// Decksplash Revived - core helpers (config, logging, identity, runtime tick, offline events)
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
        /// <summary>1.9.20: the player typed their name (Match Settings > Name). Until then the name is a made-up one.</summary>
        public static bool NameChosen;
        public static int MatchSize = 8;
        public static bool FillWithBots = true;
        public static int BotSkill = 1;
        public static int LobbyWaitSeconds = 60;
        public static string Maps = "";
        /// <summary>1.9.17: split-screen players' names and teams (1 = yellow, 2 = blue), per player number, kept until changed.</summary>
        public static string[] SplitNames = { "", "", "", "" };
        public static int[] SplitTeams = { 1, 2, 1, 2 };
        public static string GameVersion = "DSR-1";
        public static int HostPort = 46700;          // TCP for the match, and the next port (UDP) for finding matches
        // Play Online > Network: Internet (default: you host, your router's port is opened with UPnP and public matches
        // go on the world list), P2P (players connect straight to each other, no router ports), LAN (your network only)
        public static string Network = "Internet";
        public static bool InternetHosting { get { return NormalNetwork(Network) != "LAN"; } set { Network = value ? "Internet" : "LAN"; } }
        public static bool P2P { get { return NormalNetwork(Network) == "P2P"; } }
        public static string NormalNetwork(string s)
        {
            string l = (s ?? "").Trim().ToLowerInvariant();
            if (l.StartsWith("lan") || l.StartsWith("your")) return "LAN";
            if (l.StartsWith("p2p") || l.StartsWith("peer")) return "P2P";
            return "Internet";
        }
        public static string PublicAddress = "";     // your internet address, if UPnP can't tell (used in invite codes)
        // P2P networking (world match list on Nostr relays, connections over iroh): its UDP port (0 = HostPort + 31),
        // other relays than the built-in public ones (comma-separated), UPnP for it, and private addresses (LAN tests)
        public static int WorldPort = 0;
        public static string WorldListRelays = "";   // Nostr relays (wss://...), blank = built in
        public static string WorldRelays = "";       // iroh relays (https://...), blank = n0's public ones
        public static bool WorldUpnp = true;
        public static bool WorldRelayOnly = false;   // tests (self-test 6): no direct paths, only the relay (not saved)
        public static bool WorldAllowPrivate = false;
        public static string LastJoin = "";          // the last invite code / address typed in Join
        public static string RecentHosts = "";       // internet hosts you joined (ip:port, newest first): Quick Match asks them too
        public static bool UnlockAllCosmetics = false;
        public static bool SkipTitleScreen = false;
        public static bool StillMenuCamera = false;   // Options: the main menu camera holds one view of the splash
        public static float MenuCameraDistance = 1.35f;   // how far back that view is, times the camera's usual distance
        public static bool Vignette = true;
        public static bool ColorGrading = true;      // 1.9.13 (the game's colour look: tone mapping, white balance, saturation)
        public static int Smaa = 0;                  // 1.9.24: 0 (off), 1 Low, 2 Medium, 3 High, 4 Ultra
        public static int Fxaa = 0;                  // 1.9.24: FXAA's level 0-5 (Off, Very Low .. Very High) - with TAA on too
        public static int RenderScale = 100;         // 1.9.24: 100 - 200 (%), in steps of 10
        public static bool CheckForUpdates = true;   // 1.9.16: ask GitHub for a newer release at start (UPDATE NOW)
        public static float TaaSharpness = 0.3f;     // 1.9.14: TAA's sharpen, 0-3 (0.3 = the game's)
        public static int FrameRateLimit = -1;     // 0 = unlimited; -1 = not chosen yet (set on first start)
        public static string ButtonPrompts = "Auto";
        public static bool ReadControllersDirectly = true;   // 1.9.22: PlayStation / Switch Pro pads read straight from Windows (HID)
        public static bool PlayMyMusic = true;
        public static float MyMusicVolume = 0.8f;
        public static bool ShowSongNames = true;
        public static bool ShuffleMusic = true;
        public static string MusicFolder = "Music";
        public static string WindowMode = "";       // Fullscreen / Borderless / Windowed; blank = Windowed (set on first start)
        public static float FieldOfView = 60f;
        public static bool SmoothMotion = true;
        public static bool FreeLook = true;          // 1.9.26: the camera stays where the right stick turns it (10 s)
        static float _saveAt = -1f;
        static bool _loaded;
        static bool _sawSettingsVersion;   // the file was written by 1.9.12 or later
        static string _settingsVersion = "";

        public static readonly string[] SkillNames = { "Easy", "Normal", "Hard" };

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
                UpdateFromOlder();
                Log.Info("Settings loaded from " + path + " (match size " + MatchSize + ", bots " + (FillWithBots ? "on" : "off") + ", skill " + SkillName + ", hosting port " + HostPort + ", " + NormalNetwork(Network) + ")");
            }
            catch (Exception e) { Log.Exception("Config.Load", e); }
        }

        static void Apply(string key, string val)
        {
            switch (key)
            {
                case "playername": PlayerName = val; break;
                case "namechosen": NameChosen = ParseBool(val, NameChosen); break;
                case "matchsize": MatchSize = ParseInt(val, MatchSize); break;
                case "fillwithbots": FillWithBots = ParseBool(val, FillWithBots); break;
                case "botskill": BotSkill = ParseSkill(val, BotSkill); break;
                case "lobbywaitseconds": LobbyWaitSeconds = ParseInt(val, LobbyWaitSeconds); break;
                case "maps": Maps = val; break;
                case "splitscreenname1": case "splitscreenname2": case "splitscreenname3": case "splitscreenname4":
                    SplitNames[key[key.Length - 1] - '1'] = SplitScreen.CleanName(val); break;
                case "splitscreenteam1": case "splitscreenteam2": case "splitscreenteam3": case "splitscreenteam4":
                    { int t = ParseInt(val, 1); SplitTeams[key[key.Length - 1] - '1'] = t == 2 ? 2 : 1; break; }
                case "gameversion": GameVersion = val; break;
                case "hostport": HostPort = ParseInt(val, HostPort); break;
                case "networkmode": Network = NormalNetwork(val); break;
                case "network": break;   // before 1.9.2 (LAN was the default); Internet is the default now
                case "publicaddress": PublicAddress = val; break;
                case "p2pport": WorldPort = ParseInt(val, WorldPort); break;
                case "p2pbootstrap": break;   // 1.9.2 - 1.9.10 (the IPFS network): not used any more
                case "p2pmatchlistrelays": WorldListRelays = val; break;
                case "p2prelays": WorldRelays = val; break;
                case "p2pupnp": WorldUpnp = ParseBool(val, WorldUpnp); break;
                case "p2pallowprivate": WorldAllowPrivate = ParseBool(val, WorldAllowPrivate); break;
                case "lastjoin": LastJoin = val; break;
                case "recenthosts": RecentHosts = val; break;
                case "unlockallcosmetics": UnlockAllCosmetics = ParseBool(val, UnlockAllCosmetics); break;
                case "skiptitlescreen": SkipTitleScreen = ParseBool(val, SkipTitleScreen); break;
                case "stillmenucamera": StillMenuCamera = ParseBool(val, StillMenuCamera); break;
                case "menucameradistance": { float f; if (float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) MenuCameraDistance = Mathf.Clamp(f, 0.5f, 4f); break; }
                case "depthoffield": break;          // 1.1 - 1.9.12: the game's depth of field cameras are never switched on
                case "vignette": Vignette = ParseBool(val, Vignette); break;
                case "colorgrading": ColorGrading = ParseBool(val, ColorGrading); break;
                case "chromaticaberration": break;   // 1.1 - 1.9.12: nothing in the game uses chromatic aberration
                case "frameratelimit": FrameRateLimit = Util.Blank(val) ? -1 : ParseInt(val, FrameRateLimit); break;
                case "buttonprompts": ButtonPrompts = val; break;
                case "readcontrollersdirectly": ReadControllersDirectly = ParseBool(val, ReadControllersDirectly); break;
                case "playmymusic": PlayMyMusic = ParseBool(val, PlayMyMusic); break;
                case "mymusicvolume": MyMusicVolume = ParseInt(val.TrimEnd('%'), Mathf.RoundToInt(MyMusicVolume * 100)) / 100f; break;
                case "showsongnames": ShowSongNames = ParseBool(val, ShowSongNames); break;
                case "shufflemusic": ShuffleMusic = ParseBool(val, ShuffleMusic); break;
                case "musicfolder": MusicFolder = val; break;
                case "windowmode": WindowMode = val; break;
                case "settingsversion": _sawSettingsVersion = true; _settingsVersion = val; break;
                case "msaa": _oldMsaa = ParseInt(val, 0); break;      // 1.9.14 - 1.9.22 (MSAA is gone: see Normalize)
                case "smaa": Smaa = ParseInt(val, Smaa); _sawSmaa = true; break;
                case "fxaa": Fxaa = ParseInt(val, Fxaa); break;
                case "renderscale": RenderScale = ParseInt(val.TrimEnd('%', ' '), RenderScale); break;
                case "checkforupdates": CheckForUpdates = ParseBool(val, CheckForUpdates); break;
                case "taasharpness": TaaSharpness = ParseFloat(val, TaaSharpness); break;
                case "fieldofview": FieldOfView = ParseInt(val, Mathf.RoundToInt(FieldOfView)); break;
                case "smoothmotion": SmoothMotion = ParseBool(val, SmoothMotion); break;
                case "freelook": FreeLook = ParseBool(val, FreeLook); break;
            }
        }

        static int ParseInt(string s, int fallback) { int v; return int.TryParse(s, out v) ? v : fallback; }
        static float ParseFloat(string s, float fallback)
        {
            float v;
            return float.TryParse((s ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fallback;
        }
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
            if (Util.Blank(GameVersion)) GameVersion = "DSR-1";
            if (HostPort < 1024 || HostPort > 65534) HostPort = 46700;
            if (WorldPort != 0 && (WorldPort < 1024 || WorldPort > 65535)) WorldPort = 0;
            WorldListRelays = (WorldListRelays ?? "").Trim();
            WorldRelays = (WorldRelays ?? "").Trim();
            PublicAddress = (PublicAddress ?? "").Trim();
            LastJoin = (LastJoin ?? "").Trim();
            RecentHosts = (RecentHosts ?? "").Trim();
            PlayerName = (PlayerName ?? "").Trim();
            if (FrameRateLimit > 0) FrameRateLimit = Mathf.Clamp(FrameRateLimit, 10, 1000);
            else if (FrameRateLimit < -1) FrameRateLimit = 0;
            Maps = (Maps ?? "").Trim();
            MyMusicVolume = Mathf.Clamp01(MyMusicVolume);
            if (Util.Blank(ButtonPrompts)) ButtonPrompts = "Auto";
            if (Util.Blank(MusicFolder)) MusicFolder = "Music";
            FieldOfView = Mathf.Clamp(Mathf.Round(FieldOfView), FovMin, FovMax);
            // 1.9.24: MSAA is gone; an ini that had it on (and no SMAA line yet) gets SMAA High, the closest look
            int smaa = SmaaFromOldMsaa(Smaa, _oldMsaa, _sawSmaa);
            if (smaa != Smaa) { Smaa = smaa; Log.Info("Settings: MSAA " + _oldMsaa + "x is gone in 1.9.24 - SMAA High instead"); }
            _oldMsaa = 0; _sawSmaa = false;
            Smaa = Mathf.Clamp(Smaa, 0, 4);
            Fxaa = Mathf.Clamp(Fxaa, 0, 5);
            RenderScale = DeckSplashRevival.RenderScale.Clamp(RenderScale);
            TaaSharpness = Mathf.Clamp(Mathf.Round(TaaSharpness * 10f) / 10f, 0f, 3f);
            if (!Util.Blank(WindowMode)) WindowMode = Display.Name(Display.Parse(WindowMode));
        }

        /// <summary>One-time changes for a settings file from an older Decksplash Revived.</summary>
        static void UpdateFromOlder()
        {
            if (_sawSettingsVersion && !OlderThan(_settingsVersion, "1.9.14")) return;
            if (!_sawSettingsVersion)
            {
                // 1.5 - 1.9.11 could pick exclusive Fullscreen by themselves (from the game's old Fullscreen tick box), and the
                // game then switched the monitor at every start. 1.9.12 starts in a window; Options > Video picks Fullscreen again.
                string mode = WindowModeAfterUpdate(WindowMode, true);
                if (mode != WindowMode)
                {
                    WindowMode = mode;
                    Log.Info("Window Mode is Windowed again (1.9.12; Options > Video > Window Mode picks Fullscreen or Borderless Window)");
                }
            }
            // 1.9.14: TAA is the default again, as the game showed it (its saved default was FXAA Low, which it never used)
            TaaDefaultDue = true;
            Save();   // writes SettingsVersion, so this happens once
        }

        /// <summary>Set when the settings file comes from before 1.9.14: the game's saved Anti-Aliasing, if still the game's
        /// default (FXAA Low), becomes TAA once (done by PostFx when it first reads the video settings).</summary>
        public static bool TaaDefaultDue;

        /// <summary>a.b.c version a is older than b (a blank or unreadable version is older than anything).</summary>
        public static bool OlderThan(string a, string b)
        {
            int[] x = VersionParts(a), y = VersionParts(b);
            if (x == null) return true;
            if (y == null) return false;
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p < q;
            }
            return false;
        }

        static int[] VersionParts(string v)
        {
            if (Util.Blank(v)) return null;
            string[] parts = v.Trim().Split('.');
            int[] r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) if (!int.TryParse(parts[i], out r[i])) return null;
            return r;
        }

        public const float FovMin = 45f, FovMax = 120f;

        static int _oldMsaa;
        static bool _sawSmaa;
        /// <summary>1.9.24: an ini with MSAA on (2x - 8x) and no SMAA line yet gets SMAA High; otherwise SMAA as it is.</summary>
        public static int SmaaFromOldMsaa(int smaa, int oldMsaa, bool sawSmaa) { return !sawSmaa && oldMsaa >= 2 ? 3 : smaa; }

        /// <summary>The Window Mode after updating: Fullscreen from a file older than 1.9.12 becomes Windowed.</summary>
        public static string WindowModeAfterUpdate(string mode, bool olderFile)
        {
            if (olderFile && !Util.Blank(mode) && Display.Parse(mode) == global::DeckSplashRevival.WindowMode.Fullscreen) return "Windowed";
            return mode;
        }

        /// <summary>Saves a moment later (for sliders, which change many times a second).</summary>
        public static void SaveSoon() { _saveAt = Time.realtimeSinceStartup + 0.6f; }
        public static void FlushSoon() { if (_saveAt > 0 && Time.realtimeSinceStartup >= _saveAt) { _saveAt = -1f; Save(); } }

        public static void Save()
        {
            if (TestDriver.Active) return;   // the online self-test changes settings for itself only
            try
            {
                Normalize();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; Decksplash Revived settings. Lines starting with ; are comments.");
                sb.AppendLine("; Most of these can also be changed in-game from the main menu > Match Settings.");
                sb.AppendLine("; The Decksplash Revived that wrote this file (for one-time changes when updating; leave it as it is).");
                sb.AppendLine("SettingsVersion=" + Runtime.Version);
                sb.AppendLine();
                sb.AppendLine("[Player]");
                sb.AppendLine("; Your name in matches. Leave blank to get a made-up one (kept until you change it).");
                sb.AppendLine("PlayerName=" + PlayerName);
                sb.AppendLine("; Set when you type your name in-game (Match Settings > Name).");
                sb.AppendLine("NameChosen=" + B(NameChosen));
                sb.AppendLine();
                sb.AppendLine("; Go straight to the main menu: no Bossa Studios logo (from the next start), no controller-recommended screen and no 'press any button' title screen.");
                sb.AppendLine("SkipTitleScreen=" + B(SkipTitleScreen));
                sb.AppendLine("; Ask GitHub for a newer Decksplash Revived when the game starts; if there is one, UPDATE NOW shows on the main menu.");
                sb.AppendLine("CheckForUpdates=" + B(CheckForUpdates));
                sb.AppendLine("; Options > Still Menu Camera: the main menu camera holds one view of the splash instead of circling.");
                sb.AppendLine("StillMenuCamera=" + B(StillMenuCamera));
                sb.AppendLine("; How far back that view is (1 = the camera's usual distance).");
                sb.AppendLine("MenuCameraDistance=" + MenuCameraDistance.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine();
                sb.AppendLine("[Graphics]");
                sb.AppendLine("; Fullscreen (exclusive: the game sets your monitor's refresh rate), Borderless (a window covering the screen) or Windowed.");
                sb.AppendLine("; Blank = Windowed. Options > Video > Window Mode sets this too.");
                sb.AppendLine("WindowMode=" + WindowMode);
                sb.AppendLine("; Camera field of view, 45-120 (60 = the game's own). Options > General.");
                sb.AppendLine("FieldOfView=" + Mathf.RoundToInt(FieldOfView));
                sb.AppendLine("; Draw your board between physics steps and move the camera every frame (smooth on high refresh rate monitors).");
                sb.AppendLine("SmoothMotion=" + B(SmoothMotion));
                sb.AppendLine("; Free look: the right stick turns the camera around your skater and it stays there; after 10 seconds");
                sb.AppendLine("; without looking around it slowly goes back. false = the camera stays behind you (the game's own). Options > General.");
                sb.AppendLine("FreeLook=" + B(FreeLook));
                sb.AppendLine("; Post-processing effects (also in Options > Video). Anti-Aliasing, Ambient Occlusion and Bloom are the game's");
                sb.AppendLine("; own settings and are kept with its other video settings, not here.");
                sb.AppendLine("; ColorGrading: the game's colour look (tone mapping, white balance, saturation). Off = plain colours.");
                sb.AppendLine("ColorGrading=" + B(ColorGrading));
                sb.AppendLine("; Anti-aliasing (also in Options > Video): TAA (on / off) is the game's own setting, kept with its video settings.");
                sb.AppendLine("; FXAA: 0 (off), 1 Very Low .. 5 Very High - alone (the game's own) or on top of TAA. SMAA: edge anti-aliasing after the");
                sb.AppendLine("; game's post-processing, 0 (off), 1 Low, 2 Medium, 3 High, 4 Ultra. Any of the three can go together; they only");
                sb.AppendLine("; smooth edges, the game's lighting and colours stay as made.");
                sb.AppendLine("FXAA=" + Fxaa);
                sb.AppendLine("SMAA=" + Smaa);
                sb.AppendLine("; RenderScale: the world drawn at 100 - 200% of the screen's size and shrunk to fit (supersampling): smoother edges and");
                sb.AppendLine("; finer detail, same look; costs graphics card power (200% draws four times the pixels). The menus and HUD stay sharp.");
                sb.AppendLine("RenderScale=" + RenderScale);
                sb.AppendLine("; TAASharpness: how much TAA sharpens its picture, 0-3 (0.3 = the game's). TAA itself is in Options > Video.");
                sb.AppendLine("TAASharpness=" + TaaSharpness.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("; Vignette: the darker screen edges (also the darker edges painted on the match screen).");
                sb.AppendLine("Vignette=" + B(Vignette));
                sb.AppendLine("; Frame rate cap in FPS (Options > Video > Frame Rate Limit). 0 = Unlimited. Only applies with VSync off.");
                if (FrameRateLimit < 0) sb.AppendLine("; Left blank, it is set to your monitor's refresh rate the first time the game starts.");
                sb.AppendLine("FrameRateLimit=" + (FrameRateLimit >= 0 ? FrameRateLimit.ToString() : ""));
                sb.AppendLine();
                sb.AppendLine("; Button prompts: Auto (follow the keyboard or controller you use), Keyboard, Xbox, PlayStation or Nintendo.");
                sb.AppendLine("ButtonPrompts=" + ButtonPrompts);
                sb.AppendLine("; Read DualShock 4, DualSense (Edge) and Switch Pro controllers straight from Windows, over USB or Bluetooth, even after");
                sb.AppendLine("; Steam or another program has switched them to the mode DirectInput can't read. false = only the game's own controller support.");
                sb.AppendLine("ReadControllersDirectly=" + B(ReadControllersDirectly));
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
                sb.AppendLine("; Online host: start automatically this many seconds after the first friend joins (0 = only when full or when you press Start Now).");
                sb.AppendLine("LobbyWaitSeconds=" + LobbyWaitSeconds);
                sb.AppendLine("; Blank = all maps. Or a comma list, e.g. Beach,Plaza or Coral Lagoon,Sandcastle,Pool Courtyard,Orrery,Gearworks,Painter's Bedroom,Lunar Bowls");
                sb.AppendLine("; (Match Settings > Maps sets this too.)");
                sb.AppendLine("Maps=" + Maps);
                sb.AppendLine();
                sb.AppendLine("[SplitScreen]");
                sb.AppendLine("; Play > Play Offline > Split-Screen: each player's name (blank = Player 1 uses your name, the others \"Player 2\" ...) and");
                sb.AppendLine("; team (1 = yellow, 2 = blue). Set there too, and kept until changed.");
                for (int i = 0; i < 4; i++) sb.AppendLine("SplitScreenName" + (i + 1) + "=" + SplitNames[i]);
                for (int i = 0; i < 4; i++) sb.AppendLine("SplitScreenTeam" + (i + 1) + "=" + SplitTeams[i]);
                sb.AppendLine();
                sb.AppendLine("[Online]");
                sb.AppendLine("; Online matches are hosted by a player's own game (no game servers).");
                sb.AppendLine("; Internet = you host: your game is the server, your router's HostPort is opened (UPnP) and public matches go on");
                sb.AppendLine(";   the world list (on public Nostr relays, no servers of our own) so anyone can find them with Join Public Match.");
                sb.AppendLine("; P2P = players connect straight to each other through their routers (no ports to open), or through a relay when");
                sb.AppendLine(";   their networks don't allow that (carrier-grade NAT, strict firewalls); also on the world list.");
                sb.AppendLine("; LAN = players on your own network (same router / Wi-Fi) only. (Play > Play Online > Network sets this too.)");
                sb.AppendLine("NetworkMode=" + NormalNetwork(Network));
                sb.AppendLine("; Port your game hosts matches on (TCP), plus the next port (UDP) for finding matches. Everyone can use the default.");
                sb.AppendLine("; If your router has no UPnP, forward both of them to this PC by hand.");
                sb.AppendLine("HostPort=" + HostPort);
                sb.AppendLine("; Your internet address, only needed if UPnP can't find it (invite codes use it). Leave blank normally.");
                sb.AppendLine("PublicAddress=" + PublicAddress);
                sb.AppendLine("; P2P networking (the world match list, and connections through routers): its UDP port (0 = HostPort + 31),");
                sb.AppendLine("; the match list relays (Nostr, wss://...; blank = the built-in public ones), the relays for players who can't");
                sb.AppendLine("; connect directly (iroh, https://...; blank = the public ones by n0), UPnP for it, and whether private");
                sb.AppendLine("; addresses are published too (LAN tests only). Several relays can be listed, separated by commas.");
                sb.AppendLine("P2PPort=" + WorldPort);
                sb.AppendLine("P2PMatchListRelays=" + WorldListRelays);
                sb.AppendLine("P2PRelays=" + WorldRelays);
                sb.AppendLine("P2PUPnP=" + (WorldUpnp ? "true" : "false"));
                sb.AppendLine("P2PAllowPrivate=" + (WorldAllowPrivate ? "true" : "false"));
                sb.AppendLine("; Players only find and join matches with the same version text.");
                sb.AppendLine("GameVersion=" + GameVersion);
                sb.AppendLine("; Remembered for you: the last invite code you typed, and internet hosts you've joined (Quick Match asks them too).");
                sb.AppendLine("LastJoin=" + LastJoin);
                sb.AppendLine("RecentHosts=" + RecentHosts);
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch (Exception e) { Log.Exception("Config.Save", e); }
        }

        static string B(bool v) { return v ? "true" : "false"; }

        public static string SkillName { get { return SkillNames[Mathf.Clamp(BotSkill, 0, 2)]; } }
    }

    public static class Identity
    {
        const string IdKey = "DSR.UserId";
        static string _id;

        public static string Id
        {
            get
            {
                if (_id == null)
                {
                    _id = PlayerPrefs.GetString(IdKey, "");
                    if (Util.Blank(_id))
                    {
                        _id = "dsr-" + Guid.NewGuid().ToString("N").Substring(0, 20);
                        PlayerPrefs.SetString(IdKey, _id);
                        PlayerPrefs.Save();
                    }
                }
                return TestDriver.Active ? _id + "-test-" + TestDriver.Role : _id;   // two test copies on one PC need different ids
            }
        }

        public static string Name
        {
            get
            {
                Config.EnsureLoaded();
                if (TestDriver.Active) return "Test " + TestDriver.Role;
                // 1.9.20: with no name typed in, a made-up one (it was the Windows account name, which showed everyone the
                // name you log in to Windows with). It is saved, so it stays the same until you change it.
                if (NeedsMadeUpName(Config.PlayerName, Config.NameChosen, WindowsName()))
                {
                    string old = Config.PlayerName;
                    Config.PlayerName = RandomName(new System.Random());
                    Config.Save();
                    Log.Info("Player name: made up '" + Config.PlayerName + "'" + (Util.Blank(old) ? "" : " (was the Windows account name)") + " - Match Settings > Name changes it");
                }
                string n = Config.PlayerName;
                if (Util.Blank(n)) n = "Skater";
                n = n.Trim();
                if (n.Length > 24) n = n.Substring(0, 24);
                return n;
            }
        }

        static string WindowsName() { try { return Environment.UserName; } catch { return null; } }

        /// <summary>No name, or (from older versions, which used it when none was typed in) the Windows account name
        /// the player never chose themselves.</summary>
        public static bool NeedsMadeUpName(string name, bool chosen, string windowsName)
        {
            if (Util.Blank(name)) return true;
            return !chosen && !Util.Blank(windowsName) && string.Equals(name.Trim(), windowsName.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        static readonly string[] NameStarts = { "Rad", "Gnarly", "Swift", "Lucky", "Sly", "Wild", "Chill", "Neon", "Turbo", "Fuzzy", "Sunny", "Rusty", "Cosmic", "Mighty", "Sneaky", "Funky", "Crispy", "Jolly", "Zippy", "Salty" };
        static readonly string[] NameEnds = { "Kickflip", "Grind", "Ollie", "Wheelie", "Deck", "Ramp", "Splash", "Truck", "Nollie", "Shuvit", "Carver", "Rider", "Bail", "Manual", "Slide", "Halfpipe", "Bomber", "Drop", "Wave", "Comet" };

        /// <summary>A made-up skater name: two words and a number, like "GnarlyKickflip42" (letters and digits only, at most 16).</summary>
        public static string RandomName(System.Random rng)
        {
            string n;
            int number;
            do number = rng.Next(10, 100); while (number == 69);
            do n = NameStarts[rng.Next(NameStarts.Length)] + NameEnds[rng.Next(NameEnds.Length)] + number;
            while (n.Length > 16);
            return n;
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
            Config.NameChosen = true;   // 1.9.20: kept as it is from now on, whatever it is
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
                ProfilePictures.AddTo(props, p);   // 1.9.18: our profile picture, for everyone in the match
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
        public static object CurrentSinglePlayer; // 1.9.21: the last Free Skate / challenge state (self-test)
        public static object CurrentPreSingle;    // 1.9.25: the last Free Skate loading state (its "press A to start" screen; self-test)
        public static bool LastErrorIsOurs;

        public static void ShowError(string title, string message)
        {
            Log.Warn(title + ": " + message);
            if (TestDriver.Active) TestDriver.OnError(title, message);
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
        public const string Version = "1.9.26";
        /// <summary>Network version: this release, the INI's GameVersion and a tag for this build's map set. Hosts only let
        /// in players with exactly the same text, so nobody ends up in a match their game can't play.</summary>
        public static string NetVersion { get { Config.EnsureLoaded(); return Version + "+" + Config.GameVersion + "+maps1"; } }
        static readonly List<Action> _deferred = new List<Action>();
        static bool _init;

        public static void Defer(Action a) { if (a != null) _deferred.Add(a); }

        public static void Tick()
        {
            if (!_init)
            {
                _init = true;
                Config.EnsureLoaded();
                Log.Info("Decksplash Revived " + Version + " active (no EAC / Steam / PlayFab needed). Settings: " + Config.FilePath);
            }
            if (_deferred.Count > 0)
            {
                Action[] copy = _deferred.ToArray();
                _deferred.Clear();
                foreach (Action a in copy) { try { a(); } catch (Exception e) { Log.Exception("deferred action", e); } }
            }
            try { BoardLayer.Ensure(); } catch (Exception e) { Log.Exception("BoardLayer", e); }
            try { OfflineEvents.Pump(); } catch (Exception e) { Log.Exception("OfflineEvents", e); }
            try { Bots.Tick(Time.deltaTime); } catch (Exception e) { Log.Exception("Bots.Tick", e); }
            try { NetLink.Tick(); } catch (Exception e) { Log.Exception("NetLink.Tick", e); }
            if (TestDriver.Active) TestDriver.Tick();
            try { Menu.Tick(); } catch (Exception e) { Log.Exception("Menu.Tick", e); }
            try { PostFx.Tick(); } catch (Exception e) { Log.Exception("PostFx.Tick", e); }
            try { Smaa.Tick(); } catch (Exception e) { Log.Exception("Smaa.Tick", e); }
            try { DeckSplashRevival.RenderScale.Tick(); } catch (Exception e) { Log.Exception("RenderScale.Tick", e); }
            try { StartupLogo.Tick(); } catch (Exception e) { Log.Exception("StartupLogo.Tick", e); }
            try { Updater.Tick(); } catch (Exception e) { Log.Exception("Updater.Tick", e); }
            try { SplitScreen.Tick(); } catch (Exception e) { Log.Exception("SplitScreen.Tick", e); }
            try { OptionsExtras.Tick(); } catch (Exception e) { Log.Exception("Options.Tick", e); }
            try { Display.Tick(); } catch (Exception e) { Log.Exception("Display.Tick", e); }
            try { Smooth.Tick(); } catch (Exception e) { Log.Exception("Smooth.Tick", e); }
            try { SkipIntro.Tick(); } catch (Exception e) { Log.Exception("SkipIntro.Tick", e); }
            try { MenuCamera.Tick(); } catch (Exception e) { Log.Exception("MenuCamera.Tick", e); }
            try { PauseConfirm.Tick(); } catch (Exception e) { Log.Exception("PauseConfirm.Tick", e); }
            try { PauseDeck.Tick(); } catch (Exception e) { Log.Exception("PauseDeck.Tick", e); }
            try { WorldLink.Tick(); } catch (Exception e) { Log.Exception("WorldLink.Tick", e); }
            try { Gamepads.Tick(); } catch (Exception e) { Log.Exception("Gamepads.Tick", e); }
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
