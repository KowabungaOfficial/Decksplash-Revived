// DeckSplash Revival - entry points called from patched game code. Every parameter is object/primitive on purpose.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;
using WellFired.Promise;
using Framework.Core.FSM;
using GameStateMachine;
using Networking;
using Networking.Setup;
using Utils;
using Data;
using Data.Stats;
using Bossa.Skateyboard.Data;
using Bossa.Decksplash.Net.Players;
using Game.Data;
using Game.Multiplayer.Spawn;
using Game.Extensions;
using Bossa.Skateyboard;
using PlayFab;
using UI.Screens;

namespace DeckSplashRevival
{
    public static class Hooks
    {
        // ---------- frame tick (Bootstrap.Update) ----------
        public static void Tick(object bootstrap) { Runtime.Tick(); }

        // ---------- startup without Steam / EAC / PlayFab / Bossa servers ----------
        public static object Boot_AssetsToLoad(object self)
        {
            // original loaded Steam/SteamManager, which needs Steam running
            return Activator.CreateInstance(self.GetType().GetProperty("AssetsToLoad").PropertyType);
        }

        public static void Boot_OnEnterState(object self)
        {
            var menuInput = R.Get<IMenuInputController>(self, "_menuInputController");
            var buildConfig = R.Get<BuildConfig>(self, "_buildConfig");
            try
            {
                Config.EnsureLoaded();
                FixBuildConfig(buildConfig);
                var music = R.Get<Audio.Music.IPlayer>(self, "_musicPlayer");
                UserInfoLoader.Save(new UserInfo { Name = Identity.Name, ID = Identity.Id });
                PhotonNetwork.PhotonServerSettings.AppID = Config.PhotonAppId ?? "";
                Identity.ApplyToPhotonPlayer();

                PartyDataContainer container = new PartyDataContainer();
                LocalPartyHandler party = new LocalPartyHandler(container);
                new PartyLogic(new NetPlayer(Identity.Id), party, container);
                R.Set(self, "_partyHandler", party);

                Playfab.Data.Catalog catalog = LocalBackend.BuildCatalog();
                R.Set(self, "_catalog", catalog);
                LocalBackend.ApplyToPlayerData(catalog);
                try { CareerProfileStatsLoaderFactory.CachePlayerStats(); } catch (Exception e) { Log.Exception("CachePlayerStats", e); }

                // always through the title state: with Skip Title Screen on it moves on by itself on its first frame
                R.Set(self, "_nextState", new MainMenuContainerState(party, true, false, music, catalog, menuInput));
                Log.Info("Startup complete. Player '" + Identity.Name + "', level " + Progress.Level);
            }
            catch (Exception e)
            {
                Log.Exception("Startup", e);
                if (buildConfig != null) R.Set(self, "_nextState", R.New("GameStateMachine.UnrecoverableErrorState", buildConfig, e, menuInput));
            }
        }

        public static void AfterLoadBuildConfig(object self, object asset)
        {
            try { FixBuildConfig(R.Get<BuildConfig>(self, "_buildConfig")); } catch (Exception e) { Log.Exception("AfterLoadBuildConfig", e); }
        }

        public static object FixBuildConfig(object cfgObj)
        {
            BuildConfig cfg = cfgObj as BuildConfig;
            if (cfg == null) return cfgObj;
            Config.EnsureLoaded();
            cfg.EnableEAC = false;
            cfg.AnalyticsEnabled = false;
            cfg.DevelopmentAnalytics = false;
            cfg.PlayFabEnabled = false;
            cfg.DisableBossaAuth = true;
            cfg.DevConsoleEnabled = false;
            cfg.IsDebug = false;
            cfg.IsProduction = true;
            cfg.PhotonAppID = Config.PhotonAppId ?? "";
            return cfg;
        }

        public static object ResolvedObjectPromise(object ignored) { return Promise<object>.Resolved(null); }

        // ---------- PlayFab safety net ----------
        public static bool True() { return true; }

        public static void PlayFabCallFailed(string endpoint, object errorCallback)
        {
            Action<PlayFabError> cb = errorCallback as Action<PlayFabError>;
            if (cb == null) return;
            Runtime.Defer(delegate
            {
                try
                {
                    PlayFabError err = new PlayFabError();
                    err.HttpCode = 503;
                    err.HttpStatus = "ServiceUnavailable";
                    err.Error = PlayFabErrorCode.ServiceUnavailable;
                    err.ErrorMessage = "PlayFab is not used by DeckSplash Revival (" + endpoint + ")";
                    cb(err);
                }
                catch (Exception e) { Log.Exception("PlayFab error callback " + endpoint, e); }
            });
        }

        // ---------- error dialog text ----------
        public static object ErrorTitle(object result, object ex)
        {
            DsrException d = ex as DsrException;
            Session.LastErrorIsOurs = d != null;
            return d != null ? d.Title : result;
        }
        public static object ErrorText(object result, object ex) { DsrException d = ex as DsrException; return d != null ? d.Message : result; }
        public static string RetryLabel() { return Session.LastErrorIsOurs ? "Back" : "Retry"; }

        // ---------- menus ----------
        public static void OnMainMenuContainerEnter(object self) { Session.CurrentContainer = self; }
        public static void OnMainMenuEnter(object self) { Session.CurrentMainMenu = self; MusicDirector.StopGameplay("main menu"); }
        public static void OnMainMenuExit(object self) { Menu.OnMainMenuExit(); Session.CurrentMainMenu = null; }
        public static object SetMainButtons(object data, string[] texts) { return Menu.SetMainButtons(data, texts); }

        // ---------- matchmaking ----------
        public static void MatchMakingStarted(object self)
        {
            IMatchmaker mm = R.Get<IMatchmaker>(self, "_matchmaker");
            IPartyHandler ph = R.Get<IPartyHandler>(self, "_partyHandler");
            IState next;
            if (Session.Requested == PlayMode.Offline) { Session.Active = PlayMode.Offline; next = new GoOfflineState(mm, ph); }
            else { Session.Active = PlayMode.Online; next = new ConnectOnlineState(mm, ph); }
            Session.Requested = PlayMode.None;
            R.Set(self, "_nextState", next);
        }

        public static int SearchRetryCount(object self) { return Mathf.Max(1, Mathf.CeilToInt(Config.SearchSeconds / 5f)); }

        public static void GameHostEnter(object self) { Lobby.Begin(); }
        public static void GameHostExit(object self) { Lobby.End(); }

        public static void GameHostUpdate(object self, float dt)
        {
            if (R.Get<object>(self, "_nextState") != null) return;
            Lobby.Elapsed += dt;
            IMatchmaker mm = R.Get<IMatchmaker>(self, "_matchmaker");
            AuthRoomLogic auth = R.Get<AuthRoomLogic>(self, "_authRoomLogic");
            bool autoStart = R.Get<bool>(self, "_autoStart");
            bool force = false;
            try { force = R.Get<bool>(self, "ForceStartGame"); } catch { }
            int players = PhotonNetwork.room != null ? PhotonNetwork.room.playerCount : 1;
            bool full = auth != null && auth.IsReadyToGo;
            bool timer = !PhotonNetwork.offlineMode && Config.LobbyWaitSeconds > 0 && Lobby.Elapsed >= Config.LobbyWaitSeconds && (Config.FillWithBots || players >= 2);
            if (!(force || autoStart || full || timer || Lobby.StartRequested)) return;

            Log.Info("Starting match: " + players + " human(s), room size " + (PhotonNetwork.room != null ? PhotonNetwork.room.maxPlayers : 0) + (PhotonNetwork.offlineMode ? " (offline)" : " (online)"));
            Lobby.End();
            try { Bots.PrepareForMatch(); } catch (Exception e) { Log.Exception("Bots.PrepareForMatch", e); }
            mm.Cancelable = false;
            R.Set(self, "_nextState", R.New("MatchMakingStateMachine.HoldingState"));
            mm.Ready();
        }

        public static bool CreateRoom(string name, object options, object lobby)
        {
            RoomOptions ro = options as RoomOptions;
            if (PhotonNetwork.offlineMode)
            {
                if (Util.Blank(name)) name = "dsr-offline-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                Identity.ApplyToPhotonPlayer();
            }
            return PhotonNetwork.CreateRoom(name, ro, lobby as TypedLobby);
        }

        public static int MatchSize(object playlist) { Config.EnsureLoaded(); return Config.MatchSize; }

        public static void OnRaiseEvent(object peer, byte code, object content, bool reliable, object options)
        {
            try { OfflineEvents.OnRaise(code, content, options as RaiseEventOptions); } catch (Exception e) { Log.Exception("OnRaiseEvent", e); }
        }

        public static string NameServerHost() { Config.EnsureLoaded(); return Util.Blank(Config.NameServer) ? "ns.exitgames.com" : Config.NameServer; }

        // ---------- bots: identity / teams ----------
        public static object FindPlayerFallback(object result, object id)
        {
            if (result != null) return result;
            try { return BotRegistry.FakePlayer((int)id); } catch { return null; }
        }

        public static int GetTeamIdFor(object netPlayerObj)
        {
            INetPlayer np = netPlayerObj as INetPlayer;
            if (!PhotonNetwork.inRoom) throw new Exception("Not in a room, or has no data.");
            if (np != null)
            {
                BotInfo bot = BotRegistry.ByUserId(np.UniqueId);
                if (bot != null) return bot.Team;
            }
            var props = PhotonNetwork.room.customProperties;
            if (!props.ContainsKey("teamDistribution")) throw new Exception("No team distribution.");
            Dictionary<string, int> dict = JsonConvert.DeserializeObject<Dictionary<string, int>>(props["teamDistribution"] as string);
            return dict[np.UniqueId] + 1;
        }

        public static object AugmentExpectedPlayers(object humans)
        {
            IEnumerable<ExpectedPlayer> list = humans as IEnumerable<ExpectedPlayer>;
            if (list == null) return humans;
            List<ExpectedPlayer> bots = BotRegistry.ExpectedPlayers();
            if (bots.Count == 0) return humans;
            Log.Info("Match roster includes " + bots.Count + " bot(s)");
            return list.Concat(bots);
        }

        public static bool IsLocalOrBot(object psObj)
        {
            PlayerState ps = psObj as PlayerState;
            if (ps == null) return false;
            if (ps.IsLocal) return true;
            return PhotonNetwork.isMasterClient && ps.photonView != null && BotRegistry.IsBotActor(ps.photonView.ownerId);
        }

        public static void SpawnBotAvatars(object self) { Bots.SpawnAvatars(); }
        public static void BeforeSetupForPlay(object self, object cam) { Bots.BeforeSetup(self as Game.Multiplayer.Player.PlayerDefinition); }
        public static void AfterSetupForPlay(object self, object cam) { Bots.AfterSetup(self as Game.Multiplayer.Player.PlayerDefinition); }
        public static void OnPlayingEnter(object self) { Bots.OnPlayingStarted(); }
        public static void OnInGameExit(object self) { Bots.OnMatchEnded(); MusicDirector.StopGameplay("left the match"); }

        // ---------- 1.1: exit without the 100k splash, options, post effects, controllers, free loot box ----------
        public static void QuitNow(object endState) { Log.Info("Quitting"); Application.Quit(); }
        public static void NoUpdate(object self, float dt) { }
        public static void OptionsCreated(object screen, object data, object menuInput) { OptionsExtras.ScreenCreated(screen, data, menuInput); }
        public static void PopulateResolutions(object data, object list) { OptionsExtras.PopulateResolutions(data, list); }
        public static void SelectSavedResolution(object data, object list, object settings) { OptionsExtras.SelectSavedResolution(data, list, settings); }
        public static void ApplyResolution(object screen) { OptionsExtras.ApplyResolution(screen); }
        public static void AfterPostProcessing(object loader) { PostFx.Apply(loader); }
        public static void AfterApplyVideoSettings(object loader)
        {
            try { OptionsExtras.OnVideoSettingsApplied((Data.Settings.Video.VideoSettingsLoader)loader); }
            catch (Exception e) { Log.Exception("frame cap", e); }
        }
        public static void RegisterControllerProfiles() { Controllers.Register(); }

        // ---------- 1.3: extra maps ----------
        public static void EnsureMaps(object library) { try { CustomMaps.Register(library); } catch (Exception e) { Log.Exception("EnsureMaps", e); } }
        public static void EnsureMapsName(object library, string name) { EnsureMaps(library); }
        public static void AfterMapLoaded() { try { CustomMaps.OnMapLoaded(); } catch (Exception e) { Log.Exception("AfterMapLoaded", e); } }
        public static void OnCountdownEnter(object state)
        {
            try { CustomMaps.OnCountdown(); } catch (Exception e) { Log.Exception("map banner", e); }
            MusicDirector.StartGameplay("match");
        }
        public static void OnFreeSkateMenu(object selectState)
        {
            try { CustomMaps.AddFreeSkateLevels(R.Get<object>(selectState, "_singlePlayerLevelData")); }
            catch (Exception e) { Log.Exception("free skate maps", e); }
            MusicDirector.StopGameplay("free skate menu");
        }
        public static object FreeSkateSceneLoaded(object result, object transientData, object op)
        {
            try { CustomMaps.OnFreeSkateLoaded(transientData); } catch (Exception e) { Log.Exception("free skate map", e); }
            return result;
        }

        // The free loot box flow normally needs an email + mailing list; skip straight to "claim".
        public static object MapFreeLootPanel(object screen, object state)
        {
            if (state is FreeLootBoxScreenState && (FreeLootBoxScreenState)state == FreeLootBoxScreenState.EnterEmail)
            {
                try { ((GameStateMachine.FreeLootBoxesScreen)screen).SetEmailOnClaimScreen("Your free loot box is ready!"); } catch { }
                return FreeLootBoxScreenState.Confirmation;
            }
            return state;
        }

        public static void FreeLootSubmitEmail(object lootState, string email)
        {
            var screen = R.Get<GameStateMachine.FreeLootBoxesScreen>(lootState, "_freeLootBoxesScreen");
            if (!Rewards.FreeClaimed) { screen.SetEmailOnClaimScreen("Your free loot box is ready!"); screen.ShowPanel(FreeLootBoxScreenState.Confirmation); return; }
            screen.ShowError(FreeLootAlreadyClaimedText(), "Back", delegate
            {
                screen.Hide();
                try { R.Get<IMenuInputController>(lootState, "_menuInputController").EnableInput(); } catch { }
                try { R.Call(R.Get<object>(lootState, "_commonScreenElements"), "ShowControls"); } catch { }
            });
        }

        public static string FreeLootAlreadyClaimedText() { return "You've already claimed your free loot box!\nEvery level up earns you another one."; }
        public static void OnLootScreenEnter(object lootState) { LootScreen.Retext(lootState); }
        public static void AfterSetBoxContent(object lootState, object contents, object playerData) { LootScreen.AfterSetBoxContent(lootState); }

        // ---------- 1.4: title screen, Play button ----------
        /// <summary>TitleState.Update: with Skip Title Screen on, go on to the main menu as if a button had been pressed.</summary>
        public static void TitleUpdate(object titleState, float dt)
        {
            try
            {
                Config.EnsureLoaded();
                if (!Config.SkipTitleScreen || R.Get<object>(titleState, "_nextState") != null) return;
                object next = new MainMenuState(R.Get<IMatchmaker>(titleState, "_matchmaker"), R.Get<CommonScreenElements>(titleState, "_commonScreenElements"),
                    R.Get<Playfab.Data.Catalog>(titleState, "_catalog"), R.Get<IMenuInputController>(titleState, "_menuInputController"), null);
                R.Set(titleState, "_nextState", next);
                Log.Info("Skip Title Screen is on: going straight to the main menu");
            }
            catch (Exception e) { Log.Exception("skip title screen", e); }
        }
        public static void PlayPressed(object mainMenuState) { Menu.OnPlayPressed(mainMenuState); }

        // ---------- 1.4: your music, button prompts ----------
        public static void OnSinglePlayerEnter(object state) { MusicDirector.StartGameplay("Free Skate / challenge"); }
        public static void OnMatchMusicEnd(object musicPlayer) { MusicDirector.StopGameplay("match over"); }
        public static void OnMenuMusic(object musicPlayer) { MusicDirector.StopGameplay("menu music"); }
        public static void MenuBindings(object bindings) { Prompts.AddKeyboardBindings(bindings); }

        // ---------- 1.5: window modes, one APPLY button, field of view, smoother motion, skip the start-up screens ----------
        public static void DisplaySetResolution(int width, int height, bool fullScreen, int refreshRate) { Display.SetResolution(width, height, fullScreen, refreshRate); }
        public static void CameraFixedStep(object cam, bool averaged) { Smooth.CameraFixedStep(cam, averaged); }
        public static void CameraFrameStep(object cam, bool averaged) { Smooth.CameraFrameStep(cam, averaged); }
        public static float AdjustFov(object camera, object fov) { return Smooth.AdjustFov(camera, fov); }
        public static object StartupScreenType(object result, object state) { return SkipIntro.ScreenType(result, state); }
        public static void OptionsHidden(object screen, object menuInput)
        {
            try { Pending.OnHidden(screen); } catch (Exception e) { Log.Exception("options closed", e); }
        }
        public static void OptionsDefaults(object screen)
        {
            try { OptionsExtras.AfterRestoreDefaults(screen); } catch (Exception e) { Log.Exception("options defaults", e); }
        }
        public static string PlayLabel() { return Menu.PlayLabel(); }
        public static string BusyLabel() { return Menu.BusyLabel(); }

        // ---------- more than 3 players per team ----------
        public static void BuildRespawn(object self)
        {
            PlayerRespawner r = (PlayerRespawner)self;
            List<Transform> spawns = R.Get<List<Transform>>(self, "_spawnPoints");
            int id = R.Get<int>(self, "_id");
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            List<Transform> valid = spawns == null ? new List<Transform>() : spawns.Where(t => t != null).ToList();
            int n = valid.Count;
            if (n > 0)
            {
                int idx = ((id % n) + n) % n;
                int lap = Mathf.Max(0, id) / n;
                Transform t = valid[idx];
                pos = t.position;
                rot = t.rotation;
                Vector3 origin = pos;
                if (lap > 0)
                {
                    float side = ((lap % 2 == 1) ? 1f : -1f) * 1.8f * ((lap + 1) / 2);
                    pos += rot * new Vector3(side, 0f, -1.5f * lap);
                    origin = pos + Vector3.up * 2f;
                }
                RaycastHit hit;
                if (Physics.Raycast(origin, Vector3.down, out hit, float.PositiveInfinity, LayerMaskExtensions.GroundedMask, QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y;
            }
            r.RespawnPosition = pos;
            r.RespawnOrientation = rot;
        }

        // Results screens have a fixed number of name slots per team: show the first ones (humans are listed first).
        public static object LimitTeams(object groupsObj, object data)
        {
            IEnumerable<IGrouping<int, ExpectedPlayer>> groups = groupsObj as IEnumerable<IGrouping<int, ExpectedPlayer>>;
            if (groups == null || data == null) return groupsObj;
            try
            {
                int cap1 = Capacity(data, "Team1"), cap2 = Capacity(data, "Team2");
                List<IGrouping<int, ExpectedPlayer>> result = new List<IGrouping<int, ExpectedPlayer>>();
                foreach (IGrouping<int, ExpectedPlayer> g in groups)
                {
                    int cap = g.Key == 1 ? cap1 : cap2;
                    result.Add(new TeamGroup(g.Key, g.Take(cap).ToList()));
                }
                return result;
            }
            catch (Exception e) { Log.Exception("LimitTeams", e); return groupsObj; }
        }

        static int Capacity(object data, string prefix)
        {
            int cap = int.MaxValue;
            foreach (var p in data.GetType().GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
            {
                if (!p.Name.StartsWith(prefix) || p.GetIndexParameters().Length > 0) continue;
                System.Collections.ICollection c = null;
                try { c = p.GetValue(data, null) as System.Collections.ICollection; } catch { }
                if (c != null) cap = Mathf.Min(cap, c.Count);
            }
            return cap;
        }
    }
}
