// 1.9.22: PlayStation and Nintendo Switch Pro controllers read straight from Windows (HID), next to the game's own
// controller support (InControl: XInput for Xbox pads, Unity's DirectInput joysticks matched to profiles by name).
//
// Why: a DualShock 4 or DualSense on Bluetooth starts in a "simple" mode that DirectInput (and so the game) can read.
// Steam, DS4Windows, a browser or another game can switch it to its extended mode, and from then on until the pad is
// turned off it only sends the extended reports, which DirectInput can't read: the game sees a controller that never
// moves. A USB Switch Pro Controller sends nothing at all until it is sent a handshake, and the game had no profile for
// it. Here those pads are opened as HID devices (shared, the way Steam and browsers do it), their reports are read on
// background threads (both modes, USB and Bluetooth), and each one becomes an InControl device of its own. Its
// DirectInput twin is taken out so one pad is not two players. If a pad can't be opened (another program holds it
// exclusively), nothing changes for it: the game's own support stays in charge of it.
//
// Report layouts (byte offsets include the report id at [0]):
//   DualSense  USB 0x01 / Bluetooth 0x31 (one byte later):  LX LY RX RY at 1..4, L2 R2 at 5..6, buttons at 8..10
//   DualSense  Bluetooth simple 0x01, DualShock 4 0x01:     LX LY RX RY at 1..4, buttons at 5..7, L2 R2 at 8..9
//   DualShock 4 Bluetooth 0x11:                             the same, two bytes later
//   Switch Pro Bluetooth simple 0x3F: buttons 1..2, hat 3, four 16-bit axes 4..11 (larger Y = down)
//   Switch Pro full 0x30 / 0x21: buttons 3..5, sticks as 12-bit pairs 6..8 and 9..11 (larger Y = up)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace DeckSplashRevival
{
    public enum PadKind { None, DualShock4, DualSense, DualSenseEdge, SwitchPro }

    /// <summary>One controller report, read: sticks -1..1 with +Y up, triggers 0..1, face buttons by where they sit
    /// (South = Cross / Switch B, East = Circle / A, West = Square / Y, North = Triangle / X).</summary>
    public struct PadState
    {
        public float LX, LY, RX, RY, LT, RT;
        public bool South, East, West, North, LB, RB, LS, RS, Back, Start, Home, Touch, Up, Down, Left, Right;

        /// <summary>Both sticks near the middle (a pad is only used once it has been seen like this, so a device that
        /// sends nothing but zeros - a wireless adaptor with no pad - never holds the menus' stick up).</summary>
        public bool AtRest { get { return Math.Abs(LX) < 0.5f && Math.Abs(LY) < 0.5f && Math.Abs(RX) < 0.5f && Math.Abs(RY) < 0.5f; } }
    }

    /// <summary>How far a stick goes, for reports without calibration (Switch Pro): starts at a typical travel and
    /// grows to the furthest the stick has been seen.</summary>
    public class StickRange
    {
        readonly float[] _half = new float[8];

        public float Axis(int slot, int raw, int centre, float typicalHalf, bool invert)
        {
            float d = raw - centre, a = Math.Abs(d);
            float h = Math.Max(_half[slot], typicalHalf);
            if (a > h) h = Math.Min(a, centre);
            _half[slot] = h;
            float v = h > 0f ? d / h : 0f;
            if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
            return invert ? -v : v;
        }
    }

    public static class PadReports
    {
        public const int SonyVid = 0x054C, NintendoVid = 0x057E;

        public static PadKind KindOf(int vid, int pid)
        {
            if (vid == SonyVid)
            {
                if (pid == 0x05C4 || pid == 0x09CC || pid == 0x0BA0) return PadKind.DualShock4;   // v1, v2, USB wireless adaptor
                if (pid == 0x0CE6) return PadKind.DualSense;
                if (pid == 0x0DF2) return PadKind.DualSenseEdge;
            }
            if (vid == NintendoVid && pid == 0x2009) return PadKind.SwitchPro;   // also 8BitDo pads in Switch mode
            return PadKind.None;
        }

        public static bool IsSony(PadKind k) { return k == PadKind.DualShock4 || k == PadKind.DualSense || k == PadKind.DualSenseEdge; }

        public static string NameOf(PadKind k)
        {
            switch (k)
            {
                case PadKind.DualShock4: return "DUALSHOCK 4 Wireless Controller";
                case PadKind.DualSense: return "DualSense Wireless Controller";
                case PadKind.DualSenseEdge: return "DualSense Edge Wireless Controller";
                case PadKind.SwitchPro: return "Nintendo Switch Pro Controller";
            }
            return "Controller";
        }

        /// <summary>Seconds a pad that was found and opened may go without joining before the log says so.</summary>
        public const int WaitingSeconds = 5;

        /// <summary>The log line for a pad that was found and opened but hasn't joined after WaitingSeconds: nothing has
        /// come from it (raw 0), nothing that came could be read (read 0; unreadId is the last report's id), or its
        /// sticks haven't been seen in the middle. Said once, so a pad that never joins doesn't go unmentioned.</summary>
        public static string Waiting(PadKind kind, bool bluetooth, int raw, int read, int unreadId)
        {
            string who = NameOf(kind) + " (" + (bluetooth ? "Bluetooth" : "USB") + ")";
            if (raw <= 0)
                return "Controllers: " + who + " found, but nothing has come from it in " + WaitingSeconds + " seconds. It joins as soon as it sends"
                    + " something: press a button on it. If it still doesn't join, turn it off and on again"
                    + (bluetooth ? " (or remove it in Windows' Bluetooth settings and pair it again)" : " (or try another USB port or cable)");
            if (read <= 0)
                return "Controllers: " + who + " found and sending, but none of its " + raw + " reports could be read (last report id 0x"
                    + (unreadId & 0xFF).ToString("X2") + "); the game's own controller support handles it";
            return "Controllers: " + who + " found and sending, but its sticks haven't been seen in the middle yet. It joins once they"
                + " are: let go of both sticks (a drifting stick can keep it from joining)";
        }

        /// <summary>Reads one input report (r[0] is its id, n its length). inputLength is the device's input report
        /// length, which tells a Bluetooth DualSense's simple report (device length 78) from the USB one (64).
        /// False for reports that carry no input (replies, unknown modes) or are too short.</summary>
        public static bool Read(PadKind kind, byte[] r, int n, int inputLength, StickRange range, out PadState s)
        {
            s = new PadState();
            if (r == null || n < 2 || n > r.Length) return false;
            byte id = r[0];
            switch (kind)
            {
                case PadKind.DualSense:
                case PadKind.DualSenseEdge:
                    if (id == 0x01 && inputLength <= 64) return n >= 11 && Sony(r, 1, 5, 8, out s);   // USB
                    if (id == 0x31) return n >= 12 && Sony(r, 2, 6, 9, out s);                       // Bluetooth, extended
                    if (id == 0x01) return n >= 10 && SonySimple(r, 1, out s);                        // Bluetooth, simple
                    return false;
                case PadKind.DualShock4:
                    if (id == 0x01) return n >= 10 && SonySimple(r, 1, out s);   // USB and Bluetooth simple
                    if (id == 0x11) return n >= 12 && SonySimple(r, 3, out s);   // Bluetooth, extended
                    return false;
                case PadKind.SwitchPro:
                    if (range == null) range = new StickRange();
                    if (id == 0x3F) return n >= 12 && SwitchSimple(r, range, out s);
                    if (id == 0x30 || id == 0x21) return n >= 12 && SwitchFull(r, range, out s);
                    return false;
            }
            return false;
        }

        static bool Sony(byte[] r, int sticks, int triggers, int buttons, out PadState s)
        {
            s = new PadState();
            Sticks(r, sticks, ref s);
            s.LT = r[triggers] / 255f;
            s.RT = r[triggers + 1] / 255f;
            SonyButtons(r[buttons], r[buttons + 1], r[buttons + 2], ref s);
            return true;
        }

        static bool SonySimple(byte[] r, int at, out PadState s)
        {
            s = new PadState();
            Sticks(r, at, ref s);
            SonyButtons(r[at + 4], r[at + 5], r[at + 6], ref s);
            s.LT = r[at + 7] / 255f;
            s.RT = r[at + 8] / 255f;
            return true;
        }

        static void Sticks(byte[] r, int at, ref PadState s)
        {
            s.LX = Byte(r[at]); s.LY = -Byte(r[at + 1]);
            s.RX = Byte(r[at + 2]); s.RY = -Byte(r[at + 3]);
        }

        static float Byte(byte v)
        {
            float f = (v - 128) / 127f;
            return f < -1f ? -1f : f > 1f ? 1f : f;
        }

        static void SonyButtons(byte b0, byte b1, byte b2, ref PadState s)
        {
            Hat(b0 & 0x0F, ref s);
            s.West = (b0 & 0x10) != 0;    // Square
            s.South = (b0 & 0x20) != 0;   // Cross
            s.East = (b0 & 0x40) != 0;    // Circle
            s.North = (b0 & 0x80) != 0;   // Triangle
            s.LB = (b1 & 0x01) != 0;
            s.RB = (b1 & 0x02) != 0;
            s.Back = (b1 & 0x10) != 0;    // Share / Create
            s.Start = (b1 & 0x20) != 0;   // Options
            s.LS = (b1 & 0x40) != 0;
            s.RS = (b1 & 0x80) != 0;
            s.Home = (b2 & 0x01) != 0;    // PS
            s.Touch = (b2 & 0x02) != 0;   // touch pad click
        }

        /// <summary>A hat switch: 0 up, then clockwise in eighths; anything else is the middle.</summary>
        static void Hat(int h, ref PadState s)
        {
            if (h > 7) return;
            s.Up = h == 7 || h == 0 || h == 1;
            s.Right = h >= 1 && h <= 3;
            s.Down = h >= 3 && h <= 5;
            s.Left = h >= 5 && h <= 7;
        }

        static bool SwitchSimple(byte[] r, StickRange range, out PadState s)
        {
            s = new PadState();
            byte b0 = r[1], b1 = r[2];
            s.South = (b0 & 0x01) != 0;   // B
            s.East = (b0 & 0x02) != 0;    // A
            s.West = (b0 & 0x04) != 0;    // Y
            s.North = (b0 & 0x08) != 0;   // X
            s.LB = (b0 & 0x10) != 0;
            s.RB = (b0 & 0x20) != 0;
            s.LT = (b0 & 0x40) != 0 ? 1f : 0f;   // ZL
            s.RT = (b0 & 0x80) != 0 ? 1f : 0f;   // ZR
            s.Back = (b1 & 0x01) != 0;    // -
            s.Start = (b1 & 0x02) != 0;   // +
            s.LS = (b1 & 0x04) != 0;
            s.RS = (b1 & 0x08) != 0;
            s.Home = (b1 & 0x10) != 0;
            Hat(r[3], ref s);
            const float typical = 16000f;   // the sticks reach about two thirds of the 16-bit range
            s.LX = range.Axis(0, U16(r, 4), 32768, typical, false);
            s.LY = range.Axis(1, U16(r, 6), 32768, typical, true);
            s.RX = range.Axis(2, U16(r, 8), 32768, typical, false);
            s.RY = range.Axis(3, U16(r, 10), 32768, typical, true);
            return true;
        }

        static bool SwitchFull(byte[] r, StickRange range, out PadState s)
        {
            s = new PadState();
            byte right = r[3], shared = r[4], left = r[5];
            s.West = (right & 0x01) != 0;   // Y
            s.North = (right & 0x02) != 0;  // X
            s.South = (right & 0x04) != 0;  // B
            s.East = (right & 0x08) != 0;   // A
            s.RB = (right & 0x40) != 0;
            s.RT = (right & 0x80) != 0 ? 1f : 0f;
            s.Back = (shared & 0x01) != 0;
            s.Start = (shared & 0x02) != 0;
            s.RS = (shared & 0x04) != 0;
            s.LS = (shared & 0x08) != 0;
            s.Home = (shared & 0x10) != 0;
            s.Down = (left & 0x01) != 0;
            s.Up = (left & 0x02) != 0;
            s.Right = (left & 0x04) != 0;
            s.Left = (left & 0x08) != 0;
            s.LB = (left & 0x40) != 0;
            s.LT = (left & 0x80) != 0 ? 1f : 0f;
            const float typical = 1000f;   // 12-bit sticks travel about 1300-1600 each way
            s.LX = range.Axis(4, r[6] | ((r[7] & 0x0F) << 8), 2048, typical, false);
            s.LY = range.Axis(5, (r[7] >> 4) | (r[8] << 4), 2048, typical, false);
            s.RX = range.Axis(6, r[9] | ((r[10] & 0x0F) << 8), 2048, typical, false);
            s.RY = range.Axis(7, (r[10] >> 4) | (r[11] << 4), 2048, typical, false);
            return true;
        }

        static int U16(byte[] r, int at) { return r[at] | (r[at + 1] << 8); }
    }

    /// <summary>A controller read straight from Windows, as an InControl device (same controls and button names
    /// as the game's DualShock 4 profile, so menus, matches, prompts and split-screen treat it like any pad).</summary>
    public class HidPad : InControl.InputDevice
    {
        public readonly HidLink Link;
        readonly bool _sony;

        public HidPad(HidLink link) : this(link.Kind, link.Bluetooth) { Link = link; }

        /// <summary>Without a link (tests): Feed() sets what it reads.</summary>
        public HidPad(PadKind kind, bool bluetooth) : base(PadReports.NameOf(kind))
        {
            _sony = PadReports.IsSony(kind);
            Meta = PadReports.NameOf(kind) + " read directly over " + (bluetooth ? "Bluetooth" : "USB") + " (Decksplash Revived)";
            DeviceClass = InControl.InputDeviceClass.Controller;
            DeviceStyle = _sony ? InControl.InputDeviceStyle.PlayStation4 : InControl.InputDeviceStyle.NintendoSwitch;
            SortOrder = 1000;
            const float lower = 0.2f, upper = 0.9f;   // the game's controller profiles' dead zones
            AddControl(InControl.InputControlType.LeftStickLeft, "Left Stick Left", lower, upper);
            AddControl(InControl.InputControlType.LeftStickRight, "Left Stick Right", lower, upper);
            AddControl(InControl.InputControlType.LeftStickUp, "Left Stick Up", lower, upper);
            AddControl(InControl.InputControlType.LeftStickDown, "Left Stick Down", lower, upper);
            AddControl(InControl.InputControlType.RightStickLeft, "Right Stick Left", lower, upper);
            AddControl(InControl.InputControlType.RightStickRight, "Right Stick Right", lower, upper);
            AddControl(InControl.InputControlType.RightStickUp, "Right Stick Up", lower, upper);
            AddControl(InControl.InputControlType.RightStickDown, "Right Stick Down", lower, upper);
            AddControl(InControl.InputControlType.LeftTrigger, _sony ? "L2" : "ZL", lower, upper);
            AddControl(InControl.InputControlType.RightTrigger, _sony ? "R2" : "ZR", lower, upper);
            AddControl(InControl.InputControlType.DPadUp, "DPad Up", lower, upper);
            AddControl(InControl.InputControlType.DPadDown, "DPad Down", lower, upper);
            AddControl(InControl.InputControlType.DPadLeft, "DPad Left", lower, upper);
            AddControl(InControl.InputControlType.DPadRight, "DPad Right", lower, upper);
            AddControl(InControl.InputControlType.Action1, _sony ? "Cross" : "B");
            AddControl(InControl.InputControlType.Action2, _sony ? "Circle" : "A");
            AddControl(InControl.InputControlType.Action3, _sony ? "Square" : "Y");
            AddControl(InControl.InputControlType.Action4, _sony ? "Triangle" : "X");
            AddControl(InControl.InputControlType.LeftBumper, _sony ? "L1" : "L");
            AddControl(InControl.InputControlType.RightBumper, _sony ? "R1" : "R");
            AddControl(InControl.InputControlType.LeftStickButton, _sony ? "L3" : "Left Stick Button");
            AddControl(InControl.InputControlType.RightStickButton, _sony ? "R3" : "Right Stick Button");
            AddControl(BackControl, _sony ? "Share" : "Minus");
            AddControl(StartControl, _sony ? "Options" : "Plus");
            AddControl(HomeControl, _sony ? "System" : "Home");
            if (_sony) AddControl(InControl.InputControlType.TouchPadButton, "TouchPad Button");
        }

        // the game's DualShock 4 profile: Share, Options, System (its menus answer Share and Options); Switch: Back and Start
        InControl.InputControlType BackControl { get { return _sony ? InControl.InputControlType.Share : InControl.InputControlType.Back; } }
        InControl.InputControlType StartControl { get { return _sony ? InControl.InputControlType.Options : InControl.InputControlType.Start; } }
        InControl.InputControlType HomeControl { get { return _sony ? InControl.InputControlType.System : InControl.InputControlType.Home; } }

        PadState _fed;
        bool _hasFed;
        public readonly HeldLatch Latch = new HeldLatch();
        public void Feed(PadState s) { _fed = s; _hasFed = true; }

        public override void Update(ulong updateTick, float deltaTime)
        {
            PadState s = Latch.Apply(_hasFed || Link == null ? _fed : Link.Latest());
            Set(InControl.InputControlType.LeftStickLeft, Math.Max(0f, -s.LX), updateTick, deltaTime);
            Set(InControl.InputControlType.LeftStickRight, Math.Max(0f, s.LX), updateTick, deltaTime);
            Set(InControl.InputControlType.LeftStickUp, Math.Max(0f, s.LY), updateTick, deltaTime);
            Set(InControl.InputControlType.LeftStickDown, Math.Max(0f, -s.LY), updateTick, deltaTime);
            Set(InControl.InputControlType.RightStickLeft, Math.Max(0f, -s.RX), updateTick, deltaTime);
            Set(InControl.InputControlType.RightStickRight, Math.Max(0f, s.RX), updateTick, deltaTime);
            Set(InControl.InputControlType.RightStickUp, Math.Max(0f, s.RY), updateTick, deltaTime);
            Set(InControl.InputControlType.RightStickDown, Math.Max(0f, -s.RY), updateTick, deltaTime);
            Set(InControl.InputControlType.LeftTrigger, s.LT, updateTick, deltaTime);
            Set(InControl.InputControlType.RightTrigger, s.RT, updateTick, deltaTime);
            Set(InControl.InputControlType.DPadUp, s.Up ? 1f : 0f, updateTick, deltaTime);
            Set(InControl.InputControlType.DPadDown, s.Down ? 1f : 0f, updateTick, deltaTime);
            Set(InControl.InputControlType.DPadLeft, s.Left ? 1f : 0f, updateTick, deltaTime);
            Set(InControl.InputControlType.DPadRight, s.Right ? 1f : 0f, updateTick, deltaTime);
            Press(InControl.InputControlType.Action1, s.South, updateTick, deltaTime);
            Press(InControl.InputControlType.Action2, s.East, updateTick, deltaTime);
            Press(InControl.InputControlType.Action3, s.West, updateTick, deltaTime);
            Press(InControl.InputControlType.Action4, s.North, updateTick, deltaTime);
            Press(InControl.InputControlType.LeftBumper, s.LB, updateTick, deltaTime);
            Press(InControl.InputControlType.RightBumper, s.RB, updateTick, deltaTime);
            Press(InControl.InputControlType.LeftStickButton, s.LS, updateTick, deltaTime);
            Press(InControl.InputControlType.RightStickButton, s.RS, updateTick, deltaTime);
            Press(BackControl, s.Back, updateTick, deltaTime);
            Press(StartControl, s.Start, updateTick, deltaTime);
            Press(HomeControl, s.Home, updateTick, deltaTime);
            if (_sony) Press(InControl.InputControlType.TouchPadButton, s.Touch, updateTick, deltaTime);
        }

        void Set(InControl.InputControlType t, float v, ulong tick, float dt) { UpdateWithValue(t, v, tick, dt); }
        void Press(InControl.InputControlType t, bool down, ulong tick, float dt) { UpdateWithState(t, down, tick, dt); }
    }

    /// <summary>A button already down when a pad joins counts only after it has been let go: the press that woke a
    /// Switch Pro pad (it only reports changes) has already reached the game through its DirectInput twin.</summary>
    public class HeldLatch
    {
        bool _first = true;
        int _ignore;

        public PadState Apply(PadState s)
        {
            int held = Held(s);
            if (_first) { _ignore = held; _first = false; }
            _ignore &= held;   // a let-go button is the pad's again
            return Without(s, _ignore);
        }

        /// <summary>The buttons (and full triggers) held down, one bit each.</summary>
        public static int Held(PadState s)
        {
            return Bit(s.South, 0) | Bit(s.East, 1) | Bit(s.West, 2) | Bit(s.North, 3) | Bit(s.LB, 4) | Bit(s.RB, 5) | Bit(s.LS, 6) | Bit(s.RS, 7)
                   | Bit(s.Back, 8) | Bit(s.Start, 9) | Bit(s.Home, 10) | Bit(s.Touch, 11) | Bit(s.Up, 12) | Bit(s.Down, 13) | Bit(s.Left, 14)
                   | Bit(s.Right, 15) | Bit(s.LT > 0.5f, 16) | Bit(s.RT > 0.5f, 17);
        }

        static int Bit(bool on, int i) { return on ? 1 << i : 0; }

        static PadState Without(PadState s, int ignore)
        {
            if (ignore == 0) return s;
            if ((ignore & 1 << 0) != 0) s.South = false;
            if ((ignore & 1 << 1) != 0) s.East = false;
            if ((ignore & 1 << 2) != 0) s.West = false;
            if ((ignore & 1 << 3) != 0) s.North = false;
            if ((ignore & 1 << 4) != 0) s.LB = false;
            if ((ignore & 1 << 5) != 0) s.RB = false;
            if ((ignore & 1 << 6) != 0) s.LS = false;
            if ((ignore & 1 << 7) != 0) s.RS = false;
            if ((ignore & 1 << 8) != 0) s.Back = false;
            if ((ignore & 1 << 9) != 0) s.Start = false;
            if ((ignore & 1 << 10) != 0) s.Home = false;
            if ((ignore & 1 << 11) != 0) s.Touch = false;
            if ((ignore & 1 << 12) != 0) s.Up = false;
            if ((ignore & 1 << 13) != 0) s.Down = false;
            if ((ignore & 1 << 14) != 0) s.Left = false;
            if ((ignore & 1 << 15) != 0) s.Right = false;
            if ((ignore & 1 << 16) != 0) s.LT = 0f;
            if ((ignore & 1 << 17) != 0) s.RT = 0f;
            return s;
        }
    }

    /// <summary>One open HID controller and the background thread reading it.</summary>
    public sealed class HidLink
    {
        public readonly string Path;
        public readonly PadKind Kind;
        public readonly bool Bluetooth;
        public readonly DateTime OpenedAt = DateTime.UtcNow;
        public HidPad Pad;              // main thread only
        public string Error;            // why reading stopped
        public bool StandIn;            // test 10's stand-in pads (named pipes): no DirectInput twin to take out
        public bool ToldWaiting;        // main thread only: the log has said it was found but hasn't joined yet

        readonly int _inLen, _outLen;
        readonly bool _canWrite;
        readonly StickRange _range = new StickRange();
        readonly object _lock = new object();
        IntPtr _h, _buf, _ov, _ev, _wbuf, _wov, _wev;
        bool _pending;
        int _packet;
        Thread _thread;
        volatile bool _stop, _dead;
        PadState _state;
        bool _seenAtRest;
        int _reports, _raw, _unreadId = -1;

        public bool Dead { get { return _dead; } }
        /// <summary>It has sent input, and been seen with its sticks in the middle.</summary>
        public bool Ready { get { lock (_lock) return _reports > 0 && _seenAtRest; } }
        public int Reports { get { lock (_lock) return _reports; } }
        /// <summary>Every report that came from it, read or not.</summary>
        public int RawReports { get { lock (_lock) return _raw; } }
        /// <summary>The id of the last report that couldn't be read (-1: none).</summary>
        public int UnreadId { get { lock (_lock) return _unreadId; } }
        public PadState Latest() { lock (_lock) return _state; }

        HidLink(Hid.Info info, PadKind kind, IntPtr h, bool canWrite)
        {
            Path = info.Path; Kind = kind; _h = h; _canWrite = canWrite;
            _inLen = Math.Max(info.InputLength, 2);
            _outLen = info.OutputLength;
            Bluetooth = Hid.IsBluetoothPath(info.Path) || (PadReports.IsSony(kind) && info.InputLength > 64);
        }

        public static HidLink Open(Hid.Info info, PadKind kind, out string why)
        {
            why = null;
            bool canWrite = true;
            IntPtr h = Hid.CreateFileW(info.Path, Hid.GENERIC_READ | Hid.GENERIC_WRITE, Hid.FILE_SHARE_READ | Hid.FILE_SHARE_WRITE, IntPtr.Zero, Hid.OPEN_EXISTING, Hid.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (Hid.Bad(h))
            {
                canWrite = false;
                h = Hid.CreateFileW(info.Path, Hid.GENERIC_READ, Hid.FILE_SHARE_READ | Hid.FILE_SHARE_WRITE, IntPtr.Zero, Hid.OPEN_EXISTING, Hid.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            }
            if (Hid.Bad(h)) { why = Hid.ErrorText(Marshal.GetLastWin32Error()); return null; }
            HidLink l = new HidLink(info, kind, h, canWrite);
            try
            {
                l._buf = Marshal.AllocHGlobal(l._inLen);
                l._ov = Hid.NewOverlapped(out l._ev);
                if (l._outLen > 0) { l._wbuf = Marshal.AllocHGlobal(l._outLen); l._wov = Hid.NewOverlapped(out l._wev); }
                l._thread = new Thread(l.Run);
                l._thread.IsBackground = true;
                l._thread.Name = "DSR controller";
                l._thread.Start();
                return l;
            }
            catch (Exception e) { why = e.Message; l.Close(); return null; }
        }

        public void Stop() { _stop = true; }
        public void Join(int ms) { try { if (_thread != null) _thread.Join(ms); } catch { } }

        void Run()
        {
            try
            {
                if (Kind == PadKind.SwitchPro && !Bluetooth && _canWrite && _outLen >= 12) SwitchUsbStart();
                byte[] report = new byte[_inLen];
                while (!_stop)
                {
                    int n = ReadReport(250);
                    if (n < 0) break;
                    if (n == 0) continue;
                    n = Math.Min(n, _inLen);
                    Marshal.Copy(_buf, report, 0, n);
                    PadState s;
                    bool read = PadReports.Read(Kind, report, n, _inLen, _range, out s);
                    lock (_lock)
                    {
                        _raw++;
                        if (!read) { _unreadId = report[0]; continue; }
                        _state = s;
                        _reports++;
                        if (s.AtRest) _seenAtRest = true;
                    }
                }
                if (!_stop && Error == null) Error = "the controller stopped answering (" + Hid.ErrorText(Marshal.GetLastWin32Error()) + ")";
            }
            catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; }
            finally { Close(); _dead = true; }
        }

        /// <summary>Bytes of the next input report (0 if none came within timeoutMs, -1 if the device is gone). A read
        /// that is still waiting carries over to the next call.</summary>
        int ReadReport(int timeoutMs)
        {
            int n;
            if (!_pending)
            {
                Hid.ResetOverlapped(_ov);
                if (Hid.ReadFile(_h, _buf, _inLen, IntPtr.Zero, _ov))
                    return Hid.GetOverlappedResult(_h, _ov, out n, false) ? n : -1;
                if (Marshal.GetLastWin32Error() != Hid.ERROR_IO_PENDING) return -1;
                _pending = true;
            }
            uint w = Hid.WaitForSingleObject(_ev, timeoutMs);
            if (w == Hid.WAIT_TIMEOUT) return 0;
            if (w != 0) return -1;
            _pending = false;
            return Hid.GetOverlappedResult(_h, _ov, out n, false) ? n : -1;
        }

        bool Write(byte[] data)
        {
            if (_wbuf == IntPtr.Zero || !_canWrite) return false;
            byte[] b = new byte[_outLen];
            Array.Copy(data, b, Math.Min(data.Length, _outLen));
            Marshal.Copy(b, 0, _wbuf, _outLen);
            Hid.ResetOverlapped(_wov);
            int n;
            if (Hid.WriteFile(_h, _wbuf, _outLen, IntPtr.Zero, _wov)) return true;
            if (Marshal.GetLastWin32Error() != Hid.ERROR_IO_PENDING) return false;
            if (Hid.WaitForSingleObject(_wev, 250) == 0) return Hid.GetOverlappedResult(_h, _wov, out n, false);
            Hid.CancelIoEx(_h, _wov);
            Hid.GetOverlappedResult(_h, _wov, out n, true);   // the buffer is ours again once this returns
            return false;
        }

        // A USB Switch Pro Controller only sends input once it has had the same handshake a Switch (and SDL / Steam)
        // gives it: status, handshake, high speed, handshake, "USB only", then full input reports and player light 1.
        void SwitchUsbStart()
        {
            Proprietary(0x01, true);
            Proprietary(0x02, true);
            Proprietary(0x03, true);
            Proprietary(0x02, true);
            Proprietary(0x04, false);
            Subcommand(0x03, 0x30);   // input report mode: full (0x30)
            Subcommand(0x30, 0x01);   // player lights: 1
        }

        void Proprietary(byte command, bool waitForReply)
        {
            if (!Write(new byte[] { 0x80, command }) || !waitForReply) return;
            DateTime until = DateTime.UtcNow.AddMilliseconds(150);
            while (!_stop && DateTime.UtcNow < until)
            {
                int n = ReadReport(50);
                if (n < 0) return;
                if (n >= 2 && Marshal.ReadByte(_buf, 0) == 0x81 && Marshal.ReadByte(_buf, 1) == command) return;
            }
        }

        void Subcommand(byte id, byte arg)
        {
            byte[] b = { 0x01, (byte)(_packet++ & 0x0F), 0x00, 0x01, 0x40, 0x40, 0x00, 0x01, 0x40, 0x40, id, arg };   // no rumble
            if (!Write(b)) return;
            DateTime until = DateTime.UtcNow.AddMilliseconds(150);
            while (!_stop && DateTime.UtcNow < until)
            {
                int n = ReadReport(50);
                if (n < 0) return;
                if (n >= 15 && Marshal.ReadByte(_buf, 0) == 0x21 && Marshal.ReadByte(_buf, 14) == id) return;
            }
        }

        void Close()
        {
            try
            {
                if (!Hid.Bad(_h))
                {
                    int n;
                    if (_pending) { Hid.CancelIo(_h); Hid.GetOverlappedResult(_h, _ov, out n, true); _pending = false; }
                    Hid.CloseHandle(_h);
                }
            }
            catch { }
            _h = IntPtr.Zero;
            Free(ref _ev, true); Free(ref _wev, true);
            Free(ref _buf, false); Free(ref _ov, false); Free(ref _wbuf, false); Free(ref _wov, false);
        }

        static void Free(ref IntPtr p, bool handle)
        {
            if (p == IntPtr.Zero) return;
            try { if (handle) Hid.CloseHandle(p); else Marshal.FreeHGlobal(p); } catch { }
            p = IntPtr.Zero;
        }
    }

    /// <summary>Windows HID: finding controllers and opening them (hid.dll, setupapi.dll, kernel32.dll).</summary>
    public static class Hid
    {
        public struct Info { public string Path; public int Vid, Pid, UsagePage, Usage, InputLength, OutputLength; }

        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2,
                          OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000, WAIT_TIMEOUT = 0x102;
        public const int ERROR_IO_PENDING = 997;
        const int DIGCF_PRESENT = 0x02, DIGCF_DEVICEINTERFACE = 0x10, HIDP_STATUS_SUCCESS = 0x00110000;

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetAttributes(IntPtr h, IntPtr attributes);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, IntPtr caps);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid guid, int index, IntPtr data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, IntPtr data, IntPtr detail, int size, out int required, IntPtr devInfo);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool ReadFile(IntPtr h, IntPtr buffer, int length, IntPtr read, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool WriteFile(IntPtr h, IntPtr buffer, int length, IntPtr written, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetOverlappedResult(IntPtr h, IntPtr overlapped, out int transferred, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateEventW(IntPtr security, bool manualReset, bool initialState, IntPtr name);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr h, int milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CancelIo(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CancelIoEx(IntPtr h, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);

        public static bool Bad(IntPtr h) { return h == IntPtr.Zero || h == new IntPtr(-1); }

        /// <summary>Bluetooth HID devices sit under the Bluetooth HID service (classic) or HID over GATT (LE).</summary>
        public static bool IsBluetoothPath(string path)
        {
            string p = (path ?? "").ToLowerInvariant();
            return p.Contains("{00001124-0000-1000-8000-00805f9b34fb}") || p.Contains("{00001812-0000-1000-8000-00805f9b34fb}") || p.Contains("bthenum") || p.Contains("bthledevice");
        }

        /// <summary>A path that may belong to a Sony or Nintendo device (so keyboards and mice are never opened).</summary>
        public static bool MaybeOurs(string path)
        {
            string p = (path ?? "").ToLowerInvariant();
            return p.Contains("054c") || p.Contains("057e");
        }

        public static string ErrorText(int code)
        {
            switch (code)
            {
                case 2: case 3: return "not found";
                case 5: return "access denied - another program has it to itself";
                case 32: return "in use by another program";
                case 109: case 1167: return "disconnected";
                case 995: return "stopped";
            }
            return "Windows error " + code;
        }

        // OVERLAPPED: Internal, InternalHigh (pointer size each), Offset, OffsetHigh (4 each), hEvent (pointer size)
        static int OverlappedSize { get { return IntPtr.Size * 3 + 8; } }

        public static IntPtr NewOverlapped(out IntPtr ev)
        {
            ev = CreateEventW(IntPtr.Zero, true, false, IntPtr.Zero);
            if (ev == IntPtr.Zero) throw new Exception("CreateEvent failed (" + Marshal.GetLastWin32Error() + ")");
            IntPtr ov = Marshal.AllocHGlobal(OverlappedSize);
            for (int i = 0; i < OverlappedSize; i++) Marshal.WriteByte(ov, i, 0);
            Marshal.WriteIntPtr(ov, IntPtr.Size * 2 + 8, ev);
            return ov;
        }

        public static void ResetOverlapped(IntPtr ov)
        {
            for (int i = 0; i < IntPtr.Size * 2 + 8; i++) Marshal.WriteByte(ov, i, 0);   // everything but hEvent
        }

        /// <summary>Every present HID game controller from Sony or Nintendo.</summary>
        public static List<Info> Enumerate()
        {
            List<Info> list = new List<Info>();
            Guid guid;
            HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (Bad(set)) return list;
            int ifSize = 4 + 16 + 4 + IntPtr.Size;   // SP_DEVICE_INTERFACE_DATA
            IntPtr ifData = Marshal.AllocHGlobal(ifSize);
            try
            {
                for (int i = 0; i < 512; i++)
                {
                    for (int b = 0; b < ifSize; b++) Marshal.WriteByte(ifData, b, 0);
                    Marshal.WriteInt32(ifData, ifSize);
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ifData)) break;
                    int need;
                    SetupDiGetDeviceInterfaceDetailW(set, ifData, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    if (need < 8 || need > 8192) continue;
                    IntPtr detail = Marshal.AllocHGlobal(need);
                    string path = null;
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);   // SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize
                        if (SetupDiGetDeviceInterfaceDetailW(set, ifData, detail, need, out need, IntPtr.Zero))
                            path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                    if (string.IsNullOrEmpty(path) || !MaybeOurs(path)) continue;
                    Info info;
                    if (Query(path, out info) && PadReports.KindOf(info.Vid, info.Pid) != PadKind.None) list.Add(info);
                }
            }
            finally { Marshal.FreeHGlobal(ifData); SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        /// <summary>Vendor, product and report sizes, read without asking for read or write access.</summary>
        static bool Query(string path, out Info info)
        {
            info = new Info { Path = path };
            IntPtr h = CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (Bad(h)) return false;
            IntPtr mem = Marshal.AllocHGlobal(64);
            try
            {
                for (int b = 0; b < 64; b++) Marshal.WriteByte(mem, b, 0);
                Marshal.WriteInt32(mem, 12);   // HIDD_ATTRIBUTES.Size
                if (!HidD_GetAttributes(h, mem)) return false;
                info.Vid = (ushort)Marshal.ReadInt16(mem, 4);
                info.Pid = (ushort)Marshal.ReadInt16(mem, 6);
                IntPtr pp;
                if (!HidD_GetPreparsedData(h, out pp)) return false;
                try
                {
                    for (int b = 0; b < 64; b++) Marshal.WriteByte(mem, b, 0);
                    if (HidP_GetCaps(pp, mem) != HIDP_STATUS_SUCCESS) return false;   // HIDP_CAPS
                    info.Usage = (ushort)Marshal.ReadInt16(mem, 0);
                    info.UsagePage = (ushort)Marshal.ReadInt16(mem, 2);
                    info.InputLength = (ushort)Marshal.ReadInt16(mem, 4);
                    info.OutputLength = (ushort)Marshal.ReadInt16(mem, 6);
                }
                finally { HidD_FreePreparsedData(pp); }
                return true;
            }
            finally { Marshal.FreeHGlobal(mem); CloseHandle(h); }
        }
    }

    /// <summary>Finds and reads the controllers above, attaches them to InControl, and takes out their DirectInput twins.</summary>
    public static class Gamepads
    {
        static readonly List<HidLink> _links = new List<HidLink>();          // locked: shared with the scan thread
        static readonly Dictionary<string, DateTime> _retryAt = new Dictionary<string, DateTime>();
        static readonly HashSet<string> _toldFailed = new HashSet<string>(), _toldOwner = new HashSet<string>();
        static readonly List<string> _messages = new List<string>();
        static volatile bool _quit, _sonyBlocked, _switchBlocked;
        static bool _started, _off, _direct;
        static Thread _scan;
        static float _nextReport;
        static string _lastReport = "";
        static System.Reflection.FieldInfo _profileField;

        public static bool Running { get { return _direct; } }

        public static void Tick()
        {
            if (_off) return;
            if (!_started)
            {
                if (!InControl.InputManager.IsSetup) return;
                _started = true;
                if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) { _off = true; return; }
                if (Config.ReadControllersDirectly)
                {
                    _direct = true;
                    _scan = new Thread(ScanLoop);
                    _scan.IsBackground = true;
                    _scan.Name = "DSR controller scan";
                    _scan.Start();
                }
                else Log.Info("Controllers: reading PlayStation / Switch Pro pads directly is off (ReadControllersDirectly=false); the game's own controller support only");
            }
            lock (_messages) { foreach (string m in _messages) Log.Info(m); _messages.Clear(); }
            if (!InControl.InputManager.IsSetup) return;   // InControl is between a reset and its next setup

            List<HidLink> links;
            lock (_links) links = new List<HidLink>(_links);
            foreach (HidLink l in links)
            {
                if (l.Dead)
                {
                    if (l.Pad != null && l.Pad.IsAttached) InControl.InputManager.DetachDevice(l.Pad);
                    lock (_links)
                    {
                        _links.Remove(l);
                        if ((DateTime.UtcNow - l.OpenedAt).TotalSeconds < 5) _retryAt[l.Path] = DateTime.UtcNow.AddSeconds(15);   // no open-fail-open loop
                    }
                    Log.Info("Controllers: " + PadReports.NameOf(l.Kind) + " (" + (l.Bluetooth ? "Bluetooth" : "USB") + ") gone" + (l.Error != null ? ": " + l.Error : ""));
                    continue;
                }
                if (l.Pad == null)
                {
                    if (!l.Ready)
                    {
                        if (!l.ToldWaiting && !l.StandIn && (DateTime.UtcNow - l.OpenedAt).TotalSeconds >= PadReports.WaitingSeconds)
                        {
                            l.ToldWaiting = true;
                            Log.Info(PadReports.Waiting(l.Kind, l.Bluetooth, l.RawReports, l.Reports, l.UnreadId));
                        }
                        continue;
                    }
                    l.Pad = new HidPad(l);
                    InControl.InputManager.AttachDevice(l.Pad);
                    Log.Info("Controllers: " + PadReports.NameOf(l.Kind) + " connected over " + (l.Bluetooth ? "Bluetooth" : "USB") + ", read directly");
                }
                else if (!l.Pad.IsAttached) InControl.InputManager.AttachDevice(l.Pad);   // InControl was reset
            }
            RemoveTwins(links);
            if (Time.unscaledTime >= _nextReport) { _nextReport = Time.unscaledTime + 1f; Report(false); }
        }

        /// <summary>Quitting: the reading threads stop (they check every quarter of a second).</summary>
        public static void Shutdown()
        {
            _quit = true;
            List<HidLink> links;
            lock (_links) links = new List<HidLink>(_links);
            foreach (HidLink l in links) l.Stop();
            DateTime until = DateTime.UtcNow.AddMilliseconds(400);
            foreach (HidLink l in links) l.Join(Math.Max(0, (int)(until - DateTime.UtcNow).TotalMilliseconds));
        }

        static void Say(string m) { lock (_messages) _messages.Add(m); }

        /// <summary>Test 10: a stand-in pad opened by the test joins like one found by the scan.</summary>
        public static void Adopt(HidLink link) { if (link != null) lock (_links) _links.Add(link); }

        static void ScanLoop()
        {
            int failures = 0;
            while (!_quit)
            {
                int wait = 20;
                try { Scan(); failures = 0; }
                catch (Exception e)
                {
                    Say("Controllers: looking for PlayStation / Switch Pro pads failed (" + e.GetType().Name + ": " + e.Message + ")" + (++failures >= 3 ? "; giving up - the game's own controller support still works" : "; trying again"));
                    if (failures >= 3) return;
                    wait = 100;
                }
                for (int i = 0; i < wait && !_quit; i++) Thread.Sleep(100);
            }
        }

        // Programs that turn these pads into a virtual Xbox pad: reading the real pad as well would make one controller
        // two (two players in split-screen), so while one runs its pads are left to it, as before.
        static readonly string[] Mappers = { "DS4Windows", "DSX", "DualSenseX", "BetterJoy", "BetterJoyForCemu", "InputMapper", "reWASDEngine" };

        /// <summary>Steam Input tells the games it starts which real pads it has turned into virtual ones
        /// (SDL_GAMECONTROLLER_IGNORE_DEVICES: 0xVVVV/0xPPPP, comma separated).</summary>
        public static bool SteamHas(string ignoreList, int vid, int pid)
        {
            if (string.IsNullOrEmpty(ignoreList)) return false;
            foreach (string part in ignoreList.Split(','))
            {
                string[] vp = part.Trim().Split('/');
                if (vp.Length != 2) continue;
                int v, p;
                if (Hex(vp[0], out v) && Hex(vp[1], out p) && v == vid && p == pid) return true;
            }
            return false;
        }

        static bool Hex(string s, out int v)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("0x") || s.StartsWith("0X")) s = s.Substring(2);
            return int.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v);
        }

        static string _mapper;
        static DateTime _mapperAt;

        /// <summary>One of the mapper programs, if one is running (looked up at most every 10 seconds).</summary>
        static string RunningMapper()
        {
            if (DateTime.UtcNow < _mapperAt) return _mapper;
            _mapperAt = DateTime.UtcNow.AddSeconds(10);
            string found = null;
            try
            {
                foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
                {
                    try
                    {
                        string n = p.ProcessName;
                        if (found == null) foreach (string m in Mappers) if (string.Equals(n, m, StringComparison.OrdinalIgnoreCase)) found = m;
                    }
                    catch { }
                    try { p.Dispose(); } catch { }
                }
            }
            catch { }
            _mapper = found;
            return found;
        }

        static void Scan()
        {
            bool sonyBlocked = false, switchBlocked = false;
            string steam = null, mapper = null;
            try { steam = Environment.GetEnvironmentVariable("SDL_GAMECONTROLLER_IGNORE_DEVICES"); } catch { }
            List<Hid.Info> found = Hid.Enumerate();
            if (found.Count > 0) mapper = RunningMapper();
            foreach (Hid.Info f in found)
            {
                PadKind kind = PadReports.KindOf(f.Vid, f.Pid);
                if (kind == PadKind.None || f.UsagePage != 1 || (f.Usage != 4 && f.Usage != 5)) continue;   // joystick / game pad
                string owner = SteamHas(steam, f.Vid, f.Pid) ? "Steam Input" : mapper;
                if (owner != null)
                {
                    if (PadReports.IsSony(kind)) sonyBlocked = true; else switchBlocked = true;
                    if (_toldOwner.Add(f.Path + owner)) Say("Controllers: the " + PadReports.NameOf(kind) + " is left to " + owner + ", which gives the game a virtual pad for it");
                    lock (_links) foreach (HidLink l in _links) if (l.Path == f.Path) l.Stop();   // it started after the pad was opened here
                    continue;
                }
                bool open = false, wait = false;
                lock (_links)
                {
                    foreach (HidLink l in _links) if (l.Path == f.Path && !l.Dead) open = true;
                    DateTime t;
                    wait = !open && _retryAt.TryGetValue(f.Path, out t) && DateTime.UtcNow < t;
                }
                if (open) continue;
                string why = null;
                HidLink link = wait ? null : HidLink.Open(f, kind, out why);
                if (link == null)
                {
                    if (PadReports.IsSony(kind)) sonyBlocked = true; else switchBlocked = true;
                    if (wait) continue;
                    lock (_links) _retryAt[f.Path] = DateTime.UtcNow.AddSeconds(10);
                    if (_toldFailed.Add(f.Path))
                        Say("Controllers: could not open the " + PadReports.NameOf(kind) + " (" + why + "); the game's own controller support handles it");
                    continue;
                }
                lock (_links) _links.Add(link);
            }
            _sonyBlocked = sonyBlocked;
            _switchBlocked = switchBlocked;
        }

        /// <summary>Which of the DirectInput twins to take out: the n that have been still the longest (a pad that
        /// has stopped answering DirectInput never changes; one that answers moves with its HID self).</summary>
        public static List<int> PickTwins(IList<ulong> lastChangeTicks, int n)
        {
            List<int> idx = new List<int>();
            for (int i = 0; i < lastChangeTicks.Count; i++) idx.Add(i);
            idx.Sort((a, b) => lastChangeTicks[a] != lastChangeTicks[b] ? lastChangeTicks[a].CompareTo(lastChangeTicks[b]) : a.CompareTo(b));
            if (idx.Count > n) idx.RemoveRange(Math.Max(n, 0), idx.Count - Math.Max(n, 0));
            return idx;
        }

        static void RemoveTwins(List<HidLink> links)
        {
            int sony = 0, nx = 0;
            foreach (HidLink l in links)
                if (!l.Dead && !l.StandIn && l.Pad != null && l.Pad.IsAttached) { if (PadReports.IsSony(l.Kind)) sony++; else nx++; }
            if (sony == 0 && nx == 0) return;
            List<InControl.InputDevice> sonyTwins = new List<InControl.InputDevice>(), nxTwins = new List<InControl.InputDevice>();
            foreach (InControl.InputDevice d in InControl.InputManager.Devices)
            {
                if (d == null || d is HidPad || d.GetType().Name != "UnityInputDevice") continue;
                object profile = ProfileOf(d);
                if (profile is InControl.PlayStation4WinProfile) sonyTwins.Add(d);   // DualSenseWinProfile is one too
                else if (profile is SwitchProWinProfile) nxTwins.Add(d);
            }
            // a pad that could not be opened is still the game's: then the twins can't be told apart, so all stay
            if (sony > 0 && !_sonyBlocked) Detach(sonyTwins, sony);
            if (nx > 0 && !_switchBlocked) Detach(nxTwins, nx);
        }

        static void Detach(List<InControl.InputDevice> twins, int n)
        {
            if (twins.Count == 0) return;
            List<ulong> ticks = new List<ulong>();
            foreach (InControl.InputDevice d in twins) ticks.Add(d.LastChangeTick);
            foreach (int i in PickTwins(ticks, n))
            {
                InControl.InputManager.DetachDevice(twins[i]);
                Log.Info("Controllers: \"" + twins[i].Name + "\" (DirectInput) left to its directly read self");
            }
        }

        static object ProfileOf(InControl.InputDevice d)
        {
            try
            {
                if (_profileField == null) _profileField = d.GetType().GetField("profile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                return _profileField != null ? _profileField.GetValue(d) : null;
            }
            catch { return null; }
        }

        /// <summary>The log gets every change in what the game can see: Windows' joysticks and InControl's devices.</summary>
        static void Report(bool force)
        {
            try
            {
                string[] joysticks = Input.GetJoystickNames();
                List<string> named = new List<string>();
                foreach (string j in joysticks) named.Add(string.IsNullOrEmpty(j) ? "(empty slot)" : "\"" + j + "\"");
                List<string> devices = new List<string>();
                foreach (InControl.InputDevice d in InControl.InputManager.Devices)
                {
                    if (d == null) continue;
                    string how = d is HidPad ? "read directly" : d.GetType().Name == "XInputDevice" ? "XInput" : d.GetType().Name == "UnityInputDevice" ? (d.IsKnown ? "DirectInput" : "DirectInput, UNKNOWN - no buttons") : d.GetType().Name;
                    devices.Add(d.Name + " (" + how + ")");
                }
                string text = "Windows joysticks: " + (named.Count == 0 ? "none" : string.Join(", ", named.ToArray())) + ". Controllers in the game: " + (devices.Count == 0 ? "none" : string.Join(", ", devices.ToArray()));
                if (!force && text == _lastReport) return;
                _lastReport = text;
                Log.Info("Controllers: " + text);
            }
            catch (Exception e) { Log.Exception("controller report", e); }
        }
    }

    // A Switch Pro Controller on Bluetooth as Windows' DirectInput sees it ("Wireless Gamepad"; SDL's mapping):
    // buttons B A Y X L R ZL ZR - + LS RS Home Capture, left stick X/Y, right stick on the 3rd and 4th axes (Z/Rz or
    // Rx/Ry depending on the driver, so both are read; the unused ones sit at 0), d-pad on the hat. Used when the pad
    // can't be read directly. Over USB it needs the handshake above, which DirectInput can't give.
    public class SwitchProWinProfile : InControl.UnityInputDeviceProfile
    {
        public SwitchProWinProfile()
        {
            Name = "Nintendo Switch Pro Controller";
            Meta = "Switch Pro Controller on Windows, Bluetooth (Decksplash Revived)";
            DeviceClass = InControl.InputDeviceClass.Controller;
            DeviceStyle = InControl.InputDeviceStyle.NintendoSwitch;
            IncludePlatforms = new[] { "Windows" };
            JoystickNames = new[] { "Wireless Gamepad", "Pro Controller", "Nintendo Switch Pro Controller" };
            LowerDeadZone = 0.2f;
            UpperDeadZone = 0.65f;   // its sticks reach about two thirds of the axis
            ButtonMappings = new[]
            {
                Button("B", InControl.InputControlType.Action1, Button0),
                Button("A", InControl.InputControlType.Action2, Button1),
                Button("Y", InControl.InputControlType.Action3, Button2),
                Button("X", InControl.InputControlType.Action4, Button3),
                Button("L", InControl.InputControlType.LeftBumper, Button4),
                Button("R", InControl.InputControlType.RightBumper, Button5),
                Button("ZL", InControl.InputControlType.LeftTrigger, Button6),
                Button("ZR", InControl.InputControlType.RightTrigger, Button7),
                Button("Minus", InControl.InputControlType.Back, Button8),
                Button("Plus", InControl.InputControlType.Start, Button9),
                Button("Left Stick Button", InControl.InputControlType.LeftStickButton, Button10),
                Button("Right Stick Button", InControl.InputControlType.RightStickButton, Button11),
                Button("Home", InControl.InputControlType.Home, Button12),
            };
            AnalogMappings = new[]
            {
                LeftStickLeftMapping(Analog0), LeftStickRightMapping(Analog0),
                LeftStickUpMapping(Analog1), LeftStickDownMapping(Analog1),
                RightStickLeftMapping(Analog2), RightStickRightMapping(Analog2),
                RightStickLeftMapping(Analog3), RightStickRightMapping(Analog3),
                RightStickUpMapping(Analog4), RightStickDownMapping(Analog4),
                RightStickUpMapping(Analog5), RightStickDownMapping(Analog5),
                DPadLeftMapping(Analog6), DPadRightMapping(Analog6),
                DPadUpMapping2(Analog7), DPadDownMapping2(Analog7),
            };
        }

        static InControl.InputControlMapping Button(string handle, InControl.InputControlType target, InControl.InputControlSource source)
        {
            return new InControl.InputControlMapping { Handle = handle, Target = target, Source = source };
        }
    }
}
