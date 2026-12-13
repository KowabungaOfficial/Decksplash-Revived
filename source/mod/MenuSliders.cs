// Decksplash Revived 1.9.26 - menu sliders on a controller: one step for each press of left / right (d-pad, left stick
// or right stick), e.g. Field of View 90 -> 89 -> 90, held down it keeps stepping after a moment. The game moved a
// slider 4% of its length every frame the stick was held (hundreds of percent a second at a high frame rate), and on a
// slider of whole numbers (Render Scale) those 4% were rounded away, so it didn't move at all.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using InControl;
using UI.Screens;

namespace DeckSplashRevival
{
    /// <summary>The stepping rules (no Unity objects needed: tested outside the game).</summary>
    public static class StepMath
    {
        /// <summary>Held down: the first step at once, the next after this long, then one every RepeatEvery.</summary>
        public const float RepeatDelay = 0.45f, RepeatEvery = 0.09f;

        /// <summary>The slider's value one step on, kept on the step grid and inside the slider.</summary>
        public static float Next(float value, float min, float max, float step, int dir)
        {
            if (step <= 0f) step = (max - min) / 20f;
            float n = Mathf.Round((value - min) / step) + Math.Sign(dir);
            float v = min + n * step;
            if (v > max - step * 0.001f) v = max;
            if (v < min + step * 0.001f) v = min;
            return v;
        }
    }

    public static class MenuSliders
    {
        static readonly Dictionary<int, float> _steps = new Dictionary<int, float>();
        static Slider _held;
        static int _dir, _lastFrame = -10, _movedFrame = -10;
        static float _nextAt;
        /// <summary>Steps taken (self-test).</summary>
        public static int Steps;

        /// <summary>A slider's step in its own units (Field of View: one degree of its 0..1, and so on).</summary>
        public static void SetStep(Slider s, float step) { if (s != null && step > 0f) _steps[s.GetInstanceID()] = step; }

        public static float StepOf(Slider s)
        {
            float step;
            if (_steps.TryGetValue(s.GetInstanceID(), out step)) return step;
            if (s.wholeNumbers) return 1f;
            return (s.maxValue - s.minValue) / 20f;   // the volume sliders: 5%
        }

        /// <summary>The menu's left / right is held on this slider this frame (the game asks every frame).</summary>
        public static void Held(object sliderObj, int dir)
        {
            Slider s = sliderObj as Slider;
            if (s == null || dir == 0) return;
            try
            {
                int f = Time.frameCount;
                if (f == _movedFrame) return;                 // two sticks at once: still one step
                bool same = s == _held && dir == _dir && f - _lastFrame <= 2;
                _lastFrame = f;
                float now = Time.unscaledTime;
                if (!same) { _held = s; _dir = dir; _nextAt = now + StepMath.RepeatDelay; Step(s, dir); return; }
                if (now >= _nextAt) { _nextAt = now + StepMath.RepeatEvery; Step(s, dir); }
            }
            catch (Exception e) { Log.Exception("menu slider", e); }
        }

        static void Step(Slider s, int dir)
        {
            _movedFrame = Time.frameCount;
            if (!s.IsInteractable()) return;
            float v = StepMath.Next(s.value, s.minValue, s.maxValue, StepOf(s), dir);
            if (v != s.value) { s.value = v; Steps++; }
        }

        static bool _rightDown;

        /// <summary>Every frame: the right stick moves the slider the menu has selected too (the game only listens to the
        /// d-pad and the left stick).</summary>
        public static void Tick(IMenuInputController mi)
        {
            if (mi == null) { _rightDown = false; return; }
            Slider s = null;
            try { s = mi.CurrentSelectable as Slider; } catch { }
            if (s == null || !s.isActiveAndEnabled) { _rightDown = false; return; }
            float x = 0f, y = 0f;
            foreach (InputDevice d in InputManager.Devices)
            {
                if (d == null) continue;
                Vector2 v = d.RightStick.Vector;
                if (Mathf.Abs(v.x) > Mathf.Abs(x)) { x = v.x; y = v.y; }
            }
            // a little give so a stick resting near the line doesn't flicker
            bool down = Mathf.Abs(x) > (_rightDown ? 0.4f : 0.6f) && Mathf.Abs(x) > Mathf.Abs(y);
            _rightDown = down;
            if (down) Held(s, x > 0f ? 1 : -1);
        }
    }
}
