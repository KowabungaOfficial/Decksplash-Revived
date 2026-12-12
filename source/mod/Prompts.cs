// Decksplash Revived 1.4 - button prompts that follow what you are playing with (keyboard, Xbox, PlayStation or Switch)
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace DeckSplashRevival
{
    public enum PromptStyle { Xbox, PlayStation, Nintendo, Keyboard }

    public static class Prompts
    {
        // the game's own (Xbox) prompt sprites, by name -> which button they show
        static readonly Dictionary<string, string> GlyphOf = new Dictionary<string, string>
        {
            { "UI_XboxButton_A", "a" }, { "UI_XboxButton_B", "b" }, { "UI_XboxButton_X", "x" }, { "UI_XboxButton_Y", "y" },
            { "TouchButton_Y", "y" }, { "UI_LeftShoulderButton", "lb" }, { "UI_RightShoulderButton", "rb" },
            { "UI_XboxButton_ArrowBack", "view" },
        };
        static readonly Dictionary<string, Sprite> _xbox = new Dictionary<string, Sprite>();     // glyph -> the game's sprite
        static readonly Dictionary<string, Sprite> _ours = new Dictionary<string, Sprite>();     // "ps_a" -> our sprite
        static readonly Dictionary<Sprite, string> _oursGlyph = new Dictionary<Sprite, string>();
        static readonly Dictionary<int, Sprite> _origSprite = new Dictionary<int, Sprite>(); // image -> the game's sprite it started with
        static readonly Dictionary<int, float> _fitScale = new Dictionary<int, float>();
        static PromptStyle _style = PromptStyle.Xbox;
        static bool _started, _failed;
        static float _nextScan, _nextDeepScan;
        static Vector3 _lastMouse;
        static readonly KeyCode[] KeyboardKeys =
        {
            KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Tab, KeyCode.Space, KeyCode.Backspace,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Q, KeyCode.E, KeyCode.R,
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.Z, KeyCode.V, KeyCode.LeftShift, KeyCode.RightShift,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.F1
        };

        public static PromptStyle Style { get { return _style; } }
        /// <summary>The menu buttons (A/B/X/Y...) with their keyboard keys; the options page's APPLY listens to Y.</summary>
        public static MainMenuInputBindings.MainMenuInputActionSet MenuActions;

        static string Prefix(PromptStyle s) { return s == PromptStyle.PlayStation ? "ps_" : s == PromptStyle.Nintendo ? "nx_" : s == PromptStyle.Keyboard ? "kb_" : null; }

        static PromptStyle FromDevice(InControl.InputDevice dev)
        {
            if (dev == null) return PromptStyle.Xbox;
            switch (dev.DeviceStyle)
            {
                case InControl.InputDeviceStyle.PlayStation2:
                case InControl.InputDeviceStyle.PlayStation3:
                case InControl.InputDeviceStyle.PlayStation4:
                case InControl.InputDeviceStyle.PlayStationVita:
                case InControl.InputDeviceStyle.PlayStationMove:
                    return PromptStyle.PlayStation;
                case InControl.InputDeviceStyle.NintendoSwitch:
                case InControl.InputDeviceStyle.NintendoWii:
                case InControl.InputDeviceStyle.NintendoWiiU:
                    return PromptStyle.Nintendo;
            }
            string n = (dev.Name ?? "").ToLowerInvariant();
            if (n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("playstation") || n.Contains("ps4") || n.Contains("ps5")) return PromptStyle.PlayStation;
            if (n.Contains("switch") || n.Contains("nintendo")) return PromptStyle.Nintendo;
            return PromptStyle.Xbox;
        }

        static bool Forced(out PromptStyle s)
        {
            s = PromptStyle.Xbox;
            string f = (Config.ButtonPrompts ?? "auto").Trim().ToLowerInvariant();
            if (f.StartsWith("key")) { s = PromptStyle.Keyboard; return true; }
            if (f.StartsWith("xbox")) { s = PromptStyle.Xbox; return true; }
            if (f.StartsWith("play") || f == "ps" || f == "ps4" || f == "ps5") { s = PromptStyle.PlayStation; return true; }
            if (f.StartsWith("nin") || f.StartsWith("switch")) { s = PromptStyle.Nintendo; return true; }
            return false;
        }

        /// <summary>Which kind of input was used last: a key or the mouse means keyboard prompts, a pad means that pad's prompts.</summary>
        static PromptStyle Detect(PromptStyle current)
        {
            PromptStyle forced;
            if (Forced(out forced)) return forced;
            InControl.InputDevice dev = InControl.InputManager.IsSetup ? InControl.InputManager.ActiveDevice : null;
            if (dev != null && dev != InControl.InputDevice.Null)
            {
                // a button press, or a stick / d-pad pushed past halfway just now (a drifting axis held there does not count)
                bool used = dev.AnyButtonWasPressed || Pushed(dev.LeftStick, 0.6f) || Pushed(dev.RightStick, 0.6f) || Pushed(dev.DPad, 0.5f);
                if (used) return FromDevice(dev);
            }
            bool keys = false;
            foreach (KeyCode k in KeyboardKeys) if (Input.GetKeyDown(k)) { keys = true; break; }
            Vector3 mouse = Input.mousePosition;
            bool mouseMoved = (mouse - _lastMouse).sqrMagnitude > 64f && _lastMouse != Vector3.zero;
            _lastMouse = mouse;
            if (keys || mouseMoved || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) return PromptStyle.Keyboard;
            return current;
        }

        static bool Pushed(InControl.TwoAxisInputControl c, float t)
        {
            return c != null && c.Value.magnitude > t && c.LastValue.magnitude <= t;
        }

        static void Start()
        {
            _started = true;
            try
            {
                Assembly asm = typeof(Prompts).Assembly;
                foreach (string res in asm.GetManifestResourceNames())
                {
                    if (!res.StartsWith("DSR.glyph_") || !res.EndsWith(".png")) continue;
                    string key = res.Substring("DSR.glyph_".Length, res.Length - "DSR.glyph_".Length - 4);
                    Texture2D t = Embedded.Texture(res, true);
                    if (t == null) continue;
                    Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 400f, 0, SpriteMeshType.FullRect);
                    s.name = "DSR_" + key;
                    _ours[key] = s;
                    _oursGlyph[s] = key.Substring(key.IndexOf('_') + 1);
                }
                PromptStyle forced;
                if (Forced(out forced)) _style = forced;
                else if (InControl.InputManager.IsSetup && InControl.InputManager.Devices.Count > 0) _style = FromDevice(InControl.InputManager.Devices[0]);
                else _style = PromptStyle.Keyboard;
                Log.Info("Button prompts: " + _ours.Count + " images loaded, starting with " + _style + " prompts");
            }
            catch (Exception e) { _failed = true; Log.Exception("button prompts", e); }
        }

        public static void Tick()
        {
            if (_failed) return;
            try
            {
                if (!_started) Start();
                PromptStyle s = Detect(_style);
                float now = Time.unscaledTime;
                if (s != _style)
                {
                    _style = s;
                    Log.Info("Button prompts: " + s);
                    Apply(true);
                    _nextScan = now + 0.25f;
                    _nextDeepScan = now + 3f;
                    return;
                }
                if (now >= _nextDeepScan) { _nextDeepScan = now + 3f; _nextScan = now + 0.25f; Apply(true); }
                else if (now >= _nextScan) { _nextScan = now + 0.25f; Apply(false); }
            }
            catch (Exception e) { _failed = true; Log.Exception("button prompts", e); }
        }

        /// <summary>Swaps every prompt image to the current style. deep = also hidden screens and loaded prefabs, so they open with the right prompts.</summary>
        static void Apply(bool deep)
        {
            Image[] images = deep ? Resources.FindObjectsOfTypeAll<Image>() : UnityEngine.Object.FindObjectsOfType<Image>();
            string prefix = Prefix(_style);
            foreach (Image img in images)
            {
                if (img == null) continue;
                Sprite cur = img.sprite;
                if (cur == null) continue;
                int id = img.GetInstanceID();
                Sprite orig;
                string glyph;
                if (!_origSprite.TryGetValue(id, out orig))
                {
                    if (GlyphOf.TryGetValue(cur.name, out glyph))
                    {
                        orig = cur;
                        if (!_xbox.ContainsKey(glyph) || _xbox[glyph].name == "TouchButton_Y") _xbox[glyph] = cur;
                    }
                    else if (_oursGlyph.TryGetValue(cur, out glyph))
                    {
                        // a copy of a screen we already switched: its own Xbox image is the game's one for that button
                        if (!_xbox.TryGetValue(glyph, out orig)) continue;
                    }
                    else continue;
                    _origSprite[id] = orig;
                }
                if (!GlyphOf.TryGetValue(orig.name, out glyph)) continue;
                Sprite want = null;
                if (prefix != null) _ours.TryGetValue(prefix + glyph, out want);
                if (want == null) want = orig;
                if (want == cur) continue;
                Fit(img, want, orig, cur == orig);
                img.sprite = want;
            }
        }

        // Images inside layout groups take their width from the sprite; fixed-size ones are widened for wide keys (ENTER, ESC).
        static void Fit(Image img, Sprite want, Sprite orig, bool showingOrig)
        {
            RectTransform rt = img.rectTransform;
            if (rt == null || rt.anchorMin != rt.anchorMax) return;
            LayoutGroup lg = rt.parent != null ? rt.parent.GetComponent<LayoutGroup>() : null;
            if (lg != null && !(lg is GridLayoutGroup)) return;
            float h = rt.sizeDelta.y;
            if (h <= 0f || orig.rect.height <= 0f || want.rect.height <= 0f) return;
            float oa = orig.rect.width / orig.rect.height, wa = want.rect.width / want.rect.height;
            int id = img.GetInstanceID();
            float k;
            if (!_fitScale.TryGetValue(id, out k)) { k = showingOrig ? rt.sizeDelta.x / (h * oa) : 1f; _fitScale[id] = k; }
            float aspect = want == orig ? oa : Mathf.Max(oa, wa);
            rt.sizeDelta = new Vector2(h * aspect * k, h);
        }

        /// <summary>Keyboard keys for the menu actions that only had pad buttons (MainMenuInputBindings constructor).</summary>
        public static void AddKeyboardBindings(object bindings)
        {
            try
            {
                var set = R.Get<MainMenuInputBindings.MainMenuInputActionSet>(bindings, "_mainMenuInputActionSet");
                if (set == null) return;
                MenuActions = set;
                set.A.AddDefaultBinding(new[] { InControl.Key.Return });
                set.A.AddDefaultBinding(new[] { InControl.Key.PadEnter });
                set.B.AddDefaultBinding(new[] { InControl.Key.Escape });
                set.X.AddDefaultBinding(new[] { InControl.Key.R });
                set.Y.AddDefaultBinding(new[] { InControl.Key.Y });
                set.LB.AddDefaultBinding(new[] { InControl.Key.Q });
                set.RB.AddDefaultBinding(new[] { InControl.Key.E });
                set.RestoreDefaults.AddDefaultBinding(new[] { InControl.Key.R });
                set.Back.AddDefaultBinding(new[] { InControl.Key.R });
                Log.Info("Menu keys: Enter select, Esc back, Q/E (or Tab) switch tabs, R restart / restore defaults");
            }
            catch (Exception e) { Log.Exception("menu keyboard keys", e); }
        }
    }

    /// <summary>PNG files embedded in DeckSplashRevival.dll (res/ folder at build time).</summary>
    public static class Embedded
    {
        static string _folder;
        /// <summary>1.9.22: Decksplash_Data/DSR - the map textures are files there (too big to carry inside the DLL).</summary>
        public static string Folder
        {
            get
            {
                if (_folder == null) { try { _folder = Path.Combine(Application.dataPath, "DSR"); } catch { _folder = ""; } }
                return _folder;
            }
        }

        public static byte[] Bytes(string name)
        {
            if (name.StartsWith("DSR.") && !string.IsNullOrEmpty(Folder))
            {
                try
                {
                    string f = Path.Combine(Folder, name.Substring(4).Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(f)) return File.ReadAllBytes(f);
                }
                catch (Exception e) { Log.Exception("read " + name, e); }
            }
            using (Stream s = typeof(Embedded).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                byte[] b = new byte[s.Length];
                int read = 0;
                while (read < b.Length) { int n = s.Read(b, read, b.Length - read); if (n <= 0) break; read += n; }
                return b;
            }
        }

        public static Texture2D Texture(string name, bool mipmaps)
        {
            byte[] b = Bytes(name);
            if (b == null) { Log.Warn("missing embedded image " + name); return null; }
            Texture2D t = new Texture2D(4, 4, TextureFormat.ARGB32, mipmaps);
            if (!t.LoadImage(b)) { Log.Warn("could not read embedded image " + name); return null; }
            t.name = name;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 2;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return t;
        }
    }
}
