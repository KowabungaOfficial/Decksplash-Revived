// Decksplash Revived 1.9.13 - the Options window's tabs: General, Video, Audio, Controls, Credits, Help.
// The window is a little wider so the sixth tab fits, and Help (the game's "Tricks & Tips" pages, which had their own
// button on the main menu) is the last tab. LB / RB go through the tabs in that order.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UI.Screens;

namespace DeckSplashRevival
{
    public static class OptionsTabs
    {
        // the game's tab numbers (OptionsScreen.OptionsTabs) and this mod's Help page
        public const int Video = 0, Controls = 1, Audio = 2, General = 3, Credits = 4, Help = 5;
        /// <summary>The tabs from left to right.</summary>
        public static readonly int[] Order = { General, Video, Audio, Controls, Credits, Help };
        /// <summary>How much wider the window is than the game made it (679 -> 799).</summary>
        public const float ExtraWidth = 120f;

        public static int Next(int tab)
        {
            int i = Array.IndexOf(Order, tab);
            return Order[(i + 1) % Order.Length];
        }

        public static int Previous(int tab)
        {
            int i = Array.IndexOf(Order, tab);
            if (i < 0) i = 0;
            return Order[(i - 1 + Order.Length) % Order.Length];
        }

        static readonly FieldInfo CurrentTabField = typeof(OptionsScreen).GetField("_currentTab", BindingFlags.Instance | BindingFlags.NonPublic);

        static object _screen;
        static OptionsScreenData _data;
        static RectTransform _helpPanel;
        static Button _helpHeader, _prev, _next;
        static Image _picture;
        static Text _title, _message, _counter;
        static bool _helpShown;
        static int _step;

        public static bool HelpShown { get { return _helpShown && _helpPanel != null && _helpPanel && _helpPanel.gameObject.activeInHierarchy; } }
        public static int PageIndex { get { return _step; } }
        public static RectTransform HelpPanel { get { return _helpPanel; } }
        public static Button HelpHeader { get { return _helpHeader; } }
        public static Button NextButton { get { return _next; } }
        public static Button PreviousButton { get { return _prev; } }
        public static Image Picture { get { return _picture; } }
        public static Text StepTitle { get { return _title; } }
        public static Text StepMessage { get { return _message; } }
        public static Text Counter { get { return _counter; } }

        /// <summary>The Options screen was made (its rows are in): widen it, add Help, put the tabs in order, start on General.</summary>
        public static void Setup(object screen, OptionsScreenData data)
        {
            _screen = screen;
            _data = data;
            _helpShown = false;
            _helpPanel = null; _helpHeader = null; _next = null; _prev = null;
            try { Widen(data); } catch (Exception e) { Log.Exception("wider options window", e); }
            try { AddHelp(data); } catch (Exception e) { Log.Exception("help tab", e); }
            try { Arrange(data); } catch (Exception e) { Log.Exception("options tab order", e); }
            SetGameTab(screen, General);   // the window opens on its first tab
        }

        // ---------------- a little wider ----------------
        static void Widen(OptionsScreenData data)
        {
            RectTransform tabPanel = data.VideoTab.parent as RectTransform;        // "Current Tab Panel" (stretches with the window)
            RectTransform window = tabPanel != null ? tabPanel.parent as RectTransform : null;
            if (window == null) return;
            window.sizeDelta += new Vector2(ExtraWidth, 0f);
            RectTransform buttons = data.BackButton.transform.parent as RectTransform;
            if (buttons != null && buttons != window) buttons.sizeDelta += new Vector2(ExtraWidth, 0f);
            // Controls: the column headings' bar has a fixed width, and the key rows hug the left edge of their list
            Transform bar = data.ControlsTab.Find("HeadersBackground");
            if (bar != null)
            {
                RectTransform rt = (RectTransform)bar;
                rt.sizeDelta += new Vector2(ExtraWidth, 0f);
                foreach (Transform child in rt)
                {
                    RectTransform c = child as RectTransform;
                    if (c != null) c.anchoredPosition += new Vector2(ExtraWidth / 2f, 0f);       // stay centred
                }
            }
            VerticalLayoutGroup list = data.ControlsEntryParent != null ? data.ControlsEntryParent.GetComponent<VerticalLayoutGroup>() : null;
            if (list != null)
            {
                RectOffset p = list.padding;
                list.padding = new RectOffset(p.left + Mathf.RoundToInt(ExtraWidth / 2f), p.right, p.top, p.bottom);
            }
            LayoutRebuilder.MarkLayoutForRebuild(window);
            Log.Info("Options: window " + Mathf.RoundToInt(window.sizeDelta.x) + " wide (was " + Mathf.RoundToInt(window.sizeDelta.x - ExtraWidth) + ")");
        }

        // ---------------- tab order ----------------
        static Button Header(OptionsScreenData data, int tab)
        {
            switch (tab)
            {
                case Video: return data.VideoTabHeaderButton;
                case Controls: return data.ControlsTabHeaderButton;
                case Audio: return data.AudioTabHeaderButton;
                case General: return data.GeneralTabHeaderButton;
                case Credits: return data.CreditsTabHeaderButton;
                default: return _helpHeader;
            }
        }

        static void Arrange(OptionsScreenData data)
        {
            List<Transform> headers = Order.Select(t => Header(data, t)).Where(b => b != null).Select(b => b.transform).ToList();
            if (headers.Count == 0) return;
            int first = headers.Min(h => h.GetSiblingIndex());
            for (int i = 0; i < headers.Count; i++) headers[i].SetSiblingIndex(first + i);
            Log.Info("Options tabs: " + string.Join(", ", headers.Select(h => h.GetComponentInChildren<Text>(true) != null ? h.GetComponentInChildren<Text>(true).text : h.name).ToArray()));
        }

        /// <summary>The tab on show: one of the game's, or Help.</summary>
        public static int Current(object screen)
        {
            if (screen == _screen && HelpShown) return Help;
            try { return Convert.ToInt32(CurrentTabField.GetValue(screen)); } catch { return General; }
        }

        static void SetGameTab(object screen, int tab)
        {
            try { CurrentTabField.SetValue(screen, Enum.ToObject(CurrentTabField.FieldType, tab)); }
            catch (Exception e) { Log.Exception("options tab", e); }
        }

        /// <summary>OptionsScreen.NextTab / PreviousTab (LB / RB): the next tab in this order. Returns what to select.</summary>
        public static Selectable Step(object screen, int direction)
        {
            int from = Current(screen);
            return Show(screen, direction > 0 ? Next(from) : Previous(from));
        }

        public static Selectable Show(object screen, int tab)
        {
            if (tab == Help && screen == _screen && _helpPanel != null) return ShowHelp(screen);
            if (tab == Help) tab = General;
            SetGameTab(screen, tab);
            return R.Call(screen, "SetTab") as Selectable;
        }

        /// <summary>After the game showed one of its own tabs (also when one of its tab headers is clicked): Help is put away.</summary>
        public static object AfterSetTab(object result, object screen)
        {
            if (screen != _screen) return result;
            try
            {
                if (_helpPanel != null && _helpPanel) _helpPanel.gameObject.SetActive(false);
                if (_helpHeader != null && _helpHeader) _helpHeader.OnDeselect(null);
            }
            catch (Exception e) { Log.Exception("hide help tab", e); }
            _helpShown = false;
            return result;
        }

        static Selectable ShowHelp(object screen)
        {
            RectTransform shown = R.Get<RectTransform>(screen, "_currentlyEnabledTab");
            if (shown != null && shown != _helpPanel) shown.gameObject.SetActive(false);
            foreach (int t in Order)
            {
                Button b = Header(_data, t);
                if (b != null && b != _helpHeader) b.OnDeselect(null);
            }
            SetGameTab(screen, Credits);    // DEFAULTS does nothing here, as on Credits
            R.Set(screen, "_currentlyEnabledTab", _helpPanel);
            _helpPanel.gameObject.SetActive(true);
            _helpShown = true;
            if (_helpHeader != null) _helpHeader.OnSelect(null);
            ShowStep(_step);
            return _next;
        }

        // ---------------- Help ----------------
        class Page { public string Title, Message, Image; }
        static List<Page> _pages;

        /// <summary>The game's "Tricks & Tips" pages, from its How to Play screen.</summary>
        static List<Page> Pages()
        {
            if (_pages != null) return _pages;
            _pages = new List<Page>();
            try
            {
                GameObject prefab = Resources.Load<GameObject>("Screens/HowToPlayScreen");
                GameStateMachine.HowToPlayScreenData d = prefab != null ? prefab.GetComponent<GameStateMachine.HowToPlayScreenData>() : null;
                if (d != null && d.AllSteps != null)
                    foreach (HowToPlayStepDataScriptableObject s in d.AllSteps)
                        if (s != null) _pages.Add(new Page { Title = s.Title, Message = Tidy(s.Message), Image = s.ImageName });
            }
            catch (Exception e) { Log.Exception("tricks & tips pages", e); }
            Log.Info("Options > Help: " + _pages.Count + " Tricks & Tips pages");
            return _pages;
        }

        /// <summary>The pages' texts have stray carriage returns and line breaks in mid-sentence from the game's editor:
        /// a line break stays only after the end of a sentence.</summary>
        public static string Tidy(string s)
        {
            if (s == null) return "";
            string[] lines = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (string raw in lines)
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    sb.Append(last == '.' || last == '!' || last == '?' || last == ':' ? "\n" : " ");
                }
                sb.Append(t);
            }
            return sb.ToString();
        }

        static void AddHelp(OptionsScreenData data)
        {
            if (Pages().Count == 0) { Log.Warn("Options > Help: the game's Tricks & Tips pages were not found; no Help tab"); return; }
            RectTransform tabPanel = data.VideoTab.parent as RectTransform;
            // the tab header: a copy of CREDITS
            Button credits = data.CreditsTabHeaderButton;
            GameObject hdr = UnityEngine.Object.Instantiate(credits.gameObject, credits.transform.parent, false);
            hdr.name = "Help";
            _helpHeader = hdr.GetComponent<Button>();
            OptionsExtras.MuteInspectorEvents(_helpHeader.onClick);
            _helpHeader.onClick.RemoveAllListeners();
            foreach (Text t in hdr.GetComponentsInChildren<Text>(true)) t.text = "HELP";
            _helpHeader.onClick.AddListener(delegate
            {
                try
                {
                    Selectable sel = Show(_screen, Help);
                    var mi = R.Get<IMenuInputController>(_screen, "_menuInputController");
                    if (mi != null && sel != null) mi.CurrentSelectable = sel;
                }
                catch (Exception e) { Log.Exception("help tab", e); }
            });
            _helpHeader.OnDeselect(null);

            // the page: like Credits, a heading bar, then the picture, its title and text, and PREVIOUS / NEXT
            GameObject panel = new GameObject("DSR_Help", typeof(RectTransform));
            _helpPanel = (RectTransform)panel.transform;
            _helpPanel.SetParent(tabPanel, false);
            _helpPanel.anchorMin = Vector2.zero; _helpPanel.anchorMax = Vector2.one;
            _helpPanel.offsetMin = Vector2.zero; _helpPanel.offsetMax = Vector2.zero;
            _helpPanel.SetSiblingIndex(data.CreditsTab.GetSiblingIndex() + 1);

            Text creditsHeading = data.CreditsTab.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.text != null && t.text.Trim() == "CREDITS");
            Text creditsBody = data.CreditScrollRect != null && data.CreditScrollRect.content != null ? data.CreditScrollRect.content.GetComponent<Text>() : null;
            Text label = data.BloomToggle.transform.parent.GetComponentsInChildren<Text>(true).FirstOrDefault();
            Text titleStyle = creditsHeading ?? label;
            Text bodyStyle = creditsBody ?? label;

            if (creditsHeading != null)
            {
                Transform bar = creditsHeading.transform;
                while (bar.parent != null && bar.parent != (Transform)data.CreditsTab) bar = bar.parent;
                GameObject heading = UnityEngine.Object.Instantiate(bar.gameObject, _helpPanel, false);
                heading.name = "Heading";
                RectTransform h = (RectTransform)heading.transform;
                h.anchorMin = new Vector2(0f, 1f); h.anchorMax = new Vector2(1f, 1f); h.pivot = new Vector2(0.5f, 1f);
                h.anchoredPosition = Vector2.zero; h.sizeDelta = new Vector2(0f, 44f);
                foreach (Text t in heading.GetComponentsInChildren<Text>(true)) t.text = "TRICKS & TIPS";
            }

            _title = NewText("Title", titleStyle, 24, TextAnchor.MiddleCenter);
            Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -50f), new Vector2(-40f, 32f));

            GameObject pic = new GameObject("Picture", typeof(RectTransform));
            pic.transform.SetParent(_helpPanel, false);
            _picture = pic.AddComponent<Image>();
            _picture.preserveAspect = true;
            _picture.raycastTarget = false;
            Place(_picture.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(600f, 300f));

            _message = NewText("Text", bodyStyle, 17, TextAnchor.UpperCenter);
            _message.resizeTextForBestFit = true; _message.resizeTextMinSize = 12; _message.resizeTextMaxSize = 17;
            _message.horizontalOverflow = HorizontalWrapMode.Wrap; _message.verticalOverflow = VerticalWrapMode.Truncate;
            Place(_message.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -398f), new Vector2(-70f, 124f));

            _prev = NewButton(data, "PREVIOUS", -150f, () => Turn(-1));
            _next = NewButton(data, "NEXT", 150f, () => Turn(1));
            _counter = NewText("Page", label ?? bodyStyle, 18, TextAnchor.MiddleCenter);
            Place(_counter.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(120f, 30f));
            _counter.rectTransform.pivot = new Vector2(0.5f, 0f);

            panel.SetActive(false);
            _step = Mathf.Clamp(_step, 0, Pages().Count - 1);
            Log.Info("Options: Help tab added");
        }

        static Text NewText(string name, Text style, int size, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_helpPanel, false);
            Text t = go.AddComponent<Text>();
            if (style != null) { t.font = style.font; t.color = style.color; t.fontStyle = style.fontStyle; t.material = style.material; }
            t.fontSize = size;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, anchorMin.y >= 0.99f ? 1f : 0f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        /// <summary>A button in the window's own style (a copy of BACK, without its button picture).</summary>
        static Button NewButton(OptionsScreenData data, string text, float x, Action onClick)
        {
            GameObject go = UnityEngine.Object.Instantiate(data.BackButton.gameObject, _helpPanel, false);
            go.name = text;
            go.SetActive(true);
            Button b = go.GetComponent<Button>();
            OptionsExtras.MuteInspectorEvents(b.onClick);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(delegate { try { onClick(); } catch (Exception e) { Log.Exception("help page", e); } });
            Navigation nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;   // left / right turn the page instead
            foreach (Image img in go.GetComponentsInChildren<Image>(true))
                if (img.gameObject != go) UnityEngine.Object.Destroy(img.gameObject);              // the B-button picture
            foreach (Text t in go.GetComponentsInChildren<Text>(true))
            {
                t.text = text;
                RectTransform tr = t.rectTransform;
                tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = Vector2.zero; tr.offsetMax = Vector2.zero;
                t.alignment = TextAnchor.MiddleCenter;
            }
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, 8f);
            rt.sizeDelta = new Vector2(160f, 30f);
            return b;
        }

        public static void Turn(int direction)
        {
            int n = Pages().Count;
            if (n == 0) return;
            ShowStep(((_step + direction) % n + n) % n);
            try { DarkTonic.MasterAudio.MasterAudio.PlaySoundAndForget("SFX_UI_Menu_Confirm", 1f, null, 0f, null); } catch { }
        }

        static void ShowStep(int step)
        {
            List<Page> pages = Pages();
            if (pages.Count == 0 || _title == null) return;
            _step = Mathf.Clamp(step, 0, pages.Count - 1);
            Page p = pages[_step];
            _title.text = p.Title;
            _message.text = p.Message;
            _counter.text = (_step + 1) + "/" + pages.Count;
            Sprite sprite = null;
            try { sprite = Resources.Load<Sprite>("UI/HTP_images/" + p.Image); } catch (Exception e) { Log.Exception("tricks & tips picture", e); }
            _picture.sprite = sprite;
            _picture.enabled = sprite != null;
        }

        /// <summary>Left / right (stick, d-pad, arrow keys) turn the page while Help is on show.</summary>
        public static void Tick()
        {
            if (!HelpShown) return;
            var a = Prompts.MenuActions;
            if (a == null) return;
            if (a.Left.WasPressed) Turn(-1);
            else if (a.Right.WasPressed) Turn(1);
        }
    }
}
