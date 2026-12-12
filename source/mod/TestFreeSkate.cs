// Decksplash Revived 1.9.25 - self-test 11 (one copy, no network): Free Skate's pause menu and Change Map, the map's
// name on the pause menu, and pictures of the 1.9.25 fixes in the maps themselves: Coral Lagoon's bunting poles and
// lifeguard towers, Pool Courtyard's arches and agave pots (the game's own camera, moved to look at each).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UI.Screens;
using Bossa.Skateyboard.UI;
using InControl;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _fsDone;
        static readonly string[] PauseFreeSkateMap = { "Resume", "Play Online", "Customise Deck", FreeSkatePause.ButtonText, "Options", "Exit" };

        static void FreeSkateTest()
        {
            switch (_step)
            {
                case 0:
                    if (MainMenuReady && Time.unscaledTime - _start > 4f)
                    {
                        _fsDone = false;
                        TestRunner.Run(FreeSkateRun());
                        Next("Free Skate: the map's name and Change Map on the pause menu, and the maps' fixes");
                    }
                    break;
                case 1:
                    if (_fsDone) Finish();
                    else if (InStep > 900f) { Fail("the Free Skate test didn't finish in 15 minutes"); Finish(); }
                    break;
            }
        }

        static IEnumerator FreeSkateRun()
        {
            TestPad pad = new TestPad("DSR Test Pad");      // presses A on Free Skate's "press A to start" screen
            InputManager.AttachDevice(pad);
            try
            {
                // 1. Coral Lagoon from the map grid
                CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
                yield return Seconds(1f);
                CallMenu("OnPlayChoice", 3);
                object single = null;
                IEnumerator pick = PickFreeSkate("Coral Lagoon", pad, r => single = r);
                while (pick.MoveNext()) yield return pick.Current;
                if (single == null) yield break;
                Check(CustomMaps.PlayingName == "Coral Lagoon", "the map being played is known by its name (" + CustomMaps.PlayingName + ")");

                // 2. the fixes on Coral Lagoon (world = design space here: no offset; the second half is turned 180 degrees)
                IEnumerator look = Looks(new[]
                {
                    new Look2("lagoon bunting with its poles", new Vector3(-28f, 5.0f, 3f), new Vector3(-36.8f, 6.2f, 3f), 75f),
                    new Look2("lagoon bunting pole", new Vector3(-33.0f, 4.6f, 16.0f), new Vector3(-36.8f, 6.0f, 12.6f), 60f),
                    new Look2("lagoon lifeguard tower", new Vector3(-47.8f, 4.3f, 0f), new Vector3(-53.5f, 5.5f, 1.5f), 60f),
                    new Look2("lagoon lifeguard tower from below", new Vector3(-50.6f, 3.4f, -1.8f), new Vector3(-53.6f, 5.4f, 0.6f), 70f),
                    new Look2("lagoon other lifeguard tower", new Vector3(47.8f, 4.3f, 0f), new Vector3(53.5f, 5.5f, -1.5f), 60f),
                });
                while (look.MoveNext()) yield return look.Current;

                // 3. the pause menu: its buttons and the map's name
                PauseScreenData data = null;
                IEnumerator pause = OpenPause(single, "Coral Lagoon", d => data = d);
                while (pause.MoveNext()) yield return pause.Current;
                if (data == null) yield break;

                // 4. Change Map: straight to the map grid (no "leave?" question)
                UIButton change = FreeSkatePause.ButtonFor(data);
                Check(change != null, "Change Map is on Free Skate's pause menu");
                if (change == null) yield break;
                int opened = FreeSkatePause.Opened;
                float t0 = Time.unscaledTime;
                change.GetComponent<Button>().onClick.Invoke();
                bool asked = false;
                while (FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 120f)
                {
                    asked |= GameObject.Find("DSR_LeavePanel") != null;
                    yield return null;
                }
                Check(FreeSkateGrid.Current != null && FreeSkatePause.Opened == opened + 1,
                      "Change Map leaves the map for Free Skate's map grid (" + (Time.unscaledTime - t0).ToString("0.0") + " s" + (FreeSkatePause.LastProblem != null ? "; " + FreeSkatePause.LastProblem : "") + ")");
                Check(!asked, "...without asking whether to leave");
                if (FreeSkateGrid.Current == null) yield break;
                yield return Seconds(1.5f);
                Shot("change map - the map grid");

                // 5. another map from it: Pool Courtyard
                single = null;
                pick = PickFreeSkate("Pool Courtyard", pad, r => single = r);
                while (pick.MoveNext()) yield return pick.Current;
                if (single == null) yield break;
                Check(CustomMaps.PlayingName == "Pool Courtyard", "now on Pool Courtyard (" + CustomMaps.PlayingName + ")");
                look = Looks(new[]
                {
                    new Look2("courtyard loggia arches", new Vector3(-50.0f, 5.6f, -11.0f), new Vector3(-54.0f, 5.6f, -3.0f), 70f),
                    new Look2("courtyard agave pot", new Vector3(-38.6f, 2.4f, 6.0f), new Vector3(-37.0f, 1.0f, 8.6f), 60f),
                });
                while (look.MoveNext()) yield return look.Current;
                pause = OpenPause(single, "Pool Courtyard", d => data = d);
                while (pause.MoveNext()) yield return pause.Current;
                try { R.Call(single, "HidePauseScreen"); } catch { }
                yield return Seconds(1f);

                // 6. leaving the usual way (Exit) also comes to the grid; B there goes to the main menu
                opened = FreeSkatePause.Opened;
                try { R.Call(single, "Quit"); } catch (Exception e) { Fail("couldn't leave Free Skate: " + e.Message); yield break; }
                t0 = Time.unscaledTime;
                while (FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 90f) yield return null;
                Check(FreeSkateGrid.Current != null && FreeSkatePause.Opened == opened, "Exit comes back to the map grid too (not counted as Change Map)");
                yield return Seconds(1.5f);
                t0 = Time.unscaledTime;
                while (!MainMenuReady && Time.unscaledTime - t0 < 30f) { yield return Press(pad, InputControlType.Action2); yield return Seconds(1.5f); }
                Check(MainMenuReady, "B on the map grid goes back to the main menu");
            }
            finally
            {
                try { InputManager.DetachDevice(pad); } catch { }
                _fsDone = true;
            }
        }

        /// <summary>Picks a map's tile in the grid that is showing (or about to) and waits for Free Skate to start on it.</summary>
        static IEnumerator PickFreeSkate(string mapName, TestPad pad, Action<object> started)
        {
            float t0 = Time.unscaledTime;
            while (FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(1.5f);
            FreeSkateGrid.View gv = FreeSkateGrid.Current;
            MapCard card = gv != null ? gv.Cards.FirstOrDefault(c => gv.Maps[c.Index].ReadableName == mapName) : null;
            Check(card != null, mapName + " is in Free Skate's map grid");
            if (card == null) yield break;
            Session.CurrentSinglePlayer = null;
            card.Button.onClick.Invoke();
            t0 = Time.unscaledTime;
            object single = null;
            float pressed = 0f;
            while (Time.unscaledTime - t0 < 150f)
            {
                single = Session.CurrentSinglePlayer;
                object ps = null;
                if (single != null) { try { ps = R.Get<object>(single, "_pauseScreen"); } catch { } }
                if (ps != null) break;
                single = null;
                // A on the "press A to start" screen, as a player would
                if (AskingToStart() && Time.unscaledTime - pressed > 1.5f)
                {
                    pressed = Time.unscaledTime;
                    yield return Press(pad, InputControlType.Action1);
                }
                yield return null;
            }
            Check(single != null, "Free Skate on " + mapName + " starts");
            if (single == null) yield break;
            yield return Seconds(4f);
            MapGen.MapDef act = CustomMaps.Active;
            Check(act != null && act.Name == mapName, mapName + " is built (" + (act != null ? act.Name : "nothing") + ")");
            started(single);
        }

        static IEnumerator OpenPause(object single, string mapName, Action<PauseScreenData> shown)
        {
            IPauseScreen pause = null;
            try { pause = R.Get<object>(single, "_pauseScreen") as IPauseScreen; } catch { }
            if (pause == null) { Fail("no pause menu in Free Skate"); yield break; }
            R.Call(single, "ShowPauseScreen");
            yield return Seconds(1.5f);
            Check(pause.IsShowing, "the pause menu is open (" + mapName + ")");
            PauseScreenData data = pause.PauseScreenData;
            string[] texts = PauseTexts(data);
            Check(texts.SequenceEqual(PauseFreeSkateMap, StringComparer.OrdinalIgnoreCase), "the pause menu's buttons: " + string.Join(" | ", texts));
            PauseMapName label = data.GetComponentInChildren<PauseMapName>(true);
            Text title = label != null ? label.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Title") : null;
            RectTransform buttons = R.Get<RectTransform>(data, "_buttonParent");
            Button first = buttons != null ? buttons.GetComponentsInChildren<Button>(false).FirstOrDefault() : null;
            bool above = false;
            if (title != null && first != null)
            {
                Vector3[] a = new Vector3[4], b = new Vector3[4];
                title.rectTransform.GetWorldCorners(a);
                ((RectTransform)first.transform).GetWorldCorners(b);
                above = a[0].y >= b[1].y - 2f;
            }
            Check(label != null && title != null && title.text == mapName && title.isActiveAndEnabled && above,
                  "the pause menu shows the map's name above its buttons (" + (title != null ? "\"" + title.text + "\"" : "none") + (above ? "" : ", not above them") + ")");
            Shot("pause menu - " + mapName);
            shown(data);
        }

        struct Look2
        {
            public string Name; public Vector3 From, At; public float Fov;
            public Look2(string name, Vector3 from, Vector3 at, float fov) { Name = name; From = from; At = at; Fov = fov; }
        }

        /// <summary>The game's camera, its own scripts stopped for a moment, aimed at each place for a picture.</summary>
        static IEnumerator Looks(Look2[] looks)
        {
            Camera cam = Camera.allCameras.FirstOrDefault(c => c.GetComponent<Game.Multiplayer.Camera.GameCamera>() != null) ?? Camera.main;
            if (cam == null) { Fail("no game camera for the pictures"); yield break; }
            List<MonoBehaviour> stopped = cam.GetComponents<MonoBehaviour>().Where(m => m.enabled && (m is Game.Multiplayer.Camera.GameCamera || m.GetType().Name == "CameraShake")).ToList();
            Vector3 pos = cam.transform.position; Quaternion rot = cam.transform.rotation; float fov = cam.fieldOfView;
            try
            {
                foreach (MonoBehaviour m in stopped) m.enabled = false;
                foreach (Look2 l in looks)
                {
                    cam.transform.position = l.From;
                    cam.transform.rotation = Quaternion.LookRotation(l.At - l.From);
                    cam.fieldOfView = l.Fov;
                    for (int i = 0; i < 20; i++) yield return null;        // TAA and the like settle
                    Shot(l.Name);
                    for (int i = 0; i < 3; i++) yield return null;
                    Say("picture: " + l.Name);
                }
            }
            finally
            {
                cam.transform.position = pos; cam.transform.rotation = rot; cam.fieldOfView = fov;
                foreach (MonoBehaviour m in stopped) if (m) m.enabled = true;
            }
        }
    }
}
