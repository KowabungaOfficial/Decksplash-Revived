// Decksplash Revived 1.9.25 - the pause menu says which map you are on, and Free Skate's pause menu has Change Map:
// it leaves the map straight for Free Skate's map grid (the game's own way out of Free Skate leads there), without the
// "leave?" question - the button says what it does - so any map can be picked from inside Free Skate.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UI.Screens;
using Bossa.Skateyboard.UI;

namespace DeckSplashRevival
{
    public static class FreeSkatePause
    {
        public const string ButtonText = "Change Map";

        static readonly Dictionary<int, UIButton> _buttons = new Dictionary<int, UIButton>();   // pause menu -> its button
        static float _requestedAt = -1000f;
        public static int Requested, Opened;       // for the self-test: Change Map pressed, and the map grid it led to
        public static string LastProblem;

        /// <summary>Free Skate's pause menu is the one with "Play Online" in it.</summary>
        public static bool IsFreeSkate(IList<string> texts) { return texts != null && texts.Contains("Play Online"); }

        public static UIButton ButtonFor(PauseScreenData data) { UIButton b; return data != null && _buttons.TryGetValue(data.GetInstanceID(), out b) && b ? b : null; }

        public static void AttachButton(PauseScreenData data, UIButton button, UIButton exit)
        {
            if (data == null || button == null) return;
            foreach (int k in new List<int>(_buttons.Keys)) if (!_buttons[k]) _buttons.Remove(k);
            _buttons[data.GetInstanceID()] = button;
            button.GetComponent<Button>().onClick.AddListener(delegate { ChangeMap(exit); });
        }

        static void ChangeMap(UIButton exit)
        {
            try
            {
                if (PauseDeck.IsOpen) return;
                if (exit == null) { LastProblem = "the pause menu's Exit button wasn't found"; Log.Info("Change Map: " + LastProblem); return; }
                _requestedAt = Time.unscaledTime;
                Requested++;
                Log.Info("Free Skate: Change Map - to the map grid");
                PauseConfirm.SkipNext();
                exit.GetComponent<Button>().onClick.Invoke();
            }
            catch (Exception e) { LastProblem = e.Message; Log.Exception("Change Map", e); }
        }

        /// <summary>Free Skate's map grid has been built (FreeSkateGrid.Build).</summary>
        public static void OnGridBuilt()
        {
            if (Time.unscaledTime - _requestedAt > 60f) return;
            _requestedAt = -1000f;
            Opened++;
        }
    }

    /// <summary>The map's name above the pause menu's buttons (every pause menu: matches and Free Skate).</summary>
    public class PauseMapName : MonoBehaviour
    {
        public PauseScreenData Data;
        PanelHeader _header;
        string _shown;
        bool _styled;

        public static string Text { get { return CustomMaps.PlayingName; } }

        public static PauseMapName Attach(PauseScreenData data)
        {
            RectTransform parent = data != null ? R.Get<RectTransform>(data, "_buttonParent") : null;
            if (parent == null) return null;
            PauseMapName old = parent.GetComponentInChildren<PauseMapName>(true);
            if (old != null) return old;
            PanelHeader h = PanelHeader.Create(parent);
            GameObject root = h.Root;
            if (root == null) return null;
            root.name = "DSR_PauseMapName";
            PauseMapName v = root.AddComponent<PauseMapName>();
            v.Data = data; v._header = h;
            return v;
        }

        public string Shown { get { return _shown; } }

        /// <summary>The name in the pause buttons' own brush lettering, a little bigger, in white (the buttons are yellow).</summary>
        void Style(Transform button)
        {
            _styled = true;
            Text label = button.GetComponentInChildren<Text>(true);
            Text title = GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Title");
            if (label == null || title == null || label.font == null) return;
            title.font = label.font;
            title.fontSize = Mathf.RoundToInt(label.fontSize * 1.2f);
            title.fontStyle = label.fontStyle;
            title.color = Color.white;
            _header.Set(null, null); _shown = null;      // laid out again with the new size
        }

        void LateUpdate()
        {
            try
            {
                string name = Text;
                if (name != _shown) { _shown = name; _header.Set(string.IsNullOrEmpty(name) ? null : name, null); }
                Transform parent = transform.parent;
                for (int i = 0; parent != null && i < parent.childCount; i++)
                {
                    Transform c = parent.GetChild(i);
                    if (c == transform || !c.gameObject.activeSelf || c.GetComponent<Button>() == null) continue;
                    if (!_styled) Style(c);
                    _header.Place(c);
                    break;
                }
            }
            catch (Exception e) { Log.Exception("pause menu map name", e); enabled = false; }
        }
    }
}
