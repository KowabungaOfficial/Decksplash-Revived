// DeckSplash Revival - core helpers (config, logging, identity, runtime tick, offline events)
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Networking;

namespace DeckSplashRevival
{
    public static class Log
    {
        static int _errors;
        public static void Info(string msg) { Debug.Log("[DSR] " + msg); }
        public static void Warn(string msg) { Debug.LogWarning("[DSR] " + msg); }
        public static void Error(string msg) { Debug.LogError("[DSR] " + msg); }
        public static void Exception(string where, Exception e)
        {
            _errors++;
            if (_errors <= 100 || _errors % 1000 == 0) Debug.LogError("[DSR] Error in " + where + ": " + e);
        }
    }

    public static class Util
    {
        public static bool Blank(string s) { return s == null || s.Trim().Length == 0; }
        // positive = "to" is to the right of "from" (looking down from above)
        public static float SignedAngleRight(Vector3 from, Vector3 to)
        {
            return Mathf.Atan2(from.z * to.x - from.x * to.z, from.x * to.x + from.z * to.z) * Mathf.Rad2Deg;
        }
        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        public static Vector3 RotateY(Vector3 v, float degrees) { return Quaternion.AngleAxis(degrees, Vector3.up) * v; }
    }

    /// <summary>Reflection helpers for private game members (works regardless of runtime access checks).</summary>
    public static class R
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Dictionary<string, MemberInfo> _cache = new Dictionary<string, MemberInfo>();
        static Assembly _game;
        public static Assembly Game
        {
            get { if (_game == null) _game = typeof(GameStateMachine.MainMenuContainerState).Assembly; return _game; }
        }

        static MemberInfo Find(Type type, string name)
        {
            string key = type.FullName + "::" + name;
            MemberInfo m;
            if (_cache.TryGetValue(key, out m)) return m;
            for (Type t = type; t != null && m == null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, Inst | BindingFlags.DeclaredOnly);
                if (f != null) { m = f; break; }
                PropertyInfo p = t.GetProperty(name, Inst | BindingFlags.DeclaredOnly);
                if (p != null) { m = p; break; }
            }
            _cache[key] = m;
            return m;
        }

        public static T Get<T>(object obj, string name)
        {
            MemberInfo m = Find(obj.GetType(), name);
            FieldInfo f = m as FieldInfo;
            if (f != null) return (T)f.GetValue(obj);
            PropertyInfo p = m as PropertyInfo;
            if (p != null) return (T)p.GetGetMethod(true).Invoke(obj, null);
            throw new MissingMemberException(obj.GetType().FullName, name);
        }

        public static void Set(object obj, string name, object value)
        {
            MemberInfo m = Find(obj.GetType(), name);
            FieldInfo f = m as FieldInfo;
            if (f != null) { f.SetValue(obj, value); return; }
            PropertyInfo p = m as PropertyInfo;
            if (p != null) { p.GetSetMethod(true).Invoke(obj, new object[] { value }); return; }
            throw new MissingMemberException(obj.GetType().FullName, name);
        }

        public static object Call(object obj, string name, params object[] args)
        {
            for (Type t = obj.GetType(); t != null; t = t.BaseType)
                foreach (MethodInfo mi in t.GetMethods(Inst | BindingFlags.DeclaredOnly))
                    if (mi.Name == name && mi.GetParameters().Length == args.Length) return mi.Invoke(obj, args);
            throw new MissingMethodException(obj.GetType().FullName, name);
        }

        public static object New(string typeName, params object[] args)
        {
            Type t = Game.GetType(typeName, true);
            return Activator.CreateInstance(t, Inst, null, args, null);
        }
    }

    /// <summary>Settings stored in DeckSplashRevival.ini next to Decksplash.exe</summary>
    public static class Config
    {
        public static string PlayerName = "";
        public static int MatchSize = 8;
        public static bool FillWithBots = true;
        public static int BotSkill = 1;
        public static int LobbyWaitSeconds = 60;
        public static int SearchSeconds = 6;
        public static string Maps = "";
        public static string PhotonAppId = "";
        public static string Region = "us";
        public static string NameServer = "ns.exitgames.com";
        public static string GameVersion = "DSR-1";
        public static bool UnlockAllCosmetics = false;
        public static bool SkipTitleScreen = false;
        public static bool DepthOfField = true;
        public static bool Vignette = true;
        public static bool ChromaticAberration = true;
        public static int FrameRateLimit = -1;     // 0 = unlimited; -1 = not chosen yet (set on first start)
        public static string ButtonPrompts = "Auto";
        public static bool PlayMyMusic = true;
        public static float MyMusicVolume = 0.8f;
        public static bool ShowSongNames = true;
        public static bool ShuffleMusic = true;
        public static string MusicFolder = "Music";
        public static string WindowMode = "";       // Fullscreen / Borderless / Windowed; blank = carry over the game's old Fullscreen setting
        public static float FieldOfView = 60f;
        public static bool SmoothMotion = true;
        static float _saveAt = -1f;
        static bool _loaded;

        public static readonly string[] SkillNames = { "Easy", "Normal", "Hard" };
        public static readonly string[] Regions = { "us", "usw", "eu", "asia", "jp", "au", "sa", "cae", "best" };

        public static string FilePath
        {
            get
            {
                string data = Application.dataPath;
                string root = Path.GetDirectoryName(data);
                return Path.Combine(Util.Blank(root) ? data : root, "DeckSplashRevival.ini");
            }
        }

        public static void EnsureLoaded() { if (!_loaded) Load(); }

        public static void Load()
        {
            _loaded = true;
            string path = FilePath;
            try
            {
                if (!File.Exists(path)) { Save(); Log.Info("Created settings file " + path); return; }
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1);
                    int c = val.IndexOf(" ;"); if (c >= 0) val = val.Substring(0, c);
                    c = val.IndexOf("\t;"); if (c >= 0) val = val.Substring(0, c);
                    Apply(key, val.Trim());
                }
                Normalize();
                Log.Info("Settings loaded from " + path + " (match size " + MatchSize + ", bots " + (FillWithBots ? "on" : "off") + ", skill " + SkillName + ", region " + Region + ", Photon App ID " + (Util.Blank(PhotonAppId) ? "NOT SET" : "set") + ")");
            }
            catch (Exception e) { Log.Exception("Config.Load", e); }
        }

        static void Apply(string key, string val)
        {
            switch (key)
            {
                case "playername": PlayerName = val; break;
                case "matchsize": MatchSize = ParseInt(val, MatchSize); break;
                case "fillwithbots": FillWithBots = ParseBool(val, FillWithBots); break;
                case "botskill": BotSkill = ParseSkill(val, BotSkill); break;
                case "lobbywaitseconds": LobbyWaitSeconds = ParseInt(val, LobbyWaitSeconds); break;
                case "searchseconds": SearchSeconds = ParseInt(val, SearchSeconds); break;
                case "maps": Maps = val; break;
                case "photonappid": PhotonAppId = val; break;
                case "region": Region = val.ToLowerInvariant(); break;
                case "nameserver": NameServer = val; break;
                case "gameversion": GameVersion = val; break;
                case "unlockallcosmetics": UnlockAllCosmetics = ParseBool(val, UnlockAllCosmetics); break;
                case "skiptitlescreen": SkipTitleScreen = ParseBool(val, SkipTitleScreen); break;
                case "depthoffield": DepthOfField = ParseBool(val, DepthOfField); break;
                case "vignette": Vignette = ParseBool(val, Vignette); break;
                case "chromaticaberration": ChromaticAberration = ParseBool(val, ChromaticAberration); break;
                case "frameratelimit": FrameRateLimit = Util.Blank(val) ? -1 : ParseInt(val, FrameRateLimit); break;
                case "buttonprompts": ButtonPrompts = val; break;
                case "playmymusic": PlayMyMusic = ParseBool(val, PlayMyMusic); break;
                case "mymusicvolume": MyMusicVolume = ParseInt(val.TrimEnd('%'), Mathf.RoundToInt(MyMusicVolume * 100)) / 100f; break;
                case "showsongnames": ShowSongNames = ParseBool(val, ShowSongNames); break;
                case "shufflemusic": ShuffleMusic = ParseBool(val, ShuffleMusic); break;
                case "musicfolder": MusicFolder = val; break;
                case "windowmode": WindowMode = val; break;
                case "fieldofview": FieldOfView = ParseInt(val, Mathf.RoundToInt(FieldOfView)); break;
                case "smoothmotion": SmoothMotion = ParseBool(val, SmoothMotion); break;
            }
        }

        static int ParseInt(string s, int fallback) { int v; return int.TryParse(s, out v) ? v : fallback; }
        static bool ParseBool(string s, bool fallback)
        {
            s = s.ToLowerInvariant();
            if (s == "true" || s == "1" || s == "yes" || s == "on") return true;
            if (s == "false" || s == "0" || s == "no" || s == "off") return false;
            return fallback;
        }
        static int ParseSkill(string s, int fallback)
        {
            s = s.ToLowerInvariant();
            if (s.StartsWith("e") || s == "0") return 0;
            if (s.StartsWith("n") || s == "1") return 1;
            if (s.StartsWith("h") || s == "2") return 2;
            return fallback;
        }

        public static void Normalize()
        {
            MatchSize = Mathf.Clamp(MatchSize, 2, 12);
            if (MatchSize % 2 == 1) MatchSize = Mathf.Min(12, MatchSize + 1);
            BotSkill = Mathf.Clamp(BotSkill, 0, 2);
            LobbyWaitSeconds = Mathf.Clamp(LobbyWaitSeconds, 0, 600);
            SearchSeconds = Mathf.Clamp(SearchSeconds, 0, 120);
            if (Util.Blank(Region) || Array.IndexOf(Regions, Region) < 0) Region = "us";
            if (Util.Blank(NameServer)) NameServer = "ns.exitgames.com";
            if (Util.Blank(GameVersion)) GameVersion = "DSR-1";
            PhotonAppId = (PhotonAppId ?? "").Trim();
            PlayerName = (PlayerName ?? "").Trim();
            if (FrameRateLimit > 0) FrameRateLimit = Mathf.Clamp(FrameRateLimit, 10, 1000);
            else if (FrameRateLimit < -1) FrameRateLimit = 0;
            Maps = (Maps ?? "").Trim();
            MyMusicVolume = Mathf.Clamp01(MyMusicVolume);
            if (Util.Blank(ButtonPrompts)) ButtonPrompts = "Auto";
            if (Util.Blank(MusicFolder)) MusicFolder = "Music";
            FieldOfView = Mathf.Clamp(Mathf.Round(FieldOfView), 45f, 95f);
            if (!Util.Blank(WindowMode)) WindowMode = Display.Name(Display.Parse(WindowMode));
        }

        /// <summary>Saves a moment later (for sliders, which change many times a second).</summary>
        public static void SaveSoon() { _saveAt = Time.realtimeSinceStartup + 0.6f; }
        public static void FlushSoon() { if (_saveAt > 0 && Time.realtimeSinceStartup >= _saveAt) { _saveAt = -1f; Save(); } }

        public static void Save()
        {
            try
            {
                Normalize();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; DeckSplash Revival settings. Lines starting with ; are comments.");
                sb.AppendLine("; Most of these can also be changed in-game from the main menu > Match Settings.");
                sb.AppendLine();
                sb.AppendLine("[Player]");
                sb.AppendLine("; Your name in matches. Leave blank to use your Windows user name.");
                sb.AppendLine("PlayerName=" + PlayerName);
                sb.AppendLine();
                sb.AppendLine("; Go straight to the main menu: no controller-recommended screen and no 'press any button' title screen.");
                sb.AppendLine("SkipTitleScreen=" + B(SkipTitleScreen));
                sb.AppendLine();
                sb.AppendLine("[Graphics]");
                sb.AppendLine("; Fullscreen (exclusive: the game sets your monitor's refresh rate), Borderless (a window covering the screen) or Windowed.");
                if (Util.Blank(WindowMode)) sb.AppendLine("; Left blank, it follows the game's old Fullscreen setting the first time the game starts.");
                sb.AppendLine("WindowMode=" + WindowMode);
                sb.AppendLine("; Camera field of view, 45-95 (60 = the game's own). Options > General.");
                sb.AppendLine("FieldOfView=" + Mathf.RoundToInt(FieldOfView));
                sb.AppendLine("; Draw your board between physics steps and move the camera every frame (smooth on high refresh rate monitors).");
                sb.AppendLine("SmoothMotion=" + B(SmoothMotion));
                sb.AppendLine("; Camera effects (also in Options > Video).");
                sb.AppendLine("DepthOfField=" + B(DepthOfField));
                sb.AppendLine("Vignette=" + B(Vignette));
                sb.AppendLine("ChromaticAberration=" + B(ChromaticAberration));
                sb.AppendLine("; Frame rate cap in FPS (Options > Video > Frame Rate Limit). 0 = Unlimited. Only applies with VSync off.");
                if (FrameRateLimit < 0) sb.AppendLine("; Left blank, it is set to your monitor's refresh rate the first time the game starts.");
                sb.AppendLine("FrameRateLimit=" + (FrameRateLimit >= 0 ? FrameRateLimit.ToString() : ""));
                sb.AppendLine();
                sb.AppendLine("; Button prompts: Auto (follow the keyboard or controller you use), Keyboard, Xbox, PlayStation or Nintendo.");
                sb.AppendLine("ButtonPrompts=" + ButtonPrompts);
                sb.AppendLine();
                sb.AppendLine("[Music]");
                sb.AppendLine("; MP3s in the Music folder (next to Decksplash.exe) play during matches, Free Skate and challenges.");
                sb.AppendLine("; Name them  Artist - Song.mp3  to see the artist and song on screen. Also in Options > Audio.");
                sb.AppendLine("PlayMyMusic=" + B(PlayMyMusic));
                sb.AppendLine("; 0-100");
                sb.AppendLine("MyMusicVolume=" + Mathf.RoundToInt(MyMusicVolume * 100));
                sb.AppendLine("ShowSongNames=" + B(ShowSongNames));
                sb.AppendLine("ShuffleMusic=" + B(ShuffleMusic));
                sb.AppendLine("; A folder name next to Decksplash.exe, or a full path such as C:\\Users\\me\\Music\\Skate");
                sb.AppendLine("MusicFolder=" + MusicFolder);
                sb.AppendLine();
                sb.AppendLine("[Unlocks]");
                sb.AppendLine("; false = earn decks, trucks and wheels from loot boxes (one box per level up, two items per box). true = everything unlocked.");
                sb.AppendLine("UnlockAllCosmetics=" + B(UnlockAllCosmetics));
                sb.AppendLine();
                sb.AppendLine("[Match]");
                sb.AppendLine("; Total players including bots: 2, 4, 6, 8, 10 or 12 (8 = 4v4).");
                sb.AppendLine("MatchSize=" + MatchSize);
                sb.AppendLine("; Online: fill empty slots with bots when the host starts. (Offline always uses bots.)");
                sb.AppendLine("FillWithBots=" + (FillWithBots ? "true" : "false"));
                sb.AppendLine("; Easy, Normal or Hard");
                sb.AppendLine("BotSkill=" + SkillName);
                sb.AppendLine("; Online host: start automatically after this many seconds (0 = only when full or when you press Start Now).");
                sb.AppendLine("LobbyWaitSeconds=" + LobbyWaitSeconds);
                sb.AppendLine("; Online: seconds to look for someone else's game before hosting your own.");
                sb.AppendLine("SearchSeconds=" + SearchSeconds);
                sb.AppendLine("; Blank = all maps. Or a comma list, e.g. Beach,Plaza or Coral Lagoon,Sandcastle,Pool Courtyard,Orrery,Gearworks");
                sb.AppendLine("; (Match Settings > Maps sets this too.)");
                sb.AppendLine("Maps=" + Maps);
                sb.AppendLine();
                sb.AppendLine("[Online]");
                sb.AppendLine("; Free App ID from photonengine.com (application type: PUN). Everyone playing together needs the SAME id.");
                sb.AppendLine("PhotonAppId=" + PhotonAppId);
                sb.AppendLine("; us, usw, eu, asia, jp, au, sa, cae or best. Everyone playing together must use the SAME region.");
                sb.AppendLine("Region=" + Region);
                sb.AppendLine("; Only change if Photon tells you to (alternative: ns.photonengine.io)");
                sb.AppendLine("NameServer=" + NameServer);
                sb.AppendLine("; Players only see games with the same version text.");
                sb.AppendLine("GameVersion=" + GameVersion);
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch (Exception e) { Log.Exception("Config.Save", e); }
        }

        static string B(bool v) { return v ? "true" : "false"; }

        public static string SkillName { get { return SkillNames[Mathf.Clamp(BotSkill, 0, 2)]; } }

        public static CloudRegionCode RegionCode
        {
            get
            {
                switch (Region)
                {
                    case "eu": return CloudRegionCode.eu;
                    case "us": return CloudRegionCode.us;
                    case "usw": return CloudRegionCode.usw;
                    case "asia": return CloudRegionCode.asia;
                    case "jp": return CloudRegionCode.jp;
                    case "au": return CloudRegionCode.au;
                    case "sa": return CloudRegionCode.sa;
                    case "cae": return CloudRegionCode.cae;
                    case "best": return CloudRegionCode.none;
                    default: return CloudRegionCode.us;
                }
            }
        }
    }

    public static class Identity
    {
        const string IdKey = "DSR.UserId";
        static string _id;

        public static string Id
        {
            get
            {
                if (_id != null) return _id;
                _id = PlayerPrefs.GetString(IdKey, "");
                if (Util.Blank(_id))
                {
                    _id = "dsr-" + Guid.NewGuid().ToString("N").Substring(0, 20);
                    PlayerPrefs.SetString(IdKey, _id);
                    PlayerPrefs.Save();
                }
                return _id;
            }
        }

        public static string Name
        {
            get
            {
                Config.EnsureLoaded();
                string n = Config.PlayerName;
                if (Util.Blank(n)) { try { n = Environment.UserName; } catch { n = null; } }
                if (Util.Blank(n)) n = "Skater";
                n = n.Trim();
                if (n.Length > 24) n = n.Substring(0, 24);
                return n;
            }
        }

        public static void ApplyToPhotonPlayer()
        {
            PhotonPlayer p = PhotonNetwork.player;
            if (p == null) return;
            try { p.name = Name; } catch (Exception e) { Log.Exception("set player name", e); }
            try { if (p.userId != Id) R.Set(p, "userId", Id); } catch (Exception e) { Log.Exception("set player userId", e); }
        }

        public static void SetName(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length > 24) n = n.Substring(0, 24);
            if (n.Length == 0) return;
            Config.PlayerName = n;
            Config.Save();
            ApplyToPhotonPlayer();
            try { Data.UserInfoLoader.Save(new Bossa.Skateyboard.Data.UserInfo { Name = n, ID = Id }); } catch (Exception e) { Log.Exception("save user info", e); }
            try
            {
                object c = Session.CurrentContainer;
                if (c != null) R.Get<IPartyHandler>(c, "_partyHandler").Sync();
            }
            catch (Exception e) { Log.Exception("refresh party name", e); }
            Log.Info("Player name set to '" + n + "'");
        }

        public static void ApplyLoadout()
        {
            try
            {
                PhotonPlayer p = PhotonNetwork.player;
                SaveData.PlayerData pd = SaveData.PlayerData.Load();
                var props = new ExitGames.Client.Photon.Hashtable();
                props["playerDeckName"] = pd.CurrentDeck ?? "";
                props["playerTruckName"] = pd.CurrentTruck ?? "";
                props["playerWheelName"] = pd.CurrentWheel ?? "";
                props["playerLevel"] = Progress.Level;
                props["playerXp"] = Progress.XP;
                p.SetCustomProperties(props);
            }
            catch (Exception e) { Log.Exception("ApplyLoadout", e); }
        }
    }

    /// <summary>Local XP / level progression (replaces the PlayFab backend).</summary>
    public static class Progress
    {
        public static int Level { get { return Mathf.Max(1, PlayerPrefs.GetInt("DSR.Level", 1)); } }
        public static int XP { get { return Mathf.Max(0, PlayerPrefs.GetInt("DSR.XP", 0)); } }
        public static int Threshold(int level) { return 1000 + 250 * Mathf.Max(0, level); }
        public static void Add(int amount)
        {
            int level = Level;
            int xp = XP + Mathf.Max(0, amount);
            while (xp >= Threshold(level) && level < 199) { xp -= Threshold(level); level++; }
            PlayerPrefs.SetInt("DSR.Level", level);
            PlayerPrefs.SetInt("DSR.XP", xp);
            PlayerPrefs.Save();
        }
    }

    public enum PlayMode { None, Offline, Online }

    public class DsrException : Exception
    {
        public readonly string Title;
        public DsrException(string title, string message) : base(message) { Title = title; }
    }

    public static class Session
    {
        public static PlayMode Requested = PlayMode.None;
        public static PlayMode Active = PlayMode.None;
        public static object CurrentContainer;   // GameStateMachine.MainMenuContainerState
        public static object CurrentMainMenu;    // GameStateMachine.MainMenuState
        public static bool LastErrorIsOurs;

        public static void ShowError(string title, string message)
        {
            Log.Warn(title + ": " + message);
            object c = CurrentContainer;
            if (c == null) return;
            try
            {
                var party = R.Get<IPartyHandler>(c, "_partyHandler");
                var music = R.Get<Audio.Music.IPlayer>(c, "_musicPlayer");
                var catalog = R.Get<Playfab.Data.Catalog>(c, "_catalog");
                var menuInput = R.Get<UI.Screens.IMenuInputController>(c, "_menuInputController");
                var back = new GameStateMachine.MainMenuContainerState(party, false, false, music, catalog, menuInput);
                object error = R.New("GameStateMachine.UnrecoverableErrorState", back, new DsrException(title, message), menuInput);
                if (R.Get<object>(c, "_nextState") == null) R.Set(c, "_nextState", error);
            }
            catch (Exception e) { Log.Exception("ShowError", e); }
        }
    }

    public static class Lobby
    {
        public static bool HostWaiting;
        public static float Elapsed;
        public static bool StartRequested;
        public static void Begin() { HostWaiting = true; Elapsed = 0f; StartRequested = false; }
        public static void End() { HostWaiting = false; StartRequested = false; }
    }

    public static class Runtime
    {
        public const string Version = "1.5";
        /// <summary>Photon app version: the INI's GameVersion plus a tag for this build's map set, so players
        /// without the extra maps never end up in a room that picked one.</summary>
        public static string NetVersion { get { Config.EnsureLoaded(); return Config.GameVersion + "+maps1"; } }
        static readonly List<Action> _deferred = new List<Action>();
        static bool _init;

        public static void Defer(Action a) { if (a != null) _deferred.Add(a); }

        public static void Tick()
        {
            if (!_init)
            {
                _init = true;
                Config.EnsureLoaded();
                Log.Info("DeckSplash Revival " + Version + " active (no EAC / Steam / PlayFab needed). Settings: " + Config.FilePath);
            }
            if (_deferred.Count > 0)
            {
                Action[] copy = _deferred.ToArray();
                _deferred.Clear();
                foreach (Action a in copy) { try { a(); } catch (Exception e) { Log.Exception("deferred action", e); } }
            }
            try { OfflineEvents.Pump(); } catch (Exception e) { Log.Exception("OfflineEvents", e); }
            try { Bots.Tick(Time.deltaTime); } catch (Exception e) { Log.Exception("Bots.Tick", e); }
            try { Menu.Tick(); } catch (Exception e) { Log.Exception("Menu.Tick", e); }
            try { PostFx.Tick(); } catch (Exception e) { Log.Exception("PostFx.Tick", e); }
            try { OptionsExtras.Tick(); } catch (Exception e) { Log.Exception("Options.Tick", e); }
            try { Display.Tick(); } catch (Exception e) { Log.Exception("Display.Tick", e); }
            try { Smooth.Tick(); } catch (Exception e) { Log.Exception("Smooth.Tick", e); }
            try { SkipIntro.Tick(); } catch (Exception e) { Log.Exception("SkipIntro.Tick", e); }
            try { Prompts.Tick(); } catch (Exception e) { Log.Exception("Prompts.Tick", e); }
            try { MusicDirector.Tick(); } catch (Exception e) { Log.Exception("Music.Tick", e); }
            try { Config.FlushSoon(); } catch (Exception e) { Log.Exception("Config.FlushSoon", e); }
        }
    }

    /// <summary>PUN drops RaiseEvent while offline; deliver events addressed to us on the next frame.</summary>
    public static class OfflineEvents
    {
        struct Ev { public byte Code; public object Content; }
        static readonly Queue<Ev> _queue = new Queue<Ev>();

        public static void OnRaise(byte code, object content, RaiseEventOptions options)
        {
            if (!PhotonNetwork.offlineMode || !PhotonNetwork.inRoom) return;
            bool toMe;
            if (options == null) toMe = false;
            else if (options.TargetActors != null) toMe = Array.IndexOf(options.TargetActors, PhotonNetwork.player.ID) >= 0;
            else toMe = options.Receivers == ReceiverGroup.All || options.Receivers == ReceiverGroup.MasterClient;
            if (toMe) _queue.Enqueue(new Ev { Code = code, Content = content });
        }

        public static void Pump()
        {
            if (_queue.Count == 0) return;
            if (!PhotonNetwork.offlineMode) { _queue.Clear(); return; }
            if (!PhotonNetwork.isMessageQueueRunning) return;
            int n = _queue.Count;
            while (n-- > 0 && _queue.Count > 0)
            {
                Ev e = _queue.Dequeue();
                PhotonNetwork.EventCallback cb = PhotonNetwork.OnEventCall;
                if (cb != null) cb(e.Code, e.Content, PhotonNetwork.player.ID);
            }
        }
    }
}
