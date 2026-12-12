// 1.9.23: test 10's first part - the controllers read straight from Windows (Gamepads.cs), in the game.
// A real DualSense or Switch Pro can't be plugged in by a program, so two stand-ins are made from Windows named pipes:
// the reader opens them with the same calls it uses for a controller (CreateFile, overlapped ReadFile / WriteFile, the
// game's own Mono), reads the reports this test writes, and the pads go into InControl like a real one. A USB Switch Pro
// stand-in also checks the handshake the reader sends. Then each pipe is closed, as if the pad were unplugged.
// Also: Windows' HID search runs and its result (the real controllers plugged in) goes into the results.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using InControl;

namespace DeckSplashRevival
{
    /// <summary>The far end of a stand-in controller: a message pipe this test writes reports into.</summary>
    public sealed class PipePad
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maxInstances, uint outBuffer, uint inBuffer, uint timeout, IntPtr security);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ConnectNamedPipe(IntPtr h, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(IntPtr h, byte[] buffer, int length, out int written, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(IntPtr h, byte[] buffer, int length, out int read, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool PeekNamedPipe(IntPtr h, IntPtr buffer, int size, IntPtr read, out int available, IntPtr left);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);

        public readonly string Path;
        IntPtr _h;
        readonly object _lock = new object();

        public PipePad(string tag)
        {
            Path = @"\\.\pipe\dsr-pad-" + tag + "-" + System.Diagnostics.Process.GetCurrentProcess().Id;
            // duplex, message type and read mode, one instance
            _h = CreateNamedPipeW(Path, 3, 4 | 2, 1, 4096, 4096, 0, IntPtr.Zero);
            if (Hid.Bad(_h)) throw new Exception("CreateNamedPipe failed (" + Marshal.GetLastWin32Error() + ")");
        }

        /// <summary>After the reader has opened its end (it may already have: ERROR_PIPE_CONNECTED).</summary>
        public bool Connected()
        {
            lock (_lock) return ConnectNamedPipe(_h, IntPtr.Zero) || Marshal.GetLastWin32Error() == 535;
        }

        public bool Send(byte[] report) { int n; lock (_lock) return !Hid.Bad(_h) && WriteFile(_h, report, report.Length, out n, IntPtr.Zero) && n == report.Length; }

        /// <summary>The next message the reader wrote, or null after timeoutMs.</summary>
        public byte[] Receive(int timeoutMs)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < until)
            {
                int available;
                lock (_lock)
                {
                    if (Hid.Bad(_h) || !PeekNamedPipe(_h, IntPtr.Zero, 0, IntPtr.Zero, out available, IntPtr.Zero)) return null;
                    if (available > 0)
                    {
                        byte[] b = new byte[Math.Max(available, 64)];
                        int n;
                        if (!ReadFile(_h, b, b.Length, out n, IntPtr.Zero)) return null;
                        Array.Resize(ref b, n);
                        return b;
                    }
                }
                Thread.Sleep(5);
            }
            return null;
        }

        /// <summary>Unplugged: the reader's waiting read ends with "broken pipe".</summary>
        public void Close() { lock (_lock) { if (!Hid.Bad(_h)) CloseHandle(_h); _h = IntPtr.Zero; } }
    }

    public static partial class TestDriver
    {
        static IEnumerator DirectPadsRun()
        {
            Say("---- controllers read straight from Windows (stand-ins on named pipes) ----");
            if (Application.platform != RuntimePlatform.WindowsPlayer) { Say("not Windows: skipped"); yield break; }
            if (!Gamepads.Running) { Say("ReadControllersDirectly=false in DeckSplashRevival.ini: skipped"); yield break; }

            // Windows' HID search, from the game: the real PlayStation / Switch pads plugged in now
            List<Hid.Info> found = null;
            string err = null;
            try { found = Hid.Enumerate(); } catch (Exception e) { err = e.GetType().Name + ": " + e.Message; }
            Check(err == null, "Windows' controller search (hid.dll, setupapi.dll) runs in the game" + (err != null ? ": " + err
                  : ": " + (found.Count == 0 ? "no PlayStation or Switch Pro pad plugged in" : string.Join(", ", found.Select(f => PadReports.NameOf(PadReports.KindOf(f.Vid, f.Pid))
                      + (Hid.IsBluetoothPath(f.Path) || f.InputLength > 64 ? " (Bluetooth" : " (USB") + ", reports " + f.InputLength + " bytes)").ToArray()))));
            List<string> real = InputManager.Devices.Where(d => d is HidPad).Select(d => d.Name + " - " + d.Meta).ToList();
            if (real.Count > 0) Say("read directly right now: " + string.Join("; ", real.ToArray()));

            // a stand-in DualSense on USB
            PipePad pipe = null;
            HidLink link = null;
            string why = null;
            try
            {
                pipe = new PipePad("dualsense");
                link = HidLink.Open(new Hid.Info { Path = pipe.Path, Vid = PadReports.SonyVid, Pid = 0x0CE6, UsagePage = 1, Usage = 5, InputLength = 64, OutputLength = 64 }, PadKind.DualSense, out why);
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            Check(link != null && pipe.Connected(), "the reader opens a stand-in DualSense with the calls it uses for a real one" + (why != null ? " (" + why + ")" : ""));
            if (link == null) { if (pipe != null) pipe.Close(); yield break; }
            link.StandIn = true;
            Gamepads.Adopt(link);
            byte[] rest = DualSenseUsb(128, 128, 0x08, 0, 0);
            pipe.Send(rest);
            HidPad pad = null;
            for (float t = Time.unscaledTime + 3f; Time.unscaledTime < t && pad == null; )
            {
                yield return null;
                pad = InputManager.Devices.OfType<HidPad>().FirstOrDefault(d => d.Link == link);
            }
            Check(pad != null && pad.IsAttached && pad.Name == "DualSense Wireless Controller" && pad.DeviceStyle == InputDeviceStyle.PlayStation4,
                  "its first report (sticks in the middle) is read on its own thread, and it joins the game as a DualSense");
            if (pad != null)
            {
                pipe.Send(DualSenseUsb(128, 128, 0x08 | 0x20, 0, 0));   // Cross
                yield return Frames(6);
                bool cross = pad.Action1.IsPressed && SplitScreen.PressingPad() == pad;
                pipe.Send(rest);
                yield return Frames(6);
                bool up = !pad.Action1.IsPressed;
                pipe.Send(DualSenseUsb(255, 0, 0x08, 0x20, 255));   // stick right and up, Options, R2 (R2 is byte 6)
                yield return Frames(6);
                bool moved = pad.LeftStickX.Value > 0.8f && pad.LeftStickY.Value > 0.8f && pad.GetControl(InputControlType.Options).IsPressed && pad.RightTrigger.Value > 0.8f;
                pipe.Send(rest);
                yield return Frames(6);
                Check(cross && up && moved && pad.LeftStickX.Value < 0.1f,
                      "the stand-in DualSense works the game's controls: Cross (as split-screen's join button), the left stick, Options, R2 - and lets go" + " (" + cross + "/" + up + "/" + moved + ")");
                bool prompts = Prompts.Style == PromptStyle.PlayStation || (Config.ButtonPrompts ?? "auto").Trim().ToLowerInvariant() != "auto";
                Check(prompts, "button prompts follow it (PlayStation) - now " + Prompts.Style);
            }
            pipe.Close();
            for (float t = Time.unscaledTime + 3f; Time.unscaledTime < t && (pad != null && pad.IsAttached); ) yield return null;
            Check(link.Dead && (pad == null || !pad.IsAttached), "unplugged (its pipe closed): the reader stops and the pad leaves the game" + (link.Error != null ? " (" + link.Error + ")" : ""));

            // a stand-in Switch Pro on USB: the handshake, then full reports
            PipePad nxPipe = null;
            HidLink nx = null;
            why = null;
            try
            {
                nxPipe = new PipePad("switchpro");
                nx = HidLink.Open(new Hid.Info { Path = nxPipe.Path, Vid = PadReports.NintendoVid, Pid = 0x2009, UsagePage = 1, Usage = 5, InputLength = 64, OutputLength = 64 }, PadKind.SwitchPro, out why);
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            Check(nx != null && nxPipe.Connected(), "the reader opens a stand-in USB Switch Pro" + (why != null ? " (" + why + ")" : ""));
            if (nx == null) { if (nxPipe != null) nxPipe.Close(); yield break; }
            nx.StandIn = true;
            // answer the handshake the way the controller does, on a thread (the game keeps running)
            List<string> heard = new List<string>();
            bool talkDone = false;
            Thread talk = new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < 7; i++)
                    {
                        byte[] m = nxPipe.Receive(2000);
                        if (m == null) break;
                        lock (heard) heard.Add(m.Length > 11 && m[0] == 0x01 ? "sub " + m[10].ToString("X2") + " " + m[11].ToString("X2") : m[0].ToString("X2") + " " + (m.Length > 1 ? m[1].ToString("X2") : ""));
                        byte[] reply = new byte[64];
                        if (m[0] == 0x80 && m.Length > 1 && m[1] != 0x04) { reply[0] = 0x81; reply[1] = m[1]; nxPipe.Send(reply); }
                        else if (m[0] == 0x01 && m.Length > 11) { reply[0] = 0x21; reply[13] = 0x80; reply[14] = m[10]; nxPipe.Send(reply); }
                    }
                }
                catch { }
                talkDone = true;
            });
            talk.IsBackground = true;
            talk.Start();
            for (float t = Time.unscaledTime + 8f; Time.unscaledTime < t && !talkDone; ) yield return null;
            string said;
            lock (heard) said = string.Join(", ", heard.ToArray());
            Check(said == "80 01, 80 02, 80 03, 80 02, 80 04, sub 03 30, sub 30 01",
                  "a USB Switch Pro gets the Switch's handshake: status, handshake, high speed, handshake, USB only, full reports, player light 1 (" + said + ")");
            Gamepads.Adopt(nx);
            byte[] centre = SwitchFull(0, 0, 0);
            nxPipe.Send(centre);
            HidPad nxPad = null;
            for (float t = Time.unscaledTime + 3f; Time.unscaledTime < t && nxPad == null; )
            {
                yield return null;
                nxPad = InputManager.Devices.OfType<HidPad>().FirstOrDefault(d => d.Link == nx);
            }
            bool nxOk = false;
            if (nxPad != null)
            {
                nxPipe.Send(SwitchFull(0x08, 0x02, 0));   // A (east), + (start)
                yield return Frames(6);
                nxOk = nxPad.Action2.IsPressed && !nxPad.Action1.IsPressed && nxPad.GetControl(InputControlType.Start).IsPressed && nxPad.DeviceStyle == InputDeviceStyle.NintendoSwitch;
                nxPipe.Send(centre);
                yield return Frames(6);
                nxOk = nxOk && !nxPad.Action2.IsPressed;
            }
            Check(nxOk, "the stand-in Switch Pro joins the game and its A (right) and + work, by position");
            nxPipe.Close();
            for (float t = Time.unscaledTime + 3f; Time.unscaledTime < t && (nxPad != null && nxPad.IsAttached); ) yield return null;
            Check(nx.Dead && (nxPad == null || !nxPad.IsAttached), "unplugged: the Switch Pro stand-in leaves the game too");
        }

        static byte[] DualSenseUsb(byte lx, byte ly, byte buttons0, byte buttons1, byte r2)
        {
            byte[] r = new byte[64];
            r[0] = 0x01; r[1] = lx; r[2] = ly; r[3] = 128; r[4] = 128; r[5] = 0; r[6] = r2; r[8] = buttons0; r[9] = buttons1;
            return r;
        }

        static byte[] SwitchFull(byte right, byte shared, byte left)
        {
            byte[] r = new byte[64];
            r[0] = 0x30; r[3] = right; r[4] = shared; r[5] = left;
            r[6] = 0x00; r[7] = 0x08; r[8] = 0x80;   // left stick 2048, 2048
            r[9] = 0x00; r[10] = 0x08; r[11] = 0x80;  // right stick 2048, 2048
            return r;
        }
    }
}
