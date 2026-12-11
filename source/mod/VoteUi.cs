// Decksplash Revived - vote to kick, in the pause menu of online matches, plus a banner everyone sees
// while a vote runs. The host's match server counts the votes (mod/Net/VoteKick.cs); this is only the screen side.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UI.Screens;
using Bossa.Skateyboard.UI;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    /// <summary>A title and a line of text above a menu panel's first button, in the game's fonts.</summary>
    public class PanelHeader
    {
        GameObject _root;
        Text _title, _body;
        string _shownTitle, _shownBody;

        public static PanelHeader Create(Transform parent)
        {
            PanelHeader h = new PanelHeader();
            h._root = new GameObject("DSR_PanelHeader", typeof(RectTransform));
            h._root.transform.SetParent(parent, false);
            LayoutElement le = h._root.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            RectTransform rt = (RectTransform)h._root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(720f, 10f);
            h._body = MakeText(h._root.transform, "Body", UiFonts.Body, BodySize);
            h._title = MakeText(h._root.transform, "Title", UiFonts.Title, 40);
            h.Set(null, null);
            return h;
        }

        static Text MakeText(Transform parent, string name, Font font, int size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            Text t = go.AddComponent<Text>();
            t.font = font ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.fontSize = size;
            t.alignment = TextAnchor.LowerLeft;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            Outline o = go.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(2f, -2f);
            Shadow s = go.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.45f); s.effectDistance = new Vector2(3f, -4f);
            return t;
        }

        public void Set(string title, string body)
        {
            if (_root == null) return;
            if (title == _shownTitle && body == _shownBody) return;
            _shownTitle = title; _shownBody = body;
            _title.text = title ?? "";
            _body.text = body ?? "";
            Layout();
        }

        void Layout()
        {
            RectTransform brt = _body.rectTransform, trt = _title.rectTransform;
            brt.anchoredPosition = Vector2.zero; brt.sizeDelta = new Vector2(0f, 10f);
            float bh = string.IsNullOrEmpty(_body.text) ? 0f : Mathf.Ceil(_body.preferredHeight) + 4f;
            brt.sizeDelta = new Vector2(0f, bh);
            trt.anchoredPosition = new Vector2(0f, bh + 2f); trt.sizeDelta = new Vector2(0f, 48f);
        }

        /// <summary>Keeps the header just above the panel's first button (call every frame: the grid lays out late), lined
        /// up with the button's text and always inside the screen.</summary>
        public void Place(Component firstButton)
        {
            if (_root == null || firstButton == null) return;
            RectTransform b = firstButton.transform as RectTransform;
            if (b == null) return;
            RectTransform rt = (RectTransform)_root.transform;
            RectTransform parent = rt.parent as RectTransform;
            Canvas canvas = _root.GetComponentInParent<Canvas>();
            RectTransform screen = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (parent == null || screen == null) return;
            Vector3[] c = new Vector3[4];
            // the button's text, not its (wider) frame
            Text label = firstButton.GetComponentInChildren<Text>();
            RectTransform textRt = label != null ? label.rectTransform : b;
            textRt.GetWorldCorners(c);
            Vector3 top = parent.InverseTransformPoint(b.TransformPoint(new Vector3(0f, b.rect.yMax, 0f)));
            Vector3 left = parent.InverseTransformPoint(c[0]);
            if (label != null)
            {
                float slack = Mathf.Max(0f, textRt.rect.width - label.preferredWidth);
                TextAnchor a = label.alignment;
                if (a == TextAnchor.UpperCenter || a == TextAnchor.MiddleCenter || a == TextAnchor.LowerCenter) left.x += slack * 0.5f;
                else if (a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight) left.x += slack;
            }
            screen.GetWorldCorners(c);
            float minX = parent.InverseTransformPoint(c[0]).x, maxX = parent.InverseTransformPoint(c[2]).x;
            float margin = (maxX - minX) * 0.03f;
            float x = Mathf.Clamp(left.x, minX + margin, maxX - margin - 320f);
            float width = Mathf.Clamp(Mathf.Max(b.rect.width * 1.35f, 640f), 320f, maxX - margin - x);
            if (Mathf.Abs(rt.sizeDelta.x - width) > 1f) { rt.sizeDelta = new Vector2(width, 10f); Layout(); }
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 pivotOffset = new Vector2(parent.rect.width * (0.5f - parent.pivot.x), parent.rect.height * (0.5f - parent.pivot.y));
            rt.anchoredPosition = new Vector2(x, top.y + 14f) - pivotOffset;
            // never up into the top bar (the player cards of the lobby): smaller text if a long note would reach it
            float maxY = parent.InverseTransformPoint(c[1]).y, minY = parent.InverseTransformPoint(c[0]).y;
            float room = maxY - (maxY - minY) * 0.14f - (top.y + 14f);
            int size = BodySize;
            while (Height() > room && _body.fontSize > 17) { _body.fontSize -= 2; Layout(); }
            while (_body.fontSize < size && HeightAt(_body.fontSize + 2) <= room) { _body.fontSize += 2; Layout(); }
        }

        const int BodySize = 25;

        /// <summary>The header's height (body and title).</summary>
        public float Height() { return _body.rectTransform.sizeDelta.y + 2f + 48f; }

        float HeightAt(int fontSize)
        {
            int was = _body.fontSize;
            _body.fontSize = fontSize; Layout();
            float h = Height();
            _body.fontSize = was; Layout();
            return h;
        }

        public void Destroy() { if (_root != null) UnityEngine.Object.Destroy(_root); _root = null; }
    }

    /// <summary>A line of big text at the top of the screen, over everything (vote to kick, host migration).</summary>
    public sealed class OverlayBanner
    {
        readonly string _name;
        readonly float _y;
        GameObject _root;
        Text _text;
        Image _back;
        string _shown;

        public OverlayBanner(string name, float y) { _name = name; _y = y; }
        public bool Visible { get { return _root != null && _root.activeSelf; } }

        public void Show(string text)
        {
            if (text == _shown && (text == null || _root != null)) return;
            _shown = text;
            if (text == null) { if (_root != null) _root.SetActive(false); return; }
            if (_root == null) Build();
            if (_root == null) return;
            _root.SetActive(true);
            _text.text = text;
            float h = _text.preferredHeight;
            ((RectTransform)_back.transform).sizeDelta = new Vector2(Mathf.Max(520f, _text.preferredWidth + 90f), h + 34f);
        }

        void Build()
        {
            try
            {
                _root = new GameObject(_name);
                UnityEngine.Object.DontDestroyOnLoad(_root);
                Canvas c = _root.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 900;
                CanvasScaler cs = _root.AddComponent<CanvasScaler>();
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920f, 1080f);
                cs.matchWidthOrHeight = 0.5f;
                GameObject back = new GameObject("Back", typeof(RectTransform));
                back.transform.SetParent(_root.transform, false);
                RectTransform brt = (RectTransform)back.transform;
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.anchoredPosition = new Vector2(0f, _y);
                _back = back.AddComponent<Image>();
                _back.sprite = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(sp => sp != null && sp.name == "UI_MenuSelectionBar_02");
                _back.color = new Color(0f, 0f, 0f, 0.62f);
                _back.raycastTarget = false;
                GameObject tgo = new GameObject("Text", typeof(RectTransform));
                tgo.transform.SetParent(back.transform, false);
                RectTransform trt = (RectTransform)tgo.transform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(30f, 10f); trt.offsetMax = new Vector2(-30f, -10f);
                _text = tgo.AddComponent<Text>();
                _text.font = UiFonts.Title ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                _text.fontSize = 30;
                _text.alignment = TextAnchor.MiddleCenter;
                _text.color = Color.white;
                _text.supportRichText = true;
                _text.horizontalOverflow = HorizontalWrapMode.Overflow;
                _text.verticalOverflow = VerticalWrapMode.Overflow;
                _text.raycastTarget = false;
                Outline o = tgo.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(2f, -2f);
            }
            catch (Exception e) { Log.Exception("banner " + _name, e); _root = null; }
        }
    }

    public static class VoteUi
    {
        sealed class Vote
        {
            public int State, Target, Starter, Yes, No, Needed, Eligible, Seconds;
            public string Name = "", Message = "";
            public int[] Voters = new int[0];
            public float At;
            public int SecondsLeft { get { return Mathf.Max(0, Seconds - Mathf.FloorToInt(Time.unscaledTime - At)); } }
        }

        static Vote _vote;                // the running vote (State 1), or null
        static string _result;            // "X was voted out." for a few seconds
        static float _resultUntil;
        static string _denied;            // the host refused our request: shown in the panel
        static float _deniedUntil;
        static bool _asked;               // we asked for a vote and are waiting for the host

        // pause menu
        static PauseScreenData _data;
        static IPauseScreen _screen;
        static IMenuInputController _mi;
        public static IMenuInputController PauseInput { get { return _mi; } }
        static UIButton _voteButton;
        static GameObject _panel;
        static CanvasGroup _mainGroup;
        static Action _savedCancel;
        static List<UIButton> _buttons;
        static PanelHeader _header;
        static string _shownKey;
        static List<int> _targets = new List<int>();

        // banner

        public static bool Available { get { return NetLink.Online && PhotonNetwork.inRoom; } }

        public static void Reset()
        {
            _vote = null; _result = null; _denied = null; _asked = false;
            ClosePanel(false);
            SetBanner(null);
        }

        static int I(object o) { try { return Convert.ToInt32(o); } catch { return 0; } }

        /// <summary>The host's vote news (event 182).</summary>
        public static void OnStatus(object[] s)
        {
            if (s == null || s.Length < 11) return;
            Vote v = new Vote
            {
                State = I(s[0]), Target = I(s[1]), Name = s[2] as string ?? "", Starter = I(s[3]), Yes = I(s[4]), No = I(s[5]),
                Needed = I(s[6]), Eligible = I(s[7]), Seconds = I(s[8]), Message = s[10] as string ?? "", At = Time.unscaledTime,
            };
            int[] voters = s[9] as int[];
            if (voters == null && s[9] is object[]) voters = ((object[])s[9]).Select(I).ToArray();
            v.Voters = voters ?? new int[0];
            switch (v.State)
            {
                case VoteKick.State_Active: _vote = v; _asked = false; break;
                case VoteKick.State_Passed:
                case VoteKick.State_Failed:
                    _vote = null; _asked = false;
                    _result = v.Message; _resultUntil = Time.unscaledTime + 5f;
                    Log.Info("Vote: " + v.Message);
                    break;
                case VoteKick.State_Denied:
                    _asked = false;
                    _denied = v.Message; _deniedUntil = Time.unscaledTime + 6f;
                    Log.Info("Vote refused: " + v.Message);
                    break;
            }
        }

        static int Me { get { return PhotonNetwork.player != null ? PhotonNetwork.player.ID : -1; } }
        static bool CanVote(Vote v) { return v != null && v.Target != Me && !v.Voters.Contains(Me); }

        static void Send(int a, int b)
        {
            try { PhotonNetwork.RaiseEvent(DsrEvents.VoteRequest, new int[] { a, b }, true, null); }
            catch (Exception e) { Log.Exception("send vote", e); }
        }

        // ---------------- pause menu ----------------
        /// <summary>PauseScreen constructor (online matches): Resume, Vote to Kick, Options, Exit.</summary>
        public static object PauseButtons(object dataObj, string[] texts)
        {
            PauseScreenData data = (PauseScreenData)dataObj;
            if (!Available) return data.SetButtonTexts(texts);
            try
            {
                List<string> all = new List<string>(texts);
                int at = all.IndexOf("Options");
                if (at < 0) at = Mathf.Min(1, all.Count);
                all.Insert(at, "Vote to Kick");
                List<UIButton> created = data.SetButtonTexts(all.ToArray());
                _data = data;
                _voteButton = created[at];
                _voteButton.GetComponent<Button>().onClick.AddListener(OpenPanel);
                created.RemoveAt(at);
                return created;
            }
            catch (Exception e)
            {
                Log.Exception("vote button", e);
                return data.SetButtonTexts(texts);
            }
        }

        public static void OnPauseShow(object screen, object menuInput)
        {
            ClosePanel(false);   // a fresh pause menu always starts on its own buttons
            _mi = menuInput as IMenuInputController;
            _screen = screen as IPauseScreen;
        }

        /// <summary>The pause menu closed (pause button) with our list open: put back what the game expects.</summary>
        static void PauseHidden()
        {
            Action resume = null;
            try { resume = R.Get<Action>(_screen, "_onResume"); } catch { }
            Action saved = _savedCancel;
            ClosePanel(false);
            if (_mi != null) _mi.OnCancel = resume != null ? (Action)Delegate.Remove(saved, resume) : saved;
        }

        static void OpenPanel()
        {
            try
            {
                if (_data == null || _panel != null || !Available) return;
                RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
                GameObject panel = UnityEngine.Object.Instantiate(parent.gameObject, parent.parent, false);
                panel.name = "DSR_VotePanel";
                for (int i = panel.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
                CanvasGroup cloned = panel.GetComponent<CanvasGroup>();
                if (cloned != null) { cloned.alpha = 1f; cloned.interactable = true; cloned.blocksRaycasts = true; }
                panel.transform.SetSiblingIndex(parent.GetSiblingIndex() + 1);
                _panel = panel;
                _mainGroup = parent.GetComponent<CanvasGroup>() ?? parent.gameObject.AddComponent<CanvasGroup>();
                _mainGroup.alpha = 0f; _mainGroup.interactable = false; _mainGroup.blocksRaycasts = false;
                _header = PanelHeader.Create(panel.transform);
                if (_mi != null) { _savedCancel = _mi.OnCancel; _mi.OnCancel = delegate { ClosePanel(true); }; }
                _shownKey = null;
                RefreshPanel();
            }
            catch (Exception e) { Log.Exception("vote panel", e); ClosePanel(true); }
        }

        static void ClosePanel(bool select)
        {
            try
            {
                if (_panel == null) return;
                UnityEngine.Object.Destroy(_panel);
                _panel = null; _buttons = null; _header = null; _shownKey = null;
                if (_mainGroup != null) { _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true; _mainGroup = null; }
                if (_mi != null)
                {
                    _mi.OnCancel = _savedCancel;
                    if (select && _voteButton) _mi.CurrentSelectable = _voteButton.GetComponent<Selectable>();
                }
                _savedCancel = null;
            }
            catch (Exception e) { Log.Exception("close vote panel", e); }
        }

        /// <summary>Which buttons the panel needs now (rebuilt only when that changes).</summary>
        static void RefreshPanel()
        {
            if (_panel == null) return;
            Vote v = _vote;
            string title, body;
            string[] texts;
            Action<int> click;
            if (v != null)
            {
                bool target = v.Target == Me, can = CanVote(v);
                title = target ? "VOTE TO KICK YOU" : "KICK " + v.Name.ToUpperInvariant() + "?";
                body = VoteLine(v) + (target ? "\nThe other players are deciding." : can ? "\nMost players must vote yes." : "\nYou've voted.");
                texts = can ? new[] { "Vote Yes", "Vote No", "Back" } : new[] { "Back" };
                click = can ? (Action<int>)(i => { if (i == 0) Send(2, 1); else if (i == 1) Send(2, 0); else ClosePanel(true); }) : (i => ClosePanel(true));
                Build("vote:" + can, texts, click);
            }
            else
            {
                PhotonPlayer[] others = PhotonNetwork.otherPlayers.Where(p => p != null && !p.isMasterClient).OrderBy(p => p.ID).ToArray();
                title = "VOTE TO KICK";
                if (_asked) body = "Asking the host...";
                else if (Time.unscaledTime < _deniedUntil && _denied != null) body = _denied;
                else if (others.Length == 0) body = PhotonNetwork.isMasterClient ? "There's no one else in the match." : "Only the host is here, and the host can't be voted out.";
                else body = "Pick a player. They're removed if most of the others vote yes.";
                string key = "pick:" + string.Join(",", others.Select(p => p.ID + "=" + p.name).ToArray());
                _targets = others.Select(p => p.ID).ToList();
                List<string> l = others.Select(p => Util.Blank(p.name) ? "Player " + p.ID : p.name).ToList();
                l.Add("Back");
                Build(key, l.ToArray(), i =>
                {
                    if (i < _targets.Count && !_asked) { _asked = true; _denied = null; Send(1, _targets[i]); }
                    else if (i >= _targets.Count) ClosePanel(true);
                });
            }
            if (_header != null) _header.Set(title, body);
        }

        static void Build(string key, string[] texts, Action<int> click)
        {
            if (key == _shownKey) return;
            _shownKey = key;
            for (int i = _panel.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = _panel.transform.GetChild(i);
                if (c.name != "DSR_PanelHeader") UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
            RectTransform parent = R.Get<RectTransform>(_data, "_buttonParent");
            Selectable[] saved = _data.Buttons;
            R.Set(_data, "_buttonParent", _panel.GetComponent<RectTransform>());
            try { _buttons = _data.SetButtonTexts(texts); }
            finally { R.Set(_data, "_buttonParent", parent); _data.Buttons = saved; }
            for (int i = 0; i < _buttons.Count; i++)
            {
                int idx = i;
                _buttons[i].GetComponent<Button>().onClick.AddListener(delegate { try { click(idx); } catch (Exception e) { Log.Exception("vote panel click", e); } });
            }
            if (_mi != null && _buttons.Count > 0) _mi.CurrentSelectable = _buttons[0].GetComponent<Selectable>();
        }

        static string VoteLine(Vote v)
        {
            return "Yes " + v.Yes + "  ·  No " + v.No + "  ·  " + v.Needed + " needed  ·  " + v.SecondsLeft + "s";
        }

        // ---------------- every frame ----------------
        public static void Tick()
        {
            if (!Available)
            {
                if (_vote != null || _bannerUi.Visible) { _vote = null; SetBanner(null); }
                return;
            }
            if (_vote != null && _vote.SecondsLeft <= 0 && Time.unscaledTime - _vote.At > _vote.Seconds + 3f) _vote = null;   // the host went quiet
            if (_panel != null)
            {
                bool showing = true;
                try { showing = _screen == null || _screen.IsShowing; } catch { }
                if (!showing || !_panel.activeInHierarchy) { PauseHidden(); return; }
                try
                {
                    RefreshPanel();
                    if (_header != null && _buttons != null && _buttons.Count > 0 && _buttons[0]) _header.Place(_buttons[0]);
                }
                catch (Exception e) { Log.Exception("vote panel", e); ClosePanel(true); }
            }
            string banner = null;
            if (_vote != null)
            {
                bool target = _vote.Target == Me;
                banner = (target ? "<b>VOTE TO KICK YOU</b>" : "<b>VOTE TO KICK " + Esc(_vote.Name).ToUpperInvariant() + "</b>") + "\n" + VoteLine(_vote);
                if (CanVote(_vote)) banner += "\nPause > Vote to Kick to vote";
            }
            else if (_result != null && Time.unscaledTime < _resultUntil) banner = Esc(_result);
            SetBanner(banner);
        }

        static string Esc(string s) { return (s ?? "").Replace("<", "‹").Replace(">", "›"); }

        static readonly OverlayBanner _bannerUi = new OverlayBanner("DSR_VoteBanner", -70f);
        static void SetBanner(string text) { _bannerUi.Show(text); }
    }

    /// <summary>Pause menu Exit asks first: "Leave the match?" with Yes / No, in the pause menu's own buttons.</summary>
    public static class PauseConfirm
    {
        static GameObject _panel;
        static CanvasGroup _mainGroup;
        static PanelHeader _header;
        static Action _savedCancel;
        static UIButton _origin;
        static object _data;
        static bool _confirmed;
        static float _openedAt;

        /// <summary>PauseScreenData.Exit: true = skip the game's exit (the question is shown instead).</summary>
        public static bool BeforeExit(object dataObj)
        {
            if (_confirmed) { _confirmed = false; return false; }
            try
            {
                PauseScreenData data = dataObj as PauseScreenData;
                if (data == null) return false;
                if (_panel != null) return true;
                Open(data);
                return _panel != null;
            }
            catch (Exception e) { Log.Exception("leave question", e); Close(); return false; }
        }

        static void Open(PauseScreenData data)
        {
            RectTransform parent = R.Get<RectTransform>(data, "_buttonParent");
            if (parent == null) return;
            GameObject panel = UnityEngine.Object.Instantiate(parent.gameObject, parent.parent, false);
            panel.name = "DSR_LeavePanel";
            for (int i = panel.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
            CanvasGroup cloned = panel.GetComponent<CanvasGroup>();
            if (cloned != null) { cloned.alpha = 1f; cloned.interactable = true; cloned.blocksRaycasts = true; }
            panel.transform.SetSiblingIndex(parent.GetSiblingIndex() + 1);
            _panel = panel;
            _data = data;
            _openedAt = Time.unscaledTime;
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            _origin = sel != null ? sel.GetComponentInParent<UIButton>() : null;
            _mainGroup = parent.GetComponent<CanvasGroup>() ?? parent.gameObject.AddComponent<CanvasGroup>();
            _mainGroup.alpha = 0f; _mainGroup.interactable = false; _mainGroup.blocksRaycasts = false;
            _header = PanelHeader.Create(panel.transform);
            IMenuInputController mi = VoteUi.PauseInput;
            if (mi != null) { _savedCancel = mi.OnCancel; mi.OnCancel = Close; }
            // the pause menu's own button builder, pointed at the panel for a moment
            Selectable[] saved = data.Buttons;
            R.Set(data, "_buttonParent", panel.GetComponent<RectTransform>());
            List<UIButton> buttons;
            try { buttons = data.SetButtonTexts(new[] { "Yes, Leave", "No" }); }
            finally { R.Set(data, "_buttonParent", parent); data.Buttons = saved; }
            buttons[0].GetComponent<Button>().onClick.AddListener(Yes);
            buttons[1].GetComponent<Button>().onClick.AddListener(Close);
            _header.Set("LEAVE?", "Are you sure you want to leave? You'll go back to the main menu.");
            if (mi != null) mi.CurrentSelectable = buttons[1].GetComponent<Selectable>();
            Runtime.Defer(delegate { if (_header != null && buttons[0]) _header.Place(buttons[0]); });
        }

        static void Yes()
        {
            if (Time.unscaledTime - _openedAt < 0.2f) return;
            object data = _data;
            Close();
            Log.Info("Leave confirmed");
            _confirmed = true;
            try { R.Call(data, "Exit"); }
            catch (Exception e) { _confirmed = false; Log.Exception("leave", e); }
        }

        public static void Close()
        {
            try
            {
                if (_panel == null) return;
                UnityEngine.Object.Destroy(_panel);
                _panel = null; _header = null;
                if (_mainGroup != null) { _mainGroup.alpha = 1f; _mainGroup.interactable = true; _mainGroup.blocksRaycasts = true; _mainGroup = null; }
                IMenuInputController mi = VoteUi.PauseInput;
                if (mi != null)
                {
                    mi.OnCancel = _savedCancel;
                    if (_origin) mi.CurrentSelectable = _origin.GetComponent<Selectable>();
                }
                _savedCancel = null; _origin = null; _data = null;
            }
            catch (Exception e) { Log.Exception("close leave question", e); }
        }

        /// <summary>Every frame: keeps the title above the buttons; a closed pause menu takes the question with it.</summary>
        public static void Tick()
        {
            if (_panel == null) return;
            if (!_panel.activeInHierarchy) { Close(); return; }
            if (_header != null && _panel.transform.childCount > 1)
            {
                UIButton first = _panel.GetComponentInChildren<UIButton>();
                if (first != null) _header.Place(first);
            }
        }
    }
}
