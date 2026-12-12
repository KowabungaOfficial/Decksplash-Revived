// Decksplash Revived 1.9.21 - turn the board in Customise Deck to look at it from any side: drag it with the mouse
// (left button anywhere outside the list, or the right button anywhere), or push a controller's right stick. On the main
// menu's Customise Deck and on the one in the pause menu (online, offline, split-screen, Free Skate). Switching tabs
// (Decks / Trucks / Wheels) puts the board back to the game's view for that tab.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using InControl;
using UI.Screens;

namespace DeckSplashRevival
{
    /// <summary>The turning maths (no Unity objects needed: tested outside the game).</summary>
    public static class SpinMath
    {
        /// <summary>Degrees per pixel of mouse drag, for a screen this many pixels tall (half a turn per screen height).</summary>
        public static float DegreesPerPixel(float screenHeight) { return 180f / Mathf.Max(200f, screenHeight); }
        /// <summary>Degrees per second with the stick pushed all the way.</summary>
        public const float StickDegreesPerSecond = 200f;
        /// <summary>Stick values below this are ignored (worn sticks drift).</summary>
        public const float StickDeadZone = 0.2f;

        /// <summary>A turn of this many degrees around an axis (as Quaternion.AngleAxis, worked out here).</summary>
        public static Quaternion AxisAngle(Vector3 axis, float degrees)
        {
            float len = Mathf.Sqrt(axis.x * axis.x + axis.y * axis.y + axis.z * axis.z);
            if (len < 1e-6f) return Quaternion.identity;
            float half = degrees * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(half) / len;
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        /// <summary>The stick's push with the dead zone taken out (0 at the edge of the dead zone, 1 at full).</summary>
        public static Vector2 Stick(Vector2 v)
        {
            float m = v.magnitude;
            if (m < StickDeadZone) return Vector2.zero;
            float scaled = Mathf.Clamp01((m - StickDeadZone) / (1f - StickDeadZone));
            return v / m * scaled;
        }

        /// <summary>The turn for a drag / stick push of (x, y) degrees: x turns the board around the screen's up direction
        /// (dragging right brings its near side to the right), y tips it around the screen's right direction (dragging up
        /// brings the near side up). Applied in front of the current turn, so it always follows the screen.</summary>
        public static Quaternion Add(Quaternion current, float xDegrees, float yDegrees, Vector3 up, Vector3 right)
        {
            Quaternion q = AxisAngle(up, -xDegrees) * AxisAngle(right, yDegrees) * current;
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return n > 0.0001f ? new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n) : Quaternion.identity;
        }
    }

    public class BoardSpinner : MonoBehaviour
    {
        public CustomiseDeckScreen Screen;
        public CustomiseDeckScreenData Data;
        Transform _board;
        Vector3 _baseLocalPos;
        Quaternion _baseLocalRot;
        Quaternion _turn = Quaternion.identity;
        object _tab;
        bool _dragging, _ready;
        Vector3 _lastMouse;
        RectTransform _list;
        Camera _boardCam;
        Text _hint;

        /// <summary>How far the board is turned from the game's own view, in degrees (self-test).</summary>
        public float TurnedDegrees { get { return Quaternion.Angle(Quaternion.identity, _turn); } }
        public static BoardSpinner Current;

        public static void Attach(CustomiseDeckScreen screen, CustomiseDeckScreenData data)
        {
            if (data == null) return;
            BoardSpinner s = data.GetComponent<BoardSpinner>();
            if (s == null) s = data.gameObject.AddComponent<BoardSpinner>();
            s.Screen = screen; s.Data = data;
        }

        void Start()
        {
            try
            {
                if (Data == null || Data.VisualisationSkateboard == null) { enabled = false; return; }
                _board = Data.VisualisationSkateboard.transform;
                _baseLocalPos = _board.localPosition;
                _baseLocalRot = _board.localRotation;
                Transform sel = Data.transform.Find("Selector");
                _list = sel as RectTransform;
                _ready = true;
                MakeHint();
            }
            catch (Exception e) { Log.Exception("board turning", e); enabled = false; }
        }

        void OnEnable() { Current = this; }
        void OnDisable() { if (Current == this) Current = null; }

        /// <summary>A line under the board: how to turn it.</summary>
        void MakeHint()
        {
            try
            {
                Text owned = Data.OwnedText;
                if (owned == null) return;
                GameObject go = Instantiate(owned.gameObject);
                go.name = "DSR_TurnHint";
                go.transform.SetParent(Data.transform, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.sizeDelta = new Vector2(820f, 34f);
                rt.anchoredPosition = new Vector2(-80f, 150f);
                _hint = go.GetComponent<Text>();
                _hint.alignment = TextAnchor.MiddleRight;
                _hint.fontSize = 22;
                _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
                _hint.raycastTarget = false;
                _hint.text = HintText();
                _hint.color = new Color(1f, 1f, 1f, 0.85f);
            }
            catch (Exception e) { Log.Exception("board turning hint", e); }
        }

        static string HintText() { return "DRAG THE BOARD OR USE THE RIGHT STICK TO TURN IT"; }

        Camera BoardCamera()
        {
            if (_boardCam != null && _boardCam.isActiveAndEnabled) return _boardCam;
            int bit = 1 << BoardLayer.Layer;
            _boardCam = Camera.allCameras.FirstOrDefault(c => c != null && c.cullingMask == bit);
            return _boardCam;
        }

        Camera UiCamera()
        {
            Canvas c = Data != null ? Data.GetComponentInParent<Canvas>() : null;
            return c != null ? c.worldCamera : null;
        }

        void LateUpdate()
        {
            if (!_ready || _board == null) return;
            try
            {
                // the tab changed: back to the game's view for it
                object tab = null;
                try { tab = R.Get<object>(Screen, "_currentTab"); } catch { }
                if (tab != null && !tab.Equals(_tab)) { _tab = tab; _turn = Quaternion.identity; }

                Camera cam = BoardCamera();
                Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                ReadInput(up, right);

                // from the game's own pose each frame, then our turn around the board's middle
                _board.localPosition = _baseLocalPos;
                _board.localRotation = _baseLocalRot;
                if (_turn == Quaternion.identity) return;
                Vector3 centre = Centre();
                _board.rotation = _turn * _board.rotation;
                _board.position = centre + _turn * (_board.position - centre);
            }
            catch (Exception e) { Log.Exception("board turning", e); _ready = false; }
        }

        Vector3 Centre()
        {
            MeshFilter[] parts = _board.GetComponentsInChildren<MeshFilter>(false);
            MeshFilter deck = parts.FirstOrDefault(m => m.name.StartsWith("base_board")) ?? parts.FirstOrDefault();
            if (deck == null || deck.sharedMesh == null) return _board.position;
            return deck.transform.TransformPoint(deck.sharedMesh.bounds.center);
        }

        public void Turn(float xDegrees, float yDegrees)
        {
            Camera cam = BoardCamera();
            _turn = SpinMath.Add(_turn, xDegrees, yDegrees, cam != null ? cam.transform.up : Vector3.up, cam != null ? cam.transform.right : Vector3.right);
        }

        void ReadInput(Vector3 up, Vector3 right)
        {
            // mouse: left button outside the list, or the right button anywhere
            Vector3 mouse = Input.mousePosition;
            bool overList = _list != null && RectTransformUtility.RectangleContainsScreenPoint(_list, mouse, UiCamera());
            if (!_dragging && ((Input.GetMouseButtonDown(0) && !overList) || Input.GetMouseButtonDown(1))) { _dragging = true; _lastMouse = mouse; }
            if (_dragging)
            {
                if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) _dragging = false;
                else
                {
                    Vector3 d = mouse - _lastMouse;
                    _lastMouse = mouse;
                    float k = SpinMath.DegreesPerPixel(UnityEngine.Screen.height);
                    if (d.sqrMagnitude > 0f) _turn = SpinMath.Add(_turn, d.x * k, d.y * k, up, right);
                }
            }
            // controller: the right stick of whichever controller pushes it furthest
            Vector2 best = Vector2.zero;
            foreach (InputDevice dev in InputManager.Devices)
            {
                if (dev == null) continue;
                Vector2 v = dev.RightStick.Vector;
                if (v.sqrMagnitude > best.sqrMagnitude) best = v;
            }
            Vector2 s = SpinMath.Stick(best);
            if (s != Vector2.zero)
            {
                float step = SpinMath.StickDegreesPerSecond * Time.unscaledDeltaTime;
                _turn = SpinMath.Add(_turn, s.x * step, s.y * step, up, right);
            }
        }
    }
}
