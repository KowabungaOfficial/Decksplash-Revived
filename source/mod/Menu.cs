// DeckSplash Revival - main menu additions (Play Offline, Match Settings) and connection states
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Framework.Core.FSM;
using Networking;
using Networking.Setup;
using MatchMakingStateMachine;
using UI.Screens;
using Bossa.Skateyboard.UI;

namespace DeckSplashRevival
{
    public static class Menu
    {
        enum PanelKind { None, Play, Lobby, Settings, Maps }

        static UI.Screens.MainMenuScreenData _data;
        static UIButton _play, _settingsBtn, _panelOrigin;
        static List<UIButton> _panelButtons;
        static GameObject _panel;
        static PanelKind _kind;
        static CanvasGroup _mainGroup;
        static Action _savedCancel;
        // name editing
        static bool _editing, _savedNav = true;
        static string _nameBuffer = "";
        static float _ignoreClicksUntil, _editStarted;
        // map picker (Match Settings > Maps)
        static List<string> _mapValues;
        static float _cellHeight = 47f;
        static string _lobbyText;

        static void ResetState()
        {
            if (_editing) EndNameEdit(false);
            try
            {
                // leaving the menu with a panel open: put the main buttons back
                if (_mainGroup != null) { _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true; }
                if (_panel != null) UnityEngine.Object.Destroy(_panel);
            }
            catch (Exception e) { Log.Exception("reset menu panel", e); }
            _data = null; _play = null; _settingsBtn = null; _panelOrigin = null; _panelButtons = null; _panel = null; _kind = PanelKind.None;
            _mainGroup = null; _savedCancel = null; _lobbyText = null;
        }

        public static void OnMainMenuExit() { ResetState(); }

        /// <summary>Main menu buttons: Play (asks Online or Offline), Match Settings, then the game's own buttons.</summary>
        public static object SetMainButtons(object dataObj, string[] texts)
        {
            UI.Screens.MainMenuScreenData data = (UI.Screens.MainMenuScreenData)dataObj;
            ResetState();
            _data = data;
            try
            {
                Transform news = data.transform.Find("News Panel");   // "Wishlist on Steam" panel
                if (news != null) news.gameObject.SetActive(false);
            }
            catch (Exception e) { Log.Exception("hide wishlist panel", e); }
            List<string> all = new List<string>(texts);
            int playIdx = all.IndexOf("Play Online");
            if (playIdx >= 0) all[playIdx] = PlayLabel();
            int settingsIdx = all.IndexOf("Free Skate");
            if (settingsIdx < 0) settingsIdx = playIdx >= 0 ? playIdx + 1 : 0;
            all.Insert(settingsIdx, "Match Settings");
            List<UIButton> created = data.SetButtonTexts(all.ToArray());
            _settingsBtn = created[settingsIdx];
            _play = playIdx >= 0 ? created[playIdx < settingsIdx ? playIdx : playIdx + 1] : null;
            _settingsBtn.GetComponent<Button>().onClick.AddListener(delegate { OpenPanel(PanelKind.Settings, _settingsBtn); });
            List<UIButton> originals = new List<UIButton>(created);
            originals.Remove(_settingsBtn);
            return originals;
        }

        static IMatchmaker Matchmaker()
        {
            object s = Session.CurrentMainMenu;
            return s == null ? null : R.Get<IMatchmaker>(s, "_matchmaker");
        }

        static IMenuInputController MenuInput()
        {
            object s = Session.CurrentMainMenu;
            return s == null ? null : R.Get<IMenuInputController>(s, "_menuInputController");
        }

        // ---------------- Play button ----------------
        public static string PlayLabel() { return "Play"; }

        /// <summary>The Play button's text while matchmaking (the game shows "Cancel MatchMaking").</summary>
        public static string BusyLabel()
        {
            if (Lobby.HostWaiting && Session.Active == PlayMode.Online) return LobbyLabel(false);
            if (Session.Active == PlayMode.Offline) return "Starting...";
            return "Cancel Matchmaking";
        }

        static string LobbyLabel(bool startNow)
        {
            int n = PhotonNetwork.room != null ? PhotonNetwork.room.playerCount : 1;
            int max = PhotonNetwork.room != null ? PhotonNetwork.room.maxPlayers : Config.MatchSize;
            string text = (startNow ? "Start Now (" : "Lobby (") + n + "/" + max + ")";
            if (Config.LobbyWaitSeconds > 0) text += " " + Mathf.Max(0, Mathf.CeilToInt(Config.LobbyWaitSeconds - Lobby.Elapsed)) + "s";
            return text;
        }

        /// <summary>Replaces MainMenuState.OnPlayOnline: Play asks Online or Offline; while matchmaking it cancels (or, hosting a lobby, offers Start Now).</summary>
        public static void OnPlayPressed(object mainMenuState)
        {
            try
            {
                if (Time.unscaledTime < _ignoreClicksUntil || _panel != null) return;
                IMatchmaker mm = R.Get<IMatchmaker>(mainMenuState, "_matchmaker");
                UI.Screens.MainMenuScreenData data = R.Get<UI.Screens.MainMenuScreenData>(mainMenuState, "_mainMenuScreenData");
                if (mm == null) return;
                if (mm.FindingAMatch)
                {
                    if (Lobby.HostWaiting && Session.Active == PlayMode.Online) { OpenPanel(PanelKind.Lobby, _play); return; }
                    if (Session.Active == PlayMode.Offline) return;   // an offline match is starting
                    mm.StopMatchMaking();
                    if (data != null) data.DisablePlayOnlineFor(1.4f);
                    return;
                }
                OpenPanel(PanelKind.Play, _play);
            }
            catch (Exception e) { Log.Exception("Play", e); }
        }

        static void StartMatch(PlayMode mode)
        {
            IMatchmaker mm = Matchmaker();
            if (mm == null || mm.FindingAMatch) return;
            Session.Requested = mode;
            mm.StartMatchMaking();
            Log.Info(mode == PlayMode.Offline ? "Play > Offline" : "Play > Online");
            try { if (_data != null) _data.DisablePlayOnlineFor(1.4f); } catch { }
        }

        static void OnPlayChoice(int idx)
        {
            if (Time.unscaledTime < _ignoreClicksUntil) return;
            ClosePanel();
            try
            {
                if (idx == 0) StartMatch(PlayMode.Online);
                else if (idx == 1) StartMatch(PlayMode.Offline);
            }
            catch (Exception e) { Log.Exception("Play choice", e); }
        }

        static string[] LobbyTexts() { return new[] { LobbyLabel(true), "Cancel Matchmaking", "Back" }; }

        static void OnLobbyChoice(int idx)
        {
            if (Time.unscaledTime < _ignoreClicksUntil) return;
            ClosePanel();
            try
            {
                if (idx == 0 && Lobby.HostWaiting) { Lobby.StartRequested = true; Log.Info("Host pressed Start Now"); }
                else if (idx == 1)
                {
                    IMatchmaker mm = Matchmaker();
                    if (mm != null && mm.FindingAMatch) { mm.StopMatchMaking(); if (_data != null) _data.DisablePlayOnlineFor(1.4f); }
                }
            }
            catch (Exception e) { Log.Exception("Lobby choice", e); }
        }

        public static void Tick()
        {
            if (_editing) { try { TickNameEdit(); } catch (Exception e) { Log.Exception("name edit", e); EndNameEdit(false); } }
            if (_panel == null || _kind != PanelKind.Lobby) return;
            try
            {
                if (!Lobby.HostWaiting) { ClosePanel(); return; }
                string t = LobbyLabel(true);
                if (t != _lobbyText && _panelButtons != null && _panelButtons.Count > 0 && _panelButtons[0]) { _panelButtons[0].SetText(t); _lobbyText = t; }
            }
            catch (Exception e) { Log.Exception("lobby panel", e); }
        }

        // ---------------- panels (Play, Lobby, Match Settings, Maps): drawn over the faded-out main buttons ----------------
        static void OpenPanel(PanelKind kind, UIButton origin)
        {
            try
            {
                if (_data == null || _panel != null || Time.unscaledTime < _ignoreClicksUntil) return;
                RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
                GameObject panel = UnityEngine.Object.Instantiate(parent.gameObject, parent.parent, false);
                panel.name = "DSR_MenuPanel";
                for (int i = panel.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
                CanvasGroup cloned = panel.GetComponent<CanvasGroup>();
                if (cloned != null) { cloned.alpha = 1f; cloned.interactable = true; cloned.blocksRaycasts = true; }
                panel.transform.SetSiblingIndex(parent.GetSiblingIndex() + 1);
                _panel = panel;
                _panelOrigin = origin;
                GridLayoutGroup grid = panel.GetComponent<GridLayoutGroup>();
                if (grid != null && grid.cellSize.y > 1f) _cellHeight = grid.cellSize.y;

                _mainGroup = parent.GetComponent<CanvasGroup>();
                if (_mainGroup == null) _mainGroup = parent.gameObject.AddComponent<CanvasGroup>();
                _mainGroup.alpha = 0f;
                _mainGroup.interactable = false;
                _mainGroup.blocksRaycasts = false;

                IMenuInputController mi = MenuInput();
                if (mi != null) { _savedCancel = mi.OnCancel; mi.OnCancel = OnPanelCancel; }
                ShowPanel(kind, 0);
            }
            catch (Exception e)
            {
                Log.Exception("OpenPanel " + kind, e);
                ClosePanel();
            }
        }

        static void ShowPanel(PanelKind kind, int select)
        {
            _kind = kind;
            switch (kind)
            {
                case PanelKind.Play: Populate(new[] { "Play Online", "Play Offline", "Back" }, OnPlayChoice, select, _cellHeight); break;
                case PanelKind.Lobby: _lobbyText = null; Populate(LobbyTexts(), OnLobbyChoice, select, _cellHeight); break;
                case PanelKind.Settings: Populate(SettingsTexts(), OnSettingClicked, select, _cellHeight); break;
                case PanelKind.Maps: ShowMapPicker(); break;
            }
        }

        /// <summary>Fills the open panel with buttons.</summary>
        static void Populate(string[] texts, Action<int> onClick, int select, float cellHeight)
        {
            if (_panel == null) return;
            for (int i = _panel.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(_panel.transform.GetChild(i).gameObject);
            GridLayoutGroup grid = _panel.GetComponent<GridLayoutGroup>();
            if (grid != null) grid.cellSize = new Vector2(grid.cellSize.x, cellHeight);
            RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
            Selectable[] saved = _data.Buttons;
            R.Set(_data, "_buttonParent", _panel.GetComponent<RectTransform>());
            try { _panelButtons = _data.SetButtonTexts(texts); }
            finally { R.Set(_data, "_buttonParent", parent); _data.Buttons = saved; }
            for (int i = 0; i < _panelButtons.Count; i++)
            {
                int idx = i;
                _panelButtons[i].GetComponent<Button>().onClick.AddListener(delegate { onClick(idx); });
            }
            IMenuInputController mi = MenuInput();
            if (mi != null && _panelButtons.Count > 0)
                mi.CurrentSelectable = _panelButtons[Mathf.Clamp(select, 0, _panelButtons.Count - 1)].GetComponent<Selectable>();
        }

        static void OnPanelCancel()
        {
            if (_kind == PanelKind.Maps) { _ignoreClicksUntil = Time.unscaledTime + 0.2f; Runtime.Defer(delegate { ShowPanel(PanelKind.Settings, 6); }); }
            else ClosePanel();
        }

        static void ClosePanel()
        {
            try
            {
                if (_panel == null) return;
                if (_editing) EndNameEdit(false);
                UnityEngine.Object.Destroy(_panel);
                _panel = null;
                _panelButtons = null;
                _kind = PanelKind.None;
                if (_mainGroup != null)
                {
                    // switching the flags back (rather than removing the group) makes every main button re-check
                    // that it may be used again, so none stay greyed out
                    _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true;
                    _mainGroup = null;
                }
                _ignoreClicksUntil = Time.unscaledTime + 0.25f;
                IMenuInputController mi = MenuInput();
                if (mi != null)
                {
                    mi.OnCancel = _savedCancel;
                    if (_panelOrigin) mi.CurrentSelectable = _panelOrigin.GetComponent<Selectable>();
                }
                _savedCancel = null;
            }
            catch (Exception e) { Log.Exception("ClosePanel", e); }
        }

        // ---------------- map picker ----------------
        static void ShowMapPicker()
        {
            if (_panel == null) return;
            _kind = PanelKind.Maps;
            List<string> labels = new List<string>();
            _mapValues = new List<string>();
            Action<string, string> add = (label, value) => { labels.Add(label); _mapValues.Add(value); };
            add("All Maps", "");
            add("New Maps Only", MapChoice.Join(MapChoice.New));
            add("Classic Maps Only", MapChoice.Join(MapChoice.Classic));
            foreach (string n in MapChoice.New) add(n, n);
            foreach (string n in MapChoice.Classic) add(n, n);
            string cur = MapChoice.Normal(Config.Maps);
            int current = _mapValues.FindIndex(v => string.Equals(v, cur, StringComparison.OrdinalIgnoreCase));
            if (current >= 0) labels[current] = "> " + labels[current];
            labels.Add("Back");
            // a long list: slightly shorter rows so it fits on every screen shape
            Populate(labels.ToArray(), OnMapPicked, current >= 0 ? current : 0, Mathf.Min(_cellHeight, 40f));
        }

        static void OnMapPicked(int idx)
        {
            try
            {
                if (Time.unscaledTime < _ignoreClicksUntil) return;
                _ignoreClicksUntil = Time.unscaledTime + 0.2f;
                if (_mapValues != null && idx >= 0 && idx < _mapValues.Count)
                {
                    Config.Maps = _mapValues[idx];
                    Config.Save();
                    Log.Info("Maps: " + MapChoice.Label);
                }
                Runtime.Defer(delegate { ShowPanel(PanelKind.Settings, 6); });   // rebuild next frame, not inside this button's click
            }
            catch (Exception e) { Log.Exception("Map picker", e); }
        }

        static string[] SettingsTexts()
        {
            int n = Config.MatchSize;
            return new[]
            {
                "Name: " + Identity.Name,
                "Profile Picture: " + (Avatars.Current != null ? "Change" : "Choose"),
                "Players: " + n + " (" + (n / 2) + "v" + (n / 2) + ")",
                "Online Bots: " + (Config.FillWithBots ? "Fill Empty Slots" : "Off"),
                "Bot Skill: " + Config.SkillName,
                "Online Region: " + Config.Region.ToUpperInvariant(),
                "Maps: " + MapChoice.Label,
                "Back"
            };
        }

        static void RefreshTexts()
        {
            if (_panelButtons == null || _kind != PanelKind.Settings) return;
            string[] texts = SettingsTexts();
            for (int i = 0; i < _panelButtons.Count && i < texts.Length; i++)
                if (_panelButtons[i]) _panelButtons[i].SetText(texts[i]);
        }

        static void OnSettingClicked(int idx)
        {
            try
            {
                if (_editing || Time.unscaledTime < _ignoreClicksUntil) return;
                switch (idx)
                {
                    case 0: BeginNameEdit(); return;
                    case 1: Avatars.Pick(); _ignoreClicksUntil = Time.unscaledTime + 0.5f; break;
                    case 2: Config.MatchSize = Config.MatchSize >= 12 ? 2 : Config.MatchSize + 2; break;
                    case 3: Config.FillWithBots = !Config.FillWithBots; break;
                    case 4: Config.BotSkill = (Config.BotSkill + 1) % 3; break;
                    case 5:
                        {
                            int i = Array.IndexOf(Config.Regions, Config.Region);
                            Config.Region = Config.Regions[(i + 1) % Config.Regions.Length];
                            if (PhotonNetwork.connected && !PhotonNetwork.offlineMode && !PhotonNetwork.inRoom) PhotonNetwork.Disconnect();
                            break;
                        }
                    case 6: _ignoreClicksUntil = Time.unscaledTime + 0.2f; Runtime.Defer(ShowMapPicker); return;
                    default: ClosePanel(); return;
                }
                Config.Save();
                RefreshTexts();
            }
            catch (Exception e) { Log.Exception("Match Settings", e); }
        }

        // ---------------- name editing: type straight into the button ----------------
        static void BeginNameEdit()
        {
            _editing = true;
            _editStarted = Time.unscaledTime;
            _nameBuffer = Identity.Name;
            IMenuInputController mi = MenuInput();
            if (mi != null) mi.DisableInput();
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) { _savedNav = es.sendNavigationEvents; es.sendNavigationEvents = false; }
            ShowNameText();
        }

        static void EndNameEdit(bool commit)
        {
            if (!_editing) return;
            _editing = false;
            _ignoreClicksUntil = Time.unscaledTime + 0.4f;
            if (commit && _nameBuffer.Trim().Length > 0) Identity.SetName(_nameBuffer);
            IMenuInputController mi = MenuInput();
            if (mi != null) mi.EnableInput();
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) es.sendNavigationEvents = _savedNav;
            RefreshTexts();
        }

        static void TickNameEdit()
        {
            foreach (char ch in Input.inputString)
            {
                if (ch == '\b') { if (_nameBuffer.Length > 0) _nameBuffer = _nameBuffer.Substring(0, _nameBuffer.Length - 1); }
                else if (ch == '\n' || ch == '\r') { EndNameEdit(true); return; }
                else if (!char.IsControl(ch) && ch != '|' && ch != ';' && _nameBuffer.Length < 24) _nameBuffer += ch;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { EndNameEdit(false); return; }
            if (Time.unscaledTime - _editStarted > 0.3f)
            {
                InControl.InputDevice dev = InControl.InputManager.ActiveDevice;
                if (dev != null && dev.Action2.WasPressed) { EndNameEdit(false); return; }
                if (dev != null && dev.Action1.WasPressed) { EndNameEdit(true); return; }
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) { EndNameEdit(true); return; }
            }
            ShowNameText();
        }

        static void ShowNameText()
        {
            if (_kind != PanelKind.Settings || _panelButtons == null || _panelButtons.Count == 0 || !_panelButtons[0]) return;
            bool caret = ((int)(Time.unscaledTime * 2f)) % 2 == 0;
            _panelButtons[0].SetText("Name: " + _nameBuffer + (caret ? "_" : " "));
        }
    }

    /// <summary>Switches PUN to offline mode, then lets the normal "create a private room" flow run (bots fill the room).</summary>
    public class GoOfflineState : IState, Framework.Core.FSM.IUpdateable
    {
        readonly IMatchmaker _mm;
        readonly IPartyHandler _ph;
        IState _next;
        float _t;

        public GoOfflineState(IMatchmaker mm, IPartyHandler ph) { _mm = mm; _ph = ph; }

        public void OnEnterState()
        {
            _mm.OnMatchMakingStopped = (Action)Delegate.Combine(_mm.OnMatchMakingStopped, new Action(Stopped));
            if (!PhotonNetwork.offlineMode && PhotonNetwork.connected) { Log.Info("Disconnecting from Photon for an offline match"); PhotonNetwork.Disconnect(); }
        }

        public void OnExitState() { _mm.OnMatchMakingStopped = (Action)Delegate.Remove(_mm.OnMatchMakingStopped, new Action(Stopped)); }
        public bool CanTransition() { return _next != null; }
        public IState GetNextState() { return _next; }

        public void Update(float dt)
        {
            if (_next != null) return;
            _t += dt;
            bool ready = PhotonNetwork.offlineMode || !PhotonNetwork.connected;
            if (!ready && _t < 6f) return;
            try
            {
                if (!PhotonNetwork.offlineMode) PhotonNetwork.offlineMode = true;
                if (PhotonNetwork.inRoom) PhotonNetwork.LeaveRoom();
                Identity.ApplyToPhotonPlayer();
                Identity.ApplyLoadout();
                _ph.StartMatchMaking();
                Log.Info("Starting offline match vs bots (" + Config.MatchSize + " players, " + Config.SkillName + " bots)");
                _next = (IState)R.New("MatchMakingStateMachine.PartyHostCreateRoomState", _mm, _ph, false);
            }
            catch (Exception e)
            {
                Log.Exception("GoOffline", e);
                _next = new WaitForStartState(_mm, _ph);
                try { _mm.StopMatchMaking(); } catch { }
                Session.ShowError("Offline Mode", "Could not start an offline match: " + e.Message);
            }
        }

        void Stopped() { if (_next == null) _next = new WaitForStartState(_mm, _ph); }
    }

    /// <summary>Connects to Photon Cloud with the player's own App ID, then runs the normal search/host flow.</summary>
    public class ConnectOnlineState : IState, Framework.Core.FSM.IUpdateable
    {
        readonly IMatchmaker _mm;
        readonly IPartyHandler _ph;
        IState _next;
        float _t;
        bool _failed;

        public ConnectOnlineState(IMatchmaker mm, IPartyHandler ph) { _mm = mm; _ph = ph; }

        public void OnEnterState()
        {
            _mm.OnMatchMakingStopped = (Action)Delegate.Combine(_mm.OnMatchMakingStopped, new Action(Stopped));
            Config.EnsureLoaded();
            if (Util.Blank(Config.PhotonAppId))
            {
                Fail("Online Setup Needed",
                    "Online play needs a free Photon App ID.\n1. Sign up at photonengine.com\n2. Create an application of type PUN and copy its App ID\n3. Paste it after PhotonAppId= in DeckSplashRevival.ini (next to Decksplash.exe), then restart the game.\nEveryone playing together needs the same App ID. Play Offline works without it.");
                return;
            }
            try
            {
                if (PhotonNetwork.offlineMode)
                {
                    if (PhotonNetwork.inRoom) PhotonNetwork.LeaveRoom();
                    PhotonNetwork.offlineMode = false;
                }
                if (PhotonNetwork.connectedAndReady || PhotonNetwork.connected) return;
                PhotonNetwork.PhotonServerSettings.AppID = Config.PhotonAppId;
                PhotonNetwork.AuthValues = new AuthenticationValues(Identity.Id);
                Identity.ApplyToPhotonPlayer();
                Identity.ApplyLoadout();
                CloudRegionCode region = Config.RegionCode;
                string version = Runtime.NetVersion;
                Log.Info("Connecting to Photon (region " + Config.Region + ", version " + version + ")");
                bool ok = region == CloudRegionCode.none
                    ? PhotonNetwork.ConnectToBestCloudServer(version)
                    : PhotonNetwork.ConnectToRegion(region, version);
                if (!ok) Fail("Couldn't Connect", "Photon refused to start connecting. Check PhotonAppId in DeckSplashRevival.ini.");
            }
            catch (Exception e) { Log.Exception("ConnectOnline", e); Fail("Couldn't Connect", e.Message); }
        }

        public void OnExitState() { _mm.OnMatchMakingStopped = (Action)Delegate.Remove(_mm.OnMatchMakingStopped, new Action(Stopped)); }
        public bool CanTransition() { return _next != null; }
        public IState GetNextState() { return _next; }

        public void Update(float dt)
        {
            if (_next != null || _failed) return;
            _t += dt;
            if (PhotonNetwork.connectedAndReady && !PhotonNetwork.inRoom)
            {
                Log.Info("Connected to Photon. Looking for a game (" + Config.SearchSeconds + "s) before hosting one.");
                Identity.ApplyLoadout();
                _ph.StartMatchMaking();
                _next = (IState)R.New("MatchMakingStateMachine.PartyHostSearchForRoomState", _mm, _ph);
                return;
            }
            ClientState st = PhotonNetwork.connectionStateDetailed;
            if (_t > 3f && (st == ClientState.Disconnected || st == ClientState.PeerCreated))
                Fail("Couldn't Connect", "Photon closed the connection. Check that PhotonAppId in DeckSplashRevival.ini is a PUN App ID, that region '" + Config.Region + "' is right, and that you're online.");
            else if (_t > 30f)
                Fail("Couldn't Connect", "Timed out reaching Photon (region '" + Config.Region + "'). Check your internet connection and firewall.");
        }

        void Fail(string title, string message)
        {
            if (_failed) return;
            _failed = true;
            _next = new WaitForStartState(_mm, _ph);
            try { _mm.StopMatchMaking(); } catch (Exception e) { Log.Exception("StopMatchMaking", e); }
            Session.ShowError(title, message);
        }

        void Stopped() { if (_next == null) _next = new WaitForStartState(_mm, _ph); }
    }

    /// <summary>Match Settings "Maps" row: all maps, the new ones, the classic ones, or one map.</summary>
    public static class MapChoice
    {
        public static List<string> Classic { get { return new List<string>(CustomMaps.OriginalMaps); } }
        public static List<string> New { get { return CustomMaps.Names; } }

        static List<string> Choices()
        {
            List<string> c = new List<string> { "", Join(New), Join(Classic) };
            c.AddRange(New);
            c.AddRange(Classic);
            return c;
        }

        public static string Join(List<string> l) { return string.Join(",", l.ToArray()); }

        public static string Normal(string s)
        {
            return string.Join(",", (s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        }

        public static string Label
        {
            get
            {
                string cur = Normal(Config.Maps);
                if (cur.Length == 0) return "All (" + (New.Count + Classic.Count) + ")";
                if (string.Equals(cur, Join(New), StringComparison.OrdinalIgnoreCase)) return "New Maps Only";
                if (string.Equals(cur, Join(Classic), StringComparison.OrdinalIgnoreCase)) return "Classic Maps Only";
                if (cur.IndexOf(',') < 0) return cur;
                return "Custom List";
            }
        }

        public static void Next()
        {
            List<string> c = Choices();
            string cur = Normal(Config.Maps);
            int i = c.FindIndex(x => string.Equals(x, cur, StringComparison.OrdinalIgnoreCase));
            Config.Maps = c[(i + 1) % c.Count];
        }
    }
}
