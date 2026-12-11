// Decksplash Revived 1.9.2 - Options > Still Menu Camera: on the main menu the camera stops circling and holds one
// view: looking at the paint splash in the middle of the menu scene, from a little further back than its usual
// path, so every flying board is in the picture. Only the main menu's circling shot is held; the camera moves as
// normal to and from the loot box screen.
using System;
using UnityEngine;

namespace DeckSplashRevival
{
    public static class MenuCamera
    {
        static UI.Menu.MainMenuCamera _menuCam;
        static float _nextLook;

        public static void Tick()
        {
            if (!Config.StillMenuCamera) return;
            if (_menuCam == null)
            {
                if (Time.unscaledTime < _nextLook) return;
                _nextLook = Time.unscaledTime + 1f;
                _menuCam = UnityEngine.Object.FindObjectOfType<UI.Menu.MainMenuCamera>();
                if (_menuCam == null) return;
            }
            if (_menuCam.GetComponent<MenuCameraHold>() == null) _menuCam.gameObject.AddComponent<MenuCameraHold>();
        }

        /// <summary>The point closest to all the given rays (least squares); false if they are (nearly) parallel.</summary>
        public static bool ClosestPoint(Vector3[] origins, Vector3[] dirs, out Vector3 point)
        {
            // sum (I - d d^T) p = sum (I - d d^T) a
            double[,] m = new double[3, 3];
            double[] b = new double[3];
            for (int k = 0; k < origins.Length; k++)
            {
                Vector3 d = dirs[k].normalized, a = origins[k];
                double[] dv = { d.x, d.y, d.z }, av = { a.x, a.y, a.z };
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        double v = (i == j ? 1.0 : 0.0) - dv[i] * dv[j];
                        m[i, j] += v;
                        b[i] += v * av[j];
                    }
            }
            double det = m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
            point = Vector3.zero;
            if (Math.Abs(det) < 1e-6 * Math.Max(1, origins.Length * origins.Length * origins.Length)) return false;
            double[] x = new double[3];
            for (int c = 0; c < 3; c++)
            {
                double[,] mc = (double[,])m.Clone();
                for (int r = 0; r < 3; r++) mc[r, c] = b[r];
                x[c] = (mc[0, 0] * (mc[1, 1] * mc[2, 2] - mc[1, 2] * mc[2, 1]) - mc[0, 1] * (mc[1, 0] * mc[2, 2] - mc[1, 2] * mc[2, 0]) + mc[0, 2] * (mc[1, 0] * mc[2, 1] - mc[1, 1] * mc[2, 0])) / det;
            }
            point = new Vector3((float)x[0], (float)x[1], (float)x[2]);
            return true;
        }

        /// <summary>The held view: from the first sample's side, backed up by <paramref name="back"/> times its distance.</summary>
        public static void HeldPose(Vector3 target, Vector3 firstPos, float back, out Vector3 pos, out Quaternion rot)
        {
            Vector3 off = firstPos - target;
            if (off.sqrMagnitude < 1e-4f) off = new Vector3(0f, 2f, -10f);
            pos = target + off * Mathf.Clamp(back, 0.5f, 4f);
            rot = Quaternion.LookRotation(target - pos, Vector3.up);
        }
    }

    public class MenuCameraHold : MonoBehaviour
    {
        const string Circling = "CameraRotate";
        Animator _anim;
        Camera _cam;
        bool _solved, _failed, _holding;
        Vector3 _pos;
        Quaternion _rot;
        float _blend;

        void Start()
        {
            UI.Menu.MainMenuCamera mmc = GetComponent<UI.Menu.MainMenuCamera>();
            _anim = mmc != null ? mmc.Animator : GetComponentInChildren<Animator>();
            _cam = GetComponentInChildren<Camera>() ?? Camera.main;
        }

        bool Circling_()
        {
            if (_anim == null || !_anim.isActiveAndEnabled) return false;
            if (_anim.IsInTransition(0)) return false;
            return _anim.GetCurrentAnimatorStateInfo(0).IsName(Circling);
        }

        void LateUpdate()
        {
            try
            {
                if (!Config.StillMenuCamera || _cam == null || _failed) { _holding = false; return; }
                if (!Circling_()) { _holding = false; return; }
                if (!_solved) Solve();
                if (!_solved) return;
                Transform t = _cam.transform;
                if (!_holding) { _holding = true; _blend = 0f; }
                _blend = Mathf.Min(1f, _blend + Time.unscaledDeltaTime / 0.6f);      // ease in from wherever the camera was
                float k = _blend * _blend * (3f - 2f * _blend);
                t.position = Vector3.Lerp(t.position, _pos, k);
                t.rotation = Quaternion.Slerp(t.rotation, _rot, k);
            }
            catch (Exception e) { _failed = true; Log.Exception("still menu camera", e); }
        }

        /// <summary>Plays the circling shot through once (at 24 points, without waiting) to find what it looks at.</summary>
        void Solve()
        {
            AnimatorStateInfo now = _anim.GetCurrentAnimatorStateInfo(0);
            float saved = now.normalizedTime;
            const int n = 24;
            Vector3[] o = new Vector3[n], d = new Vector3[n];
            float speed = _anim.speed;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    _anim.Play(Circling, 0, i / (float)n);
                    _anim.Update(0f);
                    o[i] = _cam.transform.position;
                    d[i] = _cam.transform.forward;
                }
            }
            finally
            {
                _anim.Play(now.fullPathHash, 0, saved);
                _anim.Update(0f);
                _anim.speed = speed;
            }
            Vector3 target;
            if (!MenuCamera.ClosestPoint(o, d, out target))
            {
                // the shot doesn't turn: look where it looks, a set distance ahead
                target = o[0] + d[0].normalized * 12f;
            }
            MenuCamera.HeldPose(target, o[0], Config.MenuCameraDistance, out _pos, out _rot);
            _solved = true;
            Log.Info("Still menu camera: looking at " + target + " from " + _pos);
        }
    }
}
