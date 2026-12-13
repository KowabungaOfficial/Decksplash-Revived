// Decksplash Revived 1.9.26 - free look: on the ground, push the right stick and the camera turns around your skater
// and stays where you put it: left / right all the way round, up / down within limits. After 10 seconds without looking
// around it slowly swings back behind the skater. (The game's camera had no look at all: its stick look was never
// switched on, and the right stick only steers in the air - which it still does: in the air the stick doesn't look.)
// Options > General > Free Look switches it off.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bossa.Skateyboard;
using Bossa.Skateyboard.Controllers;

namespace DeckSplashRevival
{
    /// <summary>The free look maths (no Unity objects needed: tested outside the game).</summary>
    public static class LookMath
    {
        /// <summary>Seconds without looking around before the camera goes back.</summary>
        public const float IdleSeconds = 10f;
        /// <summary>About how long the way back takes (it eases in and out).</summary>
        public const float ReturnSeconds = 0.9f;
        public const float YawPerSecond = 150f, PitchPerSecond = 80f;
        /// <summary>How far up (negative) and down the camera may be turned from the game's own angle.</summary>
        public const float PitchUp = -30f, PitchDown = 40f;
        public const float DeadZone = 0.2f;

        public struct State
        {
            public float Yaw, Pitch, Idle, YawVel, PitchVel;
            public bool Away { get { return Mathf.Abs(Yaw) > 0.01f || Mathf.Abs(Pitch) > 0.01f; } }
        }

        public static State Fresh() { State s = new State(); s.Idle = IdleSeconds; return s; }

        /// <summary>One frame: the stick (x right, y up, dead zone not yet taken out), whether the stick looks now (on the
        /// ground), a left / right flip, and the frame time.</summary>
        public static State Step(State s, Vector2 stick, bool looking, bool invertX, float dt)
        {
            float m = stick.magnitude;
            Vector2 v = m < DeadZone ? Vector2.zero : stick / m * Mathf.Clamp01((m - DeadZone) / (1f - DeadZone));
            if (looking && v != Vector2.zero)
            {
                // right on the stick looks right, up looks up (as in most games)
                s.Yaw = Mathf.Repeat(s.Yaw + v.x * (invertX ? -1f : 1f) * YawPerSecond * dt + 180f, 360f) - 180f;
                s.Pitch = Mathf.Clamp(s.Pitch - v.y * PitchPerSecond * dt, PitchUp, PitchDown);
                s.Idle = 0f; s.YawVel = 0f; s.PitchVel = 0f;
                return s;
            }
            s.Idle += dt;
            if (s.Idle >= IdleSeconds && s.Away)
            {
                float smooth = ReturnSeconds / 3f;   // SmoothDamp's time is about a third of the whole way
                s.Yaw = Mathf.SmoothDampAngle(s.Yaw, 0f, ref s.YawVel, smooth, Mathf.Infinity, dt);
                s.Pitch = Mathf.SmoothDamp(s.Pitch, 0f, ref s.PitchVel, smooth, Mathf.Infinity, dt);
                if (Mathf.Abs(s.Yaw) < 0.05f && Mathf.Abs(s.Pitch) < 0.05f) { s.Yaw = 0f; s.Pitch = 0f; s.YawVel = 0f; s.PitchVel = 0f; }
            }
            return s;
        }
    }

    public static class FreeLook
    {
        class Cam
        {
            public LookMath.State S = LookMath.Fresh();
            public bool Wrote;
            public float WrittenX, WrittenY, AddedX, AddedY;
            public Vector3 LastTarget;
            public bool HasTarget;
            public Transform Target;
            public SkateboardPhysicsControl Skater;
        }

        static readonly Dictionary<int, Cam> _cams = new Dictionary<int, Cam>();
        static bool _failed, _logged;
        static System.Reflection.FieldInfo _mode, _target, _input, _inputControls;
        static Action<PlayerCameraController, float> _setX, _setY;

        static Action<PlayerCameraController, float> Setter(string prop)
        {
            var p = typeof(PlayerCameraController).GetProperty(prop, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return (Action<PlayerCameraController, float>)Delegate.CreateDelegate(typeof(Action<PlayerCameraController, float>), null, p.GetSetMethod(true));
        }
        static void SetX(PlayerCameraController c, float v) { if (_setX == null) _setX = Setter("DesiredX"); _setX(c, v); }
        static void SetY(PlayerCameraController c, float v) { if (_setY == null) _setY = Setter("DesiredY"); _setY(c, v); }

        /// <summary>The look of the last camera that moved (self-test).</summary>
        public static float LastYaw, LastPitch, LastIdle;
        public static int Frames;

        /// <summary>The skater's own controls (switched off by the pause menu; a bot's are always off), without making any.</summary>
        static PlayerControls ControlsOf(SkateboardPhysicsControl p)
        {
            object input = _input != null ? _input.GetValue(p) : null;
            if (input == null) return null;
            if (_inputControls == null) _inputControls = input.GetType().GetField("_playerControls", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            return _inputControls != null ? _inputControls.GetValue(input) as PlayerControls : null;
        }

        /// <summary>Each drawn frame, just after the camera read its input and before it moves: our turn goes on top of
        /// the angles the game wants.</summary>
        public static void Apply(PlayerCameraController cam, float dt)
        {
            if (_failed || cam == null) return;
            try
            {
                Cam c;
                int id = cam.GetInstanceID();
                if (!_cams.TryGetValue(id, out c))
                {
                    if (_cams.Count > 16) _cams.Clear();
                    _cams[id] = c = new Cam();
                }
                if (_mode == null)
                {
                    const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                    Type t = typeof(PlayerCameraController);
                    _mode = t.GetField("_cameraMode", F);
                    _target = t.GetField("_target", F);
                    _input = typeof(SkateboardPhysicsControl).GetField("_playerInput", F);
                }
                bool focusing = _mode != null && Convert.ToInt32(_mode.GetValue(cam)) == 2;   // the game aims at something itself
                Transform target = _target != null ? _target.GetValue(cam) as Transform : null;

                // the skater this camera follows, and its controls
                if (target != c.Target)
                {
                    c.Target = target;
                    c.Skater = target == null ? null : (target.GetComponent<SkateboardPhysicsControl>() ?? target.GetComponentInParent<SkateboardPhysicsControl>() ?? target.GetComponentInChildren<SkateboardPhysicsControl>());
                }
                PlayerControls controls = c.Skater != null ? ControlsOf(c.Skater) : null;
                // the right stick of the skater's own controller (split-screen: each player's), on the ground only (in the
                // air it steers), and not while the pause menu has the controls
                bool looking = controls != null && controls.Enabled && c.Skater.IsGrounded;
                Vector2 stick = Vector2.zero;
                if (looking)
                {
                    InControl.InputDevice dev = controls.Device ?? InControl.InputManager.ActiveDevice;
                    if (dev != null) stick = dev.RightStick.Vector;
                }
                if (!_logged && controls != null && controls.Enabled)
                {
                    _logged = true;
                    Log.Info("Free look: the right stick of the skater's controller (" + (controls.Device != null ? controls.Device.Name : "the one in use") + ") turns the camera on the ground; back after " + LookMath.IdleSeconds + " s");
                }

                if (!Config.FreeLook || focusing || target == null)
                {
                    Undo(cam, c);
                    c.S = LookMath.Fresh();
                    c.HasTarget = false;
                    return;
                }
                // a jump of the skater (back to spawn, out of bounds): the camera starts behind it again
                Vector3 tp = target.position;
                if (c.HasTarget && (tp - c.LastTarget).sqrMagnitude > 15f * 15f) c.S = LookMath.Fresh();
                c.LastTarget = tp; c.HasTarget = true;

                c.S = LookMath.Step(c.S, stick, looking, false, Mathf.Clamp(dt, 0f, 0.1f));
                LastYaw = c.S.Yaw; LastPitch = c.S.Pitch; LastIdle = c.S.Idle; Frames++;

                // the game's own angles: what it set this frame, or (if it set nothing) what we wrote less our part
                float dx = cam.DesiredX, dy = cam.DesiredY;
                float baseX = c.Wrote && Same(dx, c.WrittenX) ? dx - c.AddedX : dx;
                float baseY = c.Wrote && Same(dy, c.WrittenY) ? dy - c.AddedY : dy;
                c.AddedX = c.S.Yaw; c.AddedY = c.S.Pitch;
                c.WrittenX = baseX + c.AddedX; c.WrittenY = baseY + c.AddedY;
                SetX(cam, c.WrittenX); SetY(cam, c.WrittenY);
                c.Wrote = true;
            }
            catch (Exception e) { _failed = true; Log.Exception("free look", e); }
        }

        static bool Same(float a, float b) { return Mathf.Abs(a - b) < 0.001f; }

        static void Undo(PlayerCameraController cam, Cam c)
        {
            if (!c.Wrote) return;
            c.Wrote = false;
            if (Same(cam.DesiredX, c.WrittenX)) SetX(cam, c.WrittenX - c.AddedX);
            if (Same(cam.DesiredY, c.WrittenY)) SetY(cam, c.WrittenY - c.AddedY);
        }
    }
}
