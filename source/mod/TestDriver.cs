// Decksplash Revived - online self-test. Off unless the game is started with  -dsrtest host|join|join2 <folder> [scenario]
// ("Test Online Play.bat" starts the small windows on one PC). Scenario "basic" (two copies): host and join through the
// real menus, play a match, run a vote to kick, come back to the main menu. Scenarios "crash", "leave" and "cut" (three
// copies): two players join, and mid-match the host's game is killed / leaves / loses its network; the two players must
// move the match to a new host and play on. Every step goes to <folder>\<role>.txt.
// In this mode nothing is saved to DeckSplashRevival.ini and each copy gets its own test name and player id.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _parsed;
        static string _role, _dir;
        static int _step, _fails;
        static float _stepAt, _start = -1f;
        static bool _playing, _init, _done;
        static string _lastSaid, _errorTitle, _errorText;
        static string _hostIp;
        static int _hostPort;
        static string _code;
        static LanQuery _query;
        static string _scenario = "basic";
        static bool _migrationSeen;
        static float _migrationStart, _lastNetTime = -1f;
        static double _lastPhotonTime;
        static int _clockJumps;
        static int _errorsAfterMove;
        static string _firstError;

        /// <summary>Errors and exceptions the game logs once the match is moving to a new host (none are expected).</summary>
        static void OnLog(string message, string stack, LogType type)
        {
            if (!_migrationSeen || _done) return;
            bool error = type == LogType.Exception || type == LogType.Error || (message != null && message.StartsWith("[DSR] Error in"));
            if (!error || message == null) return;
            if (message.StartsWith("Receiving failed")) return;   // (the old host's socket closing)
            if (message == "[Photon] Disconnected") return;       // the game logs every disconnect as an error, leaving included
            _errorsAfterMove++;
            if (_firstError == null)
            {
                string where = stack != null ? stack.Split('\n').FirstOrDefault(x => x.Trim().Length > 0) : null;
                _firstError = message.Length > 160 ? message.Substring(0, 160) : message;
                if (!string.IsNullOrEmpty(where)) _firstError += " at " + where.Trim();
            }
        }

        static void Parse()
        {
            if (_parsed) return;
            _parsed = true;
            try
            {
                string[] a = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(a, "-dsrtest");
                if (i >= 0 && i + 2 < a.Length && (a[i + 1] == "host" || a[i + 1] == "join" || a[i + 1] == "join2"))
                {
                    _role = a[i + 1]; _dir = a[i + 2];
                    if (i + 3 < a.Length && !a[i + 3].StartsWith("-")) _scenario = a[i + 3];
                }
            }
            catch { }
        }

        public static bool Active { get { Parse(); return _role != null; } }
        public static string Role { get { Parse(); return _role; } }

        public static void OnPlayingEnter() { _playing = true; Say("the match is playing (PlayingState)"); }
        public static void OnError(string title, string text) { _errorTitle = title; _errorText = text; }

        static void Say(string s)
        {
            if (s == _lastSaid) return;
            _lastSaid = s;
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            Debug.Log("[DSR] DSRTEST " + _role + ": " + s);
            try { File.AppendAllText(Path.Combine(_dir, _role + ".txt"), line + "\r\n"); } catch { }
        }

        static void Fail(string s) { _fails++; Say("FAIL: " + s); }
        static void Check(bool ok, string s) { if (ok) Say("ok: " + s); else Fail(s); }
        static void Next(string s) { _step++; _stepAt = Time.unscaledTime; Say("step " + _step + ": " + s); }

        static object CallMenu(string name, params object[] args)
        {
            MethodInfo m = typeof(Menu).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).First(x => x.Name == name && x.GetParameters().Length == args.Length);
            return m.Invoke(null, args);
        }
        static object Kind(string name) { return Enum.Parse(typeof(Menu).GetNestedType("PanelKind", BindingFlags.NonPublic), name); }
        static void SetMenu(string field, object value) { typeof(Menu).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, value); }
        static object GetMenu(string field) { return typeof(Menu).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }
        static object GetVote(string field) { return typeof(VoteUi).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null); }
        // ---------------- the Options window (one copy, no network) ----------------
        static readonly string[] TabNames = { "GENERAL", "VIDEO", "AUDIO", "CONTROLS", "CREDITS", "HELP" };
        static int _tab;

        static void OptionsTest()
        {
            object screen = OptionsExtras.CurrentScreen;
            UI.Screens.OptionsScreenData data = OptionsExtras.CurrentData;
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        CameraCensus();
                        CheckMainMenuHelp();
                        Button opt = MainMenuButton("Options");
                        if (opt == null) { Fail("no Options button on the main menu"); Finish(); return; }
                        opt.onClick.Invoke();
                        Next("pressed Options");
                    }
                    break;
                case 1:
                    if (data != null && data && data.gameObject.activeInHierarchy && InStep > 2.5f)
                    {
                        CheckWindow(data);
                        _tab = 0;
                        Next("Options is open; going through the tabs with RB");
                    }
                    else if (InStep > 30f) { Fail("Options didn't open in 30 s"); Finish(); }
                    break;
                case 2:
                    if (InStep < 1f) break;
                    CheckTab(screen, data, _tab);
                    if (OptionsTabs.Order[_tab] == OptionsTabs.General) CheckFov(data);
                    Shot("options " + (_tab + 1) + " " + TabNames[_tab].ToLowerInvariant());
                    _tab++;
                    _stepAt = Time.unscaledTime;
                    if (_tab < TabNames.Length) R.Call(screen, "NextTab");      // RB
                    else Next("all six tabs checked");
                    break;
                case 3:
                    if (InStep < 0.5f) break;
                    R.Call(screen, "NextTab");
                    int afterHelp = OptionsTabs.Current(screen);
                    R.Call(screen, "PreviousTab");
                    int back = OptionsTabs.Current(screen);
                    R.Call(screen, "PreviousTab");
                    int beforeHelp = OptionsTabs.Current(screen);
                    Check(afterHelp == OptionsTabs.General && back == OptionsTabs.Help && beforeHelp == OptionsTabs.Credits,
                          "RB on HELP goes round to GENERAL, LB goes back to HELP, then CREDITS (" + Name(afterHelp) + ", " + Name(back) + ", " + Name(beforeHelp) + ")");
                    OptionsTabs.Show(screen, OptionsTabs.Video);
                    Next("post-processing switches (Video tab)");
                    break;
                case 4:
                    if (InStep < 0.8f) break;
                    TestRunner.Run(Grab(new Rect(0, 0, Screen.width, Screen.height), t => { SavePng(t, "options video tab"); UnityEngine.Object.Destroy(t); }));   // 1.9.24: the rows as shown
                    Next("picture of the Video tab");
                    break;
                case 5:
                    if (InStep < 0.5f) break;
                    CheckEffects(data);
                    R.Get<Action>(data, "OnBack")();
                    Next("closed Options");
                    break;
                case 6:
                    if (MainMenuReady && InStep > 2f) { Next("back at the main menu"); Finish(); }
                    else if (InStep > 30f) { Fail("not back at the main menu"); Finish(); }
                    break;
            }
        }

        static string Name(int tab) { int i = Array.IndexOf(OptionsTabs.Order, tab); return i >= 0 ? TabNames[i] : tab.ToString(); }

        static Button MainMenuButton(string text)
        {
            Component data = GetMenu("_data") as Component;
            if (data == null) return null;
            return data.GetComponentsInChildren<Button>(true).FirstOrDefault(b => { Text t = b.GetComponentInChildren<Text>(true); return t != null && t.text.Trim() == text; });
        }

        static void CheckMainMenuHelp()
        {
            Component data = GetMenu("_data") as Component;
            if (data == null) { Fail("no main menu"); return; }
            string[] shown = data.GetComponentsInChildren<Button>(false).Select(b => b.GetComponentInChildren<Text>(true)).Where(t => t != null && t.text.Trim().Length > 0)
                                 .Select(t => t.text.Trim()).ToArray();
            Button help = MainMenuButton("Help");
            Check(!shown.Contains("Help") && help != null && !help.gameObject.activeSelf, "the main menu has no Help button any more (its buttons: " + string.Join(", ", shown) + ")");
        }

        static void CheckWindow(UI.Screens.OptionsScreenData data)
        {
            RectTransform tabPanel = data.VideoTab.parent as RectTransform;
            RectTransform window = tabPanel.parent as RectTransform;
            Check(Mathf.Abs(window.rect.width - 799f) < 1f, "the Options window is 799 wide (the game's was 679): " + window.rect.width.ToString("0"));
            Transform row = data.GeneralTabHeaderButton.transform.parent;
            string[] heads = Enumerable.Range(0, row.childCount).Select(i => row.GetChild(i)).Where(c => c.gameObject.activeSelf && c.GetComponent<Button>() != null)
                                       .Select(c => c.GetComponentInChildren<Text>(true).text.Trim()).ToArray();
            Check(heads.SequenceEqual(TabNames), "tabs left to right: " + string.Join(", ", heads));
            // the six tab buttons fit in their row, side by side
            RectTransform rrt = (RectTransform)row;
            bool fit = true; float lastRight = float.MinValue;
            foreach (Transform c in rrt)
            {
                if (!c.gameObject.activeSelf || c.GetComponent<Button>() == null) continue;
                Rect r = InSpace((RectTransform)c, rrt);
                if (r.xMin < rrt.rect.xMin - 1f || r.xMax > rrt.rect.xMax + 1f || r.xMin < lastRight - 1f) fit = false;
                lastRight = r.xMax;
            }
            Check(fit, "the tab buttons fit side by side across the window");
            Check(OptionsTabs.Current(OptionsExtras.CurrentScreen) == OptionsTabs.General, "Options opens on GENERAL");
        }

        static RectTransform TabPanel(UI.Screens.OptionsScreenData data, int tab)
        {
            switch (tab)
            {
                case OptionsTabs.Video: return data.VideoTab;
                case OptionsTabs.Controls: return data.ControlsTab;
                case OptionsTabs.Audio: return data.AudioTab;
                case OptionsTabs.General: return data.GeneralTab;
                case OptionsTabs.Credits: return data.CreditsTab;
                default: return OptionsTabs.HelpPanel;
            }
        }

        /// <summary>A rect in another transform's space.</summary>
        static Rect InSpace(RectTransform rt, RectTransform space)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static bool Masked(Transform t, Transform root)
        {
            for (Transform p = t.parent; p != null && p != root; p = p.parent)
                if (p.GetComponent<Mask>() != null || p.GetComponent<RectMask2D>() != null) return true;
            return false;
        }

        /// <summary>The first picture or text on the tab that isn't inside the window, or null.</summary>
        static string Outside(RectTransform tab)
        {
            RectTransform panel = (RectTransform)tab.parent;
            Rect area = panel.rect;
            foreach (Graphic g in tab.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || Masked(g.transform, tab)) continue;
                Rect r = InSpace(g.rectTransform, panel);
                if (r.width < 1f || r.height < 1f) continue;
                if (r.xMin < area.xMin - 1.5f || r.xMax > area.xMax + 1.5f || r.yMin < area.yMin - 1.5f || r.yMax > area.yMax + 1.5f)
                    return g.name + " (" + (g.transform.parent != null ? g.transform.parent.name : "") + ")";
            }
            return null;
        }

        /// <summary>Rows of a list tab that overlap the one above, or are too short to read; null if none.</summary>
        static string RowTrouble(RectTransform tab)
        {
            List<RectTransform> rows = new List<RectTransform>();
            foreach (Transform c in tab) if (c.gameObject.activeSelf && c is RectTransform && c.GetComponentInChildren<Selectable>(true) != null) rows.Add((RectTransform)c);
            RectTransform panel = (RectTransform)tab.parent;
            List<Rect> rs = rows.Select(r => InSpace(r, panel)).OrderByDescending(r => r.yMax).ToList();
            for (int i = 0; i < rs.Count; i++)
            {
                if (rs[i].height < 29.5f) return "a row is only " + rs[i].height.ToString("0") + " high";
                if (i > 0 && rs[i].yMax > rs[i - 1].yMin + 1f) return "two rows overlap";
            }
            return rows.Count == 0 ? "no rows" : null;
        }

        static void CheckTab(object screen, UI.Screens.OptionsScreenData data, int i)
        {
            int tab = OptionsTabs.Order[i];
            Check(OptionsTabs.Current(screen) == tab, "tab " + (i + 1) + " on show: " + Name(OptionsTabs.Current(screen)) + " (expected " + TabNames[i] + ")");
            RectTransform panel = TabPanel(data, tab);
            if (panel == null) { Fail(TabNames[i] + ": no such tab"); return; }
            int shown = new[] { OptionsTabs.Video, OptionsTabs.Controls, OptionsTabs.Audio, OptionsTabs.General, OptionsTabs.Credits, OptionsTabs.Help }
                .Count(t => TabPanel(data, t) != null && TabPanel(data, t).gameObject.activeInHierarchy);
            Check(panel.gameObject.activeInHierarchy && shown == 1, TabNames[i] + ": only its own page is on show");
            string outside = Outside(panel);
            Check(outside == null, TabNames[i] + ": everything on it is inside the window" + (outside != null ? " - not: " + outside : ""));
            if (tab == OptionsTabs.Video || tab == OptionsTabs.Audio || tab == OptionsTabs.General)
            {
                string trouble = RowTrouble(panel);
                Check(trouble == null, TabNames[i] + ": " + (trouble ?? "its rows are all full height and don't overlap") + " (" + panel.Cast<Transform>().Count(c => c.gameObject.activeSelf) + " rows)");
            }
            if (tab == OptionsTabs.Video)
            {
                string[] labels = panel.GetComponentsInChildren<Text>(false).Where(t => t.GetComponentInParent<Dropdown>() == null).Select(t => t.text.Trim()).ToArray();
                Say("Video rows: " + string.Join(" | ", labels));
            }
            if (tab == OptionsTabs.Controls)
            {
                Transform bar = data.ControlsTab.Find("HeadersBackground");
                RectTransform entry = data.ControlsEntryParent.Cast<Transform>().Where(c => c.gameObject.activeSelf).Select(c => (RectTransform)c).FirstOrDefault();
                if (bar != null && entry != null)
                {
                    float dx = InSpace((RectTransform)bar, (RectTransform)data.ControlsTab).center.x - InSpace(entry, (RectTransform)data.ControlsTab).center.x;
                    Check(Mathf.Abs(dx) < 6f, "CONTROLS: the key list sits under its column headings (" + dx.ToString("0") + " px apart)");
                }
            }
            if (tab == OptionsTabs.Audio)
            {
                Button mb = OptionsExtras.MusicButton;
                Text mt = OptionsExtras.MusicButtonText;
                bool installed = MusicPack.Installed;
                Check(mb != null && mb.gameObject.activeInHierarchy && mt != null && mt.text == (installed ? "Installed" : "Download") && mb.interactable == !installed,
                      "AUDIO: Included Music is under Shuffle Songs and says \"" + (mt != null ? mt.text : "?") + "\" (" + MusicPack.Missing(MusicPack.Folder, MusicPack.SongFiles, false).Count
                      + " of " + MusicPack.SongFiles.Count + " included songs missing from the Music folder" + (installed ? "; greyed out" : "") + ")");
            }
            if (tab == OptionsTabs.Credits)
            {
                Text credits = data.CreditScrollRect != null && data.CreditScrollRect.content != null ? data.CreditScrollRect.content.GetComponent<Text>() : null;
                string t = credits != null ? credits.text : "";
                Check(t.Contains("Melodic In Fusion") && t.Contains(ModCredits.Source) && t.Contains(ModCredits.LicenseUrl) && ModCredits.HomeRecordings.Concat(ModCredits.StartSomewhere).All(x => t.Contains(x)),
                      "CREDITS: the music is credited at the end (Melodic In Fusion, the 13 songs, the source and CC BY 4.0)");
            }
            if (tab == OptionsTabs.Help)
            {
                Check(OptionsTabs.Picture != null && OptionsTabs.Picture.sprite != null, "HELP: the page's picture is shown (" + (OptionsTabs.Picture != null && OptionsTabs.Picture.sprite != null ? OptionsTabs.Picture.sprite.name : "none") + ")");
                Check(OptionsTabs.StepTitle != null && OptionsTabs.StepTitle.text.Length > 0 && OptionsTabs.StepMessage.text.Length > 20, "HELP: page title \"" + (OptionsTabs.StepTitle != null ? OptionsTabs.StepTitle.text : "") + "\" and its text");
                string counter = OptionsTabs.Counter != null ? OptionsTabs.Counter.text : "";
                OptionsTabs.Turn(1);
                string turned = OptionsTabs.Counter.text;
                OptionsTabs.Turn(-1);
                Check(counter.StartsWith("1/") && turned.StartsWith("2/") && OptionsTabs.Counter.text == counter, "HELP: NEXT / PREVIOUS turn the pages (" + counter + " -> " + turned + " -> " + OptionsTabs.Counter.text + ")");
                int longest = HelpFits();
                Check(longest < 0, "HELP: every page's text fits its box" + (longest >= 0 ? " - page " + (longest + 1) + " doesn't" : ""));
            }
        }

        /// <summary>Shows every Help page and returns the first whose text doesn't fit (or -1).</summary>
        static int HelpFits()
        {
            int start = OptionsTabs.PageIndex, bad = -1, smallest = 99, n = 0;
            string first = OptionsTabs.Counter.text;
            int.TryParse(first.Substring(first.IndexOf('/') + 1), out n);
            for (int k = 0; k < n; k++)
            {
                Text t = OptionsTabs.StepMessage;
                Canvas.ForceUpdateCanvases();
                Vector2 size = t.rectTransform.rect.size;
                TextGenerationSettings set = t.GetGenerationSettings(size);
                TextGenerator gen = new TextGenerator();
                gen.Populate(t.text, set);
                int used = gen.fontSizeUsedForBestFit > 0 ? gen.fontSizeUsedForBestFit : t.fontSize;
                smallest = Mathf.Min(smallest, used);
                set.resizeTextForBestFit = false; set.fontSize = used; set.verticalOverflow = VerticalWrapMode.Overflow;
                float need = gen.GetPreferredHeight(t.text, set) / Mathf.Max(0.01f, t.pixelsPerUnit);
                if (bad < 0 && need > size.y + 1f) bad = OptionsTabs.PageIndex;
                OptionsTabs.Turn(1);
            }
            while (OptionsTabs.PageIndex != start) OptionsTabs.Turn(1);
            Say("HELP: " + n + " pages; the smallest text size any page needed is " + smallest + " (17 is the most)");
            return bad;
        }

        static void CheckEffects(UI.Screens.OptionsScreenData data)
        {
            string[] labels = data.VideoTab.GetComponentsInChildren<Text>(false).Where(t => t.GetComponentInParent<Dropdown>() == null).Select(t => t.text.Trim()).ToArray();
            Check(labels.Contains("TAA Anti-Aliasing") && labels.Any(l => l.StartsWith("TAA Sharpness")) && labels.Contains("FXAA Anti-Aliasing") && labels.Any(l => l.StartsWith("SMAA Anti-Aliasing"))
                  && labels.Any(l => l.StartsWith("Render Scale")) && !labels.Any(l => l.StartsWith("MSAA")),
                  "Video has TAA, TAA Sharpness, FXAA, SMAA and Render Scale rows (no MSAA)");
            Check(labels.Contains("Color Grading") && labels.Contains("Vignette") && labels.Contains("Bloom") && labels.Any(l => l.StartsWith("Ambient Occlusion")),
                  "Video has Ambient Occlusion, Bloom, Color Grading and Vignette");
            Check(!labels.Contains("Depth of Field") && !labels.Contains("Chromatic Aberration") && !labels.Contains("Anti Aliasing"), "no Depth of Field / Chromatic Aberration, and the game's one Anti Aliasing list is now the rows above");
            Toggle taa = OptionsExtras.TaaToggle; Slider sharp = OptionsExtras.SharpnessSlider, scale = OptionsExtras.RenderScaleSlider; Dropdown fxaa = OptionsExtras.FxaaDropdown, smaa = OptionsExtras.SmaaDropdown;
            if (taa == null || sharp == null || fxaa == null || smaa == null || scale == null) { Fail("anti-aliasing rows not found"); return; }
            Check(fxaa.options.Select(o => o.text).SequenceEqual(OptionsExtras.FxaaNames) && smaa.options.Select(o => o.text).SequenceEqual(Smaa.Names)
                  && Mathf.RoundToInt(scale.minValue) * RenderScale.Step == 100 && Mathf.RoundToInt(scale.maxValue) * RenderScale.Step == 200,
                  "FXAA offers " + string.Join(", ", fxaa.options.Select(o => o.text).ToArray()) + "; SMAA offers " + string.Join(", ", smaa.options.Select(o => o.text).ToArray())
                  + "; Render Scale goes " + (scale.minValue * RenderScale.Step) + "% - " + (scale.maxValue * RenderScale.Step) + "%");
            Check(Smaa.Available, "SMAA can run here (" + (Smaa.Available ? Smaa.Status : Smaa.Unavailable) + ")");
            var video = R.Get<Data.Settings.Video.VideoSettingsLoader>(OptionsExtras.CurrentScreen, "_videoSettingsLoader");
            int aa0 = video.CachedSettings.AntiAliasing;
            int fx0 = Config.Fxaa;
            Check(taa.isOn == (aa0 == PostFx.Taa) && fxaa.value == OptionsExtras.FxaaShown(aa0, fx0), "the rows show the saved anti-aliasing (" + (aa0 == 6 ? "TAA" : aa0 == 0 ? "off" : "FXAA " + OptionsExtras.FxaaNames[aa0]) + ")");
            // 1.9.24: TAA, FXAA and SMAA go together
            taa.isOn = true;
            fxaa.value = 3;
            smaa.value = 2;
            bool a1 = taa.isOn && fxaa.value == 3 && smaa.value == 2 && sharp.interactable;
            taa.isOn = false;
            bool a2 = fxaa.value == 3 && smaa.value == 2 && !sharp.interactable;
            taa.isOn = true;
            fxaa.value = 0;
            bool a3 = taa.isOn && smaa.value == 2;
            Check(a1 && a2 && a3, "TAA, FXAA and SMAA can all be on together, and switching one leaves the others as they are (TAA Sharpness greyed out only with TAA off)");
            Pending.RevertAll();
            Check(taa.isOn == (aa0 == PostFx.Taa) && fxaa.value == OptionsExtras.FxaaShown(aa0, fx0) && smaa.value == Config.Smaa, "leaving without APPLY puts the rows back");
            // apply TAA with sharpness 1.5, then SMAA High and Render Scale 150%, check what the menu camera does, then put everything back
            bool cg, vig, aa, istaa, ao, bloom;
            float sharp0 = Config.TaaSharpness; int smaa0 = Config.Smaa, scale0 = Config.RenderScale;
            taa.isOn = true;
            sharp.value = OptionsExtras.SliderFromSharpness(1.5f);
            Pending.ApplyAll();
            bool probed = PostFx.Probe(out aa, out istaa, out ao, out bloom, out cg, out vig);
            float s1 = PostFx.ProbeSharpen();
            Camera menuCam = Camera.allCameras.FirstOrDefault(c => c.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>() != null);
            Check(video.CachedSettings.AntiAliasing == PostFx.Taa && Mathf.Abs(Config.TaaSharpness - 1.5f) < 0.01f, "APPLY saves TAA and TAA Sharpness 1.5");
            if (probed) Check(aa && istaa && Mathf.Abs(s1 - 1.5f) < 0.01f, "the menu camera now uses TAA with sharpness " + s1.ToString("0.0"));
            fxaa.value = 4;
            smaa.value = 3;
            scale.value = 150 / RenderScale.Step;
            Pending.ApplyAll();
            PostFx.ApplyAll();
            bool probed2 = PostFx.Probe(out aa, out istaa, out ao, out bloom, out cg, out vig);
            Check(Config.Smaa == 3 && Config.Fxaa == 4 && Config.RenderScale == 150 && video.CachedSettings.AntiAliasing == PostFx.Taa && PostFx.FxaaOnTaa == 4,
                  "APPLY saves TAA + FXAA High + SMAA High and Render Scale 150% (FXAA run by the mod on top of the game's TAA)");
            if (probed2) Check(aa && istaa, "with all three on, the menu camera's own anti-aliasing is TAA");
            Check(menuCam != null && menuCam.actualRenderingPath == RenderingPath.DeferredShading,
                  "the menu camera still draws as the game made it (" + (menuCam != null ? menuCam.actualRenderingPath + (menuCam.hdr ? ", HDR" : "") : "none") + ")");
            // back as it was
            smaa.value = smaa0;
            scale.value = scale0 / RenderScale.Step;
            taa.isOn = aa0 == PostFx.Taa;
            fxaa.value = OptionsExtras.FxaaShown(aa0, fx0);
            sharp.value = OptionsExtras.SliderFromSharpness(sharp0);
            Pending.ApplyAll();
            Config.Fxaa = fx0; Config.Save();
            Check(video.CachedSettings.AntiAliasing == aa0 && Mathf.Abs(Config.TaaSharpness - sharp0) < 0.01f && Config.Smaa == smaa0 && Config.RenderScale == scale0,
                  "and back as they were");

            if (!probed) { Say("note: no camera with post-processing on show in the menu, so the effect switches could not be checked against one"); return; }
            var saved = Data.Settings.Video.VideoSettingsLoader.GetSavedSettings();
            PostFx.Probe(out aa, out istaa, out ao, out bloom, out cg, out vig);
            Check(ao == saved.AmbientOcclusion && bloom == saved.Bloom && aa == (saved.AntiAliasing > 0) && (!aa || istaa == (saved.AntiAliasing >= 6)),
                  "the menu camera shows the game's own settings: anti-aliasing " + (aa ? (istaa ? "TAA" : "FXAA") : "off") + ", ambient occlusion " + (ao ? "on" : "off") + ", bloom " + (bloom ? "on" : "off"));
            Toggle cgToggle = ToggleOnRow(data.VideoTab, "Color Grading"), vigToggle = ToggleOnRow(data.VideoTab, "Vignette");
            if (cgToggle == null || vigToggle == null) { Fail("Color Grading / Vignette switches not found"); return; }
            bool cg0 = Config.ColorGrading, vig0 = Config.Vignette;
            cgToggle.isOn = false; vigToggle.isOn = false; Pending.ApplyAll();
            PostFx.Probe(out aa, out istaa, out ao, out bloom, out cg, out vig);
            bool offOk = !cg && !vig;
            cgToggle.isOn = true; vigToggle.isOn = true; Pending.ApplyAll();
            PostFx.Probe(out aa, out istaa, out ao, out bloom, out cg, out vig);
            Check(offOk && cg && vig, "Color Grading and Vignette switch the menu camera's effects off and on again (after APPLY)");
            cgToggle.isOn = cg0; vigToggle.isOn = vig0; Pending.ApplyAll();
            Shot("options video effects");
        }

        /// <summary>Skip Title Screen and the Bossa logo: what the start-up file says now, and whether the running game lets it
        /// be changed (opened for writing and closed again; nothing is written).</summary>
        static void CheckStartupLogo()
        {
            try
            {
                byte[] data = StartupLogo.ReadShared(StartupLogo.FilePath);
                int state = StartupLogo.LogoState(data);
                Check(state >= 0, "the game's start-up file is one this mod installed (the Bossa logo can be switched): the logo " + (state == 1 ? "shows" : state == 0 ? "is skipped" : "?")
                      + " at the next start; Skip Title Screen is " + (Config.SkipTitleScreen ? "on" : "off"));
                bool writable;
                try { using (new FileStream(StartupLogo.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) { } writable = true; }
                catch (Exception) { writable = false; }
                Say("while the game runs its start-up file " + (writable ? "can be changed straight away" : "is in use, so a Skip Title Screen change is made as the game closes"));
            }
            catch (Exception e) { Fail("start-up file: " + e.Message); }
        }

        static void CheckFov(UI.Screens.OptionsScreenData data)
        {
            CheckStartupLogo();
            Slider fov = data.GeneralTab.GetComponentsInChildren<Slider>(true).FirstOrDefault(sl => sl.transform.parent != null && RowName(sl.transform) == "DSR_FieldOfView");
            if (fov == null) { Fail("Field of View slider not found"); return; }
            float v0 = fov.value;
            fov.value = 1f;
            string top = fov.transform.parent.GetComponentsInChildren<Text>(true).Select(t => t.text).FirstOrDefault(t => t.StartsWith("Field of View")) ?? "";
            fov.value = v0;
            Pending.RevertAll();
            Check(top.Contains("120"), "the Field of View slider goes up to 120 (" + top + ")");
        }

        static string RowName(Transform t)
        {
            while (t.parent != null && t.parent.GetComponent<VerticalLayoutGroup>() == null) t = t.parent;
            return t.name;
        }

        /// <summary>Every camera drawing in the main menu and the screen effects on it (the effect inventory, seen in the game).</summary>
        static void CameraCensus()
        {
            string[] effectish = { "PostProcessing", "ImageEffects", "Colorful", "OutlineEffect", "LensDirt", "SSAO", "FXAA", "RetroPixel" };
            List<string> lines = new List<string>();
            bool dofOn = false;
            foreach (Camera cam in Camera.allCameras)
            {
                string[] fx = cam.GetComponents<MonoBehaviour>().Where(m => m != null && m.enabled && effectish.Any(e => (m.GetType().FullName ?? "").Contains(e)))
                                 .Select(m => m.GetType().Name).ToArray();
                if (fx.Any(n => n.Contains("DepthOfField"))) dofOn = true;
                lines.Add(cam.name + (fx.Length > 0 ? " [" + string.Join(", ", fx) + "]" : ""));
            }
            Say("cameras drawing in the main menu: " + string.Join("; ", lines.ToArray()));
            Check(!dofOn, "no depth of field effect is drawing in the main menu (the game's depth of field cameras stay off)");
        }

        static Toggle ToggleOnRow(Transform tab, string label)
        {
            foreach (Transform row in tab)
            {
                Text t = row.GetComponentsInChildren<Text>(true).FirstOrDefault(x => x.text.Trim() == label);
                if (t != null) return row.GetComponentInChildren<Toggle>(true);
            }
            return null;
        }

        static void Shot(string name)
        {
            try { Application.CaptureScreenshot(Path.Combine(_dir, name + ".png")); }
            catch (Exception e) { Say("screenshot " + name + " failed: " + e.Message); }
        }

        // ---------------- the updater (one copy, needs internet) ----------------
        static int _webPhase;
        static Updater.Release _apiRel;

        static void UpdaterTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        Check(Updater.UpdateButton != null && !Updater.UpdateButton.gameObject.activeSelf, "no UPDATE NOW button before anything is known");
                        Updater.TestCheck();
                        Next("asking GitHub for the latest release");
                    }
                    break;
                case 1:
                    if (!Updater.Busy && InStep > 0.5f && _webPhase == 1)
                    {
                        // 1.9.19: the same question without GitHub's API (what happens when it says no)
                        Updater.Release w = Updater.Latest;
                        Check(Updater.Current != Updater.State.Off && Updater.CheckedVia == "web" && w != null && _apiRel != null && w.Tag == _apiRel.Tag && w.Zip == _apiRel.Zip,
                              "without the API, the release pages give the same answer: " + (w != null ? w.Tag + ", " + (w.ZipName ?? "no zip") : "nothing") + (Updater.Current == Updater.State.Off ? " (" + Updater.Error + ")" : ""));
                        _webPhase = 2;
                    }
                    if (!Updater.Busy && InStep > 0.5f && _webPhase == 0)
                    {
                        Updater.Release r = Updater.Latest;
                        if (Updater.Current == Updater.State.Off) { Fail("GitHub couldn't be asked: " + Updater.Error); Finish(); return; }
                        Check(true, "GitHub answered (" + Updater.CheckedVia + "): newest release " + (r != null ? r.Tag + " (" + r.Version + ")" : "none with a version number") + "; this is " + Runtime.Version
                                    + " -> " + (Updater.Current == Updater.State.Available ? "an update is out" : "up to date"));
                        Check(r == null || r.Zip == null || Updater.ZipScore(r.ZipName) > 0, "the zip it would download is the mod's: " + (r != null ? r.ZipName : "-"));
                        bool shown = Updater.UpdateButton != null && Updater.UpdateButton.gameObject.activeSelf;
                        Check(shown == (Updater.Current == Updater.State.Available), "UPDATE NOW is " + (shown ? "shown" : "hidden") + " (only when there is an update)");
                        _apiRel = r;
                        _webPhase = 1;
                        Updater.TestCheckWeb();
                        Say("asking the release pages too (no API)");
                        return;
                    }
                    if (!Updater.Busy && InStep > 0.5f && _webPhase == 2)
                    {
                        Updater.Release r = _apiRel;
                        if (r == null || Util.Blank(r.Zip)) { Say("note: the latest release has no zip, so downloading wasn't tried"); Finish(); return; }
                        _rel = r;
                        Say("release zip: " + r.ZipName + ", " + (r.ZipSize / (1024 * 1024)) + " MB; " + (r.MusicZip != null ? MusicPack.ZipName + ": " + (r.MusicZipSize / (1024 * 1024)) + " MB" : "no " + MusicPack.ZipName + " (the music part isn't tested)"));
                        // pretend a newer version is out: the real zips are downloaded into a stand-in game folder in the test
                        // folder and installed there; the real game and its Music folder are not changed
                        _fakeGame = Path.Combine(_dir, "stand-in game");
                        Updater.TestFolder = Path.Combine(_fakeGame, Updater.FolderName);
                        MusicPack.TestFolder = Path.Combine(_fakeGame, "Music");
                        Updater.TestPretend(new Updater.Release { Tag = "v99.0.0", Version = "99.0.0", Page = r.Page, Zip = r.Zip, ZipName = r.ZipName, ZipSize = r.ZipSize, MusicZip = r.MusicZip, MusicZipSize = r.MusicZipSize });
                        Next("pretending 99.0.0 is out (the stand-in game has no songs yet)");
                    }
                    else if (InStep > 90f) { Fail("GitHub didn't answer in 90 s"); Finish(); }
                    break;
                case 2:
                    if (InStep > 1f)
                    {
                        Text label = Updater.UpdateButton != null ? Updater.UpdateButton.GetComponentInChildren<Text>(true) : null;
                        Check(Updater.UpdateButton != null && Updater.UpdateButton.gameObject.activeInHierarchy && label != null && label.text.StartsWith("UPDATE NOW"),
                              "the main menu shows the button: \"" + (label != null ? label.text : "") + "\"");
                        Shot("updater 1 update now");
                        _sawMusic = false;
                        Updater.Pressed();
                        Next("pressed UPDATE NOW: downloading");
                    }
                    break;
                case 3:
                    if (Updater.Current == Updater.State.DownloadingMusic && !_sawMusic) { _sawMusic = true; Shot("updater 2 downloading music"); }
                    if (Updater.Current == Updater.State.Ready || Updater.Current == Updater.State.Failed)
                    {
                        Check(Updater.Current == Updater.State.Ready, "downloaded and unpacked in " + InStep.ToString("0") + " s" + (Updater.Current == Updater.State.Failed ? " - failed: " + Updater.Error : ""));
                        if (Updater.Current != Updater.State.Ready) { Finish(); return; }
                        string pkg = Updater.PackageIn(Path.Combine(Updater.TestFolder, "99.0.0"));
                        Check(pkg != null, "the download is a Decksplash Revived package (installer and mod files in place)");
                        List<string> list = pkg != null ? MusicPack.ReadList(Path.Combine(Path.Combine(Path.Combine(pkg, "files"), "Music"), MusicPack.ListName)) : null;
                        Say("the release lists " + (list != null ? list.Count + " included song(s)" : "no included songs (no " + MusicPack.ListName + ")"));
                        if (_rel.MusicZip != null && list != null && list.Count > 0)
                        {
                            List<string> missing = MusicPack.Missing(MusicPack.TestFolder, list, false);
                            Check(_sawMusic && Updater.MusicStep.StartsWith("added") && missing.Count == 0,
                                  "the stand-in game had none of the songs, so " + MusicPack.ZipName + " was downloaded and the songs put in its Music folder (" + Updater.MusicStep + "; "
                                  + (list.Count - missing.Count) + " of " + list.Count + " there)");
                            Check(MusicPack.AddedBefore(MusicPack.TestFolder).Count == list.Count, "...and listed as added, so a song deleted later isn't added again by an update");
                        }
                        Text label = Updater.UpdateButton.GetComponentInChildren<Text>(true);
                        Check(label.text.StartsWith("INSTALL 99.0.0"), "the button now says \"" + label.text + "\"");
                        Shot("updater 3 install and restart");
                        // the stand-in game: just what the installer looks for (the game's code file, a settings file so the
                        // real game's window setting isn't touched), and an empty Decksplash.exe that is never run
                        Directory.CreateDirectory(Path.Combine(_fakeGame, Path.Combine("Decksplash_Data", "Managed")));
                        File.Copy(Path.Combine(Path.Combine(Application.dataPath, "Managed"), "Assembly-CSharp.dll"), Path.Combine(Path.Combine(Path.Combine(_fakeGame, "Decksplash_Data"), "Managed"), "Assembly-CSharp.dll"), true);
                        File.WriteAllText(Path.Combine(_fakeGame, "Decksplash.exe"), "");
                        File.WriteAllText(Path.Combine(_fakeGame, "DeckSplashRevival.ini"), "SettingsVersion=" + Runtime.Version + "\r\n");
                        // the finishing script first waits for a program to close: here a ping that lasts about 4 seconds
                        System.Diagnostics.ProcessStartInfo pi = new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 5 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true };
                        _waitFor = System.Diagnostics.Process.Start(pi);
                        _waitFrom = DateTime.Now;
                        _script = Updater.InstallAndRestart(_waitFor.Id);     // the self-test writes it; it doesn't close the game
                        string text = _script != null && File.Exists(_script) ? File.ReadAllText(_script) : "";
                        Check(text.Contains("call \"%~dp099.0.0\\") && text.Contains("Install Decksplash Revived.bat\" /quiet \"%~dp0..\"") && text.Contains("PID eq " + _waitFor.Id)
                              && text.Contains("echo started>"), "INSTALL AND RESTART wrote the script that waits for the game to close, runs the new installer for the game folder, then starts the game");
                        Say("the finishing script in the real game says: start \"\" \"%~dp0..\\Decksplash.exe\" (here it notes started.txt instead)");
                        System.Diagnostics.ProcessStartInfo ci = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c \"\"" + _script + "\" > \"" + Path.Combine(_dir, "finish update log.txt") + "\" 2>&1 < nul\"")
                        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Updater.TestFolder };
                        _finish = System.Diagnostics.Process.Start(ci);
                        Next("running the finishing script on the stand-in game folder");
                    }
                    else if (InStep > 900f) { Fail("the download didn't finish in 15 minutes"); Finish(); }
                    break;
                case 4:
                    if (_finish.HasExited || InStep > 300f)
                    {
                        bool exited = _finish.HasExited;
                        Check(exited && _finish.ExitCode == 0, exited ? "the finishing script ended with code " + _finish.ExitCode + " (0 = installed)" : "the finishing script didn't end in 5 minutes");
                        string log = Path.Combine(_dir, "finish update log.txt");
                        if (File.Exists(log)) foreach (string line in File.ReadAllLines(log)) if (line.Trim().Length > 0) Say("  | " + line);
                        string started = Path.Combine(_fakeGame, "started.txt");
                        double after = File.Exists(started) ? (File.GetLastWriteTime(started) - _waitFrom).TotalSeconds : -1;
                        Check(_waitFor.HasExited && after >= 3.0,
                              "it waited for the program to close (a 4-second ping), then 'started the game' " + (after >= 0 ? after.ToString("0.0") + " s after it began" : "- never"));
                        string pkg = Updater.PackageIn(Path.Combine(Updater.TestFolder, "99.0.0"));
                        Func<string, string> md5 = f => File.Exists(f) ? StartupLogo.Md5(File.ReadAllBytes(f)) : "missing";
                        string data = Path.Combine(_fakeGame, "Decksplash_Data"), from = Path.Combine(Path.Combine(pkg ?? "", "files"), "Decksplash_Data");
                        bool same = true;
                        foreach (string f in new[] { Path.Combine("Managed", "DeckSplashRevival.dll"), Path.Combine("Managed", "Assembly-CSharp.dll"), Path.Combine("Plugins", "dsr_net.dll") })
                            if (md5(Path.Combine(data, f)) != md5(Path.Combine(from, f)) || md5(Path.Combine(data, f)) == "missing") { same = false; Say("  not installed: " + f); }
                        Check(same, "the stand-in game now has the new version's mod, game code and network library");
                        Check(File.Exists(Path.Combine(Path.Combine(_fakeGame, "Decksplash Revived Backup"), "Assembly-CSharp.dll")), "...and its original game code is in \"Decksplash Revived Backup\"");
                        if (_rel.MusicZip == null) { Finish(); return; }
                        // round 2: the stand-in game has the songs now, so the next update mustn't download addedmusic.zip
                        _songsBefore = MusicPack.Present(MusicPack.TestFolder).Count;
                        _sawMusic = false;
                        Updater.TestPretend(new Updater.Release { Tag = "v99.0.1", Version = "99.0.1", Page = _rel.Page, Zip = _rel.Zip, ZipName = _rel.ZipName, ZipSize = _rel.ZipSize, MusicZip = _rel.MusicZip, MusicZipSize = _rel.MusicZipSize });
                        Updater.Pressed();
                        Next("pretending 99.0.1 is out and pressing UPDATE NOW again (the stand-in game has the songs now)");
                    }
                    break;
                case 5:
                    if (Updater.Current == Updater.State.DownloadingMusic) _sawMusic = true;
                    if (Updater.Current == Updater.State.Ready || Updater.Current == Updater.State.Failed)
                    {
                        Check(Updater.Current == Updater.State.Ready && !_sawMusic && Updater.MusicStep == "not needed" && MusicPack.Present(MusicPack.TestFolder).Count == _songsBefore,
                              "every included song was already there, so only the mod was downloaded - " + MusicPack.ZipName + " was skipped (" + Updater.MusicStep + ")");
                        // Options > Audio > Included Music: the latest release's addedmusic.zip, into a folder of its own
                        MusicPack.TestReset(Path.Combine(_dir, "Included Music button"), null);
                        Check(!MusicPack.Installed && MusicPack.Label(MusicPack.Current, false, 0, 0) == "Download" && MusicPack.CanPress(MusicPack.Current, false),
                              "Options > Audio > Included Music with no songs: \"Download\", can be pressed");
                        MusicPack.Download();
                        Next("Included Music: downloading the latest release's " + MusicPack.ZipName);
                    }
                    else if (InStep > 900f) { Fail("the second update didn't finish in 15 minutes"); Finish(); }
                    break;
                case 6:
                    if (MusicPack.Current == MusicPack.State.Done || MusicPack.Current == MusicPack.State.Failed)
                    {
                        bool installed = MusicPack.Installed;
                        Check(MusicPack.Current == MusicPack.State.Done && installed, "Included Music downloaded " + MusicPack.LastAdded + " song(s) in " + InStep.ToString("0") + " s"
                              + (MusicPack.Current == MusicPack.State.Failed ? " - failed: " + MusicPack.Error + " (" + MusicPack.Url + ")" : ""));
                        Check(MusicPack.Label(MusicPack.Current, installed, 0, 0) == "Installed" && !MusicPack.CanPress(MusicPack.Current, installed),
                              "...and now says \"Installed\" and can't be pressed (greyed out)");
                        Check(!Directory.Exists(MusicPack.DownloadFolder), "its download folder was cleaned up");
                        Finish();
                    }
                    else if (InStep > 900f) { Fail("Included Music didn't finish in 15 minutes"); Finish(); }
                    break;
            }
        }

        static Updater.Release _rel;
        static bool _sawMusic;
        static int _songsBefore;

        static string _fakeGame, _script;
        static System.Diagnostics.Process _waitFor, _finish;
        static DateTime _waitFrom;

        // ---------------- host migration scenarios (three copies) ----------------
        /// <summary>The match clock must never jump while the match moves to a new host.</summary>
        static void WatchClock()
        {
            if (!_playing || !NetLink.MatchRunning) { _lastNetTime = -1f; return; }
            // during a host change the last reading is kept, so the first one after it must carry straight on
            if (Migration.Active || !PhotonNetwork.inRoom) return;
            double t = PhotonNetwork.time;
            if (_lastNetTime >= 0f)
            {
                double expected = _lastPhotonTime + (Time.unscaledTime - _lastNetTime);
                if (Math.Abs(t - expected) > 1.5) { _clockJumps++; Say("match clock jumped by " + (t - expected).ToString("0.00") + " s"); }
            }
            _lastNetTime = Time.unscaledTime;
            _lastPhotonTime = t;
        }

        static string Players() { return string.Join(", ", PhotonNetwork.playerList.Select(p => p.ID + "=" + p.name + (p.isMasterClient ? " (master)" : "")).ToArray()); }

        static void MigHost()
        {
            if (_step <= 4) { Host(); return; }   // open the menus, host an invite-only match, lobby up
            switch (_step)
            {
                case 5:
                    if (PhotonNetwork.room != null && PhotonNetwork.room.playerCount >= 3) Next("both players are in: " + Players());
                    else if (InStep > 240f) { Fail("the two players didn't both join in 240 s"); Finish(); }
                    break;
                case 6:
                    if (InStep > 4f) { CheckOthersShared(); Lobby.StartRequested = true; Next("pressed Start Now"); }
                    break;
                case 7:
                    if (_playing && InStep > 1f) Next("in the match with " + PhotonNetwork.room.playerCount + " players and " + Bots.Active.Count + " bot(s)");
                    else if (InStep > 150f) { Fail("the match didn't start in 150 s"); Finish(); }
                    break;
                case 8:
                    if (InStep < 20f) break;   // time for the players' copies of the match and connection reports
                    if (_scenario == "crash")
                    {
                        Next("killing this game on purpose, as if it crashed");
                        Say("RESULT: PASS (the other two windows check the rest)");
                        Display.OnQuit();   // a killed game doesn't get to do this itself
                        System.Diagnostics.Process.GetCurrentProcess().Kill();
                    }
                    else if (_scenario == "leave")
                    {
                        R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit");
                        Next("left the match on purpose (pause > Exit)");
                    }
                    else
                    {
                        NetLink.Server.CutOffRemote = true;
                        Next("cut this PC off from the other players (as if its network cable was pulled)");
                    }
                    break;
                case 9:
                    if (_scenario == "leave")
                    {
                        if (Session.CurrentMainMenu != null && !NetLink.Hosting && !NetLink.Active) { Next("back at the main menu; stopped hosting"); Finish(); }
                        else if (InStep > 60f) { Fail("still hosting / connected 60 s after leaving"); Finish(); }
                    }
                    else
                    {
                        // the cut-off host must notice the others carried on without it, and leave
                        if (_errorText != null)
                        {
                            Check(_errorText.Contains("new host"), "the left-behind host was told: " + _errorTitle + " - " + _errorText);
                            Finish();
                        }
                        else if (InStep > 150f) { Fail("the cut-off host never noticed the others moved on"); Finish(); }
                    }
                    break;
            }
        }

        // ---------------- P2P: the world match list on the real P2P network (two copies) ----------------
        static void P2pHost()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f) { CallMenu("OpenPanel", Kind("Play"), GetMenu("_play")); CallMenu("ShowPanel", Kind("Online"), 0); Next("opened Play > Play Online"); }
                    break;
                case 1:
                    if (InStep > 1f)
                    {
                        string[] texts = ((System.Collections.Generic.List<Bossa.Skateyboard.UI.UIButton>)GetMenu("_panelButtons")).Select(b => b.GetComponentInChildren<Text>().text).ToArray();
                        Check(texts.Contains("Network: P2P (no port forwarding)"), "Play Online list is: " + string.Join(" | ", texts));
                        CallMenu("OnOnlineChoice", 1);   // Host Public Match
                        Next("pressed Host Public Match");
                    }
                    break;
                case 2:
                    if (NetLink.Hosting && PhotonNetwork.inRoom && Lobby.HostWaiting)
                    {
                        Check(World.Running, "P2P networking is running" + (World.Running ? " (node " + World.PeerId + ")" : ": " + WorldLink.Problem));
                        Check(NetLink.CodeIsWorld, "the invite code works from anywhere: " + NetLink.BestCode);
                        File.WriteAllText(Path.Combine(_dir, "code.txt"), NetLink.BestCode);
                        CheckLobbyLayout();
                        Next("lobby is open and announced on the world list");
                    }
                    else if (InStep > 40f) { Fail("no lobby after 40 s (hosting " + NetLink.Hosting + ", last error " + NetLink.LastError + ")"); Finish(); }
                    break;
                case 3:
                    if (PhotonNetwork.room != null && PhotonNetwork.room.playerCount >= 2) Next("the joiner is in: " + Players());
                    else if (InStep > 300f) { Fail("nobody joined through the world list in 300 s"); Finish(); }
                    break;
                case 4:
                    if (InStep > 4f) { Lobby.StartRequested = true; Next("pressed Start Now"); }
                    break;
                case 5:
                    if (_playing && InStep > 1f) Next("in the match with " + PhotonNetwork.room.playerCount + " players");
                    else if (InStep > 150f) { Fail("the match didn't start in 150 s"); Finish(); }
                    break;
                case 6:
                    if (PhotonNetwork.room.playerCount == 1) Next("the joiner left");
                    else if (InStep > 120f) { Fail("the joiner didn't leave"); Finish(); }
                    break;
                case 7:
                    if (InStep > 3f) { R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit"); Next("left the match"); }
                    break;
                case 8:
                    if (Session.CurrentMainMenu != null && !NetLink.Hosting) { Next("back at the main menu"); Finish(); }
                    else if (InStep > 60f) { Fail("still hosting 60 s after leaving"); Finish(); }
                    break;
            }
        }

        /// <summary>The lobby screen: no dead Steam party buttons, and the lobby's text below the top bar.</summary>
        static void CheckLobbyLayout()
        {
            UI.Screens.CommonScreenElementsData d = UnityEngine.Object.FindObjectOfType<UI.Screens.CommonScreenElementsData>();
            bool hidden = d != null && (d.InviteButton == null || !d.InviteButton.gameObject.activeInHierarchy) && (d.LeaveButton == null || !d.LeaveButton.gameObject.activeInHierarchy);
            Check(hidden, "the old Steam party buttons (Invite / Leave) are hidden");
            Transform header = null;
            object panel = GetMenu("_panel");
            Component pc = panel as Component;
            if (pc != null) header = pc.transform.Find("DSR_PanelHeader");
            if (header != null)
            {
                Canvas canvas = pc.GetComponentInParent<Canvas>();
                Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
                float top = 0f;
                foreach (Text t in header.GetComponentsInChildren<Text>())
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    Vector3[] c = new Vector3[4];
                    t.rectTransform.GetWorldCorners(c);
                    // the text's own height, not its box's: bottom of the box + the lines it needs
                    float bottom = RectTransformUtility.WorldToScreenPoint(cam, c[0]).y;
                    float scale = (RectTransformUtility.WorldToScreenPoint(cam, c[1]).y - bottom) / Mathf.Max(1f, t.rectTransform.rect.height);
                    top = Mathf.Max(top, bottom + t.preferredHeight * scale);
                }
                Check(top <= Screen.height * 0.88f, "the lobby's title and note stay below the top bar (top at " + Mathf.RoundToInt(100f * top / Screen.height) + "% of the screen height)");
            }
        }

        static PublicSearch _p2pSearch;
        static void P2pJoin()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && File.Exists(Path.Combine(_dir, "code.txt")) && Time.unscaledTime - _start > 4f)
                    {
                        _p2pSearch = PublicSearch.Start(true);
                        Check(_p2pSearch.UsesWorld, "searching the world list" + (_p2pSearch.UsesWorld ? "" : ": " + WorldLink.Problem));
                        Next("searching the world list (not this network)");
                    }
                    break;
                case 1:
                    {
                        MatchTarget m = _p2pSearch.Results.FirstOrDefault(t => t.World != null && t.Name == "Test host");
                        if (m != null)
                        {
                            Say("found in the world list: " + Menu.MatchLabel(m));
                            _p2pSearch.Stop();
                            CallMenu("StartJoin", m);
                            Next("joining it through P2P");
                        }
                        else if (_p2pSearch.Done && InStep < 240f) { _p2pSearch = PublicSearch.Start(true); Say("not in the world list yet: searching again"); }
                        else if (InStep > 240f) { Fail("the host's match never showed up in the world list (240 s)"); Finish(); }
                        break;
                    }
                case 2:
                    if (PhotonNetwork.inRoom)
                    {
                        Check((NetLink.MasterAddress ?? "").StartsWith("127.0.0.1:"), "connected through a P2P tunnel (" + NetLink.MasterAddress + ", " + (World.LastTunnelDirect == true ? "direct" : "through the relay") + ")");
                        if (_scenario == "p2prelay") Check(World.LastTunnelDirect == false, "with direct paths switched off, the connection goes through the internet relay");
                        Next("in the host's lobby: " + Players());
                    }
                    else if (_errorText != null) { Fail("couldn't join: " + _errorText); Finish(); }
                    else if (InStep > 90f) { Fail("not in the lobby after 90 s; last error " + NetLink.LastError); Finish(); }
                    break;
                case 3:
                    if (_playing && InStep > 1f) Next("in the match");
                    else if (InStep > 200f) { Fail("the match didn't start"); Finish(); }
                    break;
                case 4:
                    if (InStep > 15f) { R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit"); Next("played 15 s through P2P; leaving"); }
                    break;
                case 5:
                    if (Session.CurrentMainMenu != null && !NetLink.Active) { Next("back at the main menu, disconnected"); Finish(); }
                    else if (InStep > 60f) { Fail("not back at the main menu"); Finish(); }
                    break;
            }
        }

        static void MigJoin()
        {
            if (_migrationSeen == false && Migration.Active) { _migrationSeen = true; _migrationStart = Time.unscaledTime; Say("MIGRATING HOST... (the banner is up)"); }
            switch (_step)
            {
                case 0:
                    {
                        string f = Path.Combine(_dir, "code.txt");
                        float wait = _role == "join2" ? 8f : 4f;
                        if (MainMenuReady && File.Exists(f) && Time.unscaledTime - _start > wait)
                        {
                            _code = File.ReadAllText(f).Trim();
                            CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
                            CallMenu("ShowPanel", Kind("Join"), 0);
                            SetMenu("_joinText", _code);
                            CallMenu("TryJoin");
                            Next("joined with the invite code " + _code);
                        }
                        break;
                    }
                case 1:
                    if (PhotonNetwork.inRoom) Next("in the lobby: " + Players());
                    else if (_errorText != null) { Fail("refused: " + _errorText); Finish(); }
                    else if (InStep > 60f) { Fail("not in the lobby after 60 s (" + NetLink.LastError + ")"); Finish(); }
                    break;
                case 2:
                    if (_playing && InStep > 1f) Next("in the match: " + Players() + "; standby server on port " + Standby.Port);
                    else if (InStep > 240f) { Fail("the match didn't start"); Finish(); }
                    break;
                case 3:
                    if (Standby.Backup != null && Standby.Backup.Succession.Count >= 2)
                        Next("got the host's copy of the match: " + Standby.Backup.Actors.Count + " players, " + Standby.Backup.Cache.Count + " cached events, next host in line: " + string.Join(", ", Standby.Backup.Succession.Select(c => c.Name).ToArray()));
                    else if (InStep > 30f) { Fail("no copy of the match from the host after 30 s (" + (Standby.Backup == null ? "none" : Standby.Backup.Succession.Count + " in line") + ")"); Finish(); }
                    break;
                case 4:
                    if (_migrationSeen) Next("the host is gone: moving the match");
                    else if (InStep > 120f) { Fail("the host never went away"); Finish(); }
                    break;
                case 5:
                    if (!Migration.Active)
                    {
                        bool ok = PhotonNetwork.inRoom && NetLink.MatchRunning;
                        Check(ok, "host migration finished in " + (Time.unscaledTime - _migrationStart).ToString("0.0") + " s; still in the match: " + ok + "; players " + (PhotonNetwork.inRoom ? Players() : "-"));
                        if (!ok) { Say("message: " + _errorTitle + " - " + _errorText + " / " + NetLink.LostReason); Finish(); return; }
                        Next(NetLink.Hosting ? "THIS copy is the new host" : "the other player is the new host");
                    }
                    else if (InStep > 70f) { Fail("still migrating after 70 s"); Finish(); }
                    break;
                case 6:
                    if (InStep < 3f) break;
                    Check(PhotonNetwork.room.playerCount == 2, "2 players left in the match: " + Players());
                    Check(PhotonNetwork.isMasterClient == NetLink.Hosting, "the new host is the master client");
                    Check(_clockJumps == 0, "the match clock didn't jump (" + _clockJumps + " jumps)");
                    if (NetLink.Hosting) Check(Bots.Active.Count == BotRegistry.Current.Count, "the new host drives the bots (" + Bots.Active.Count + " of " + BotRegistry.Current.Count + ")");
                    Next(NetLink.Hosting ? "playing on as host" : "playing on");
                    break;
                case 7:
                    if (NetLink.Hosting)
                    {
                        if (InStep < 8f) break;
                        CallVote("OpenPanel");
                        System.Collections.IList buttons = GetVote("_buttons") as System.Collections.IList;
                        Check(buttons != null && buttons.Count == 2, "Vote to Kick lists the other player (" + (buttons != null ? buttons.Count : -1) + " buttons)");
                        if (buttons != null && buttons.Count > 0) ((Component)buttons[0]).GetComponent<Button>().onClick.Invoke();
                        Next("the new host votes the other player out (votes still work after the move)");
                    }
                    else Next("waiting to be voted out by the new host");
                    break;
                case 8:
                    if (NetLink.Hosting)
                    {
                        if (PhotonNetwork.room.playerCount == 1) { CallVote("ClosePanel", false); Next("the other player is out"); }
                        else if (InStep > 40f) { Fail("the vote didn't remove the other player"); Finish(); }
                    }
                    else if (_errorText != null && _errorTitle == "Removed from the Match") { Next("voted out, as planned: " + _errorText); }
                    else if (InStep > 90f) { Fail("wasn't voted out"); Finish(); }
                    break;
                case 9:
                    if (NetLink.Hosting)
                    {
                        if (InStep < 5f) break;
                        R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit");
                        Next("left the match");
                    }
                    else if (InStep > 2f && DismissError()) Next("closed the message");
                    else if (InStep > 20f) { Fail("couldn't close the message"); Finish(); }
                    break;
                case 10:
                    if (Session.CurrentMainMenu != null && !NetLink.Active && !NetLink.Hosting && InStep > 2f) { Next("back at the main menu, disconnected"); Finish(); }
                    else if (InStep > 60f) { Fail("not back at the main menu"); Finish(); }
                    break;
            }
        }

        static void CallVote(string name, params object[] args)
        {
            typeof(VoteUi).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).First(x => x.Name == name && x.GetParameters().Length == args.Length).Invoke(null, args);
        }

        static bool MainMenuReady { get { return Session.CurrentMainMenu != null && GetMenu("_data") != null && GetMenu("_panel") == null; } }
        static float InStep { get { return Time.unscaledTime - _stepAt; } }

        /// <summary>Presses the error box's button (it goes back to the main menu).</summary>
        static bool DismissError()
        {
            UnityEngine.Object alert = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().FirstOrDefault(b => b != null && b.GetType().Name == "AlertData");
            if (alert == null) return false;
            Action accept = R.Get<Action>(alert, "OnAcceptButton");
            if (accept == null) return false;
            accept();
            return true;
        }

        public static void Tick()
        {
            if (!_init)
            {
                _init = true;
                _start = Time.unscaledTime;
                try { Directory.CreateDirectory(_dir); } catch { }
                Config.EnsureLoaded();
                Config.SkipTitleScreen = true;      // nobody is there to press a button
                Config.LobbyWaitSeconds = 0;        // the host starts when the joiner is in
                Config.InternetHosting = false;     // no router changes during a test
                if (_scenario == "p2p") { Config.Network = "P2P"; Config.WorldAllowPrivate = true; }   // the world list; both copies are on this PC
                if (_scenario == "p2prelay") { Config.Network = "P2P"; Config.WorldRelayOnly = true; }   // no direct path: only the internet relay
                Display.Suspend = true;
                Screen.SetResolution(960, 540, false);
                Application.logMessageReceived += OnLog;
                Say("Decksplash Revived " + Runtime.Version + " self-test started (" + _role + ", " + _scenario + "), network version " + Runtime.NetVersion + ", this PC " + NetAddresses.LanAddress());
                if (_scenario == "basic") { try { File.Delete(Path.Combine(_dir, DeckDoneFile)); } catch { } }   // 1.9.20: left from an earlier run
            }
            if (_done) return;
            TakeDueShot();
            try
            {
                if (_scenario == "options") { OptionsTest(); return; }
                if (_scenario == "graphics") { GraphicsTest(); return; }
                if (_scenario == "updater") { UpdaterTest(); return; }
                if (_scenario == "splitscreen") { SplitTest(); return; }
                if (_scenario == "freeskate") { FreeSkateTest(); return; }
                if (_scenario == "controls") { ControlsTest(); return; }
                bool p2p = _scenario == "p2p" || _scenario == "p2prelay";
                if (Time.unscaledTime - _start > (p2p ? 660f : 480f)) { Fail("timed out at step " + _step); Finish(); return; }
                if (p2p) { if (_role == "host") P2pHost(); else P2pJoin(); return; }
                bool migration = _scenario != "basic";
                if (migration) WatchClock();
                if (_role == "host") { if (migration) MigHost(); else Host(); }
                else if (migration) MigJoin();
                else Join();
            }
            catch (Exception e) { Fail("exception at step " + _step + ": " + e); Finish(); }
        }

        static void Finish()
        {
            if (_migrationSeen && !_done)
                Check(_errorsAfterMove == 0, "no errors logged after the host change (" + _errorsAfterMove + (_firstError != null ? "; first: " + _firstError : "") + ")");
            _done = true;
            Say(_fails == 0 ? "RESULT: PASS" : "RESULT: FAIL (" + _fails + " problem" + (_fails == 1 ? "" : "s") + ")");
            Runtime.Defer(delegate { Application.Quit(); });
        }

        // ---------------- the hosting copy ----------------
        static void Host()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f) { CallMenu("OpenPanel", Kind("Play"), GetMenu("_play")); Next("opened Play"); }
                    break;
                case 1:
                    if (InStep > 1f)
                    {
                        string[] texts = ((System.Collections.Generic.List<Bossa.Skateyboard.UI.UIButton>)GetMenu("_panelButtons")).Select(b => b.GetComponentInChildren<Text>().text).ToArray();
                        Check(texts.Length == 5 && texts[0] == "Quick Match" && texts[1] == "Play Online" && texts[2] == "Play Offline" && texts[3] == "Free Skate", "Play list is: " + string.Join(" | ", texts));
                        CallMenu("ShowPanel", Kind("Online"), 0);
                        Next("opened Play Online");
                    }
                    break;
                case 2:
                    if (InStep > 1f)
                    {
                        string[] texts = ((System.Collections.Generic.List<Bossa.Skateyboard.UI.UIButton>)GetMenu("_panelButtons")).Select(b => b.GetComponentInChildren<Text>().text).ToArray();
                        Check(texts.Length > 2 && texts[0] == "Join Public Match" && texts[2] == "Host Invite-Only Match", "Play Online list is: " + string.Join(" | ", texts));
                        CallMenu("OnOnlineChoice", 2);   // Host Invite-Only Match
                        Next("pressed Host Invite-Only Match");
                    }
                    break;
                case 3:
                    if (NetLink.Hosting && PhotonNetwork.inRoom && Lobby.HostWaiting)
                    {
                        Check(!Util.Blank(NetLink.LanCode), "invite code " + NetLink.LanCode);
                        File.WriteAllText(Path.Combine(_dir, "code.txt"), NetLink.LanCode);
                        Next("lobby is open: room " + PhotonNetwork.room.name + ", up to " + PhotonNetwork.room.maxPlayers + " players");
                    }
                    else if (InStep > 40f) { Fail("no lobby after 40 s (hosting " + NetLink.Hosting + ", connection " + PhotonNetwork.connectionStateDetailed + ", last error " + NetLink.LastError + ")"); Finish(); }
                    break;
                case 4:
                    if (InStep > 2f && GetMenu("_panel") == null) Fail("the lobby list (invite code, Start Now) didn't open by itself");
                    if (InStep > 2f) { CheckLobbyLayout(); Next("lobby list shown; waiting for the other copy"); }
                    break;
                case 5:
                    if (PhotonNetwork.room != null && PhotonNetwork.room.playerCount >= 2)
                        Next("the joiner is in: " + string.Join(", ", PhotonNetwork.playerList.Select(p => p.ID + "=" + p.name).ToArray()));
                    else if (InStep > 200f) { Fail("nobody joined in 200 s"); Finish(); }
                    break;
                case 6:
                    if (InStep > 4f) { CheckOthersShared(); Lobby.StartRequested = true; Next("pressed Start Now"); }
                    break;
                case 7:
                    if (_playing && InStep > 1f) Next("in the match with " + PhotonNetwork.room.playerCount + " players");
                    else if (InStep > 150f) { Fail("the match didn't start in 150 s"); Finish(); }
                    break;
                case 8:
                    if (InStep > 6f && !_matchShareChecked) CheckMatchShowsEveryone();   // 1.9.18: names, boards and pictures
                    if (InStep > 6f && HostDeckChecks())   // 1.9.20: the joiner changes their board from the pause menu
                    {
                        Check(GetVote("_voteButton") != null, "the pause menu has a Vote to Kick button");
                        CallVote("OpenPanel");
                        System.Collections.IList buttons = GetVote("_buttons") as System.Collections.IList;
                        Check(buttons != null && buttons.Count == 2, "Vote to Kick lists the other player plus Back (" + (buttons != null ? buttons.Count : -1) + " buttons)");
                        if (buttons != null && buttons.Count > 0) ((Component)buttons[0]).GetComponent<Button>().onClick.Invoke();
                        Next("picked the other player in Vote to Kick");
                    }
                    break;
                case 9:
                    if (PhotonNetwork.room.playerCount == 1) { CallVote("ClosePanel", false); Next("the other player was voted out (2 humans: the host's vote is the majority)"); }
                    else if (InStep > 40f) { Fail("the vote didn't remove the other player"); Finish(); }
                    break;
                case 10:
                    if (InStep > 6f)
                    {
                        R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit");
                        Next("left the match (pause > Exit)");
                    }
                    break;
                case 11:
                    if (Session.CurrentMainMenu != null && !NetLink.Hosting && !NetLink.Active) { Next("back at the main menu; hosting stopped and disconnected"); Finish(); }
                    else if (InStep > 60f) { Fail("60 s after leaving: hosting " + NetLink.Hosting + ", connected " + NetLink.Active); Finish(); }
                    break;
            }
        }

        // ---------------- the joining copy ----------------
        static void Join()
        {
            switch (_step)
            {
                case 0:
                    {
                        string f = Path.Combine(_dir, "code.txt");
                        if (MainMenuReady && File.Exists(f) && Time.unscaledTime - _start > 4f)
                        {
                            _code = File.ReadAllText(f).Trim();
                            System.Net.IPAddress ip; string secret, problem;
                            Check(InviteCode.TryRead(_code, out ip, out _hostPort, out secret, out problem), "read the host's invite code " + _code);
                            _hostIp = ip != null ? ip.ToString() : "127.0.0.1";
                            _query = LanQuery.Start(1500);
                            Next("looking for public matches on the network");
                        }
                        break;
                    }
                case 1:
                    if (_query.Result != null)
                    {
                        Check(!_query.Result.Any(m => m.HostName == "Test host"), "the invite-only match is hidden from searches (" + _query.Result.Count + " public match(es) found)");
                        CallMenu("StartJoin", _hostIp, _hostPort, null);
                        Next("tried to join " + _hostIp + ":" + _hostPort + " WITHOUT the invite code");
                    }
                    break;
                case 2:
                    if (_errorText != null)
                    {
                        Check(_errorText.Contains("invite-only"), "refused with: " + _errorTitle + " - " + _errorText);
                        _errorText = null;
                        Next("dismissing the error box");
                    }
                    else if (PhotonNetwork.inRoom) { Fail("got into an invite-only match without the code"); Finish(); }
                    else if (InStep > 30f) { Fail("no answer after 30 s"); Finish(); }
                    break;
                case 3:
                    if (InStep > 2f && DismissError()) Next("pressed Back on the error box");
                    else if (InStep > 20f) { Fail("couldn't find the error box to close it"); Finish(); }
                    break;
                case 4:
                    if (MainMenuReady && InStep > 2f)
                    {
                        CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
                        CallMenu("ShowPanel", Kind("Join"), 0);
                        SetMenu("_joinText", _code.ToLowerInvariant().Replace("-", " "));   // typed sloppily: still works
                        CallMenu("TryJoin");
                        Next("typed the invite code in Join with Invite Code and pressed Join");
                    }
                    else if (InStep > 40f) { Fail("main menu didn't come back"); Finish(); }
                    break;
                case 5:
                    if (PhotonNetwork.inRoom)
                        Next("in the host's lobby: " + string.Join(", ", PhotonNetwork.playerList.Select(p => p.ID + "=" + p.name + (p.isMasterClient ? " (host)" : "")).ToArray()) + "; Play button: '" + Menu.BusyLabel() + "'");
                    else if (_errorText != null) { Fail("refused: " + _errorText); Finish(); }
                    else if (InStep > 40f) { Fail("not in the lobby after 40 s; last error " + NetLink.LastError + ", connection " + PhotonNetwork.connectionStateDetailed); Finish(); }
                    break;
                case 6:
                    if (InStep > 1f && PhotonNetwork.inRoom) CheckOthersShared();   // 1.9.18: the host's name, board and picture
                    if (_playing && InStep > 1f) Next("in the match");
                    else if (InStep > 200f) { Fail("the match didn't start"); Finish(); }
                    break;
                case 7:
                    if (_playing && InStep > 5f && Util.Blank(NetLink.LostReason)) CheckMatchShowsEveryone();
                    if (_playing && InStep > 8f && !_deckRunStarted && Util.Blank(NetLink.LostReason)) { _deckRunStarted = true; TestRunner.Run(PauseDeckOnline()); }   // 1.9.20
                    if (!Util.Blank(NetLink.LostReason)) Next("the host ended our connection: " + NetLink.LostReason);
                    else if (InStep > 120f) { Fail("wasn't removed by the vote"); Finish(); }
                    break;
                case 8:
                    if (_errorText != null)
                    {
                        Check(_errorTitle == "Removed from the Match" && _errorText.Contains("voted out"), "back at the menu with: " + _errorTitle + " - " + _errorText);
                        Next("dismissing the error box");
                    }
                    else if (InStep > 90f) { Fail("no message about being removed"); Finish(); }
                    break;
                case 9:
                    if (InStep > 2f && DismissError()) { Next("pressed Back"); }
                    else if (InStep > 20f) { Fail("couldn't close the error box"); Finish(); }
                    break;
                case 10:
                    if (MainMenuReady && !NetLink.Active) { Next("back at the main menu, disconnected"); Finish(); }
                    else if (InStep > 40f) { Fail("not back at the main menu"); Finish(); }
                    break;
            }
        }
    }
}
