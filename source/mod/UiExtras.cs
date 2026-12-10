// DeckSplash Revival 1.4 - on-screen cards: "Now Playing" for your music and the level-up loot box notice
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeckSplashRevival
{
    /// <summary>The game's own fonts, found once its UI has loaded them.</summary>
    public static class UiFonts
    {
        static Font _title, _body;
        static float _nextTry;

        static void Find()
        {
            if ((_title != null && _body != null) || Time.realtimeSinceStartup < _nextTry) return;
            _nextTry = Time.realtimeSinceStartup + 3f;
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (f == null) continue;
                if (_title == null && f.name == "Days Sans Black") _title = f;
                if (_body == null && (f.name == "Tofino Medium" || f.name == "Tofino Regular")) _body = f;
            }
        }

        public static Font Title { get { Find(); return _title; } }
        public static Font Body { get { Find(); return _body ?? _title; } }
    }

    public class Toasts : MonoBehaviour
    {
        static Toasts _inst;
        static readonly Color[] Accents =
        {
            new Color(1f, 0.82f, 0.25f), new Color(1f, 0.24f, 0.6f), new Color(0.13f, 0.82f, 0.78f),
            new Color(0.54f, 0.36f, 1f), new Color(0.65f, 1f, 0.24f)
        };

        // now playing
        string _song, _artist, _songFit, _artistFit;
        float _songShown = -100f, _fitScale;
        Color _accent = Accents[0];
        int _accentIdx;
        // level up
        string _levelTitle, _levelSub;
        float _levelShown = -100f;

        Texture2D _panel, _bar, _note;
        GUIStyle _small, _big, _body, _levelBig, _levelBody, _bg;

        static Toasts Inst
        {
            get
            {
                if (_inst == null)
                {
                    GameObject go = new GameObject("DSR_Toasts");
                    DontDestroyOnLoad(go);
                    _inst = go.AddComponent<Toasts>();
                }
                return _inst;
            }
        }

        public static void NowPlaying(string song, string artist)
        {
            try
            {
                Toasts t = Inst;
                t._song = song ?? ""; t._artist = artist ?? "";
                t._songFit = null; t._artistFit = null;
                t._songShown = Time.realtimeSinceStartup;
                t._accentIdx = (t._accentIdx + 1) % Accents.Length;
                t._accent = Accents[t._accentIdx];
            }
            catch (Exception e) { Log.Exception("now playing card", e); }
        }

        public static void HideNowPlaying() { if (_inst != null && Time.realtimeSinceStartup - _inst._songShown < 6.5f) _inst._songShown = Time.realtimeSinceStartup - 6.5f; }

        public static void LevelUp(string title, string sub)
        {
            try { Toasts t = Inst; t._levelTitle = title; t._levelSub = sub; t._levelShown = Time.realtimeSinceStartup; }
            catch (Exception e) { Log.Exception("level up card", e); }
        }

        static Texture2D Rounded(int size, int radius, Color c)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.ARGB32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color(c.r, c.g, c.b, c.a * a);
                }
            t.SetPixels(px);
            t.Apply();
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return t;
        }

        void Styles()
        {
            if (_panel == null)
            {
                _panel = Rounded(64, 18, new Color(0.07f, 0.08f, 0.13f, 0.88f));
                _bar = Rounded(32, 8, Color.white);
                _note = Embedded.Texture("DSR.ui_note.png", true);
            }
            if (_bg == null)
            {
                _bg = new GUIStyle { border = new RectOffset(18, 18, 18, 18) };
                _bg.normal.background = _panel;
            }
            if (_small == null)
            {
                _small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip, wordWrap = false };
                _big = new GUIStyle(_small);
                _body = new GUIStyle(_small);
                _levelBig = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                _levelBody = new GUIStyle(_levelBig);
            }
            Font title = UiFonts.Title, body = UiFonts.Body;
            if (title != null) { _small.font = title; _big.font = title; _levelBig.font = title; }
            if (body != null) { _body.font = body; _levelBody.font = body; }
        }

        static string Fit(GUIStyle st, string s, float width)
        {
            if (string.IsNullOrEmpty(s) || st.CalcSize(new GUIContent(s)).x <= width) return s;
            for (int n = s.Length - 1; n > 1; n--)
            {
                string t = s.Substring(0, n).TrimEnd() + "...";
                if (st.CalcSize(new GUIContent(t)).x <= width) return t;
            }
            return s.Substring(0, 1) + "...";
        }

        static void Shadowed(Rect r, string text, GUIStyle st, Color c, float off)
        {
            Color keep = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.6f * c.a);
            GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
            st.normal.textColor = keep;
        }

        void OnGUI()
        {
            float now = Time.realtimeSinceStartup;
            bool song = !string.IsNullOrEmpty(_song) && now - _songShown < 7f && Config.ShowSongNames;
            bool level = _levelTitle != null && now - _levelShown < 8f;
            if (!song && !level) return;
            try
            {
                Styles();
                GUI.depth = -1000;
                float s = Screen.height / 1080f;
                if (song) DrawSong(now - _songShown, s);
                if (level) DrawLevel(now - _levelShown, s);
            }
            catch (Exception e) { Log.Exception("toast", e); _song = null; _levelTitle = null; }
        }

        void DrawSong(float t, float s)
        {
            // slides in from the right edge, stays, slides back out
            float w = 470 * s, h = 100 * s, margin = 28 * s;
            float slideIn = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.35f));
            float slideOut = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 6.3f) / 0.45f));
            float x = Screen.width - margin - w + (w + margin + 10) * (1 - slideIn) + (w + margin + 10) * slideOut;
            float y = Screen.height - margin - h - 40 * s;
            Rect r = new Rect(x, y, w, h);
            GUI.Box(r, GUIContent.none, _bg);
            // accent bar + note badge
            Color keep = GUI.color;
            GUI.color = _accent;
            GUI.DrawTexture(new Rect(r.x + 10 * s, r.y + 12 * s, 7 * s, h - 24 * s), _bar);
            float badge = 64 * s;
            Rect b = new Rect(r.x + 28 * s, r.y + (h - badge) / 2, badge, badge);
            GUI.DrawTexture(b, _bar);
            GUI.color = new Color(0.07f, 0.08f, 0.13f, 1f);
            if (_note != null) GUI.DrawTexture(new Rect(b.x + badge * 0.18f, b.y + badge * 0.16f, badge * 0.64f, badge * 0.68f), _note, ScaleMode.ScaleToFit);
            GUI.color = keep;

            float tx = b.xMax + 16 * s, tw = r.xMax - tx - 18 * s;
            _small.fontSize = Mathf.RoundToInt(15 * s); _big.fontSize = Mathf.RoundToInt(27 * s); _body.fontSize = Mathf.RoundToInt(20 * s);
            if (_songFit == null || Mathf.Abs(_fitScale - s) > 0.001f)
            {
                _fitScale = s;
                _songFit = Fit(_big, _song, tw);
                _artistFit = Fit(_body, _artist, tw);
            }
            bool hasArtist = !string.IsNullOrEmpty(_artistFit);
            float top = r.y + (hasArtist ? 12 : 20) * s;
            Shadowed(new Rect(tx, top, tw, 20 * s), "NOW PLAYING", _small, _accent, 1.5f * s);
            Shadowed(new Rect(tx, top + 19 * s, tw, 36 * s), _songFit, _big, Color.white, 2f * s);
            if (hasArtist) Shadowed(new Rect(tx, top + 52 * s, tw, 28 * s), _artistFit, _body, new Color(0.85f, 0.87f, 0.93f, 1f), 1.5f * s);
        }

        void DrawLevel(float t, float s)
        {
            float a = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((8f - t) / 1.2f);
            float pop = 1f + 0.25f * Mathf.Max(0, 1 - t * 4f);
            _levelBig.fontSize = Mathf.RoundToInt(72 * s * pop);
            _levelBody.fontSize = Mathf.RoundToInt(28 * s);
            Rect r1 = new Rect(0, Screen.height * 0.12f, Screen.width, 100 * s);
            Rect r2 = new Rect(0, Screen.height * 0.12f + 92 * s, Screen.width, 44 * s);
            Shadowed(r1, _levelTitle, _levelBig, new Color(1f, 0.86f, 0.25f, a), 4f * s);
            if (!string.IsNullOrEmpty(_levelSub)) Shadowed(r2, _levelSub, _levelBody, new Color(1, 1, 1, a), 2f * s);
        }
    }

    public static class LevelUpToast
    {
        public static void Show(int level, int earned)
        {
            int boxes = Rewards.LootBoxes;
            Toasts.LevelUp("LEVEL " + level + "!", "+" + earned + (earned == 1 ? " loot box" : " loot boxes") + " - open " + (boxes == 1 ? "it" : "them") + " from the main menu (" + boxes + " waiting)");
        }
    }
}
