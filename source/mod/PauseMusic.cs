// Decksplash Revived 1.6 - a small music player on the right of the pause menu:
// song and artist, PREV / PAUSE-PLAY / NEXT, time and length, and a progress bar you can click, drag,
// or (with a controller or the arrow keys) select and scrub with left / right.
// Built from the pause screen's own button prefab, fonts and brush-stroke bar so it matches the game.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UI.Screens;

namespace DeckSplashRevival
{
    public static class PauseMusic
    {
        /// <summary>PauseScreen.Show (prefix): build the player once per pause screen, then refresh it.</summary>
        public static void OnPauseShow(object screen, object menuInput)
        {
            try
            {
                PauseScreenData data = R.Get<PauseScreenData>(screen, "_pauseScreenData");
                if (data == null) return;
                PauseMusicView view = data.GetComponentInChildren<PauseMusicView>(true);
                if (view == null) view = PauseMusicView.Build(data);
                if (view == null) return;
                view.Screen = screen as IPauseScreen;
                view.Input = menuInput as IMenuInputController;
                view.Data = data;
                view.Refresh(true);
            }
            catch (Exception e) { Log.Exception("pause music player", e); }
        }

        public static string Clock(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds)) return "-:--";
            int s = (int)Math.Floor(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }

    /// <summary>The progress bar: click or drag to jump; selected with a controller, left / right scrub.</summary>
    public class SeekBar : Selectable, IDragHandler, IInitializePotentialDragHandler
    {
        public PauseMusicView View;
        public bool Selected { get; private set; }

        public override void OnSelect(BaseEventData e) { base.OnSelect(e); Selected = true; }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); Selected = false; }

        float FractionAt(PointerEventData e)
        {
            RectTransform rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return -1;
            Rect r = rt.rect;
            return Mathf.Clamp01((local.x - r.xMin) / Mathf.Max(1f, r.width));
        }

        public override void OnPointerDown(PointerEventData e)
        {
            base.OnPointerDown(e);
            if (e.button != PointerEventData.InputButton.Left || View == null) return;
            float f = FractionAt(e);
            if (f >= 0) View.Drag(f);
        }

        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || View == null) return;
            float f = FractionAt(e);
            if (f >= 0) View.Drag(f);
        }

        public override void OnPointerUp(PointerEventData e)
        {
            base.OnPointerUp(e);
            if (e.button == PointerEventData.InputButton.Left && View != null) View.CommitSeek();
        }
    }

    public class PauseMusicView : MonoBehaviour
    {
        public IPauseScreen Screen;
        public IMenuInputController Input;
        public PauseScreenData Data;

        Text _header, _title, _artist, _time, _hint, _idle;
        Image _track, _fill, _knob;
        SeekBar _bar;
        Button _prev, _play, _next;
        Text[] _playTexts;
        GameObject _controls;
        Selectable[] _pauseButtons = new Selectable[0];
        string _shownTitle, _shownArtist, _shownTime, _shownPlay;
        bool _shownHasSong = true, _wired;
        // scrubbing: where the bar is being dragged to before the song jumps there
        double _pending = -1;
        float _pendingAt, _holdStart, _repeatAt;
        int _holdDir;
        Song _pendingSong;

        const float Width = 560f;

        // ---------------- building ----------------
        static Text MakeText(Transform parent, string name, Font font, int size, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta, bool outline)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            Text t = go.AddComponent<Text>();
            t.font = font ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (outline)
            {
                Outline o = go.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.75f); o.effectDistance = new Vector2(2f, -2f);
                Shadow s = go.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.45f); s.effectDistance = new Vector2(3f, -4f);
            }
            return t;
        }

        static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            Image i = go.AddComponent<Image>();
            i.sprite = sprite; i.color = color; i.raycastTarget = false;
            return i;
        }

        Button MakeButton(Selectable prefab, Transform parent, string label, float x, float width, Action onClick, out Text[] texts)
        {
            GameObject go = Instantiate(prefab.gameObject);
            go.name = "DSR_Music_" + label;
            go.transform.SetParent(parent, false);
            go.SetActive(true);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width, 47f);
            rt.anchoredPosition = new Vector2(x, 0f);
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            texts = go.GetComponentsInChildren<Text>(true).Where(t => t.transform.parent == go.transform).ToArray();
            foreach (Text t in texts)
            {
                t.text = label;
                t.alignment = TextAnchor.MiddleCenter;
                // the prefab's texts are sized for wide menu buttons; shrink to fit these small ones
                t.resizeTextMaxSize = t.fontSize;
                t.resizeTextMinSize = Math.Min(18, t.fontSize);
                t.resizeTextForBestFit = true;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                RectTransform trt = (RectTransform)t.transform;
                trt.offsetMin = new Vector2(6f, trt.offsetMin.y);
                trt.offsetMax = new Vector2(-6f, trt.offsetMax.y);
            }
            Button b = go.GetComponent<Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++) b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => { try { onClick(); } catch (Exception e) { Log.Exception("music button " + label, e); } });
            return b;
        }

        public static PauseMusicView Build(PauseScreenData data)
        {
            Selectable prefab = R.Get<Selectable>(data, "_buttonPrefab");
            if (prefab == null) { Log.Warn("Pause music player: no button prefab"); return null; }
            Sprite brush = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s != null && s.name == "UI_MenuSelectionBar_02");
            Sprite circle = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s != null && s.name == "CircleWithAlpha");

            GameObject root = new GameObject("DSR_MusicPlayer", typeof(RectTransform));
            root.transform.SetParent(data.transform, false);
            RectTransform rrt = (RectTransform)root.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(1f, 0.5f);
            rrt.pivot = new Vector2(1f, 0.5f);
            rrt.sizeDelta = new Vector2(Width, 300f);
            rrt.anchoredPosition = new Vector2(-90f, -10f);
            PauseMusicView v = root.AddComponent<PauseMusicView>();
            Font title = UiFonts.Title, body = UiFonts.Body;
            Vector2 top = new Vector2(0.5f, 1f);

            v._header = MakeText(root.transform, "Header", title, 44, TextAnchor.MiddleLeft, top, top, new Vector2(0, -24), new Vector2(Width, 50), true);
            v._header.text = "NOW PLAYING";
            v._title = MakeText(root.transform, "Song", title, 34, TextAnchor.MiddleLeft, top, top, new Vector2(0, -74), new Vector2(Width, 42), true);
            v._title.horizontalOverflow = HorizontalWrapMode.Wrap;
            v._title.resizeTextForBestFit = true; v._title.resizeTextMinSize = 18; v._title.resizeTextMaxSize = 34;
            v._artist = MakeText(root.transform, "Artist", body, 26, TextAnchor.MiddleLeft, top, top, new Vector2(0, -110), new Vector2(Width, 30), true);
            v._artist.color = new Color(1f, 1f, 1f, 0.85f);
            v._artist.horizontalOverflow = HorizontalWrapMode.Wrap;
            v._artist.resizeTextForBestFit = true; v._artist.resizeTextMinSize = 16; v._artist.resizeTextMaxSize = 26;
            v._idle = MakeText(root.transform, "Idle", body, 26, TextAnchor.MiddleLeft, top, top, new Vector2(0, -80), new Vector2(Width, 34), true);
            v._idle.gameObject.SetActive(false);

            // everything that only makes sense with a song loaded
            GameObject controls = new GameObject("Controls", typeof(RectTransform));
            controls.transform.SetParent(root.transform, false);
            RectTransform crt = (RectTransform)controls.transform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            v._controls = controls;

            // progress bar: the game's brush-stroke bar as track and fill
            GameObject barGo = new GameObject("SeekBar", typeof(RectTransform));
            barGo.transform.SetParent(controls.transform, false);
            RectTransform brt = (RectTransform)barGo.transform;
            brt.anchorMin = brt.anchorMax = top; brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(Width, 34f); brt.anchoredPosition = new Vector2(0, -154);
            Image hit = barGo.AddComponent<Image>();               // invisible, catches the mouse over the whole bar
            hit.color = new Color(1, 1, 1, 0);
            v._track = MakeImage(barGo.transform, "Track", brush, new Color(0f, 0f, 0f, 0.45f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            v._fill = MakeImage(barGo.transform, "Fill", brush, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            if (brush != null) { v._fill.type = Image.Type.Filled; v._fill.fillMethod = Image.FillMethod.Horizontal; v._fill.fillOrigin = 0; }
            else { v._track.color = new Color(0, 0, 0, 0.45f); }
            v._knob = MakeImage(barGo.transform, "Knob", circle, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(26, 26));
            v._knob.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);
            v._bar = barGo.AddComponent<SeekBar>();
            v._bar.View = v;
            v._bar.targetGraphic = hit;
            v._bar.transition = Selectable.Transition.None;

            v._time = MakeText(controls.transform, "Time", body, 24, TextAnchor.MiddleRight, top, top, new Vector2(0, -192), new Vector2(Width, 28), true);
            v._hint = MakeText(controls.transform, "Hint", body, 22, TextAnchor.MiddleLeft, top, top, new Vector2(0, -192), new Vector2(Width, 28), true);
            v._hint.text = "LEFT / RIGHT: SKIP THROUGH THE SONG";
            v._hint.color = new Color(1f, 1f, 1f, 0.8f);
            v._hint.gameObject.SetActive(false);

            // PREV  PAUSE  NEXT, from the pause menu's own button
            GameObject row = new GameObject("Buttons", typeof(RectTransform));
            row.transform.SetParent(controls.transform, false);
            RectTransform rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = new Vector2(0f, 0f); rowRt.anchorMax = new Vector2(1f, 0f); rowRt.pivot = new Vector2(0.5f, 0f);
            rowRt.sizeDelta = new Vector2(0, 47f); rowRt.anchoredPosition = new Vector2(0, 8f);
            Text[] unused;
            v._prev = v.MakeButton(prefab, row.transform, "PREV", -185f, 170f, () => { MusicDirector.Previous(); v.AfterSongChange(); }, out unused);
            v._play = v.MakeButton(prefab, row.transform, "PAUSE", 0f, 190f, () => { MusicDirector.TogglePause(); v.Refresh(true); }, out v._playTexts);
            v._next = v.MakeButton(prefab, row.transform, "NEXT", 185f, 170f, () => { MusicDirector.Next(); v.AfterSongChange(); }, out unused);
            Log.Info("Pause menu: music player added");
            return v;
        }

        void AfterSongChange()
        {
            _pending = -1;
            Toasts.HideNowPlaying();      // the player already shows the new song
            Refresh(true);
        }

        // ---------------- navigation (keyboard / controller) ----------------
        static void SetNav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            if (s == null) return;
            Navigation n = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
            s.navigation = n;
        }

        void Wire(bool hasSong)
        {
            // the pause menu's own buttons, top to bottom
            Selectable[] buttons = Data != null ? (Data.Buttons ?? new Selectable[0]) : new Selectable[0];
            _pauseButtons = buttons.Where(b => b != null && b.gameObject.activeSelf).ToArray();
            for (int i = 0; i < _pauseButtons.Length; i++)
            {
                Selectable b = _pauseButtons[i];
                SetNav(b, i > 0 ? _pauseButtons[i - 1] : null, i < _pauseButtons.Length - 1 ? _pauseButtons[i + 1] : null, null, hasSong ? (Selectable)_play : null);
            }
            Selectable back = _pauseButtons.Length > 0 ? _pauseButtons[0] : null;
            // left / right on the bar scrub the song, so they don't move away from it
            SetNav(_bar, null, _play, null, null);
            SetNav(_prev, _bar, null, back, _play);
            SetNav(_play, _bar, null, _prev, _next);
            SetNav(_next, _bar, null, _play, null);
            _wired = true;
        }

        // ---------------- updating ----------------
        bool Showing
        {
            get
            {
                try
                {
                    if (Screen != null && !Screen.IsShowing) return false;
                    CanvasGroup g = Data != null ? Data.CanvasGroup : null;
                    return g == null || (g.interactable && g.alpha > 0.5f);
                }
                catch { return false; }
            }
        }

        bool UsingMouse
        {
            get { try { return Input != null && (int)Input.LastInputType == 3; } catch { return false; } }
        }

        public void Drag(float fraction)
        {
            double d = MusicDirector.Duration;
            if (d <= 0) return;
            _pending = fraction * d;
            _pendingAt = Time.unscaledTime;
            _pendingSong = MusicDirector.Current;
        }

        public void CommitSeek()
        {
            if (_pending < 0) return;
            if (_pendingSong == MusicDirector.Current) MusicDirector.Seek(_pending);
            _pending = -1;
            Refresh(false);
        }

        void Step(int dir, double seconds)
        {
            double d = MusicDirector.Duration;
            double from = _pending >= 0 ? _pending : MusicDirector.Position;
            double to = from + dir * seconds;
            if (to < 0) to = 0;
            if (d > 0 && to > d - 0.5) to = Math.Max(0, d - 0.5);
            _pending = to;
            _pendingAt = Time.unscaledTime;
            _pendingSong = MusicDirector.Current;
        }

        bool BarIsCurrent
        {
            get
            {
                try { return _bar != null && _bar.Selected && Input != null && Input.CurrentSelectable == (Selectable)_bar; }
                catch { return false; }
            }
        }

        void ScrubInput()
        {
            bool selected = BarIsCurrent && Showing && !UsingMouse && MusicDirector.HasSong;
            if (_hint != null && _hint.gameObject.activeSelf != selected) _hint.gameObject.SetActive(selected);
            if (!selected) { _holdDir = 0; return; }
            float axis = 0f;
            MainMenuInputBindings.MainMenuInputActionSet set = null;
            try { set = Input != null ? Input.MenuInput : null; } catch { }
            if (set == null) set = Prompts.MenuActions;
            if (set != null) axis = set.Right.Value - set.Left.Value;
            if (Mathf.Abs(axis) < 0.5f)
            {
                if (UnityEngine.Input.GetKey(KeyCode.RightArrow)) axis = 1f;
                else if (UnityEngine.Input.GetKey(KeyCode.LeftArrow)) axis = -1f;
            }
            int dir = axis > 0.5f ? 1 : axis < -0.5f ? -1 : 0;
            float now = Time.unscaledTime;
            if (dir == 0)
            {
                if (_holdDir != 0 && _pending >= 0) CommitSeek();      // let go: jump there
                _holdDir = 0;
                return;
            }
            if (dir != _holdDir)
            {
                _holdDir = dir; _holdStart = now; _repeatAt = now + 0.35f;
                Step(dir, 5);
            }
            else if (now >= _repeatAt)
            {
                _repeatAt = now + 0.1f;
                Step(dir, now - _holdStart > 1.5f ? 10 : 5);       // held: faster
            }
        }

        void Update()
        {
            ScrubInput();
            // a click or drag with the mouse is committed on release; a scrub that stopped moving is committed too
            if (_pending >= 0 && _holdDir == 0 && !UnityEngine.Input.GetMouseButton(0) && Time.unscaledTime - _pendingAt > 0.25f) CommitSeek();
            Refresh(false);
        }

        public void Refresh(bool force)
        {
            bool has = MusicDirector.HasSong;
            Song s = MusicDirector.Current;
            if (force || has != _shownHasSong || !_wired)
            {
                _shownHasSong = has;
                _controls.SetActive(has);
                _idle.gameObject.SetActive(!has);
                _title.gameObject.SetActive(has);
                _artist.gameObject.SetActive(has);
                _header.text = has ? "NOW PLAYING" : "MY MUSIC";
                Wire(has);
                force = true;
            }
            if (!has)
            {
                string why = MusicDirector.IdleReason();
                if (_idle.text != why) _idle.text = why;
                return;
            }
            string title = s != null ? s.Title : "", artist = s != null ? s.Artist : "";
            if (force || title != _shownTitle) { _title.text = string.IsNullOrEmpty(title) ? "Unknown song" : title; _shownTitle = title; }
            if (force || artist != _shownArtist) { _artist.text = string.IsNullOrEmpty(artist) ? "" : artist; _shownArtist = artist; }
            if (_pendingSong != null && _pendingSong != s) _pending = -1;
            double d = MusicDirector.Duration;
            double p = _pending >= 0 ? _pending : MusicDirector.Position;
            if (d > 0) p = Math.Min(p, d);
            string time = PauseMusic.Clock(p) + (d > 0 ? " / " + PauseMusic.Clock(d) : "");
            if (time != _shownTime) { _time.text = time; _shownTime = time; }
            float f = d > 0 ? Mathf.Clamp01((float)(p / d)) : 0f;
            _fill.fillAmount = f;
            RectTransform bar = (RectTransform)_bar.transform;
            ((RectTransform)_knob.transform).anchoredPosition = new Vector2(f * bar.rect.width, 0f);
            bool sel = BarIsCurrent && !UsingMouse;
            _knob.transform.localScale = Vector3.one * (sel ? 1.35f : 1f);
            _track.color = new Color(0f, 0f, 0f, sel ? 0.65f : 0.45f);
            string play = MusicDirector.Paused ? "PLAY" : "PAUSE";
            if (play != _shownPlay) { foreach (Text t in _playTexts) t.text = play; _shownPlay = play; }
        }
    }
}
