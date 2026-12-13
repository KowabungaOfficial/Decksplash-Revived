// Decksplash Revived - Options screen additions, built by cloning the game's own option rows.
//   Resolution        "2560 x 1440  (16:9)", highest first
//   Refresh Rate      only the rates the monitor reports for that resolution, highest first
//   Window Mode       Fullscreen (exclusive) / Borderless Window / Windowed
//   Frame Rate Limit  30 ... 360 FPS, Unlimited, or Custom... (type any number)
// 1.5: nothing changes until APPLY (next to DEFAULTS at the bottom) is pressed. APPLY is greyed out while
// everything on the page is applied and lights up as soon as something is edited.
// Every open dropdown list also scrolls with the mouse wheel.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Data.Settings.Video;
using UI.Screens;

namespace DeckSplashRevival
{
    public static class OptionsExtras
    {
        static readonly List<KeyValuePair<int, int>> _sizes = new List<KeyValuePair<int, int>>();
        static readonly List<int> _rates = new List<int>();      // real refresh rates for the selected size
        static readonly List<int> _fps = new List<int>();        // frame limits; 0 = Unlimited, -2 = "Custom..."
        static readonly int[] FpsPresets = { 30, 60, 75, 90, 120, 144, 165, 240, 360 };
        const int Unlimited = 0, CustomEntry = -2;
        const float FovMin = Config.FovMin, FovMax = Config.FovMax;
        static List<Resolution> _all = new List<Resolution>();
        static Dropdown _resDropdown, _rateDropdown, _fpsDropdown, _modeDropdown;
        static object _screen;
        static OptionsScreenData _data;
        static int _savedRate, _fpsChoice;
        static bool _populating, _typing, _savedNav = true;
        static string _typed = "";
        static float _typingStarted;

        // ---------------- Resolution ----------------
        public static void PopulateResolutions(object dataObj, object listObj)
        {
            OptionsScreenData data = (OptionsScreenData)dataObj;
            _all = (listObj as List<Resolution>) ?? new List<Resolution>();
            _sizes.Clear();
            foreach (Resolution r in _all)
            {
                if (r.width <= 0 || r.height <= 0) continue;
                KeyValuePair<int, int> kv = new KeyValuePair<int, int>(r.width, r.height);
                if (!_sizes.Contains(kv)) _sizes.Add(kv);
            }
            _sizes.Sort((a, b) =>
            {
                int c = ((long)b.Key * b.Value).CompareTo((long)a.Key * a.Value);
                return c != 0 ? c : b.Key.CompareTo(a.Key);
            });
            _resDropdown = data.ResolutionDropdown;
            _resDropdown.ClearOptions();
            List<Dropdown.OptionData> opts = _sizes.Select(s => new Dropdown.OptionData(SizeLabel(s.Key, s.Value))).ToList();
            opts.Add(new Dropdown.OptionData());        // the game's own list ends with a blank entry too
            _resDropdown.AddOptions(opts);
        }

        static string SizeLabel(int w, int h)
        {
            string a = Aspect(w, h);
            return w + " x " + h + (a != null ? "  (" + a + ")" : "");
        }

        /// <summary>Marketing aspect ratio (1366x768 is "16:9", 3440x1440 is "21:9").</summary>
        public static string Aspect(int w, int h)
        {
            if (w <= 0 || h <= 0) return null;
            string[] names = { "4:3", "5:4", "3:2", "16:10", "5:3", "16:9", "21:9", "21:9", "32:10", "32:9" };
            float[] vals = { 4f / 3f, 5f / 4f, 3f / 2f, 16f / 10f, 5f / 3f, 16f / 9f, 64f / 27f, 43f / 18f, 32f / 10f, 32f / 9f };
            float r = (float)w / h;
            int best = -1;
            float bestErr = 0.025f;
            for (int i = 0; i < vals.Length; i++)
            {
                float err = Mathf.Abs(r - vals[i]) / vals[i];
                if (err < bestErr) { bestErr = err; best = i; }
            }
            if (best >= 0) return names[best];
            int g = Gcd(w, h);
            return (w / g) + ":" + (h / g);
        }

        static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return Mathf.Max(1, a); }

        public static void SelectSavedResolution(object dataObj, object listObj, object settingsObj)
        {
            OptionsScreenData data = (OptionsScreenData)dataObj;
            VideoSettings vs = settingsObj as VideoSettings;
            int w = vs != null ? vs.Width : Screen.width, h = vs != null ? vs.Height : Screen.height;
            _savedRate = vs != null && vs.RefreshRate > 0 ? vs.RefreshRate : Screen.currentResolution.refreshRate;
            int idx = _sizes.FindIndex(s => s.Key == w && s.Value == h);
            if (idx < 0) idx = _sizes.FindIndex(s => s.Key == Screen.width && s.Value == Screen.height);
            if (idx < 0) idx = 0;
            data.ResolutionDropdown.value = idx;
        }

        static bool SelectedSize(out KeyValuePair<int, int> size)
        {
            size = new KeyValuePair<int, int>(Screen.width, Screen.height);
            if (_resDropdown == null) return false;
            int si = _resDropdown.value;
            if (si < 0 || si >= _sizes.Count) return false;
            size = _sizes[si];
            return true;
        }

        static WindowMode SelectedMode()
        {
            if (_modeDropdown == null) return Display.Mode;
            return (WindowMode)Mathf.Clamp(_modeDropdown.value, 0, 2);
        }

        static VideoSettingsLoader VideoLoader() { return _screen == null ? null : R.Get<VideoSettingsLoader>(_screen, "_videoSettingsLoader"); }

        /// <summary>The game's old "Apply Resolution" button (now hidden) goes through APPLY too.</summary>
        public static void ApplyResolution(object screen) { if (_screen == screen) Pending.ApplyAll(); }

        // ---------------- display (resolution + refresh rate + window mode): one pending change ----------------
        static void MarkDisplay()
        {
            if (_populating || Pending.Reverting) return;
            VideoSettingsLoader loader = VideoLoader();
            if (loader == null) return;
            VideoSettings vs = loader.CachedSettings;
            KeyValuePair<int, int> size;
            SelectedSize(out size);
            int rate = SelectedRate();
            WindowMode mode = SelectedMode();
            int appliedRate = vs.RefreshRate > 0 ? vs.RefreshRate : Screen.currentResolution.refreshRate;
            bool differs = mode != Display.Mode
                || (mode != WindowMode.Borderless && (size.Key != vs.Width || size.Value != vs.Height))
                || (mode == WindowMode.Fullscreen && rate != appliedRate);
            UpdateDisplayRows();
            Pending.Mark("display", 0, differs, delegate
            {
                Config.WindowMode = Display.Name(mode);
                vs.Width = size.Key; vs.Height = size.Value;
                if (rate > 0) vs.RefreshRate = rate;
                vs.FullScreen = mode != WindowMode.Windowed;
                loader.Save();
                _savedRate = rate;
                Display.Apply(size.Key, size.Value, rate, mode, true);
                int desktop = Screen.currentResolution.refreshRate;
                if (mode != WindowMode.Fullscreen && rate > 0 && desktop > 0 && rate != desktop)
                    Hint.Show(Display.ModeNames[(int)mode] + " uses the refresh rate set in Windows (" + desktop + " Hz).\nChoose Fullscreen to let the game run your monitor at " + rate + " Hz.");
            }, RevertDisplay);
        }

        static void RevertDisplay()
        {
            VideoSettingsLoader loader = VideoLoader();
            if (loader == null || _resDropdown == null) return;
            VideoSettings vs = loader.CachedSettings;
            _populating = true;
            try
            {
                int idx = _sizes.FindIndex(s => s.Key == vs.Width && s.Value == vs.Height);
                if (idx >= 0) _resDropdown.value = idx;
                if (_modeDropdown != null) { _modeDropdown.value = (int)Display.Mode; _modeDropdown.RefreshShownValue(); }
            }
            finally { _populating = false; }
            PopulateRates(vs.RefreshRate > 0 ? vs.RefreshRate : _savedRate);
            UpdateDisplayRows();
        }

        /// <summary>Borderless always covers the whole monitor at its own resolution and refresh rate; a window uses the
        /// refresh rate Windows is set to. Those rows are greyed out when they do nothing.</summary>
        static void UpdateDisplayRows()
        {
            WindowMode m = SelectedMode();
            SetRowEnabled(_resDropdown, m != WindowMode.Borderless);
            SetRowEnabled(_rateDropdown, m == WindowMode.Fullscreen);
        }

        static void SetRowEnabled(Selectable s, bool on)
        {
            if (s == null) return;
            s.interactable = on;
            Transform row = RowOf(s.transform);
            CanvasGroup g = row.GetComponent<CanvasGroup>() ?? row.gameObject.AddComponent<CanvasGroup>();
            g.alpha = on ? 1f : 0.45f;
        }

        // ---------------- Frame rate limit ----------------
        public static void ApplyFrameCap(int fps)
        {
            Application.targetFrameRate = fps > 0 ? fps : -1;
        }

        /// <summary>After the game applies its video settings (start-up, or APPLY): the frame rate limit.
        /// First start of 1.3: 1.2 used the refresh-rate box as the frame cap, so that value carries over.</summary>
        public static void OnVideoSettingsApplied(VideoSettingsLoader loader)
        {
            Config.EnsureLoaded();
            if (Config.FrameRateLimit < 0)
            {
                int old = loader != null ? loader.CachedSettings.RefreshRate : 0;
                Config.FrameRateLimit = old > 0 ? old : 0;
                Config.Save();
                Log.Info("Frame Rate Limit set to " + FpsLabel(Config.FrameRateLimit) + " (Options > Video)");
            }
            ApplyFrameCap(Config.FrameRateLimit);
        }

        static void SetFrameLimit(int fps)
        {
            Config.FrameRateLimit = Mathf.Max(0, fps);
            ApplyFrameCap(Config.FrameRateLimit);
            Log.Info("Frame Rate Limit: " + FpsLabel(Config.FrameRateLimit) + (QualitySettings.vSyncCount > 0 ? " (VSync is on, so the monitor's refresh rate sets the pace)" : ""));
            if (QualitySettings.vSyncCount > 0 && Config.FrameRateLimit > 0)
                Hint.Show("VSync is on, so the frame rate follows your monitor.\nTurn VSync off to use the Frame Rate Limit.");
        }

        static void MarkFps(int fps)
        {
            if (_populating || Pending.Reverting) return;
            _fpsChoice = Mathf.Max(0, fps);
            int v = _fpsChoice;
            Pending.Mark("fps", 0, v != Mathf.Max(0, Config.FrameRateLimit), () => SetFrameLimit(v), () => { _fpsChoice = Mathf.Max(0, Config.FrameRateLimit); PopulateFps(_fpsChoice); });
        }

        static string FpsLabel(int v) { return v == Unlimited ? "Unlimited" : v == CustomEntry ? "Custom..." : v + " FPS"; }

        /// <summary>The menu input of the options page on show (null when none is).</summary>
        static IMenuInputController ShownInput()
        {
            IOptionsScreen os = _screen as IOptionsScreen;
            if (os == null || !os.IsShowing) return null;
            return R.Get<IMenuInputController>(_screen, "_menuInputController");
        }

        // ---------------- rows ----------------
        public static void ScreenCreated(object screen, object dataObj, object menuInput)
        {
            OptionsScreenData data = (OptionsScreenData)dataObj;
            _screen = screen;
            _data = data;
            _typing = false;
            Config.EnsureLoaded();
            Pending.Begin(screen, data);
            // one APPLY for everything replaces "Apply Resolution"; Window Mode replaces the Fullscreen tick box
            try { HideRow(data.ApplyResolutionButton); HideRow(data.FullScreenToggle); } catch (Exception e) { Log.Exception("hide old display rows", e); }
            try { AddRefreshRate(screen, data); } catch (Exception e) { Log.Exception("refresh rate option", e); }
            try { AddWindowMode(screen, data); } catch (Exception e) { Log.Exception("window mode option", e); }
            try { AddFrameRateLimit(screen, data); } catch (Exception e) { Log.Exception("frame rate limit option", e); }
            try
            {
                // the game's post-processing effects that had no switch (Anti Aliasing, Ambient Occlusion and Bloom are the game's own rows)
                List<Selectable> added = new List<Selectable>();
                added.Add(CloneToggle(data.BloomToggle, "Color Grading", 0, "colorgrading", () => Config.ColorGrading, v => { Config.ColorGrading = v; PostFx.Changed(); }, data.BloomToggle));
                added.Add(CloneToggle(data.BloomToggle, "Vignette", 0, "vignette", () => Config.Vignette, v => { Config.Vignette = v; PostFx.Changed(); }, added.Last()));
                Splice(data.BloomToggle, added);
            }
            catch (Exception e) { Log.Exception("post-processing options", e); }
            try
            {
                Toggle skip = CloneToggle(data.ShowPersonalOutlineToggle, "Skip Title Screen", 3, "skiptitle", () => Config.SkipTitleScreen, v => { Config.SkipTitleScreen = v; StartupLogo.Sync("Options"); }, data.ShowPersonalOutlineToggle);
                Toggle still = CloneToggle(data.ShowPersonalOutlineToggle, "Still Menu Camera", 3, "stillcam", () => Config.StillMenuCamera, v => Config.StillMenuCamera = v, skip);
                Toggle smooth = CloneToggle(data.ShowPersonalOutlineToggle, "Smooth Motion", 3, "smooth", () => Config.SmoothMotion, v => Config.SmoothMotion = v, still);
                Toggle look = CloneToggle(data.ShowPersonalOutlineToggle, "Free Look", 3, "freelook", () => Config.FreeLook, v => Config.FreeLook = v, smooth);
                Slider fov = AddFovSlider(data, RowOf(look.transform));
                Splice(data.ShowPersonalOutlineToggle, new List<Selectable> { skip, still, smooth, look, fov });
            }
            catch (Exception e) { Log.Exception("general options", e); }
            try { AddAudioRows(data); } catch (Exception e) { Log.Exception("music options", e); }
            try { Pending.WireGameControls(screen, data); } catch (Exception e) { Log.Exception("options apply", e); }
            try { AddAntiAliasing(screen, data); } catch (Exception e) { Log.Exception("anti-aliasing options", e); }
            try { Pending.AddApplyButton(data); } catch (Exception e) { Log.Exception("apply button", e); }
            // the added rows must still fit inside the options panel
            try { FitTab(RowOf(data.ResolutionDropdown.transform).parent); } catch (Exception e) { Log.Exception("fit video tab", e); }
            try { FitTab(RowOf(data.ShowPersonalOutlineToggle.transform).parent); } catch (Exception e) { Log.Exception("fit general tab", e); }
            try { SkipHiddenRows(RowOf(data.ResolutionDropdown.transform).parent); } catch (Exception e) { Log.Exception("video tab navigation", e); }
            try { OptionsTabs.Setup(screen, data); } catch (Exception e) { Log.Exception("options tabs", e); }
            try { if (data.CreditScrollRect != null && data.CreditScrollRect.content != null) ModCredits.AddTo(data.CreditScrollRect.content.GetComponent<Text>()); }
            catch (Exception e) { Log.Exception("music credits", e); }
            UpdateDisplayRows();
            Pending.Clear();
        }

        /// <summary>Up/down on a controller jumps over the rows that were hidden.</summary>
        static void SkipHiddenRows(Transform tab)
        {
            Func<Selectable, bool> shown = x => x != null && x.gameObject.activeSelf && RowOf(x.transform).gameObject.activeSelf;
            foreach (Selectable s in tab.GetComponentsInChildren<Selectable>(true))
            {
                if (!shown(s)) continue;
                Navigation n = s.navigation;
                if (n.mode != Navigation.Mode.Explicit) continue;
                Selectable down = n.selectOnDown, up = n.selectOnUp;
                for (int guard = 0; down != null && !shown(down) && guard < 20; guard++) down = down.navigation.selectOnDown;
                for (int guard = 0; up != null && !shown(up) && guard < 20; guard++) up = up.navigation.selectOnUp;
                n.selectOnDown = down; n.selectOnUp = up;
                s.navigation = n;
            }
        }

        static void HideRow(Selectable s)
        {
            if (s == null) return;
            RowOf(s.transform).gameObject.SetActive(false);
        }

        /// <summary>Shrinks a tab's rows (empty spacer rows first, then every row a little) until they fit the panel.</summary>
        static void FitTab(Transform tab)
        {
            RectTransform rt = tab as RectTransform;
            VerticalLayoutGroup vl = tab != null ? tab.GetComponent<VerticalLayoutGroup>() : null;
            if (rt == null || vl == null) return;
            float avail = rt.rect.height;
            RectTransform panel = rt.parent as RectTransform;
            if (avail < 100f && panel != null) avail = panel.rect.height;
            if (avail < 100f) return;
            List<LayoutElement> rows = new List<LayoutElement>(), spacers = new List<LayoutElement>();
            float total = vl.padding.top + vl.padding.bottom;
            int n = 0;
            for (int i = 0; i < tab.childCount; i++)
            {
                Transform c = tab.GetChild(i);
                if (!c.gameObject.activeSelf) continue;
                LayoutElement le = c.GetComponent<LayoutElement>();
                RectTransform crt = c as RectTransform;
                float h = le != null ? Mathf.Max(le.minHeight, le.preferredHeight) : (crt != null ? crt.rect.height : 0f);
                total += h;
                n++;
                if (le == null || le.ignoreLayout) continue;
                bool empty = c.GetComponentInChildren<Selectable>(true) == null && c.GetComponentInChildren<Text>(true) == null;
                if (empty) spacers.Add(le); else rows.Add(le);
            }
            total += vl.spacing * Mathf.Max(0, n - 1);
            float over = total - avail + 4f;
            if (over <= 0f) return;
            foreach (LayoutElement sp in spacers)
            {
                float h = Mathf.Max(sp.minHeight, sp.preferredHeight);
                float cut = Mathf.Min(over, Mathf.Max(0f, h - 8f));
                if (cut <= 0f) continue;
                sp.minHeight = h - cut;
                if (sp.preferredHeight > sp.minHeight) sp.preferredHeight = sp.minHeight;
                over -= cut;
            }
            if (over > 0f && rows.Count > 0)
            {
                float per = Mathf.Ceil(over / rows.Count);
                foreach (LayoutElement r in rows)
                {
                    float h = Mathf.Max(r.minHeight, r.preferredHeight);
                    r.minHeight = Mathf.Max(30f, h - per);
                    if (r.preferredHeight > r.minHeight) r.preferredHeight = r.minHeight;
                }
            }
            LayoutRebuilder.MarkLayoutForRebuild(rt);
            Log.Info("Options: fitted " + rows.Count + " rows into the " + tab.name + " tab");
        }

        // the option rows are direct children of each tab's vertical layout
        static Transform RowOf(Transform t)
        {
            while (t.parent != null && t.parent.GetComponent<VerticalLayoutGroup>() == null) t = t.parent;
            return t;
        }

        /// <summary>A copy of a toggle row, placed under insertAfter's row. Changes wait for APPLY.</summary>
        static Toggle CloneToggle(Toggle original, string label, int tab, string key, Func<bool> applied, Action<bool> apply, Selectable insertAfter)
        {
            Transform row = RowOf(original.transform);
            Transform after = RowOf(insertAfter.transform);
            GameObject clone = UnityEngine.Object.Instantiate(row.gameObject, after.parent, false);
            clone.name = "DSR_" + label.Split('(')[0].Trim().Replace(" ", "");
            clone.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            clone.SetActive(true);
            SetLabel(clone.transform, label);
            Toggle t = clone.GetComponentInChildren<Toggle>(true);
            MuteInspectorEvents(t.onValueChanged);
            t.onValueChanged.RemoveAllListeners();
            t.isOn = applied();
            Pending.BindToggle(t, key, tab, applied, apply);
            return t;
        }

        // ---------------- Video tab: anti-aliasing ----------------
        // TAA (on / off) and how much it sharpens, FXAA (the game's Anti Aliasing list without its TAA entry: Off, Very Low
        // ... Very High), SMAA (1.9.24: Off, Low, Medium, High, Ultra - it took MSAA's place) and Render Scale (1.9.24:
        // 100% - 200%). 1.9.24: any of TAA, FXAA and SMAA can go together. The game's own setting is one number (TAA, or an
        // FXAA level); FXAA's level is also kept in the mod's settings (Config.Fxaa), and with TAA on the mod runs it on top.
        public const float DefaultSharpness = 0.3f;
        public static readonly string[] FxaaNames = { "Off", "Very Low", "Low", "Medium", "High", "Very High" };
        static Toggle _taa;
        static Slider _sharp, _scale;
        static Dropdown _fxaa, _smaa;
        static bool _aaSync;

        /// <summary>The game's Anti Aliasing number from the TAA switch and the FXAA list.</summary>
        public static int AntiAliasingFrom(bool taa, int fxaa) { return taa ? PostFx.Taa : Mathf.Clamp(fxaa, 0, 5); }
        /// <summary>The FXAA level in the game's Anti Aliasing number (0 with TAA, or off).</summary>
        public static int FxaaEntry(int antiAliasing) { return antiAliasing >= 1 && antiAliasing <= 5 ? antiAliasing : 0; }
        /// <summary>1.9.24: the FXAA list's entry: the game's FXAA level, or with TAA on, the level kept for on top of it.</summary>
        public static int FxaaShown(int antiAliasing, int keptFxaa) { return antiAliasing == PostFx.Taa ? Mathf.Clamp(keptFxaa, 0, 5) : FxaaEntry(antiAliasing); }
        public static float SharpnessFromSlider(float v) { return Mathf.Round(Mathf.Clamp01(v) * 30f) / 10f; }
        public static float SliderFromSharpness(float f) { return Mathf.Clamp01(f / 3f); }

        static void AddAntiAliasing(object screen, OptionsScreenData data)
        {
            VideoSettingsLoader video = VideoLoader();
            if (video == null) return;
            _fxaa = data.AntialiasingDropdown;
            SetLabel(RowOf(_fxaa.transform), "FXAA Anti-Aliasing");
            _aaSync = true;
            try
            {
                _fxaa.ClearOptions();
                _fxaa.AddOptions(FxaaNames.Select(n => new Dropdown.OptionData(n)).ToList());
            }
            finally { _aaSync = false; }

            // TAA and its sharpness above FXAA, SMAA and Render Scale below it
            Transform above = RowOf(data.TextureQualityDropdown.transform);
            Transform fxaaRow = RowOf(_fxaa.transform);
            GameObject taaRow = UnityEngine.Object.Instantiate(RowOf(data.BloomToggle.transform).gameObject, fxaaRow.parent, false);
            taaRow.name = "DSR_TAA";
            taaRow.transform.SetSiblingIndex(fxaaRow.GetSiblingIndex());
            taaRow.SetActive(true);
            SetLabel(taaRow.transform, "TAA Anti-Aliasing");
            _taa = taaRow.GetComponentInChildren<Toggle>(true);
            MuteInspectorEvents(_taa.onValueChanged);
            _taa.onValueChanged.RemoveAllListeners();

            GameObject sharpRow = CloneSliderRow(data, "DSR_TAASharpness", fxaaRow.parent, fxaaRow.GetSiblingIndex());
            _sharp = sharpRow.GetComponentInChildren<Slider>(true);
            MuteInspectorEvents(_sharp.onValueChanged);
            _sharp.onValueChanged.RemoveAllListeners();
            _sharp.minValue = 0f; _sharp.maxValue = 1f; _sharp.wholeNumbers = false;
            MenuSliders.SetStep(_sharp, 1f / 30f);   // 1.9.26: 0.1 a press
            Action<float> sharpLabel = f => SetLabel(sharpRow.transform, "TAA Sharpness: " + f.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                                                       + (Mathf.Abs(f - DefaultSharpness) < 0.01f ? " (default)" : ""));

            // SMAA and Render Scale below FXAA
            bool smaaOk = Smaa.Available;
            _smaa = CloneDropdownRow(screen, data, smaaOk ? "SMAA Anti-Aliasing" : "SMAA Anti-Aliasing (unavailable)", fxaaRow);
            _aaSync = true;
            try
            {
                _smaa.ClearOptions();
                _smaa.AddOptions(Smaa.Names.Select(n => new Dropdown.OptionData(n)).ToList());
            }
            finally { _aaSync = false; }
            Transform smaaRow = RowOf(_smaa.transform);
            GameObject scaleRow = CloneSliderRow(data, "DSR_RenderScale", fxaaRow.parent, smaaRow.GetSiblingIndex() + 1);
            _scale = scaleRow.GetComponentInChildren<Slider>(true);
            MuteInspectorEvents(_scale.onValueChanged);
            _scale.onValueChanged.RemoveAllListeners();
            _scale.minValue = RenderScale.Min / RenderScale.Step; _scale.maxValue = RenderScale.Max / RenderScale.Step; _scale.wholeNumbers = true;
            Action<int> scaleLabel = pct => SetLabel(scaleRow.transform, "Render Scale: " + pct + "%" + (pct == 100 ? " (default)" : ""));

            Action sync = null;
            sync = delegate
            {
                _aaSync = true;
                try
                {
                    int aa = video.CachedSettings.AntiAliasing;
                    _taa.isOn = aa == PostFx.Taa;
                    _fxaa.value = FxaaShown(aa, Config.Fxaa); _fxaa.RefreshShownValue();
                    _sharp.value = SliderFromSharpness(Config.TaaSharpness); sharpLabel(Config.TaaSharpness);
                    _smaa.value = Mathf.Clamp(Config.Smaa, 0, 4); _smaa.RefreshShownValue();
                    _scale.value = RenderScale.Clamp(Config.RenderScale) / RenderScale.Step; scaleLabel(RenderScale.Clamp(Config.RenderScale));
                    SetRowEnabled(_sharp, _taa.isOn);
                    SetRowEnabled(_smaa, smaaOk);
                }
                finally { _aaSync = false; }
            };
            sync();

            Action<int> markAa = aa =>
            {
                SetRowEnabled(_sharp, aa == PostFx.Taa);
                Pending.Mark("aa", 0, aa != video.CachedSettings.AntiAliasing, () => video.CachedSettings.AntiAliasing = aa, sync);
            };
            Action<int> markFxaa = level => Pending.Mark("fxaa", 0, level != Config.Fxaa, () => Config.Fxaa = level, sync);
            _taa.onValueChanged.AddListener(on =>
            {
                if (_aaSync || Pending.Reverting) return;
                markAa(AntiAliasingFrom(on, _fxaa.value));
                markFxaa(_fxaa.value);
            });
            _fxaa.onValueChanged.AddListener(i =>
            {
                if (_aaSync || Pending.Reverting || i < 0 || i > 5) return;
                markAa(AntiAliasingFrom(_taa.isOn, i));
                markFxaa(i);
            });
            _smaa.onValueChanged.AddListener(i =>
            {
                if (_aaSync || Pending.Reverting || i < 0 || i > 4) return;
                Pending.Mark("smaa", 0, i != Config.Smaa, () => Config.Smaa = i, sync);
            });
            _scale.onValueChanged.AddListener(v =>
            {
                int pct = RenderScale.Clamp(Mathf.RoundToInt(v) * RenderScale.Step);
                scaleLabel(pct);
                if (_aaSync || Pending.Reverting) return;
                Pending.Mark("renderscale", 0, pct != Config.RenderScale, () => Config.RenderScale = pct, sync);
            });
            _sharp.onValueChanged.AddListener(v =>
            {
                float f = SharpnessFromSlider(v);
                sharpLabel(f);
                if (_aaSync || Pending.Reverting) return;
                Pending.Mark("taasharp", 0, Mathf.Abs(f - Config.TaaSharpness) > 0.01f, () => Config.TaaSharpness = f, sync);
            });
            Pending.Register("aa", 0, sync);
            Pending.Register("fxaa", 0, sync);
            Pending.Register("taasharp", 0, sync);
            Pending.Register("smaa", 0, sync);
            Pending.Register("renderscale", 0, sync);

            Splice(data.TextureQualityDropdown, new List<Selectable> { _taa, _sharp });
            Splice(_fxaa, new List<Selectable> { _smaa, _scale });
            Log.Info("Options: anti-aliasing rows (TAA, TAA Sharpness, FXAA, SMAA" + (smaaOk ? "" : " - unavailable: " + Smaa.Unavailable) + ", Render Scale)");
        }

        /// <summary>The anti-aliasing rows (for the self-test).</summary>
        public static Toggle TaaToggle { get { return _taa; } }
        public static Slider SharpnessSlider { get { return _sharp; } }
        public static Dropdown FxaaDropdown { get { return _fxaa; } }
        public static Dropdown SmaaDropdown { get { return _smaa; } }
        public static Slider RenderScaleSlider { get { return _scale; } }

        /// <summary>A slider row dressed like the Video rows (copied from the Audio tab's music slider, whose label is bigger,
        /// further right and lower), at index in parent.</summary>
        static GameObject CloneSliderRow(OptionsScreenData data, string name, Transform parent, int index)
        {
            GameObject row = UnityEngine.Object.Instantiate(RowOf(data.MusicSlider.transform).gameObject, parent, false);
            row.name = name;
            row.transform.SetSiblingIndex(index);
            row.SetActive(true);
            Slider slider = row.GetComponentInChildren<Slider>(true);
            try
            {
                Text videoLabel = RowOf(data.BloomToggle.transform).GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.GetComponentInParent<Toggle>() == null || t.transform.parent == RowOf(data.BloomToggle.transform));
                Text myLabel = row.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.GetComponentInParent<Slider>() == null);
                if (videoLabel != null && myLabel != null)
                {
                    myLabel.fontSize = videoLabel.fontSize;
                    myLabel.rectTransform.anchoredPosition = videoLabel.rectTransform.anchoredPosition;
                    myLabel.rectTransform.sizeDelta = videoLabel.rectTransform.sizeDelta;
                }
                RectTransform srt = (RectTransform)slider.transform;
                RectTransform dd = (RectTransform)data.TextureQualityDropdown.transform;
                srt.anchoredPosition = new Vector2(dd.anchoredPosition.x, srt.anchoredPosition.y);
                srt.sizeDelta = new Vector2(dd.sizeDelta.x, srt.sizeDelta.y);
                LayoutElement le = row.GetComponent<LayoutElement>(), vle = RowOf(data.BloomToggle.transform).GetComponent<LayoutElement>();
                if (le != null && vle != null) { le.minHeight = vle.minHeight; le.preferredHeight = vle.preferredHeight; le.minWidth = vle.minWidth; }
            }
            catch (Exception e) { Log.Exception(name + " row look", e); }
            return row;
        }

        // ---------------- General tab: Field of View ----------------
        static Slider AddFovSlider(OptionsScreenData data, Transform afterRow)
        {
            Transform template = RowOf(data.MusicSlider.transform);
            GameObject row = UnityEngine.Object.Instantiate(template.gameObject, afterRow.parent, false);
            row.name = "DSR_FieldOfView";
            row.transform.SetSiblingIndex(afterRow.GetSiblingIndex() + 1);
            row.SetActive(true);
            Slider sl = row.GetComponentInChildren<Slider>(true);
            MuteInspectorEvents(sl.onValueChanged);
            sl.onValueChanged.RemoveAllListeners();
            sl.minValue = 0f; sl.maxValue = 1f; sl.wholeNumbers = false;   // 0..1 like the volume sliders
            MenuSliders.SetStep(sl, 1f / (FovMax - FovMin));                 // 1.9.26: one degree a press
            Func<float, float> toFov = v => Mathf.Round(FovMin + Mathf.Clamp01(v) * (FovMax - FovMin));
            Func<float, float> toSlider = f => Mathf.InverseLerp(FovMin, FovMax, f);
            Action<float> label = f => SetLabel(row.transform, "Field of View: " + Mathf.RoundToInt(f) + (Mathf.RoundToInt(f) == 60 ? " (default)" : ""));
            sl.value = toSlider(Config.FieldOfView);
            label(Config.FieldOfView);
            sl.onValueChanged.AddListener(v =>
            {
                float f = toFov(v);
                label(f);
                if (Pending.Reverting) return;
                Pending.Mark("fov", 3, Mathf.RoundToInt(f) != Mathf.RoundToInt(Config.FieldOfView), () => Config.FieldOfView = f,
                    () => { sl.value = toSlider(Config.FieldOfView); label(Config.FieldOfView); });
            });
            Pending.Register("fov", 3, () => { sl.value = toSlider(Config.FieldOfView); label(Config.FieldOfView); });
            return sl;
        }

        // ---------------- Audio tab: your own music ----------------
        static void AddAudioRows(OptionsScreenData data)
        {
            Transform musicRow = RowOf(data.MusicSlider.transform), sfxRow = RowOf(data.SfxSlider.transform);
            GameObject sliderRow = UnityEngine.Object.Instantiate(musicRow.gameObject, musicRow.parent, false);
            sliderRow.name = "DSR_MyMusicVolume";
            sliderRow.transform.SetSiblingIndex(sfxRow.GetSiblingIndex() + 1);
            SetLabel(sliderRow.transform, "My Music Volume");
            Slider sl = sliderRow.GetComponentInChildren<Slider>(true);
            MuteInspectorEvents(sl.onValueChanged);
            sl.onValueChanged.RemoveAllListeners();
            sl.value = Mathf.Clamp(Config.MyMusicVolume, sl.minValue, sl.maxValue);
            Pending.BindSlider(sl, "mymusic", 2, () => Config.MyMusicVolume, v => Config.MyMusicVolume = Mathf.Clamp01(v));

            MusicLibrary.Scan(true);
            int songs = MusicLibrary.Count;
            string playLabel = PlayLabel(songs);
            List<Selectable> added = new List<Selectable> { sl };
            Toggle play = CloneToggle(data.ShowPersonalOutlineToggle, playLabel, 2, "playmymusic", () => Config.PlayMyMusic, v => Config.PlayMyMusic = v, sl);
            added.Add(play);
            _playText = LabelOf(RowOf(play.transform));   // 1.9.19: the song count follows the Music folder while Options is open
            _playCount = songs;
            Toggle names = CloneToggle(data.ShowPersonalOutlineToggle, "Show Song Names", 2, "songnames", () => Config.ShowSongNames, v => Config.ShowSongNames = v, play);
            added.Add(names);
            Toggle shuffle = CloneToggle(data.ShowPersonalOutlineToggle, "Shuffle Songs", 2, "shuffle", () => Config.ShuffleMusic, v => Config.ShuffleMusic = v, names);
            added.Add(shuffle);
            try { Button music = AddIncludedMusicRow(data, shuffle); if (music != null) added.Add(music); }
            catch (Exception e) { Log.Exception("Included Music row", e); }
            Splice(data.SfxSlider, added);
            Log.Info("Options > Audio: My Music Volume " + Mathf.RoundToInt(Config.MyMusicVolume * 100) + "%, " + songs + " song(s) in " + MusicLibrary.Folder);
        }

        // 1.9.19: "Play My Music (N songs)" - N is updated while Options is open: at once when Included Music has added its
        // songs, and within about 10 seconds when MP3s are put in (or taken out of) the Music folder by hand.
        static Text _playText;
        static int _playCount = -1;

        public static string PlayLabel(int songs)
        {
            return "Play My Music " + (songs == 0 ? "(no MP3s yet)" : "(" + songs + (songs == 1 ? " song)" : " songs)"));
        }

        static void TickPlayLabel()
        {
            if (ReferenceEquals(_playText, null)) return;
            if (!_playText) { _playText = null; return; }
            if (!_playText.gameObject.activeInHierarchy) return;
            int n = MusicLibrary.Count;   // looks at the folder again every 10 seconds (and right after Included Music)
            if (n == _playCount) return;
            _playCount = n;
            _playText.text = PlayLabel(n);
            Log.Info("Options > Audio: Play My Music now shows " + n + " song(s)");
        }

        internal static Text PlayMusicLabel { get { return _playText; } }

        // 1.9.17: Included Music - downloads the latest release's addedmusic.zip into the Music folder. Greyed out as
        // "Installed" when every included song is there (also right after the download).
        static Button _musicButton;
        static Text _musicButtonText;
        static string _musicShown;
        internal static Button MusicButton { get { return _musicButton; } }
        internal static Text MusicButtonText { get { return _musicButtonText; } }

        static Button AddIncludedMusicRow(OptionsScreenData data, Selectable after)
        {
            if (data.ApplyResolutionButton == null || data.ResolutionDropdown == null) return null;
            Transform template = RowOf(data.ApplyResolutionButton.transform);      // the game's (hidden) Apply Resolution row
            Transform afterRow = RowOf(after.transform);
            GameObject row = UnityEngine.Object.Instantiate(template.gameObject, afterRow.parent, false);
            row.name = "DSR_IncludedMusic";
            row.transform.SetSiblingIndex(afterRow.GetSiblingIndex() + 1);
            row.SetActive(true);
            Transform label = RowOf(data.ResolutionDropdown.transform).Find("ResolutionLabel");
            if (label != null)
            {
                GameObject l = UnityEngine.Object.Instantiate(label.gameObject, row.transform, false);
                l.name = "Text";
                Text lt = l.GetComponent<Text>();
                if (lt != null) lt.text = "Included Music (" + MusicPack.SongFiles.Count + " songs)";
            }
            Button b = row.GetComponentInChildren<Button>(true);
            if (b == null) return null;
            b.gameObject.SetActive(true);
            MuteInspectorEvents(b.onClick);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => { if (MusicPack.CanPress(MusicPack.Current, MusicPack.Installed)) MusicPack.Download(); });
            _musicButton = b;
            _musicButtonText = b.GetComponentInChildren<Text>(true);
            _musicShown = null;
            _installedChecked = -100f;
            TickMusicRow();
            return b;
        }

        static bool _installed;
        static float _installedChecked = -100f;

        /// <summary>Keeps the Included Music button's text and state up to date while Options is open.</summary>
        static void TickMusicRow()
        {
            if (ReferenceEquals(_musicButton, null)) return;
            if (!_musicButton) { _musicButton = null; _musicButtonText = null; return; }
            if (!_musicButton.gameObject.activeInHierarchy) return;
            // the folder is looked at every 3 seconds (and at once when a download ends)
            MusicPack.State st = MusicPack.Current;
            if (Time.unscaledTime - _installedChecked > 3f || (st == MusicPack.State.Done && _musicShown != null && _musicShown.StartsWith("Adding")))
            {
                _installedChecked = Time.unscaledTime;
                _installed = MusicPack.Installed;
            }
            string label = MusicPack.Label(st, _installed, MusicPack.Received, MusicPack.Total);
            bool can = MusicPack.CanPress(st, _installed);
            if (_musicButton.interactable != can) _musicButton.interactable = can;
            if (_musicButtonText != null && label != _musicShown)
            {
                _musicButtonText.text = label;
                Color c = _musicButtonText.color; c.a = can ? 1f : 0.5f; _musicButtonText.color = c;   // greyed out when it can't be pressed
                _musicShown = label;
            }
        }

        /// <summary>Copied controls keep the listeners set up in the game's editor; switch those off so a copy only does its own job.</summary>
        internal static void MuteInspectorEvents(UnityEngine.Events.UnityEventBase ev)
        {
            for (int i = 0; i < ev.GetPersistentEventCount(); i++) ev.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
        }

        static void SetLabel(Transform row, string label)
        {
            Text text = LabelOf(row);
            if (text != null) text.text = label;
        }

        static Text LabelOf(Transform row)
        {
            Transform direct = row.Find("Text");
            Text text = direct != null ? direct.GetComponent<Text>() : null;
            if (text == null)
                text = row.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.GetComponentInParent<Dropdown>() == null && x.GetComponentInParent<Slider>() == null);
            return text;
        }

        /// <summary>A new dropdown row (a copy of the Shadow Quality row) placed under 'afterRow'.</summary>
        static Dropdown CloneDropdownRow(object screen, OptionsScreenData data, string label, Transform afterRow)
        {
            Transform template = RowOf(data.ShadowQualityDropdown.transform);
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, afterRow.parent, false);
            clone.name = "DSR_" + label.Replace(" ", "");
            clone.transform.SetSiblingIndex(afterRow.GetSiblingIndex() + 1);
            foreach (Text t in clone.GetComponentsInChildren<Text>(true))
                if (t.GetComponentInParent<Dropdown>() == null) t.text = label;
            Dropdown dd = clone.GetComponentInChildren<Dropdown>(true);
            MuteInspectorEvents(dd.onValueChanged);
            dd.onValueChanged.RemoveAllListeners();
            WireDropdownEvents(screen, dd, label);
            return dd;
        }

        // same open/close behaviour as the game's other dropdowns (gamepad friendly)
        static void WireDropdownEvents(object screen, Dropdown dd, string label)
        {
            MethodInfo returnToMenu = FindMethod(screen.GetType(), "ReturnToMenu");
            Action cancel = null;
            cancel = delegate
            {
                try
                {
                    var mi = R.Get<IMenuInputController>(screen, "_menuInputController");
                    if (returnToMenu != null) mi.OnCancel = (Action)Delegate.Combine(mi.OnCancel, Delegate.CreateDelegate(typeof(Action), screen, returnToMenu));
                    mi.OnCancel = (Action)Delegate.Remove(mi.OnCancel, cancel);
                    dd.Hide();
                    mi.CurrentSelectable = dd;
                    R.Set(screen, "_dropDownOpen", false);
                }
                catch (Exception e) { Log.Exception("close " + label + " list", e); }
            };
            try { R.Call(screen, "SetupDropdownEventTriggers", dd, cancel); } catch (Exception e) { Log.Exception(label + " dropdown events", e); }
        }

        static void AddRefreshRate(object screen, OptionsScreenData data)
        {
            _resDropdown = data.ResolutionDropdown;
            _rateDropdown = CloneDropdownRow(screen, data, "Refresh Rate", RowOf(data.ResolutionDropdown.transform));
            PopulateRates(_savedRate);
            _resDropdown.onValueChanged.AddListener(i => { if (!_populating) { PopulateRates(SelectedRate()); MarkDisplay(); } });
            _rateDropdown.onValueChanged.AddListener(i => MarkDisplay());
            Splice(data.ResolutionDropdown, new List<Selectable> { _rateDropdown });
        }

        static void AddWindowMode(object screen, OptionsScreenData data)
        {
            Selectable after = _rateDropdown != null ? (Selectable)_rateDropdown : data.ResolutionDropdown;
            _modeDropdown = CloneDropdownRow(screen, data, "Window Mode", RowOf(after.transform));
            _populating = true;
            try
            {
                _modeDropdown.ClearOptions();
                _modeDropdown.AddOptions(Display.ModeNames.Select(n => new Dropdown.OptionData(n)).ToList());
                _modeDropdown.value = (int)Display.Mode;
                _modeDropdown.RefreshShownValue();
            }
            finally { _populating = false; }
            _modeDropdown.onValueChanged.AddListener(i => MarkDisplay());
            Splice(after, new List<Selectable> { _modeDropdown });
            Pending.Register("display", 0, RevertDisplay);
        }

        static void AddFrameRateLimit(object screen, OptionsScreenData data)
        {
            Selectable after = data.VSyncToggle != null ? (Selectable)data.VSyncToggle : _modeDropdown;
            _fpsDropdown = CloneDropdownRow(screen, data, "Frame Rate Limit", RowOf(after.transform));
            _fpsChoice = Mathf.Max(0, Config.FrameRateLimit);
            PopulateFps(_fpsChoice);
            _fpsDropdown.onValueChanged.AddListener(i =>
            {
                if (_populating || i < 0 || i >= _fps.Count) return;
                if (_fps[i] == CustomEntry) BeginTyping();
                else MarkFps(_fps[i]);
            });
            Splice(after, new List<Selectable> { _fpsDropdown });
            Pending.Register("fps", 0, () => { _fpsChoice = Mathf.Max(0, Config.FrameRateLimit); PopulateFps(_fpsChoice); });
        }

        static void PopulateRates(int preferred)
        {
            if (_rateDropdown == null || _resDropdown == null) return;
            bool was = _populating;
            _populating = true;
            try
            {
                HashSet<int> set = new HashSet<int>();
                KeyValuePair<int, int> size;
                if (SelectedSize(out size))
                    foreach (Resolution r in _all) if (r.width == size.Key && r.height == size.Value && r.refreshRate > 0) set.Add(r.refreshRate);
                if (set.Count == 0)
                {
                    int desktop = Screen.currentResolution.refreshRate;
                    set.Add(desktop > 0 ? desktop : 60);
                }
                _rates.Clear();
                _rates.AddRange(set.OrderByDescending(r => r));
                _rateDropdown.ClearOptions();
                _rateDropdown.AddOptions(_rates.Select(r => new Dropdown.OptionData(r + " Hz")).ToList());
                // the saved rate if this size has it, otherwise the closest one
                int idx = 0;
                for (int i = 1; i < _rates.Count; i++)
                    if (Mathf.Abs(_rates[i] - preferred) < Mathf.Abs(_rates[idx] - preferred)) idx = i;
                _rateDropdown.value = idx;
                _rateDropdown.RefreshShownValue();
            }
            finally { _populating = was; }
        }

        static int SelectedRate()
        {
            if (_rateDropdown == null || _rates.Count == 0) return _savedRate;
            return _rates[Mathf.Clamp(_rateDropdown.value, 0, _rates.Count - 1)];
        }

        static void PopulateFps(int current)
        {
            if (_fpsDropdown == null) return;
            bool was = _populating;
            _populating = true;
            try
            {
                HashSet<int> set = new HashSet<int>(FpsPresets);
                int desktop = Screen.currentResolution.refreshRate;
                if (desktop >= 30) set.Add(desktop);
                if (current > 0) set.Add(current);
                if (Config.FrameRateLimit > 0) set.Add(Config.FrameRateLimit);
                _fps.Clear();
                _fps.AddRange(set.Where(v => v > 0).OrderBy(v => v));
                _fps.Add(Unlimited);
                _fps.Add(CustomEntry);
                _fpsDropdown.ClearOptions();
                _fpsDropdown.AddOptions(_fps.Select(v => new Dropdown.OptionData(FpsLabel(v))).ToList());
                int idx = _fps.IndexOf(current > 0 ? current : Unlimited);
                _fpsDropdown.value = Mathf.Max(0, idx);
                _fpsDropdown.RefreshShownValue();
            }
            finally { _populating = was; }
        }

        // ---------------- "Custom...": type any frame rate limit ----------------
        static IMenuInputController OptionsInput()
        {
            try { return _screen == null ? null : R.Get<IMenuInputController>(_screen, "_menuInputController"); } catch { return null; }
        }

        static void BeginTyping()
        {
            if (_typing) return;
            _typing = true;
            _typed = "";
            _typingStarted = Time.unscaledTime;
            IMenuInputController mi = OptionsInput();
            if (mi != null) mi.DisableInput();
            EventSystem es = EventSystem.current;
            if (es != null) { _savedNav = es.sendNavigationEvents; es.sendNavigationEvents = false; }
            ShowTyping();
        }

        static void EndTyping(bool commit)
        {
            if (!_typing) return;
            _typing = false;
            int v;
            if (commit && int.TryParse(_typed, out v) && v > 0) _fpsChoice = Mathf.Clamp(v, 10, 1000);
            PopulateFps(_fpsChoice);
            MarkFps(_fpsChoice);
            IMenuInputController mi = OptionsInput();
            if (mi != null) { mi.EnableInput(); if (_fpsDropdown) mi.CurrentSelectable = _fpsDropdown; }
            EventSystem es = EventSystem.current;
            if (es != null) es.sendNavigationEvents = _savedNav;
        }

        static void ShowTyping()
        {
            if (_fpsDropdown == null || _fpsDropdown.captionText == null) return;
            bool caret = ((int)(Time.unscaledTime * 2f)) % 2 == 0;
            _fpsDropdown.captionText.text = "Type: " + _typed + (caret ? "_" : " ") + " FPS  (Enter)";
        }

        public static void Tick()
        {
            try { DropdownLists.Tick(); } catch (Exception e) { Log.Exception("dropdown scrolling", e); }
            try { OptionsTabs.Tick(); } catch (Exception e) { Log.Exception("help tab", e); }
            try { Pending.Tick(); } catch (Exception e) { Log.Exception("options apply", e); }
            try { TickMusicRow(); } catch (Exception e) { Log.Exception("Included Music row", e); }
            try { TickPlayLabel(); } catch (Exception e) { Log.Exception("Play My Music count", e); }
            try { MenuSliders.Tick(ShownInput()); } catch (Exception e) { Log.Exception("menu sliders", e); }
            if (ReferenceEquals(_fpsDropdown, null)) return;
            if (!_fpsDropdown) { _fpsDropdown = null; _rateDropdown = null; _modeDropdown = null; _typing = false; return; }
            if (!_typing) return;
            foreach (char ch in Input.inputString)
            {
                if (ch == '\b') { if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1); }
                else if (ch == '\n' || ch == '\r') { EndTyping(true); return; }
                else if (char.IsDigit(ch) && _typed.Length < 4) _typed += ch;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { EndTyping(false); return; }
            if (Time.unscaledTime - _typingStarted > 0.3f)
            {
                InControl.InputDevice dev = InControl.InputManager.ActiveDevice;
                if (dev != null && dev.Action2.WasPressed) { EndTyping(false); return; }
                if (dev != null && dev.Action1.WasPressed) { EndTyping(_typed.Length > 0); return; }
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) { EndTyping(_typed.Length > 0); return; }
            }
            ShowTyping();
        }

        public static bool Typing { get { return _typing; } }
        /// <summary>The Options screen on show (for the self-test).</summary>
        public static object CurrentScreen { get { return _screen; } }
        public static OptionsScreenData CurrentData { get { return _data; } }

        /// <summary>APPLY pressed: the post-processing effects follow the Video tab straight away (the game's three too).</summary>
        public static void AfterApply()
        {
            try
            {
                VideoSettingsLoader loader = VideoLoader();
                if (loader != null) PostFx.UseSettings(loader.CachedSettings);
                PostFx.Changed();
                RenderScale.Refresh();
            }
            catch (Exception e) { Log.Exception("apply effects", e); }
        }
        public static void CancelTyping() { if (_typing) EndTyping(false); }

        /// <summary>DEFAULTS: the game has reset its own settings on the current tab; reset this mod's settings on that tab too.</summary>
        public static void AfterRestoreDefaults(object screen)
        {
            if (screen != _screen) return;
            int tab = 0;
            try { tab = Convert.ToInt32(R.Get<object>(screen, "_currentTab")); } catch { }
            switch (tab)
            {
                case 0:
                    Config.ColorGrading = true; Config.Vignette = true; Config.Smaa = 0; Config.Fxaa = 0; Config.RenderScale = 100; Config.TaaSharpness = DefaultSharpness;
                    PostFx.Changed();
                    break;
                case 2: Config.MyMusicVolume = 0.8f; Config.PlayMyMusic = true; Config.ShowSongNames = true; Config.ShuffleMusic = true; break;
                case 3: Config.FieldOfView = 60f; Config.SkipTitleScreen = false; Config.StillMenuCamera = false; Config.SmoothMotion = true; Config.FreeLook = true; StartupLogo.Sync("DEFAULTS"); break;
            }
            Config.Save();
            Pending.RevertTab(tab);
            Log.Info("Options: defaults restored on tab " + tab);
        }

        static MethodInfo FindMethod(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (m != null) return m;
            }
            return null;
        }

        // keep controller navigation working if the screen uses explicit up/down links
        static void Splice(Selectable original, List<Selectable> added)
        {
            if (original == null || added.Count == 0) return;
            Navigation nav = original.navigation;
            if (nav.mode != Navigation.Mode.Explicit)
            {
                foreach (Selectable s in added) { Navigation n = s.navigation; n.mode = Navigation.Mode.Automatic; s.navigation = n; }
                return;
            }
            Selectable below = nav.selectOnDown;
            Selectable prev = original;
            foreach (Selectable s in added)
            {
                Navigation pn = prev.navigation; pn.selectOnDown = s; prev.navigation = pn;
                Navigation sn = s.navigation; sn.mode = Navigation.Mode.Explicit; sn.selectOnUp = prev; sn.selectOnDown = below;
                sn.selectOnLeft = null; sn.selectOnRight = null; s.navigation = sn;
                prev = s;
            }
            if (below != null)
            {
                Navigation bn = below.navigation;
                if (bn.mode == Navigation.Mode.Explicit && bn.selectOnUp == original) { bn.selectOnUp = prev; below.navigation = bn; }
            }
        }
    }

    /// <summary>Changes on the options page wait here until APPLY is pressed (or the page is left, which drops them).</summary>
    public static class Pending
    {
        class Change { public int Tab; public Action Apply; }
        static readonly Dictionary<string, Change> _changes = new Dictionary<string, Change>();
        static readonly Dictionary<string, KeyValuePair<int, Action>> _reverts = new Dictionary<string, KeyValuePair<int, Action>>();
        static readonly List<string> Order = new List<string> { "vsync", "texture", "aa", "shadows", "ao", "bloom", "colorgrading", "vignette", "taasharp", "msaa", "fps" };
        static object _screen;
        static Button _apply;
        static CanvasGroup _applyGroup;
        public static bool Reverting;
        static bool _lastState = true, _applying;

        public static int Count { get { return _changes.Count; } }

        public static void Begin(object screen, OptionsScreenData data)
        {
            _screen = screen;
            _changes.Clear();
            _reverts.Clear();
            _apply = null;
            _lastState = true;
        }

        public static void Clear() { _changes.Clear(); Refresh(); }

        /// <summary>How to put a control back to the applied value (used when changes are dropped).</summary>
        public static void Register(string key, int tab, Action revert) { _reverts[key] = new KeyValuePair<int, Action>(tab, revert); }

        public static void Mark(string key, int tab, bool differs, Action apply, Action revert)
        {
            if (Reverting || _applying) return;
            if (revert != null) Register(key, tab, revert);
            if (differs) _changes[key] = new Change { Tab = tab, Apply = apply };
            else _changes.Remove(key);
            Refresh();
        }

        public static void BindToggle(Toggle t, string key, int tab, Func<bool> applied, Action<bool> apply)
        {
            Register(key, tab, () => t.isOn = applied());
            t.onValueChanged.AddListener(v => { if (!Reverting) Mark(key, tab, v != applied(), () => apply(v), null); });
        }

        public static void BindDropdown(Dropdown d, string key, int tab, Func<int> applied, Action<int> apply)
        {
            Register(key, tab, () => { d.value = applied(); d.RefreshShownValue(); });
            d.onValueChanged.AddListener(v => { if (!Reverting) Mark(key, tab, v != applied(), () => apply(v), null); });
        }

        public static void BindSlider(Slider s, string key, int tab, Func<float> applied, Action<float> apply)
        {
            Register(key, tab, () => s.value = applied());
            s.onValueChanged.AddListener(v => { if (!Reverting) Mark(key, tab, Mathf.Abs(v - applied()) > 0.001f, () => apply(v), null); });
        }

        /// <summary>The game's own controls wrote straight into its settings (and applied them). Now they wait for APPLY.</summary>
        public static void WireGameControls(object screen, OptionsScreenData data)
        {
            VideoSettingsLoader video = R.Get<VideoSettingsLoader>(screen, "_videoSettingsLoader");
            Data.Settings.Audio.AudioSettingsLoader audio = R.Get<Data.Settings.Audio.AudioSettingsLoader>(screen, "_audioSettingsLoader");
            Data.Settings.Controls.ControlsSettingsLoader controls = R.Get<Data.Settings.Controls.ControlsSettingsLoader>(screen, "_controlSettingsLoader");
            Data.Settings.Audio.GeneralSettingsLoader general = R.Get<Data.Settings.Audio.GeneralSettingsLoader>(screen, "_generalSettingsLoader");

            data.TextureQualityDropdown.onValueChanged.RemoveAllListeners();
            BindDropdown(data.TextureQualityDropdown, "texture", 0, () => video.CachedSettings.TextureQuality, v => video.CachedSettings.TextureQuality = v);
            data.AntialiasingDropdown.onValueChanged.RemoveAllListeners();   // 1.9.14: the FXAA row (OptionsExtras.AddAntiAliasing)
            data.ShadowQualityDropdown.onValueChanged.RemoveAllListeners();
            BindDropdown(data.ShadowQualityDropdown, "shadows", 0, () => video.CachedSettings.ShadowsQuality, v => video.CachedSettings.ShadowsQuality = v);
            data.VSyncToggle.onValueChanged.RemoveAllListeners();
            BindToggle(data.VSyncToggle, "vsync", 0, () => video.CachedSettings.VSync, v => video.CachedSettings.VSync = v);
            data.AmbientOcclusionToggle.onValueChanged.RemoveAllListeners();
            BindToggle(data.AmbientOcclusionToggle, "ao", 0, () => video.CachedSettings.AmbientOcclusion, v => video.CachedSettings.AmbientOcclusion = v);
            data.BloomToggle.onValueChanged.RemoveAllListeners();
            BindToggle(data.BloomToggle, "bloom", 0, () => video.CachedSettings.Bloom, v => video.CachedSettings.Bloom = v);
            data.MusicSlider.onValueChanged.RemoveAllListeners();
            BindSlider(data.MusicSlider, "music", 2, () => audio.CachedSettings.MusicVolume, v => audio.CachedSettings.MusicVolume = v);
            data.SfxSlider.onValueChanged.RemoveAllListeners();
            BindSlider(data.SfxSlider, "sfx", 2, () => audio.CachedSettings.SfxVolume, v => audio.CachedSettings.SfxVolume = v);
            data.RightStickCameraToggle.onValueChanged.RemoveAllListeners();
            BindToggle(data.RightStickCameraToggle, "rightstick", 3, () => controls.CachedSettings.RightStickCamera, v => controls.CachedSettings.RightStickCamera = v);
            data.ShowPersonalOutlineToggle.onValueChanged.RemoveAllListeners();
            BindToggle(data.ShowPersonalOutlineToggle, "outline", 3, () => general.CachedSettings.ShowPersonalOutline, v => general.CachedSettings.ShowPersonalOutline = v);
        }

        /// <summary>APPLY, a copy of the DEFAULTS button next to it at the bottom of the page.</summary>
        public static void AddApplyButton(OptionsScreenData data)
        {
            Button defaults = data.DefaultsButton;
            GameObject go = UnityEngine.Object.Instantiate(defaults.gameObject, defaults.transform.parent, false);
            go.name = "DSR_ApplyButton";
            go.SetActive(true);
            go.transform.SetSiblingIndex(defaults.transform.GetSiblingIndex() + 1);
            _apply = go.GetComponent<Button>();
            for (int i = 0; i < _apply.onClick.GetPersistentEventCount(); i++) _apply.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            _apply.onClick.RemoveAllListeners();
            _apply.onClick.AddListener(ApplyAll);
            Navigation nav = _apply.navigation; nav.mode = Navigation.Mode.None; _apply.navigation = nav;
            foreach (Text t in go.GetComponentsInChildren<Text>(true)) t.text = "APPLY";
            // its button prompt: Y (switched to the keyboard / PlayStation / Switch picture like every other prompt)
            Sprite[] loaded = Resources.FindObjectsOfTypeAll<Sprite>();
            Sprite y = loaded.FirstOrDefault(s => s != null && s.name == "UI_XboxButton_Y") ?? loaded.FirstOrDefault(s => s != null && s.name == "TouchButton_Y");
            foreach (Image img in go.GetComponentsInChildren<Image>(true))
                if (img.gameObject != go && img.sprite != null && img.sprite.name != null && (img.sprite.name.Contains("Button_X") || img.sprite.name.EndsWith("_x")))
                {
                    if (y != null) img.sprite = y;
                    else img.enabled = false;     // better no prompt than the wrong one
                }
            _applyGroup = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            _lastState = true;
            Refresh();
        }

        static void Refresh()
        {
            if (_apply == null) return;
            bool on = _changes.Count > 0;
            if (on == _lastState && _apply.interactable == on) return;
            _lastState = on;
            _apply.interactable = on;
            if (_applyGroup != null) { _applyGroup.alpha = on ? 1f : 0.4f; _applyGroup.blocksRaycasts = on; }
        }

        public static void ApplyAll()
        {
            if (_changes.Count == 0 || _applying) return;
            // snapshot first: applying a setting makes the game push values back into the controls
            List<KeyValuePair<string, Action>> todo = _changes
                .OrderBy(c => { int i = Order.IndexOf(c.Key); return i < 0 ? 50 : (c.Key == "display" ? 100 : i); })
                .Select(c => new KeyValuePair<string, Action>(c.Key, c.Value.Apply)).ToList();
            _applying = true;
            Display.Suspend = true;      // the screen is changed once, at the end, not for every video setting written
            try
            {
                foreach (KeyValuePair<string, Action> c in todo)
                {
                    try { c.Value(); } catch (Exception e) { Log.Exception("apply " + c.Key, e); }
                }
            }
            finally { Display.Suspend = false; _applying = false; }
            Config.Save();
            OptionsExtras.AfterApply();
            _changes.Clear();
            Refresh();
            Log.Info("Options applied: " + string.Join(", ", todo.Select(c => c.Key).ToArray()));
            try { DarkTonic.MasterAudio.MasterAudio.PlaySoundAndForget("SFX_UI_Menu_Confirm", 1f, null, 0f, null); } catch { }
        }

        /// <summary>Leaving the page drops changes that were not applied (the controls go back to what is applied).</summary>
        public static void RevertAll()
        {
            if (_changes.Count == 0) return;
            List<string> keys = _changes.Keys.ToList();
            Revert(keys);
            Log.Info("Options: dropped changes that were not applied (" + string.Join(", ", keys.ToArray()) + ")");
        }

        public static void RevertTab(int tab)
        {
            Revert(_reverts.Where(r => r.Value.Key == tab).Select(r => r.Key).ToList());
        }

        static void Revert(List<string> keys)
        {
            Reverting = true;
            try
            {
                foreach (string k in keys)
                {
                    KeyValuePair<int, Action> r;
                    if (_reverts.TryGetValue(k, out r) && r.Value != null) { try { r.Value(); } catch (Exception e) { Log.Exception("revert " + k, e); } }
                    _changes.Remove(k);
                }
            }
            finally { Reverting = false; }
            Refresh();
        }

        public static void OnHidden(object screen)
        {
            if (screen != _screen) return;
            OptionsExtras.CancelTyping();
            RevertAll();
        }

        public static void Tick()
        {
            if (_apply == null) return;
            if (!_apply) { _apply = null; _screen = null; _changes.Clear(); return; }
            Refresh();
            // Y on a controller (Y key on the keyboard) applies, like the prompt on the button shows
            if (_changes.Count > 0 && _apply.gameObject.activeInHierarchy && !OptionsExtras.Typing && Prompts.MenuActions != null && Prompts.MenuActions.Y.WasPressed)
                ApplyAll();
        }
    }

    /// <summary>Open dropdown lists (any screen): the mouse wheel scrolls them, and the highlighted entry stays in view
    /// when moving through a long list with a controller or the keyboard.</summary>
    public static class DropdownLists
    {
        const float ItemsPerNotch = 2f;
        static ScrollRect _open;
        static GameObject _lastSel;
        static Vector3 _lastMouse;
        static float _lastWheel = -10f, _lastMouseMove = -10f;

        public static void Tick()
        {
            float wheel = Input.mouseScrollDelta.y;
            Vector3 mouse = Input.mousePosition;
            if ((mouse - _lastMouse).sqrMagnitude > 1f) { _lastMouse = mouse; _lastMouseMove = Time.unscaledTime; }
            EventSystem es = EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            bool selChanged = sel != _lastSel;
            _lastSel = sel;
            bool wheeled = Mathf.Abs(wheel) > 0.001f;
            if (!wheeled && !selChanged) return;
            ScrollRect sr = OpenList(sel);
            if (sr == null) return;
            if (wheeled)
            {
                _lastWheel = Time.unscaledTime;
                Scroll(sr, wheel);
            }
            else if (sel != null && Time.unscaledTime - _lastWheel > 0.35f && Time.unscaledTime - _lastMouseMove > 0.2f && !Input.GetMouseButton(0))
                KeepVisible(sr, sel.transform);
        }

        static float _lastSearch = -10f;

        static ScrollRect OpenList(GameObject sel)
        {
            if (_open != null && _open && _open.gameObject.activeInHierarchy) return _open;
            _open = null;
            // usually the selection is the dropdown itself or an entry of its open list
            if (sel != null)
            {
                Dropdown dd = sel.GetComponent<Dropdown>();
                Transform list = dd != null ? dd.transform.Find("Dropdown List") : null;
                ScrollRect sr = list != null ? list.GetComponent<ScrollRect>() : sel.GetComponentInParent<ScrollRect>();
                if (IsOpenList(sr)) return _open = sr;
            }
            // otherwise look around, but not every frame (the wheel can be used in matches too)
            if (Time.unscaledTime - _lastSearch < 0.5f) return null;
            _lastSearch = Time.unscaledTime;
            foreach (ScrollRect sr in UnityEngine.Object.FindObjectsOfType<ScrollRect>())
                if (IsOpenList(sr)) return _open = sr;
            return null;
        }

        static bool IsOpenList(ScrollRect sr)
        {
            return sr != null && sr.name == "Dropdown List" && sr.content != null && sr.gameObject.activeInHierarchy && sr.GetComponentInParent<Dropdown>() != null;
        }

        static float ItemHeight(RectTransform content)
        {
            for (int i = 0; i < content.childCount; i++)
            {
                RectTransform c = content.GetChild(i) as RectTransform;
                if (c != null && c.gameObject.activeSelf && c.rect.height > 1f) return c.rect.height;
            }
            return 30f;
        }

        static void Scroll(ScrollRect sr, float notches)
        {
            RectTransform content = sr.content;
            RectTransform view = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            float ch = content.rect.height, vh = view.rect.height;
            if (ch <= vh + 1f) return;
            sr.scrollSensitivity = 0f;        // the list's own wheel handling (if any) would double up
            sr.StopMovement();
            float step = notches * ItemsPerNotch * ItemHeight(content) / (ch - vh);
            sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition + step);
        }

        static void KeepVisible(ScrollRect sr, Transform sel)
        {
            RectTransform content = sr.content;
            if (!sel.IsChildOf(content)) return;
            RectTransform view = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            float ch = content.rect.height, vh = view.rect.height;
            if (ch <= vh + 1f) return;
            RectTransform item = sel as RectTransform;
            while (item != null && item.parent != content) item = item.parent as RectTransform;
            if (item == null) return;
            Vector3[] c = new Vector3[4];
            item.GetWorldCorners(c);
            float topEdge = (1f - content.pivot.y) * ch;
            float top = topEdge - content.InverseTransformPoint(c[1]).y;
            float bottom = topEdge - content.InverseTransformPoint(c[0]).y;
            float scroll = (1f - sr.verticalNormalizedPosition) * (ch - vh);
            if (top < scroll) scroll = top;
            else if (bottom > scroll + vh) scroll = bottom - vh;
            else return;
            sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(scroll / (ch - vh));
        }
    }

    /// <summary>A short message at the bottom of the screen (settings hints).</summary>
    public class Hint : MonoBehaviour
    {
        static Hint _inst;
        string _text;
        float _shown;
        GUIStyle _style;
        Texture2D _bg;

        public static void Show(string text)
        {
            try
            {
                if (_inst == null)
                {
                    GameObject go = new GameObject("DSR_Hint");
                    DontDestroyOnLoad(go);
                    _inst = go.AddComponent<Hint>();
                }
                _inst._text = text;
                _inst._shown = Time.realtimeSinceStartup;
            }
            catch (Exception e) { Log.Exception("hint", e); }
        }

        void OnGUI()
        {
            if (_text == null) return;
            float t = Time.realtimeSinceStartup - _shown;
            if (t > 8f) { _text = null; return; }
            float a = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((8f - t) / 1f);
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                _bg = new Texture2D(1, 1);
                _bg.SetPixel(0, 0, new Color(0, 0, 0, 0.75f));
                _bg.Apply();
            }
            float s = Screen.height / 1080f;
            _style.fontSize = Mathf.RoundToInt(24 * s);
            float w = Mathf.Min(Screen.width * 0.9f, 1100 * s), h = 96 * s;
            Rect r = new Rect((Screen.width - w) / 2, Screen.height - h - 60 * s, w, h);
            Color old = GUI.color;
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(r, _bg);
            _style.normal.textColor = new Color(1, 1, 1, a);
            GUI.Label(new Rect(r.x + 16 * s, r.y, r.width - 32 * s, r.height), _text, _style);
            GUI.color = old;
        }
    }
}
