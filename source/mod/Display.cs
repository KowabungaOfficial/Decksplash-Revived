// Decksplash Revived 1.5 - window modes (Fullscreen / Borderless Window / Windowed) and smoother motion
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace DeckSplashRevival
{
    public enum WindowMode { Fullscreen = 0, Borderless = 1, Windowed = 2 }

    /// <summary>All screen changes go through here. "Fullscreen" is exclusive fullscreen (the installer switches the game's
    /// fullscreen type from borderless to exclusive); "Borderless Window" is a frameless window covering the monitor.</summary>
    public static class Display
    {
        public static readonly string[] ModeNames = { "Fullscreen", "Borderless Window", "Windowed" };
        public static bool Suspend;          // set while several video settings are written at once
        static bool _haveLast;
        static int _lastW, _lastH, _lastRate;
        static WindowMode _lastMode;
        static int _borderlessAtFrame = -1;
        static float _nextCheck;

        public static WindowMode Mode
        {
            get
            {
                Config.EnsureLoaded();
                return Parse(Config.WindowMode);
            }
        }

        public static WindowMode Parse(string s)
        {
            string v = (s ?? "").Trim().ToLowerInvariant();
            if (v.StartsWith("border")) return WindowMode.Borderless;
            if (v.StartsWith("full")) return WindowMode.Fullscreen;
            return WindowMode.Windowed;   // "Windowed", and blank (1.9.12: the game starts in a window until you pick another mode)
        }

        public static string Name(WindowMode m) { return m == WindowMode.Borderless ? "Borderless" : m == WindowMode.Windowed ? "Windowed" : "Fullscreen"; }

        /// <summary>A new settings file: Windowed. (1.5 - 1.9.11 carried over the game's old Fullscreen tick box here, which could
        /// be left on from long ago, and then switched the monitor to exclusive fullscreen at start-up.)</summary>
        public static void Migrate(bool fullScreen)
        {
            Config.EnsureLoaded();
            if (!Util.Blank(Config.WindowMode)) return;
            Config.WindowMode = "Windowed";
            Config.Save();
            Log.Info("Window Mode: Windowed (Options > Video changes it)");
        }

        /// <summary>Replaces Screen.SetResolution inside the game's video settings: the window mode comes from Window Mode.</summary>
        public static void SetResolution(int w, int h, bool fullScreen, int rate)
        {
            try
            {
                Migrate(fullScreen);
                if (Suspend) return;
                Apply(w, h, rate, Mode, false);
            }
            catch (Exception e) { Log.Exception("display", e); }
        }

        public static void Apply(int w, int h, int rate, WindowMode mode, bool force)
        {
            if (w <= 0 || h <= 0) { w = Screen.width; h = Screen.height; }
            if (!force && _haveLast && w == _lastW && h == _lastH && rate == _lastRate && mode == _lastMode) return;
            bool first = !_haveLast;
            _haveLast = true; _lastW = w; _lastH = h; _lastRate = rate; _lastMode = mode;
            _borderlessAtFrame = -1;
            if (!force && AlreadyShowing(w, h, rate, mode))
            {
                // the game's window opened like this (Unity remembers the last one): changing nothing means no flash and no
                // switch between a window and fullscreen at start-up
                if (mode == WindowMode.Borderless) _borderlessAtFrame = Time.frameCount + 1;
                else Win.RestoreFrame();
                Log.Info("Display: " + Screen.width + "x" + Screen.height + ", " + ModeNames[(int)mode] + (first ? " (the window opened that way)" : " (no change)"));
                return;
            }
            switch (mode)
            {
                case WindowMode.Fullscreen:
                    Win.RestoreFrame();
                    Screen.SetResolution(w, h, true, rate);
                    break;
                case WindowMode.Windowed:
                    Win.RestoreFrame();
                    Screen.SetResolution(w, h, false, rate);
                    break;
                case WindowMode.Borderless:
                    {
                        int mw, mh;
                        MonitorSize(out mw, out mh);
                        Screen.SetResolution(mw, mh, false, rate);
                        _borderlessAtFrame = Time.frameCount + 2;   // after Unity has made its window
                        w = mw; h = mh;
                        break;
                    }
            }
            Log.Info("Display: " + w + "x" + h + (mode == WindowMode.Borderless ? "" : " @ " + rate + " Hz") + ", " + ModeNames[(int)mode]);
            if (!TestDriver.Active) SaveStartupWindow(w, h, mode);
        }

        /// <summary>The screen already shows this size and mode (refresh rate too, for Fullscreen).</summary>
        static bool AlreadyShowing(int w, int h, int rate, WindowMode mode)
        {
            int mw = 0, mh = 0;
            if (mode == WindowMode.Borderless) MonitorSize(out mw, out mh);
            return Shows(mode, w, h, rate, Screen.fullScreen, Screen.width, Screen.height, Screen.currentResolution.refreshRate, mw, mh);
        }

        /// <summary>A screen that is fullscreen or not, sw x sh at refresh Hz, shows Window Mode mode at w x h and rate Hz
        /// (Borderless: the monitor's size mw x mh).</summary>
        public static bool Shows(WindowMode mode, int w, int h, int rate, bool fullScreen, int sw, int sh, int refresh, int mw, int mh)
        {
            if ((mode == WindowMode.Fullscreen) != fullScreen) return false;
            switch (mode)
            {
                case WindowMode.Fullscreen: return sw == w && sh == h && (rate <= 0 || refresh == rate);
                case WindowMode.Windowed: return sw == w && sh == h;
                default: return sw == mw && sh == mh;
            }
        }

        static void MonitorSize(out int mw, out int mh)
        {
            Win.Rect m;
            if (Win.MonitorRect(out m)) { mw = m.Right - m.Left; mh = m.Bottom - m.Top; return; }
            mw = Screen.currentResolution.width; mh = Screen.currentResolution.height;
        }

        // ---------------- the window the game opens with ----------------
        // Unity makes the game's window before any of the game's code runs, from three values it keeps with the game's
        // saved settings (in the registry). If they say "a window" and the game then asks for fullscreen (or the other way
        // round), the screen goes black, flashes and switches at every start. They are kept the same as Window Mode and
        // Resolution, so the window opens the way the game wants it. (The online self-test's small windows change them
        // too; they put the game's own values back when they close.)
        public const string StartFullscreenKey = "Screenmanager Is Fullscreen mode";
        public const string StartWidthKey = "Screenmanager Resolution Width";
        public const string StartHeightKey = "Screenmanager Resolution Height";

        /// <summary>The size and fullscreen on/off the game will ask for at its next start.</summary>
        public static bool StartupWindow(WindowMode mode, int savedW, int savedH, int monitorW, int monitorH, out int w, out int h, out bool full)
        {
            full = mode == WindowMode.Fullscreen;
            if (mode == WindowMode.Borderless) { w = monitorW; h = monitorH; }
            else { w = savedW; h = savedH; }
            return w >= 320 && h >= 200 && w <= 16384 && h <= 16384;
        }

        static void SaveStartupWindow(int w, int h, WindowMode mode)
        {
            try
            {
                int sw, sh; bool full;
                if (!StartupWindow(mode, w, h, w, h, out sw, out sh, out full)) return;
                WriteStartupWindow(sw, sh, full);
            }
            catch (Exception e) { Log.Exception("start-up window", e); }
        }

        /// <summary>Game closing (the real game and the self-test copies): leave the values for the next start.</summary>
        public static void OnQuit()
        {
            try
            {
                Config.EnsureLoaded();
                WindowMode mode = Mode;
                int savedW, savedH, mw, mh;
                SavedResolution(out savedW, out savedH);
                MonitorSize(out mw, out mh);
                int w, h; bool full;
                if (!StartupWindow(mode, savedW, savedH, mw, mh, out w, out h, out full)) return;
                WriteStartupWindow(w, h, full);
                Log.Info("Next start: " + w + "x" + h + ", " + ModeNames[(int)mode]);
            }
            catch (Exception e) { Log.Exception("start-up window", e); }
        }

        /// <summary>The Resolution the game saved (Options > Video).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void SavedResolution(out int w, out int h)
        {
            global::Data.Settings.Video.VideoSettings vs = global::Data.Settings.Video.VideoSettingsLoader.GetSavedSettings();
            w = vs.Width; h = vs.Height;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void WriteStartupWindow(int w, int h, bool full)
        {
            if (PlayerPrefs.GetInt(StartFullscreenKey, -1) == (full ? 1 : 0) && PlayerPrefs.GetInt(StartWidthKey, -1) == w && PlayerPrefs.GetInt(StartHeightKey, -1) == h) return;
            PlayerPrefs.SetInt(StartFullscreenKey, full ? 1 : 0);
            PlayerPrefs.SetInt(StartWidthKey, w);
            PlayerPrefs.SetInt(StartHeightKey, h);
            PlayerPrefs.Save();
        }

        public static void Tick()
        {
            if (_borderlessAtFrame >= 0 && Time.frameCount >= _borderlessAtFrame)
            {
                _borderlessAtFrame = -1;
                Win.MakeBorderless();
            }
            // Unity can put the frame back (alt-tab, other resolution changes): keep the borderless window frameless
            if (_haveLast && _lastMode == WindowMode.Borderless && Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + 1f;
                if (!Screen.fullScreen && Win.HasFrame()) Win.MakeBorderless();
            }
        }
    }

    /// <summary>Win32 calls for the borderless window (Windows only; everything else is ignored).</summary>
    static class Win
    {
        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        const int WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_SYSMENU = 0x00080000, WS_MINIMIZEBOX = 0x00020000,
                  WS_MAXIMIZEBOX = 0x00010000, WS_BORDER = 0x00800000, WS_DLGFRAME = 0x00400000;
        const int WS_POPUP = unchecked((int)0x80000000), WS_VISIBLE = 0x10000000;
        const int WS_EX_DLGMODALFRAME = 0x1, WS_EX_WINDOWEDGE = 0x100, WS_EX_CLIENTEDGE = 0x200, WS_EX_STATICEDGE = 0x20000;
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_FRAMECHANGED = 0x20, SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200;

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int Size; public Rect Monitor; public Rect Work; public uint Flags; }
        delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint threadId, EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hWnd, StringBuilder buf, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

        static IntPtr _hwnd;
        static bool _framed = true, _failed, _warned;
        static int _savedStyle, _savedEx;
        static EnumProc _proc;   // kept alive while Windows calls it
        static IntPtr _found;

        static bool Windows { get { return Application.platform == RuntimePlatform.WindowsPlayer && !_failed; } }

        static IntPtr Handle()
        {
            if (_hwnd != IntPtr.Zero) return _hwnd;
            _found = IntPtr.Zero;
            if (_proc == null)
                _proc = (h, l) =>
                {
                    StringBuilder sb = new StringBuilder(64);
                    GetClassNameW(h, sb, sb.Capacity);
                    if (sb.ToString() == "UnityWndClass" && IsWindowVisible(h)) { _found = h; return false; }
                    return true;
                };
            EnumThreadWindows(GetCurrentThreadId(), _proc, IntPtr.Zero);
            if (_found == IntPtr.Zero)
            {
                // the window may belong to another thread of this process
                uint me = GetCurrentProcessId();
                EnumWindows((h, l) =>
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    return pid != me || _proc(h, l);
                }, IntPtr.Zero);
            }
            _hwnd = _found;
            if (_hwnd == IntPtr.Zero && !_warned) { _warned = true; Log.Warn("Borderless window: could not find the game window"); }
            return _hwnd;
        }

        public static bool MonitorRect(out Rect r)
        {
            r = new Rect();
            if (!Windows) return false;
            try
            {
                IntPtr h = Handle();
                if (h == IntPtr.Zero) return false;
                MonitorInfo mi = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (!GetMonitorInfoW(MonitorFromWindow(h, 2 /* nearest */), ref mi)) return false;
                r = mi.Monitor;
                return r.Right > r.Left && r.Bottom > r.Top;
            }
            catch (Exception e) { _failed = true; Log.Exception("monitor size", e); return false; }
        }

        public static bool HasFrame()
        {
            if (!Windows) return false;
            try
            {
                IntPtr h = Handle();
                return h != IntPtr.Zero && (GetWindowLong(h, GWL_STYLE) & WS_CAPTION) != 0;
            }
            catch { return false; }
        }

        public static void MakeBorderless()
        {
            if (!Windows) return;
            try
            {
                IntPtr h = Handle();
                if (h == IntPtr.Zero) return;
                int style = GetWindowLong(h, GWL_STYLE), ex = GetWindowLong(h, GWL_EXSTYLE);
                if (_framed && (style & WS_CAPTION) != 0) { _savedStyle = style; _savedEx = ex; }
                SetWindowLong(h, GWL_STYLE, (style & ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_BORDER | WS_DLGFRAME)) | WS_POPUP | WS_VISIBLE);
                SetWindowLong(h, GWL_EXSTYLE, ex & ~(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_STATICEDGE));
                Rect m;
                if (MonitorRect(out m))
                    SetWindowPos(h, IntPtr.Zero, m.Left, m.Top, m.Right - m.Left, m.Bottom - m.Top, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOOWNERZORDER);
                _framed = false;
            }
            catch (Exception e) { _failed = true; Log.Exception("borderless window", e); }
        }

        public static void RestoreFrame()
        {
            if (!Windows || _framed) return;
            try
            {
                IntPtr h = Handle();
                if (h == IntPtr.Zero) return;
                if (_savedStyle != 0)
                {
                    SetWindowLong(h, GWL_STYLE, _savedStyle | WS_VISIBLE);
                    SetWindowLong(h, GWL_EXSTYLE, _savedEx);
                    SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED | SWP_NOOWNERZORDER);
                }
                _framed = true;
            }
            catch (Exception e) { _failed = true; Log.Exception("window frame", e); }
        }
    }

    /// <summary>Smoother motion: the skater's physics runs 50 times a second, and the game's camera also moved in those
    /// physics steps. On a 120 Hz screen that looks like 30-40 fps. Now the board is drawn between physics steps and the
    /// camera moves once per drawn frame.</summary>
    public static class Smooth
    {
        static Action<Bossa.Skateyboard.PlayerCameraController, bool> _origUpdate;
        static Action<Bossa.Skateyboard.PlayerCameraController> _updateFov;
        static bool _failed;
        static float _nextScan;

        static void Bind()
        {
            if (_origUpdate != null || _failed) return;
            try
            {
                Type t = typeof(Bossa.Skateyboard.PlayerCameraController);
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                _origUpdate = (Action<Bossa.Skateyboard.PlayerCameraController, bool>)Delegate.CreateDelegate(
                    typeof(Action<Bossa.Skateyboard.PlayerCameraController, bool>), null, t.GetMethod("UpdateTransformAndFov", F));
                _updateFov = (Action<Bossa.Skateyboard.PlayerCameraController>)Delegate.CreateDelegate(
                    typeof(Action<Bossa.Skateyboard.PlayerCameraController>), null, t.GetMethod("UpdateFov", F));
            }
            catch (Exception e) { _failed = true; Log.Exception("smooth camera", e); }
        }

        /// <summary>PlayerCameraController.FixedUpdate: with smooth motion the camera no longer moves in physics steps.</summary>
        public static void CameraFixedStep(object cam, bool averaged)
        {
            Bind();
            if (Config.SmoothMotion && !_failed) return;
            if (_origUpdate != null) _origUpdate((Bossa.Skateyboard.PlayerCameraController)cam, averaged);
        }

        /// <summary>PlayerCameraController.LateUpdate: move the camera once per drawn frame with that frame's time.</summary>
        public static void CameraFrameStep(object camObj, bool averaged)
        {
            Bind();
            Bossa.Skateyboard.PlayerCameraController cam = (Bossa.Skateyboard.PlayerCameraController)camObj;
            FreeLook.Apply(cam, Time.deltaTime);   // 1.9.26: the player's own look on top of the game's angles
            if (!Config.SmoothMotion || _failed || _updateFov == null)
            {
                if (_origUpdate != null) _origUpdate(cam, averaged);
                return;
            }
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.1f);
            cam.UpdateTransform(cam.transform, dt);
            _updateFov(cam);
        }

        static readonly System.Collections.Generic.List<Rigidbody> _smoothed = new System.Collections.Generic.List<Rigidbody>();

        /// <summary>Boards simulated on this PC (you, and bots you host) are drawn between physics steps.</summary>
        public static void Tick()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 0.5f;
            try
            {
                if (!Config.SmoothMotion)
                {
                    // switched off in Options: back to how the game had it
                    foreach (Rigidbody rb in _smoothed) if (rb != null) rb.interpolation = RigidbodyInterpolation.None;
                    _smoothed.Clear();
                    return;
                }
                _smoothed.RemoveAll(rb => rb == null);
                foreach (Bossa.Skateyboard.SkateboardPhysicsControl b in UnityEngine.Object.FindObjectsOfType<Bossa.Skateyboard.SkateboardPhysicsControl>())
                {
                    Rigidbody rb = b.GetComponent<Rigidbody>();
                    if (rb == null || rb.interpolation != RigidbodyInterpolation.None) continue;
                    PhotonView pv = b.GetComponent<PhotonView>();
                    if (pv != null && !pv.isMine && !PhotonNetwork.offlineMode) continue;   // other players' boards follow the network
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    _smoothed.Add(rb);
                }
            }
            catch (Exception e) { Log.Exception("smooth motion", e); _nextScan = Time.unscaledTime + 10f; }
        }

        /// <summary>GameCamera / UICamera SetFov: add the Field of View setting to the game's own (speed-based) value.</summary>
        public static float AdjustFov(object camera, object fov)
        {
            float f = fov is float ? (float)fov : 60f;
            f = Mathf.Clamp(f + (Config.FieldOfView - 60f), 20f, 170f);
            return SplitScreen.Active ? SplitScreen.AdjustFov(camera, f) : f;   // 1.9.17: a part of the screen keeps the full screen's sideways view
        }
    }
}
