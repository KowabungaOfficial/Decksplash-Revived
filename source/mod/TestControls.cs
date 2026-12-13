// Decksplash Revived 1.9.26 - self-test 12 (one copy, no network): the controller changes, with a virtual controller.
//   Customise Deck: R2 zooms in, L2 out, the next tab puts the board back; its own light; pointing at entries leaves the
//     picked board on show.
//   Options: one step for each press of left / right on a slider (d-pad and right stick), held down it repeats;
//     Render Scale moves too.
//   Free Skate: the pause menu has no Play Online; the small left button (Create / Share) takes the skater back to
//     spawn without restarting; the pause button only pauses; free look (the right stick, on the ground) turns the
//     camera, it stays turned, and after 10 seconds goes back by itself.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UI.Screens;
using Bossa.Skateyboard;
using Bossa.Skateyboard.UI;
using InControl;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _ctlDone;

        static void ControlsTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        _ctlDone = false;
                        TestRunner.Run(ControlsRun());
                        Next("controls: Customise Deck zoom and light, menu sliders, back to spawn, pause, free look");
                    }
                    break;
                case 1:
                    if (_ctlDone) Finish();
                    else if (InStep > 900f) { Fail("the controls test didn't finish in 15 minutes"); Finish(); }
                    break;
            }
        }

        static IEnumerator ControlsRun()
        {
            TestPad pad = new TestPad("DSR Test Pad");
            InputManager.AttachDevice(pad);
            try
            {
                IEnumerator part = DeckZoomRun(pad);
                while (part.MoveNext()) yield return part.Current;
                part = SliderStepsRun(pad);
                while (part.MoveNext()) yield return part.Current;
                part = RespawnAndLookRun(pad);
                while (part.MoveNext()) yield return part.Current;
            }
            finally
            {
                foreach (InputControlType c in new[] { InputControlType.RightTrigger, InputControlType.LeftTrigger, InputControlType.RightStickRight, InputControlType.RightStickUp }) pad.Set(c, 0f);
                try { InputManager.DetachDevice(pad); } catch { }
                _ctlDone = true;
            }
        }

        // ---------------- Customise Deck ----------------
        static IEnumerator DeckZoomRun(TestPad pad)
        {
            UI.Screens.MainMenuScreenData md = GetMenu("_data") as UI.Screens.MainMenuScreenData;
            if (md == null || md.OnCustomiseDeck == null) { Fail("main menu: Customise Deck couldn't be opened"); yield break; }
            md.OnCustomiseDeck();
            float t0 = Time.unscaledTime;
            while ((BoardSpinner.Current == null || BoardSpinner.Current.Data == null || !BoardSpinner.Current.Data.gameObject.activeInHierarchy) && Time.unscaledTime - t0 < 20f) yield return null;
            yield return Seconds(1.5f);
            BoardSpinner spin = BoardSpinner.Current;
            Check(spin != null && spin.Data != null, "main menu > Customise Deck opens");
            if (spin == null || spin.Data == null) yield break;
            Transform board = spin.Data.VisualisationSkateboard.transform;

            Light l = spin.BoardLight;
            Check(l != null && l.enabled && l.cullingMask == 1 << BoardLayer.Layer && l.type == LightType.Directional && Mathf.Abs(l.intensity - BoardSpinner.LightIntensity) < 0.01f,
                  "a light of its own lights the board (only the board's layer, intensity " + (l != null ? l.intensity.ToString("0.00") : "-") + ")");
            Shot("customise deck - the board with its light");
            Check(Mathf.Abs(spin.Zoom - 1f) < 0.01f, "the board starts at the game's own size");

            // R2: in
            float s0 = board.localScale.x;
            pad.Set(InputControlType.RightTrigger, 1f);
            yield return Seconds(1.3f);
            pad.Set(InputControlType.RightTrigger, 0f);
            yield return Seconds(0.6f);
            float zin = spin.Zoom;
            Check(zin > 1.4f || zin >= spin.MaxZoomNow - 0.01f, "R2 zooms in (x" + zin.ToString("0.00") + ", most here x" + spin.MaxZoomNow.ToString("0.00") + ")");
            Check(Mathf.Abs(board.localScale.x / s0 - zin) < 0.02f, "...the board is drawn that much bigger");
            Shot("customise deck - zoomed in with R2");
            yield return Seconds(0.8f);
            Check(Mathf.Abs(spin.Zoom - zin) < 0.01f, "...and stays there when R2 is let go");

            // L2: out, to the limit
            pad.Set(InputControlType.LeftTrigger, 1f);
            yield return Seconds(2.2f);
            pad.Set(InputControlType.LeftTrigger, 0f);
            yield return Seconds(0.6f);
            Check(Mathf.Abs(spin.Zoom - SpinMath.ZoomMin) < 0.01f, "L2 zooms out, down to x" + SpinMath.ZoomMin.ToString("0.0") + " (x" + spin.Zoom.ToString("0.00") + ")");
            Shot("customise deck - zoomed out with L2");

            // a part pull is slower than a full one
            pad.Set(InputControlType.RightTrigger, 0.4f);
            yield return Seconds(0.5f);
            pad.Set(InputControlType.RightTrigger, 0f);
            float part = spin.ZoomTarget;
            spin.SetZoomTarget(SpinMath.ZoomMin);
            yield return Seconds(0.6f);
            pad.Set(InputControlType.RightTrigger, 1f);
            yield return Seconds(0.5f);
            pad.Set(InputControlType.RightTrigger, 0f);
            float full = spin.ZoomTarget;
            Check(part > SpinMath.ZoomMin + 0.02f && full > part + 0.05f, "the harder R2 is pulled the faster it zooms (half a second: x" + part.ToString("0.00") + " at 40%, x" + full.ToString("0.00") + " fully pulled)");

            // the next tab: back to the game's view
            yield return Press(pad, InputControlType.RightBumper);
            yield return Seconds(0.8f);
            Check(Mathf.Abs(spin.Zoom - 1f) < 0.01f && spin.TurnedDegrees < 1f, "the next tab shows the board the game's way again (x" + spin.Zoom.ToString("0.00") + ")");

            // pointing at entries: nothing changes; picking one (a controller moving to it) does
            List<ItemData> entries = spin.Data.GetComponentsInChildren<ItemData>(true).Where(e => e != null && e.gameObject.activeInHierarchy).ToList();
            Check(entries.Count > 1 && entries.All(e => e.OnPointerEnterAction == BoardSpinner.NoPreview), "pointing at a list entry with the mouse does nothing (" + entries.Count + " entries)");
            Func<string> look = () => string.Join(",", board.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Select(m => m != null ? m.name : "-").ToArray());
            string before = look();
            bool changedByHover = false, changedBySelect = false;
            foreach (ItemData e in entries.Skip(1).Take(4))
            {
                ExecuteEvents.Execute(e.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                yield return Frames(3);
                changedByHover |= look() != before;
            }
            Check(!changedByHover, "...the board stays the one picked");
            foreach (ItemData e in entries.Skip(1).Take(4))
            {
                if (e.OnSelectAction != null) e.OnSelectAction();
                yield return Frames(3);
                if (look() != before) { changedBySelect = true; break; }
            }
            Check(changedBySelect, "...while picking another entry (as a controller does) puts it on the board");
            Shot("customise deck - another entry picked");

            yield return Press(pad, InputControlType.Action2);
            t0 = Time.unscaledTime;
            while (!MainMenuReady && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(2f);
        }

        // ---------------- Options sliders ----------------
        static IEnumerator SliderStepsRun(TestPad pad)
        {
            Button opt = MainMenuButton("Options");
            if (opt == null) { Fail("no Options button on the main menu"); yield break; }
            opt.onClick.Invoke();
            float t0 = Time.unscaledTime;
            while ((OptionsExtras.CurrentData == null || !OptionsExtras.CurrentData.gameObject.activeInHierarchy) && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(2f);
            object screen = OptionsExtras.CurrentScreen;
            OptionsScreenData data = OptionsExtras.CurrentData;
            if (screen == null || data == null) { Fail("Options didn't open"); yield break; }
            IMenuInputController mi = R.Get<IMenuInputController>(screen, "_menuInputController");

            // Field of View (General)
            OptionsTabs.Show(screen, OptionsTabs.General);
            yield return Seconds(0.8f);
            Slider fov = data.GetComponentsInChildren<Slider>(true).FirstOrDefault(s => s.transform.parent != null && RowName(s) == "DSR_FieldOfView");
            if (fov == null) { Fail("Field of View slider not found"); yield break; }
            Func<int> deg = () => Mathf.RoundToInt(Config.FovMin + fov.value * (Config.FovMax - Config.FovMin));
            mi.CurrentSelectable = fov;
            yield return Frames(3);
            int f0 = deg();
            yield return Press(pad, InputControlType.DPadRight);
            int f1 = deg();
            yield return Press(pad, InputControlType.DPadLeft);
            int f2 = deg();
            Check(f1 == f0 + 1 && f2 == f0, "Field of View: one press of the d-pad moves it one degree (" + f0 + " -> " + f1 + " -> " + f2 + ")");
            yield return Press(pad, InputControlType.LeftStickRight);
            int f3 = deg();
            yield return Press(pad, InputControlType.RightStickLeft);
            int f4 = deg();
            Check(f3 == f0 + 1 && f4 == f0, "...the left stick and the right stick too (" + f0 + " -> " + f3 + " -> " + f4 + ")");
            pad.Set(InputControlType.DPadRight, 1f);
            yield return Seconds(1.5f);
            pad.Set(InputControlType.DPadRight, 0f);
            yield return Frames(4);
            int held = deg() - f0;
            Check(held >= 6 && held <= 20, "...held down it keeps stepping, about ten a second (" + held + " degrees in 1.5 s)");
            Shot("options - field of view stepped");

            // Render Scale (Video)
            OptionsTabs.Show(screen, OptionsTabs.Video);
            yield return Seconds(0.8f);
            Slider scale = OptionsExtras.RenderScaleSlider;
            if (scale == null) { Fail("Render Scale slider not found"); yield break; }
            mi.CurrentSelectable = scale;
            yield return Frames(3);
            float r0 = scale.value;
            int dir = r0 >= scale.maxValue ? -1 : 1;
            yield return Press(pad, dir > 0 ? InputControlType.DPadRight : InputControlType.DPadLeft);
            float r1 = scale.value;
            yield return Press(pad, dir > 0 ? InputControlType.RightStickLeft : InputControlType.RightStickRight);
            float r2 = scale.value;
            Check(Mathf.Approximately(r1, r0 + dir) && Mathf.Approximately(r2, r0), "Render Scale moves on a controller, 10% a press (" + Pct(r0) + " -> " + Pct(r1) + " -> " + Pct(r2) + ")");
            Shot("options - render scale stepped");

            R.Get<Action>(data, "OnBack")();      // nothing applied: leaving drops the changes
            t0 = Time.unscaledTime;
            while (!MainMenuReady && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(1.5f);
        }

        static string RowName(Component c)
        {
            for (Transform t = c.transform; t != null; t = t.parent) if (t.name.StartsWith("DSR_")) return t.name;
            return "";
        }

        static string Pct(float sliderValue) { return Mathf.RoundToInt(sliderValue * RenderScale.Step) + "%"; }

        // ---------------- Free Skate: back to spawn, pause, free look ----------------
        static SkateboardPhysicsControl SinglePlayerSkater(object single)
        {
            try
            {
                object ctx = R.Get<object>(single, "_context");
                Player p = R.Get<Player>(ctx, "Player");
                return p != null ? p.MovementController : null;
            }
            catch { return null; }
        }

        static IEnumerator RespawnAndLookRun(TestPad pad)
        {
            CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
            yield return Seconds(1f);
            CallMenu("OnPlayChoice", 3);
            object single = null;
            IEnumerator pick = PickFreeSkate("Coral Lagoon", pad, r => single = r);
            while (pick.MoveNext()) yield return pick.Current;
            if (single == null) yield break;
            SkateboardPhysicsControl skater = SinglePlayerSkater(single);
            Check(skater != null, "Free Skate's skater found");
            if (skater == null) yield break;
            yield return Seconds(2f);
            Vector3 spawn = skater.transform.position;

            // the Reset Position action of the skater's controls
            UnityPlayerControllerProbe probe = new UnityPlayerControllerProbe(skater);
            Check(RespawnButton.Fixed > 0 && probe.Has(InputControlType.Share) && probe.Has(InputControlType.Back) && probe.Has(InputControlType.View) && !probe.Has(InputControlType.Options) && !probe.Has(InputControlType.Start),
                  "back to spawn is on Create / Share, Back and View, not on Options / Start (" + probe.Describe() + ")");

            // ride away, then Create / Share
            IEnumerator ride = RideAway(pad, skater, spawn);
            while (ride.MoveNext()) yield return ride.Current;
            float away = Vector3.Distance(skater.transform.position, spawn);
            yield return Press(pad, InputControlType.Share);
            yield return Seconds(1.5f);
            float after = Vector3.Distance(skater.transform.position, spawn);
            object next = null;
            try { next = R.Get<object>(single, "_nextState"); } catch { }
            Check(away > 4f && after < 3f, "Create / Share takes the skater back to spawn (" + away.ToString("0.0") + " m away, then " + after.ToString("0.0") + " m)");
            Check(next == null && Session.CurrentSinglePlayer == single && !AskingToStart(), "...without restarting the level (no \"press A to start\")");

            // ride away again; the pause button only pauses
            ride = RideAway(pad, skater, spawn);
            while (ride.MoveNext()) yield return ride.Current;
            yield return Seconds(0.5f);
            Vector3 here = skater.transform.position;
            IPauseScreen pause = R.Get<object>(single, "_pauseScreen") as IPauseScreen;
            yield return Press(pad, InputControlType.Options);
            yield return Seconds(1.5f);
            Check(pause != null && pause.IsShowing, "Options opens the pause menu");
            float fromSpawn = Vector3.Distance(skater.transform.position, spawn);
            Check(Vector3.Distance(here, spawn) > 4f && fromSpawn > 3f, "...and doesn't take the skater back to spawn (" + fromSpawn.ToString("0.0") + " m from it)");
            if (pause != null && pause.IsShowing)
            {
                PauseScreenData data = pause.PauseScreenData;
                string[] texts = PauseTexts(data);
                UIButton online = data.PlayOnlineButton;
                Check(!texts.Contains("Play Online") && online != null && !online.gameObject.activeSelf, "Free Skate's pause menu has no Play Online (" + string.Join(" | ", texts) + ")");
                Shot("free skate pause menu without play online");
                yield return Press(pad, InputControlType.Options);
                yield return Seconds(1.5f);
                Check(!pause.IsShowing, "Options closes it again");
                yield return Seconds(1f);
                Check(Vector3.Distance(skater.transform.position, spawn) > 3f, "...nor does closing it (" + Vector3.Distance(skater.transform.position, spawn).ToString("0.0") + " m from spawn)");
                probe = new UnityPlayerControllerProbe(skater);
                Check(probe.Has(InputControlType.Share) && !probe.Has(InputControlType.Options), "the controls the game makes after the pause menu are fixed too (" + probe.Describe() + ")");
            }

            // free look (standing still: the right stick is the camera stick)
            yield return Press(pad, InputControlType.Share);
            yield return Seconds(2f);
            Camera cam = Camera.allCameras.FirstOrDefault(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null) ?? Camera.main;
            Func<float> camYaw = () => cam != null ? cam.transform.eulerAngles.y : 0f;
            float y0 = camYaw();
            Shot("free look - the game's own camera");
            pad.Set(InputControlType.RightStickRight, 1f);
            yield return Seconds(0.8f);
            pad.Set(InputControlType.RightStickRight, 0f);
            yield return Seconds(1f);
            float yaw1 = FreeLook.LastYaw, turned1 = Mathf.Abs(Mathf.DeltaAngle(y0, camYaw()));
            Check(Mathf.Abs(yaw1) > 60f && turned1 > 45f, "the right stick turns the camera around the skater (" + yaw1.ToString("0") + " degrees; the camera turned " + turned1.ToString("0") + ")");
            Shot("free look - turned");
            pad.Set(InputControlType.RightStickUp, 1f);
            yield return Seconds(0.4f);
            pad.Set(InputControlType.RightStickUp, 0f);
            yield return Seconds(0.5f);
            float pitch = FreeLook.LastPitch;
            Check(pitch < -10f, "...up on the stick looks up (" + pitch.ToString("0") + " degrees)");
            yield return Seconds(4f);
            float yaw2 = FreeLook.LastYaw, turned2 = Mathf.Abs(Mathf.DeltaAngle(y0, camYaw()));
            Check(Mathf.Abs(yaw2 - yaw1) < 1f && turned2 > 45f, "...and it stays turned when the stick is let go (" + yaw2.ToString("0") + " degrees after 4 s)");
            Shot("free look - still turned after 4 seconds");
            float waited = 0f;
            while (Mathf.Abs(FreeLook.LastYaw) > 0.01f && waited < 16f) { yield return Seconds(0.25f); waited += 0.25f; }
            float since = 0.5f + 4f + waited;      // since the stick was last let go (up)
            yield return Seconds(1f);
            float turned3 = Mathf.Abs(Mathf.DeltaAngle(y0, camYaw()));
            Check(Mathf.Abs(FreeLook.LastYaw) < 0.01f && Mathf.Abs(FreeLook.LastPitch) < 0.01f && since >= LookMath.IdleSeconds && since < LookMath.IdleSeconds + 4f && turned3 < 15f,
                  "after 10 seconds without looking around it goes back to the game's camera (back " + since.ToString("0.0") + " s after letting go; camera " + turned3.ToString("0") + " degrees from where it started)");
            Shot("free look - back");

            // leave
            try { R.Call(single, "Quit"); } catch (Exception e) { Fail("couldn't leave Free Skate: " + e.Message); yield break; }
            IEnumerator leave = LeaveFreeSkateGrid(pad);
            while (leave.MoveNext()) yield return leave.Current;
            Check(MainMenuReady, "back at the main menu");
        }

        /// <summary>Holds accelerate until the skater is a few metres from spawn.</summary>
        static IEnumerator RideAway(TestPad pad, SkateboardPhysicsControl skater, Vector3 spawn)
        {
            float t0 = Time.unscaledTime;
            pad.Set(InputControlType.RightTrigger, 1f);
            while (Vector3.Distance(skater.transform.position, spawn) < 6f && Time.unscaledTime - t0 < 6f) yield return null;
            pad.Set(InputControlType.RightTrigger, 0f);
            yield return Seconds(1f);
        }

        /// <summary>The skater's Reset Position bindings.</summary>
        sealed class UnityPlayerControllerProbe
        {
            readonly List<PlayerAction> _actions = new List<PlayerAction>();
            public UnityPlayerControllerProbe(SkateboardPhysicsControl p)
            {
                try
                {
                    var ctrl = R.Get<Bossa.Skateyboard.Controllers.UnityPlayerController>(p, "InputController");
                    if (ctrl != null) _actions = RespawnButton.ActionsOf(ctrl, RespawnButton.ActionName);
                }
                catch (Exception e) { Say("couldn't read the skater's controls: " + e.Message); }
            }
            public bool Has(InputControlType t) { return _actions.Any(a => RespawnButton.Has(a, t)); }
            public string Describe()
            {
                return _actions.Count == 0 ? "no action" : string.Join(", ", _actions.SelectMany(a => a.UnfilteredBindings).OfType<DeviceBindingSource>().Select(b => b.Control.ToString()).Distinct().ToArray());
            }
        }
    }
}
