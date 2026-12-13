// Decksplash Revived 1.9.17 - self-test 10: split-screen (one copy, no network).
// Virtual controllers stand in for real ones (InControl devices the test presses buttons on). For 2, 3 and 4 players:
// Play > Play Offline > Split-Screen, the players join (the keyboard by Enter can't be pressed by a program, so Player 1
// takes the keyboard seat directly; the controllers join by pressing A), switch team, leave and come back, get a name;
// Start Match; then in the match: each player's part of the screen, their camera and HUD (readied for them), names and
// teams, that each controller drives only its own skater (and the skater moves), the pause menu stopping everyone, and
// leaving the match back to a full-screen menu; 1.9.20: Customise Deck from the pause menu with a controller. Saves a picture of each join screen and each match. The settings it
// touches (names, teams, maps) are put back as they were.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using InControl;
using Bossa.Skateyboard;
using UI.Player;

namespace DeckSplashRevival
{
    /// <summary>A controller the self-test presses buttons on.</summary>
    public class TestPad : InputDevice
    {
        static readonly InputControlType[] All =
        {
            InputControlType.LeftStickUp, InputControlType.LeftStickDown, InputControlType.LeftStickLeft, InputControlType.LeftStickRight, InputControlType.LeftStickButton,
            InputControlType.RightStickUp, InputControlType.RightStickDown, InputControlType.RightStickLeft, InputControlType.RightStickRight, InputControlType.RightStickButton,
            InputControlType.DPadUp, InputControlType.DPadDown, InputControlType.DPadLeft, InputControlType.DPadRight,
            InputControlType.LeftTrigger, InputControlType.RightTrigger, InputControlType.LeftBumper, InputControlType.RightBumper,
            InputControlType.Action1, InputControlType.Action2, InputControlType.Action3, InputControlType.Action4,
            InputControlType.Start, InputControlType.Back, InputControlType.Select, InputControlType.Command,
            InputControlType.Menu, InputControlType.Options, InputControlType.View, InputControlType.Share   // 1.9.19: Xbox One / PlayStation names
        };
        readonly Dictionary<InputControlType, float> _values = new Dictionary<InputControlType, float>();

        public TestPad(string name) : base(name) { foreach (InputControlType c in All) AddControl(c, c.ToString()); }
        public void Set(InputControlType c, float v) { _values[c] = v; }
        public void ReleaseAll() { _values.Clear(); }

        public override void Update(ulong updateTick, float deltaTime)
        {
            foreach (InputControlType c in All) { float v; _values.TryGetValue(c, out v); UpdateWithValue(c, v, updateTick, deltaTime); }
        }
    }

    public static partial class TestDriver
    {
        static bool _splitDone, _splitAbort;
        static List<TestPad> _pads = new List<TestPad>();

        static void SplitTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        _splitDone = false;
                        TestRunner.Run(SplitRun());
                        Next("split-screen: 2, 3 and 4 players");
                    }
                    break;
                case 1:
                    if (_splitDone) Finish();
                    else if (InStep > 1200f) { Fail("the split-screen test didn't finish in 20 minutes"); Finish(); }
                    break;
            }
        }

        static IEnumerator SplitRun()
        {
            string[] names = (string[])Config.SplitNames.Clone();
            int[] teams = (int[])Config.SplitTeams.Clone();
            string maps = Config.Maps;
            Config.Maps = "Plaza";   // the quickest map to load (put back afterwards)
            try
            {
                // 1.9.23: the controllers read straight from Windows, with stand-in pads on named pipes
                IEnumerator direct = DirectPadsRun();
                while (direct.MoveNext()) yield return direct.Current;
                for (int i = 0; i < 3; i++) { TestPad p = new TestPad("DSR Test Pad " + (i + 1)); InputManager.AttachDevice(p); _pads.Add(p); }
                Check(_pads.All(p => p.IsAttached && InputManager.Devices.Contains(p)), "three virtual controllers plugged in");
                // 1.9.20: the main menu's Customise Deck (turning the board) and Free Skate (map grid, pause > Customise Deck)
                IEnumerator menus = MenuDeckAndFreeSkateRun(_pads[0]);
                while (menus.MoveNext()) yield return menus.Current;
                foreach (int n in new[] { 2, 3, 4 })
                {
                    IEnumerator round = SplitRound(n);
                    while (round.MoveNext()) yield return round.Current;
                    if (_splitAbort) break;
                }
            }
            finally
            {
                Config.SplitNames = names; Config.SplitTeams = teams; Config.Maps = maps;
                Config.Save();
                foreach (TestPad p in _pads) { try { InputManager.DetachDevice(p); } catch { } }
                _pads.Clear();
                Say("the split-screen names and teams and the Maps setting are back as they were; the virtual controllers are unplugged");
                _splitDone = true;
            }
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static IEnumerator Seconds(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) yield return null; }

        /// <summary>A picture of the screen: each player's part must be the world, not black (its middle, away from the HUD's
        /// corners).</summary>
        static IEnumerator PartsShowWorld(int n, string what)
        {
            Texture2D tex = null;
            yield return Grab(new Rect(0, 0, Screen.width, Screen.height), t => tex = t);
            if (tex == null) { Fail("split-screen: no picture of the screen (" + what + ")"); yield break; }
            List<string> parts = new List<string>();
            bool all = true;
            for (int i = 0; i < n; i++)
            {
                Rect r = SplitScreen.LayoutNow(i);
                int x0 = Mathf.RoundToInt((r.xMin + r.width * 0.3f) * tex.width), x1 = Mathf.RoundToInt((r.xMin + r.width * 0.7f) * tex.width);
                int y0 = Mathf.RoundToInt((r.yMin + r.height * 0.3f) * tex.height), y1 = Mathf.RoundToInt((r.yMin + r.height * 0.7f) * tex.height);
                double sum = 0; int count = 0, dark = 0;
                for (int y = y0; y < y1; y += 2)
                    for (int x = x0; x < x1; x += 2)
                    {
                        Color c = tex.GetPixel(x, y);
                        sum += 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; count++;
                        if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) <= 2.5f / 255f) dark++;     // pure black: nothing drawn there
                    }
                float mean = count > 0 ? (float)(sum / count) : 0f, darkShare = count > 0 ? dark / (float)count : 1f;
                bool ok = darkShare < 0.5f;      // a dark map (The Strip) is dark, but not pure black
                all &= ok;
                parts.Add("P" + (i + 1) + " " + (ok ? "" : "BLACK ") + "brightness " + mean.ToString("0.00") + ", " + Mathf.RoundToInt(darkShare * 100) + "% pure black");
            }
            try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, "split " + n + " parts - " + what.Replace("%", " pct").Replace(",", "") + ".png"), tex.EncodeToPNG()); } catch { }
            UnityEngine.Object.Destroy(tex);
            Check(all, n + " players, " + what + ": every player's part of the screen shows the world (" + string.Join("; ", parts.ToArray()) + ")");
        }

        /// <summary>Every camera drawing now: what it draws, where, in which order, with which effects.</summary>
        static string CameraList()
        {
            return string.Join(" | ", Camera.allCameras.OrderBy(c => c.depth).Select(c =>
                c.name + " d" + c.depth + " rect(" + c.rect.x.ToString("0.##") + "," + c.rect.y.ToString("0.##") + "," + c.rect.width.ToString("0.##") + "," + c.rect.height.ToString("0.##") + ")"
                + " clear " + c.clearFlags + " mask " + c.cullingMask + (c.targetTexture != null ? " -> " + c.targetTexture.name : "") + (c.hdr ? " hdr" : "") + " " + c.renderingPath
                + " [" + string.Join(",", c.GetComponents<MonoBehaviour>().Where(m => m != null && m.enabled).Select(m => m.GetType().Name).ToArray()) + "]").ToArray());
        }

        static IEnumerator Press(TestPad pad, InputControlType c)
        {
            pad.Set(c, 1f);
            yield return Frames(4);
            pad.Set(c, 0f);
            yield return Frames(4);
        }

        static string[] PanelTexts()
        {
            var buttons = GetMenu("_panelButtons") as List<Bossa.Skateyboard.UI.UIButton>;
            return buttons == null ? new string[0] : buttons.Where(b => b).Select(b => b.GetComponentInChildren<Text>().text).ToArray();
        }

        static IEnumerator SplitRound(int n)
        {
            Say("---- " + n + " players ----");
            // Play > Play Offline > Split-Screen
            CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
            yield return Seconds(1f);
            CallMenu("ShowPanel", Kind("Offline"), 0);
            yield return Seconds(1f);
            string[] off = PanelTexts();
            if (n == 2) Check(off.Length == 4 && off[0] == "Join Offline Match" && off[1] == "Split-Screen (2-4 Players)", "Play Offline list: " + string.Join(" | ", off));
            CallMenu("OnOfflineChoice", 1);
            yield return Seconds(1f);
            string[] rows = PanelTexts();
            Check(GetMenu("_kind").ToString() == "Split" && rows.Length == 6 && rows[0].StartsWith("P1: press A") && rows[1] == "P2: -" && rows[4].StartsWith("Start Match") && rows[5] == "Back",
                  "the Split-Screen screen: " + string.Join(" | ", rows));
            // Player 1: the keyboard (a program can't press Enter, so the seat is taken directly); the others press A
            SplitScreen.Join(null);
            yield return Seconds(0.5f);
            for (int k = 1; k < n; k++)
            {
                yield return Press(_pads[k - 1], InputControlType.Action1);
                yield return Seconds(0.5f);
            }
            Check(SplitScreen.Seats.Count == n && SplitScreen.Seats[0].Keyboard && Enumerable.Range(1, n - 1).All(k => SplitScreen.Seats[k].Device == _pads[k - 1]),
                  n + " players joined: " + string.Join(", ", Enumerable.Range(0, SplitScreen.Seats.Count).Select(k => SplitScreen.SeatLabel(k)).ToArray()));
            if (n == 2)
            {
                int before = SplitScreen.TeamOf(1);
                yield return Press(_pads[0], InputControlType.DPadRight);
                int after = SplitScreen.TeamOf(1);
                yield return Seconds(0.2f);
                yield return Press(_pads[0], InputControlType.DPadLeft);
                Check(after != before && SplitScreen.TeamOf(1) == before, "Player 2's D-pad switches their team (" + SplitScreen.TeamName(before) + " -> " + SplitScreen.TeamName(after) + " -> " + SplitScreen.TeamName(SplitScreen.TeamOf(1)) + ")");
                yield return Press(_pads[0], InputControlType.Action4);
                Check(SplitScreen.Seats.Count == 1, "Y / Triangle: Player 2 leaves");
                yield return Seconds(0.3f);
                yield return Press(_pads[0], InputControlType.Action1);
                yield return Seconds(0.5f);
                Check(SplitScreen.Seats.Count == 2 && SplitScreen.Seats[1].Device == _pads[0], "...and A joins them again");
                yield return Press(_pads[1], InputControlType.Action4);
                Check(SplitScreen.Seats.Count == 2, "a controller that hasn't joined can't make anyone leave");
                SplitScreen.SetName(1, "Tester Two");
                yield return Frames(3);
                Check(PanelTexts()[1].StartsWith("P2: Tester Two") && Config.SplitNames[1] == "Tester Two" && System.IO.File.ReadAllText(Config.FilePath).Contains("SplitScreenName2=Tester Two"),
                      "a new name shows on the screen and is saved (" + PanelTexts()[1] + ")");
            }
            // teams for this round: 2 = yellow vs blue; 3 = yellow vs two blue; 4 = two each
            int[][] plan = { null, null, new[] { 1, 2 }, new[] { 1, 2, 2 }, new[] { 1, 2, 1, 2 } };
            for (int k = 0; k < n; k++) Config.SplitTeams[k] = plan[n][k];
            SplitScreen.Changed = true;
            yield return Seconds(0.6f);
            Shot("split " + n + " join screen");
            _playing = false;
            CallMenu("OnSplitChoice", SplitScreen.MaxPlayers);   // Start Match
            float t0 = Time.unscaledTime;
            while (!_playing) { if (Time.unscaledTime - t0 > 240f) { Fail("the " + n + "-player match didn't start in 4 minutes"); _splitAbort = true; yield break; } yield return null; }
            t0 = Time.unscaledTime;
            while (SplitScreen.Rigs.Any(r => !r.Live) && Time.unscaledTime - t0 < 10f) yield return null;
            yield return Seconds(2f);
            IEnumerator checks = SplitMatchChecks(n);
            while (checks.MoveNext()) yield return checks.Current;
            // leave the match
            try { R.Call(R.Get<object>(typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null), "_netGameLogic"), "Quit"); }
            catch (Exception e) { Fail("couldn't leave the match: " + e.Message); _splitAbort = true; yield break; }
            t0 = Time.unscaledTime;
            while (!(MainMenuReady && !SplitScreen.Active)) { if (Time.unscaledTime - t0 > 150f) { Fail("not back at the main menu 150 s after leaving"); _splitAbort = true; yield break; } yield return null; }
            yield return Seconds(1f);
            bool leftovers = UnityEngine.Object.FindObjectsOfType<PlayerCameraController>().Any(c => c && c.gameObject.name.StartsWith("PlayerCamera P"))
                             || GameObject.Find("DSR_SplitBackdrop") != null || GameObject.Find("DSR_SplitOverview") != null;
            Check(!leftovers && SplitScreen.Rigs.Count == 0 && PhotonNetwork.playerName == Identity.Name,
                  "back at the main menu: the extra cameras and HUDs are gone and your own name is back (" + PhotonNetwork.playerName + ")");
        }

        static bool Near(Rect a, Rect b) { return Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.y - b.y) < 0.01f && Mathf.Abs(a.width - b.width) < 0.01f && Mathf.Abs(a.height - b.height) < 0.01f; }
        static Camera Cam(object c) { Component k = c as Component; return k != null ? k.GetComponent<Camera>() : null; }
        static string R4(Rect r) { return "(" + r.x.ToString("0.00") + "," + r.y.ToString("0.00") + " " + r.width.ToString("0.00") + "x" + r.height.ToString("0.00") + ")"; }

        static PlayerAction ActionNamed(PlayerActionSet set, string name)
        {
            return set == null ? null : set.Actions.FirstOrDefault(a => a.Name == name) ?? set.Actions.FirstOrDefault(a => a.Name.Replace(" ", "").IndexOf(name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static IEnumerator SplitMatchChecks(int n)
        {
            Check(SplitScreen.Active && SplitScreen.Rigs.Count == n - 1 && SplitScreen.Rigs.All(r => r.Live && r.Player != null),
                  "a " + n + "-player split-screen match: " + SplitScreen.Rigs.Count(r => r.Live) + " extra player(s) skating");
            Player me = UnityEngine.Object.FindObjectsOfType<Player>().FirstOrDefault(p => p.PlayerState != null && p.PlayerState.IsLocal);
            PlayerCameraController p1 = SplitScreen.PlayerOneCamera;
            // screen layout
            List<string> parts = new List<string>();
            bool layout = p1 != null && Near(Cam(p1.GameCamera).rect, SplitScreen.LayoutNow(0)) && Near(Cam(p1.UICamera).rect, SplitScreen.LayoutNow(0));
            parts.Add("P1 " + (p1 != null ? R4(Cam(p1.GameCamera).rect) : "?"));
            foreach (SplitScreen.Rig r in SplitScreen.Rigs)
            {
                Rect want = SplitScreen.LayoutNow(r.Seat);
                layout &= Near(Cam(r.Cam.GameCamera).rect, want) && Near(Cam(r.Cam.UICamera).rect, want) && Cam(r.Cam.GameCamera).enabled;
                parts.Add("P" + (r.Seat + 1) + " " + R4(Cam(r.Cam.GameCamera).rect));
            }
            if (n == 3) { layout &= SplitScreen.Overview != null && Near(SplitScreen.Overview.rect, SplitScreen.LayoutNow(3)); parts.Add("arena view " + (SplitScreen.Overview != null ? R4(SplitScreen.Overview.rect) : "missing")); }
            Check(layout, "each player's game camera and HUD camera cover their part of the screen" + (n == 2 ? " (top / bottom)" : " (quarters)") + ": " + string.Join(", ", parts.ToArray()));
            // HUDs: each one readied for its own player
            foreach (SplitScreen.Rig r in SplitScreen.Rigs)
            {
                Canvas canvas = r.Hud != null ? r.Hud.GetComponent<Canvas>() : null;
                PlayerScoreHUDWidget score = r.Hud != null ? r.Hud.GetComponentInChildren<PlayerScoreHUDWidget>(true) : null;
                object tracker = score != null ? R.Get<object>(score, "_playerScoreTracker") : null;
                Check(r.Hud != null && r.Hud.gameObject.activeSelf && canvas != null && canvas.worldCamera == Cam(r.Cam.UICamera) && tracker != null && ReferenceEquals(tracker, r.Player.ScoreTracker),
                      "Player " + (r.Seat + 1) + "'s HUD is on, drawn by their camera, and shows their own score");
            }
            HUD p1Hud = UnityEngine.Object.FindObjectsOfType<HUD>().FirstOrDefault(h => h.gameObject.name == "HudCanvas");
            PlayerScoreHUDWidget p1Score = p1Hud != null ? p1Hud.GetComponentInChildren<PlayerScoreHUDWidget>(true) : null;
            Check(me != null && p1Score != null && ReferenceEquals(R.Get<object>(p1Score, "_playerScoreTracker"), me.ScoreTracker), "Player 1's own HUD still shows Player 1's score");
            // names and teams
            bool named = me != null && me.PlayerState.PlayerName == SplitScreen.NameOf(0) && me.PlayerState.TeamId == SplitScreen.TeamOf(0);
            List<string> who = new List<string> { "P1 " + (me != null ? me.PlayerState.PlayerName + " " + SplitScreen.TeamName(me.PlayerState.TeamId) : "?") };
            foreach (SplitScreen.Rig r in SplitScreen.Rigs)
            {
                named &= r.Player.PlayerState.PlayerName == SplitScreen.NameOf(r.Seat) && r.Player.PlayerState.TeamId == SplitScreen.TeamOf(r.Seat);
                who.Add("P" + (r.Seat + 1) + " " + r.Player.PlayerState.PlayerName + " " + SplitScreen.TeamName(r.Player.PlayerState.TeamId));
            }
            Check(named, "names and teams from the join screen: " + string.Join(", ", who.ToArray()));
            CheckSplitTags(n, p1Hud);   // 1.9.18: name tags over the other players, Player 1's picture
            // one controller per player
            PlayerControls mine = me != null ? me.Input.Controls : null;
            Func<PlayerActionSet, bool> keysOnly = s => s != null && s.Actions.All(a => !a.Bindings.Any(b => b is DeviceBindingSource || b is UnknownDeviceBindingSource));
            Check(keysOnly(mine), "Player 1 (keyboard) has no controller buttons");
            Check(SplitScreen.Rigs.All(r => r.Controls.Device == _pads[r.Seat - 1] && r.Controls.Actions.All(a => !a.Bindings.Any(b => b is KeyBindingSource || b is MouseBindingSource))),
                  "players 2-" + n + " each have only their own controller (no keyboard keys)");
            foreach (SplitScreen.Rig r in SplitScreen.Rigs)
            {
                PlayerAction accel = ActionNamed(r.Controls, "Accelerate");
                DeviceBindingSource bind = accel != null ? accel.Bindings.OfType<DeviceBindingSource>().FirstOrDefault() : null;
                if (bind == null) { Fail("Player " + (r.Seat + 1) + "'s controls have no controller button for Accelerate"); continue; }
                TestPad pad = _pads[r.Seat - 1];
                Vector3 from = r.Player.transform.position;
                bool others = false, own = false;
                pad.Set(bind.Control, 1f);
                float end = Time.unscaledTime + 2.5f;
                while (Time.unscaledTime < end)
                {
                    yield return null;
                    own |= accel.IsPressed;
                    PlayerAction p1a = ActionNamed(mine, "Accelerate");
                    others |= p1a != null && p1a.IsPressed;
                    foreach (SplitScreen.Rig o in SplitScreen.Rigs) if (o != r) { PlayerAction oa = ActionNamed(o.Controls, "Accelerate"); others |= oa != null && oa.IsPressed; }
                }
                pad.Set(bind.Control, 0f);
                float moved = Vector3.Distance(from, r.Player.transform.position);
                Check(own && !others, "Player " + (r.Seat + 1) + "'s controller (" + bind.Control + " = Accelerate) works their controls and nobody else's");
                Check(moved > 1.5f, "...and their skater moved " + moved.ToString("0.0") + " m");
                yield return Seconds(0.3f);
            }
            // field of view: a part of the screen keeps the full screen's sideways view
            Camera g = SplitScreen.Rigs.Count > 0 ? Cam(SplitScreen.Rigs[0].Cam.GameCamera) : null;
            if (g != null)
            {
                float full = Screen.width / (float)Screen.height, part = g.pixelWidth / (float)g.pixelHeight;
                float hfov = 2f * Mathf.Atan(Mathf.Tan(g.fieldOfView * 0.5f * Mathf.Deg2Rad) * part) * Mathf.Rad2Deg;
                Say("Player 2's camera: " + g.pixelWidth + "x" + g.pixelHeight + ", vertical field of view " + g.fieldOfView.ToString("0") + ", sideways " + hfov.ToString("0") + " (screen " + full.ToString("0.00") + ":1, part " + part.ToString("0.00") + ":1)");
            }
            Shot("split " + n + " players");
            // 1.9.26: every player's part shows the world (with render scale on, the backdrop camera used to wipe them all black)
            IEnumerator seen = PartsShowWorld(n, "render scale " + RenderScale.Percent + "%");
            while (seen.MoveNext()) yield return seen.Current;
            if (n == 2)
            {
                Say("cameras: " + CameraList());
                // the same with TAA on and off, ambient occlusion on and off, at 100% and 200%
                foreach (int aa in new[] { 6, 0 })
                    foreach (int ao in new[] { 1, 0 })
                        foreach (int pct in new[] { 100, 200 })
                        {
                            PostFx.TestAntiAliasing = aa; PostFx.TestAo = ao; RenderScale.TestPercent = pct;
                            PostFx.Changed();
                            yield return Seconds(1.5f);
                            seen = PartsShowWorld(n, (aa == 6 ? "TAA" : "no TAA") + ", " + (ao == 1 ? "AO" : "no AO") + ", render scale " + pct + "%");
                            while (seen.MoveNext()) yield return seen.Current;
                        }
                PostFx.TestAntiAliasing = -1; PostFx.TestAo = -1; RenderScale.TestPercent = 0;
                PostFx.Changed();
                yield return Seconds(1f);
                Say("cameras: " + CameraList() + "; render scale parts drawn " + RenderScale.PartsDrawn + ", shown " + RenderScale.PartsShown);
            }
            // the pause menu stops everyone; closing it gives Player 1 keyboard-only controls again
            if (n == 2)
            {
                object inGame = typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                object playing = null;
                try { playing = R.Get<object>(R.Get<object>(inGame, "_internalStateMachine"), "CurrentState"); } catch { }
                if (playing == null || playing.GetType().Name != "PlayingState") { Say("note: the pause menu part wasn't tried (no playing state found)"); yield break; }
                R.Call(playing, "ShowPauseScreen");
                yield return Seconds(1.5f);
                Check(SplitScreen.Rigs.All(r => !r.Controls.Enabled), "the pause menu: the other players' controls are off too");
                Shot("split 2 paused");
                R.Call(playing, "HidePauseScreen");
                yield return Seconds(1.5f);
                PlayerControls after = me.Input.Controls;
                Check(SplitScreen.Rigs.All(r => r.Controls.Enabled) && !ReferenceEquals(after, mine) && keysOnly(after),
                      "closing it: everyone skates again, and Player 1's new controls (the game makes new ones) are keyboard-only again");
                // 1.9.19: each kind of controller's own pause button opens the pause menu, and closes it again
                object pauseScreen = null;
                try { pauseScreen = R.Get<object>(playing, "_pauseScreen"); } catch { }
                Func<bool> showing = () => { try { return pauseScreen != null && R.Get<bool>(pauseScreen, "IsShowing"); } catch { return false; } };
                TestPad pad = _pads.Count > 0 ? _pads[0] : null;
                if (pad == null || pauseScreen == null) Say("note: the controller pause buttons weren't tried (no controller or pause screen)");
                else
                    foreach (KeyValuePair<InputControlType, string> btn in new[] {
                        new KeyValuePair<InputControlType, string>(InputControlType.Menu, "Menu (Xbox One / Series)"),
                        new KeyValuePair<InputControlType, string>(InputControlType.Options, "Options (PlayStation)"),
                        new KeyValuePair<InputControlType, string>(InputControlType.Start, "Start (Xbox 360)") })
                    {
                        pad.Set(btn.Key, 1f); yield return Seconds(0.2f); pad.Set(btn.Key, 0f); yield return Seconds(1.5f);
                        bool opened = showing();
                        Check(opened, "pressing " + btn.Value + " on a controller opens the pause menu");
                        if (opened) Shot("split 2 paused by " + btn.Key);
                        pad.Set(btn.Key, 1f); yield return Seconds(0.2f); pad.Set(btn.Key, 0f); yield return Seconds(1.5f);
                        if (opened) Check(!showing(), "...and pressing it again closes it");
                        else if (showing()) R.Call(playing, "HidePauseScreen");
                    }
                // 1.9.20: Customise Deck from the pause menu, all with a controller
                if (pad != null && pauseScreen != null)
                {
                    IEnumerator deck = PauseDeckRun(playing, "split-screen", pad, PauseMatch);
                    while (deck.MoveNext()) yield return deck.Current;
                }
            }
        }
    }
}
