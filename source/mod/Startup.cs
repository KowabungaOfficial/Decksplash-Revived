// Decksplash Revived - Skip Title Screen skips the Bossa Studios logo (1.9.15, from the next start: see StartupLogo below)
// and what comes between it and the main menu:
//   the "controller recommended" picture shown while the game starts (the plain Decksplash loading screen instead,
//   from the very first frame: 1.9.2 no longer waits for the game's loading-screen data before swapping it),
//   and the "press any button" title screen (TitleState moves straight on; see Hooks.TitleUpdate).
// (1.5 to 1.9.1 removed the logo for everyone in the installer; 1.9.2 to 1.9.13 always showed it.)
using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public static class SkipIntro
    {
        const int StartUpScreen = 6;              // Data.LoadingScreenDefinition.ScreenType.StartUp
        const string PadPicture = "Decksplash_ControlPadRecommended";
        static bool _done;
        static Sprite _generic;

        static bool On { get { Config.EnsureLoaded(); return Config.SkipTitleScreen; } }

        /// <summary>StartupState / ConnectToNeededServersState get_Screen: the plain loading screen instead of the controller picture.</summary>
        public static object ScreenType(object result, object state)
        {
            try
            {
                if (result != null && On && Convert.ToInt32(result) == StartUpScreen) return Enum.ToObject(result.GetType(), 0);
            }
            catch (Exception e) { Log.Exception("skip start-up screen", e); }
            return result;
        }

        /// <summary>The loading screen in the first scene starts out showing the controller picture: swap it before it is
        /// drawn (the first call is in the first frame's Update, before anything is rendered).</summary>
        public static void Tick()
        {
            if (_done) return;
            if (!On || Time.realtimeSinceStartup > 90f) { _done = true; return; }
            try
            {
                foreach (UI.LoadingScreen ls in UnityEngine.Object.FindObjectsOfType<UI.LoadingScreen>())
                {
                    foreach (Image img in ls.GetComponentsInChildren<Image>(true))
                    {
                        if (img == null || img.sprite == null || img.sprite.name != PadPicture) continue;
                        Sprite generic = Generic(R.Get<Data.LoadingScreenData>(ls, "_data"));
                        if (generic != null) img.sprite = generic;
                        else img.color = Color.black;      // nothing to swap in yet: at least hide the controller
                    }
                }
            }
            catch (Exception e) { _done = true; Log.Exception("skip start-up screen", e); }
        }

        static Sprite Generic(Data.LoadingScreenData data)
        {
            if (_generic != null) return _generic;
            if (data == null)
            {
                // the game is still loading it in the background: load it now (the same asset, so nothing extra)
                try { data = Resources.Load<Data.LoadingScreenData>("Data/LoadingScreenData"); } catch (Exception e) { Log.Exception("loading screen data", e); }
            }
            Data.LoadingScreenData[] all = data != null ? new[] { data } : Resources.FindObjectsOfTypeAll<Data.LoadingScreenData>();
            foreach (Data.LoadingScreenData d in all)
            {
                if (d == null || d.Data == null) continue;
                foreach (Data.LoadingScreenDefinition def in d.Data)
                    if (def != null && Convert.ToInt32(def.Screen) == 0 && def.Asset != null) { _generic = def.Asset; FixColours(); return _generic; }
            }
            return null;
        }
    
        static void FixColours()
        {
            // anything blacked out while waiting gets its colour back with the plain picture
            foreach (UI.LoadingScreen ls in UnityEngine.Object.FindObjectsOfType<UI.LoadingScreen>())
                foreach (Image img in ls.GetComponentsInChildren<Image>(true))
                    if (img != null && img.color == Color.black && (img.sprite == null || img.sprite.name == PadPicture)) { img.sprite = _generic; img.color = Color.white; }
        }
    }

    // ---------------- the Bossa Studios logo ----------------
    // The logo is Unity's start-up splash screen. Unity draws it from the game's start-up settings
    // (Decksplash_Data\globalgamemanagers, PlayerSettings m_ShowUnitySplashScreen) before any of the game's or this mod's code
    // runs, and this Unity (5.5) has no way for code to stop it. So Skip Title Screen switches that one byte, which counts
    // from the next start. While the game runs Unity may keep the file open; then the change is made as the game closes, by
    // a small hidden command that waits for the game to let go of the file and puts the changed copy in place.
    // Only the two versions of the file this mod installs are ever touched.
    public static class StartupLogo
    {
        public const int Offset = 4096 + 108;
        public const int FileSize = 1233380;
        public const string WithLogoMd5 = "258698cf80c07facaf94c5ac81d5b0bf", WithoutLogoMd5 = "f6846522af29f67a42ae3c2fc7b1621d";
        static bool _pending, _checked;
        static bool _wantLogo;
        static float _at = -1f;

        public static string FilePath { get { return Path.Combine(Application.dataPath, "globalgamemanagers"); } }
        static string NextPath { get { return FilePath + ".dsr-next"; } }

        /// <summary>1 = the logo shows, 0 = it is skipped, -1 = not one of this mod's two versions of the file.</summary>
        public static int LogoState(byte[] data)
        {
            if (data == null || data.Length != FileSize) return -1;
            string md5 = Md5(data);
            if (md5 == WithLogoMd5) return 1;
            if (md5 == WithoutLogoMd5) return 0;
            return -1;
        }

        public static byte[] WithLogo(byte[] data, bool show)
        {
            byte[] copy = (byte[])data.Clone();
            copy[Offset] = (byte)(show ? 1 : 0);
            return copy;
        }

        public static string Md5(byte[] data)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        public static byte[] ReadShared(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] b = new byte[fs.Length];
                int got = 0;
                while (got < b.Length) { int n = fs.Read(b, got, b.Length - got); if (n <= 0) break; got += n; }
                return b;
            }
        }

        /// <summary>A few seconds after the game starts: make the file match the setting.</summary>
        public static void Tick()
        {
            if (_checked) return;
            if (_at < 0f) { _at = Time.realtimeSinceStartup + 3f; return; }
            if (Time.realtimeSinceStartup < _at) return;
            _checked = true;
            Sync("start");
        }

        /// <summary>The setting may have changed (start-up, APPLY, DEFAULTS).</summary>
        public static void Sync(string why)
        {
            if (TestDriver.Active) return;     // the self-test's copies never change the game's files
            try
            {
                Config.EnsureLoaded();
                bool show = !Config.SkipTitleScreen;
                string path = FilePath;
                if (!File.Exists(path)) return;
                byte[] data = ReadShared(path);
                int state = LogoState(data);
                if (state < 0) { Log.Info("Start-up logo: Decksplash_Data\\globalgamemanagers isn't a version this mod installed, so the logo can't be switched (" + why + ")"); return; }
                if (state == (show ? 1 : 0))
                {
                    _pending = false;
                    try { if (File.Exists(NextPath)) File.Delete(NextPath); } catch { }
                    if (why != "start") Log.Info("Start-up logo: " + (show ? "shown" : "skipped") + " (already so)");
                    return;
                }
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
                    {
                        fs.Position = Offset;
                        fs.WriteByte((byte)(show ? 1 : 0));
                    }
                    _pending = false;
                    Log.Info("Start-up logo: " + (show ? "shown" : "skipped") + " from the next start");
                    return;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                _pending = true;
                _wantLogo = show;
                Log.Info("Start-up logo: " + (show ? "shown" : "skipped") + " from the next start (the game is using the file now; it is changed when the game closes)");
            }
            catch (Exception e) { Log.Exception("start-up logo", e); }
        }

        /// <summary>Game closing: if the file couldn't be changed while it ran, leave the changed copy and a hidden command
        /// that puts it in place once the game has let go of the file (it tries for about a minute).</summary>
        public static void OnQuit()
        {
            if (!_pending || TestDriver.Active) return;
            try
            {
                string path = FilePath;
                byte[] data = ReadShared(path);
                if (LogoState(data) < 0) return;
                File.WriteAllBytes(NextPath, WithLogo(data, _wantLogo));
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", HelperArguments(NextPath, path));
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
                Log.Info("Start-up logo: will be " + (_wantLogo ? "shown" : "skipped") + " from the next start (changed as the game closes)");
            }
            catch (Exception e) { Log.Exception("start-up logo", e); }
        }

        /// <summary>cmd /c: about once a second for a minute, move the changed copy over the file until that works.</summary>
        public static string HelperArguments(string from, string to)
        {
            return "/c for /l %i in (1,1,60) do (ping -n 2 127.0.0.1 >nul & move /y \"" + from + "\" \"" + to + "\" >nul 2>&1 && exit /b 0)";
        }
    }
}
