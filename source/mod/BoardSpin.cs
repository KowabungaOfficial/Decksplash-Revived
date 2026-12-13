// Decksplash Revived 1.9.21 - turn the board in Customise Deck to look at it from any side: drag it with the mouse
// (left button anywhere outside the list, or the right button anywhere), or push a controller's right stick. On the main
// menu's Customise Deck and on the one in the pause menu (online, offline, split-screen, Free Skate). Switching tabs
// (Decks / Trucks / Wheels) puts the board back to the game's view for that tab.
// 1.9.26: zoom, the way games let you look at an item up close (inventory "inspect" views, character and garage
// screens): R2 / RT zooms in and L2 / LT out, the harder the trigger is pulled the faster, eased, within limits; the
// mouse wheel does the same (when the pointer isn't over the list). A small light of its own lights the board (and
// nothing else) from the front, so it isn't dark. Only the board you pick (click, or move to with a controller) is
// shown: pointing at the other entries with the mouse no longer puts them on the board.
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

        /// <summary>Zoom limits (1 = the game's own view) and speed: a fully pulled trigger goes from one end to the other
        /// in about a second.</summary>
        public const float ZoomMin = 0.7f, ZoomMax = 2.5f, ZoomPerSecond = 1.3f, ZoomPerWheelNotch = 1.15f, TriggerDeadZone = 0.1f;

        /// <summary>The zoom wanted after this frame: R2 in, L2 out (0..1 each), wheel notches, kept within min..max.</summary>
        public static float Zoom(float target, float leftTrigger, float rightTrigger, float wheel, float dt, float max)
        {
            float l = leftTrigger < TriggerDeadZone ? 0f : leftTrigger, r = rightTrigger < TriggerDeadZone ? 0f : rightTrigger;
            target *= Mathf.Exp((r - l) * ZoomPerSecond * dt);
            if (wheel != 0f) target *= Mathf.Pow(ZoomPerWheelNotch, wheel);
            return Mathf.Clamp(target, ZoomMin, Mathf.Clamp(max, 1f, ZoomMax));
        }

        /// <summary>The most zoom before the board's nearest part would reach the camera (perspective view).</summary>
        public static float MaxZoom(float distance, float nearClip, float radius)
        {
            if (radius <= 0.0001f) return ZoomMax;
            return Mathf.Clamp((distance - nearClip) * 0.85f / radius, 1f, ZoomMax);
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
        PromptStyle _hintStyle = (PromptStyle)(-1);
        Vector3 _baseLocalScale;
        float _zoom = 1f, _zoomTarget = 1f, _maxZoom = SpinMath.ZoomMax;
        bool _showing, _zoomLogged;
        Light _light;

        /// <summary>How far the board is turned from the game's own view, in degrees (self-test).</summary>
        public float TurnedDegrees { get { return Quaternion.Angle(Quaternion.identity, _turn); } }
        /// <summary>How much bigger than the game's own view the board is drawn, and the most it can be (self-test).</summary>
        public float Zoom { get { return _zoom; } }
        public float ZoomTarget { get { return _zoomTarget; } }
        public float MaxZoomNow { get { return _maxZoom; } }
        public Light BoardLight { get { return _light; } }
        public static BoardSpinner Current;

        /// <summary>CustomiseDeckScreen.InstantiateEntry: what an entry does when the mouse points at it. Nothing now (it put
        /// that entry on the board; the list scrolling under a still pointer kept changing it).</summary>
        public static void EntryHover(object item, object action)
        {
            try { ((ItemData)item).OnPointerEnterAction = NoPreview; }
            catch (Exception e) { Log.Exception("customise deck hover", e); try { ((ItemData)item).OnPointerEnterAction = action as Action ?? NoPreview; } catch { } }
        }
        public static readonly Action NoPreview = delegate { };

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
                _baseLocalScale = _board.localScale;
                Transform sel = Data.transform.Find("Selector");
                _list = sel as RectTransform;
                _ready = true;
                MakeHint();
                MakeLight();
            }
            catch (Exception e) { Log.Exception("board turning", e); enabled = false; }
        }

        void OnEnable() { Current = this; ResetView(); }
        void OnDisable()
        {
            if (Current == this) Current = null;
            if (_light != null) _light.enabled = false;
        }

        void ResetView() { _turn = Quaternion.identity; _zoom = _zoomTarget = 1f; _dragging = false; }

        /// <summary>A light for the board alone (its layer), from above and to the left of the board camera.</summary>
        void MakeLight()
        {
            try
            {
                GameObject go = new GameObject("DSR_BoardLight");
                go.transform.SetParent(Data.transform, false);
                _light = go.AddComponent<Light>();
                _light.type = LightType.Directional;
                _light.color = new Color(1f, 0.97f, 0.93f);
                _light.intensity = LightIntensity;
                _light.shadows = LightShadows.None;
                _light.renderMode = LightRenderMode.ForcePixel;
                _light.cullingMask = 1 << BoardLayer.Layer;
                _light.enabled = false;
            }
            catch (Exception e) { Log.Exception("customise deck light", e); }
        }

        /// <summary>The board light's strength (a soft front light; the scene's own lights still do the rest).</summary>
        public const float LightIntensity = 0.6f;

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
                rt.sizeDelta = new Vector2(820f, 64f);
                rt.anchoredPosition = new Vector2(-80f, 120f);      // the first line where the one line always was, the zoom line under it
                _hint = go.GetComponent<Text>();
                _hint.alignment = TextAnchor.MiddleRight;
                _hint.fontSize = 22;
                _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
                _hint.verticalOverflow = VerticalWrapMode.Overflow;
                _hint.lineSpacing = 1.1f;
                _hint.raycastTarget = false;
                _hint.text = HintText(Prompts.Style);
                _hint.color = new Color(1f, 1f, 1f, 0.85f);
            }
            catch (Exception e) { Log.Exception("board turning hint", e); }
        }

        public static string HintText(PromptStyle style)
        {
            string triggers = style == PromptStyle.PlayStation ? "L2 / R2" : style == PromptStyle.Nintendo ? "ZL / ZR" : style == PromptStyle.Keyboard ? null : "LT / RT";
            return "DRAG THE BOARD OR USE THE RIGHT STICK TO TURN IT\n"
                 + (triggers != null ? triggers + " OR THE MOUSE WHEEL TO ZOOM IN AND OUT" : "THE MOUSE WHEEL ZOOMS IN AND OUT");
        }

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
                // opened again (the screen is only hidden in between): the game's own view
                bool showing = true;
                try { showing = Screen == null || Screen.IsShowing; } catch { }
                if (showing && !_showing) ResetView();
                _showing = showing;

                // the tab changed: back to the game's view for it
                object tab = null;
                try { tab = R.Get<object>(Screen, "_currentTab"); } catch { }
                if (tab != null && !tab.Equals(_tab)) { _tab = tab; ResetView(); }

                if (_hint != null && Prompts.Style != _hintStyle) { _hintStyle = Prompts.Style; _hint.text = HintText(_hintStyle); }

                Camera cam = BoardCamera();
                Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                if (_light != null)
                {
                    _light.enabled = showing;
                    if (cam != null) _light.transform.rotation = Quaternion.LookRotation((cam.transform.forward * 0.55f - up * 0.65f + right * 0.5f).normalized, up);
                }
                ReadInput(up, right);

                // from the game's own pose each frame, then our turn around the board's middle, then the zoom
                _board.localPosition = _baseLocalPos;
                _board.localRotation = _baseLocalRot;
                _board.localScale = _baseLocalScale;
                UpdateZoom(cam);
                if (_turn == Quaternion.identity && Mathf.Abs(_zoom - 1f) < 0.0005f) return;
                Vector3 centre = Centre();
                if (_turn != Quaternion.identity)
                {
                    _board.rotation = _turn * _board.rotation;
                    _board.position = centre + _turn * (_board.position - centre);
                }
                if (Mathf.Abs(_zoom - 1f) >= 0.0005f)
                {
                    _board.localScale = _baseLocalScale * _zoom;
                    _board.position = centre + (_board.position - centre) * _zoom;
                }
            }
            catch (Exception e) { Log.Exception("board turning", e); _ready = false; }
        }

        /// <summary>Triggers and the mouse wheel; the most zoom from where the board is (the board's pose is the game's here).</summary>
        void UpdateZoom(Camera cam)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float lt = 0f, rt = 0f;
            foreach (InputDevice dev in InputManager.Devices)
            {
                if (dev == null) continue;
                lt = Mathf.Max(lt, dev.LeftTrigger.Value);
                rt = Mathf.Max(rt, dev.RightTrigger.Value);
            }
            float wheel = 0f;
            Vector3 mouse = Input.mousePosition;
            bool overList = _list != null && RectTransformUtility.RectangleContainsScreenPoint(_list, mouse, UiCamera());
            if (!overList) wheel = Input.mouseScrollDelta.y;
            _maxZoom = SpinMath.ZoomMax;
            if (cam != null && !cam.orthographic)
            {
                MeshFilter[] parts = _board.GetComponentsInChildren<MeshFilter>(false);
                MeshFilter deck = parts.FirstOrDefault(m => m.name.StartsWith("base_board")) ?? parts.FirstOrDefault();
                if (deck != null && deck.sharedMesh != null)
                {
                    Vector3 centre = deck.transform.TransformPoint(deck.sharedMesh.bounds.center);
                    float radius = Vector3.Scale(deck.sharedMesh.bounds.extents, deck.transform.lossyScale).magnitude * 1.15f;
                    float distance = Vector3.Dot(centre - cam.transform.position, cam.transform.forward);
                    _maxZoom = SpinMath.MaxZoom(distance, cam.nearClipPlane, radius);
                    if (!_zoomLogged)
                    {
                        _zoomLogged = true;
                        Log.Info("Customise Deck zoom: board " + distance.ToString("0.00") + " from the camera, " + radius.ToString("0.00") + " across (half), near clip " + cam.nearClipPlane.ToString("0.00") + ", up to " + _maxZoom.ToString("0.00") + "x");
                    }
                }
            }
            _zoomTarget = SpinMath.Zoom(_zoomTarget, lt, rt, wheel, dt, _maxZoom);
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(_zoom - _zoomTarget) < 0.001f) _zoom = _zoomTarget;
        }

        /// <summary>The zoom the self-test asks for (as if the triggers had been pulled until it got there).</summary>
        public void SetZoomTarget(float z) { _zoomTarget = Mathf.Clamp(z, SpinMath.ZoomMin, _maxZoom); }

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
