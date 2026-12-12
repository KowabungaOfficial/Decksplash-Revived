// Decksplash Revived 1.9.20 - self-test of Customise Deck from the pause menu.
// Online (test 1, the joining copy): pause, Customise Deck, equip a deck and wheels, Back; the host's copy then checks
// that the joiner's skater on ITS screen carries the new board. Split-screen (test 10, offline vs bots): the same with a
// controller - D-pad to the button, A to open, the pause button must not close it, RB to the next tab, A to equip, B
// to go back, the pause button closes the pause menu again. Pictures are saved of the screen over the match.
// The self-test never writes the game's save (PauseDeck skips it while a test runs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using InControl;
using UI.Screens;
using Bossa.Skateyboard;
using Bossa.Skateyboard.UI;
using Game.Multiplayer.Player;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _deckRunStarted;
        static string[] _deckPicked;
        const string DeckDoneFile = "deckdone.txt";

        static object PlayingState()
        {
            object inGame = typeof(NetLink).GetField("_inGame", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            object st = null;
            try { st = R.Get<object>(R.Get<object>(inGame, "_internalStateMachine"), "CurrentState"); } catch { }
            return st != null && st.GetType().Name == "PlayingState" ? st : null;
        }

        static string[] PauseTexts(PauseScreenData data)
        {
            return data == null || data.Buttons == null ? new string[0]
                : data.Buttons.Where(b => b).Select(b => { Text t = b.GetComponentInChildren<Text>(true); return t != null ? t.text.Trim() : "?"; }).ToArray();
        }

        static List<PlayerDefinition> MySkaters()
        {
            string me = PhotonNetwork.player != null ? PhotonNetwork.player.userId : null;
            return UnityEngine.Object.FindObjectsOfType<PlayerDefinition>().Where(d => d != null && (d.IsOnlineGame ? d.Owner == me : true)).ToList();
        }

        static string Next3(PlayerDefinition pd, string field)
        {
            try
            {
                Player sk = pd.GetComponent<Player>();
                return sk != null && sk.CustomisationNodes != null ? R.Get<string>(sk.CustomisationNodes, field) : null;
            }
            catch { return null; }
        }

        static ItemData OtherEntry(string field, string current)
        {
            IEnumerable<ItemData> entries = R.Get<IEnumerable<ItemData>>(PauseDeck.Screen, field);
            return entries == null ? null : entries.FirstOrDefault(e => e != null && e.ItemId != current);
        }

        /// <summary>The whole round, from the pause menu being shut to it being shut again. pad = null: the buttons' own
        /// actions are used (what a click or A does); otherwise a controller presses everything.</summary>
        public static readonly string[] PauseMatch = { "Resume", "Customise Deck", "Options", "Exit" };
        public static readonly string[] PauseOnline = { "Resume", "Customise Deck", "Vote to Kick", "Options", "Exit" };
        public static readonly string[] PauseFreeSkate = { "Resume", "Play Online", "Customise Deck", FreeSkatePause.ButtonText, "Options", "Exit" };

        static IEnumerator PauseDeckRun(object playing, string who, TestPad pad, string[] want)
        {
            IPauseScreen pause = null;
            try { pause = R.Get<object>(playing, "_pauseScreen") as IPauseScreen; } catch { }
            if (pause == null) { Fail("Customise Deck: no pause menu found in the match"); yield break; }
            Func<bool> pauseShowing = () => { try { return pause.IsShowing; } catch { return false; } };

            // 1. the pause menu, with its new button
            if (pad != null) yield return Press(pad, InputControlType.Menu);
            else R.Call(playing, "ShowPauseScreen");
            yield return Seconds(1.5f);
            Check(pauseShowing(), "Customise Deck: the pause menu is open (" + who + ")");
            PauseScreenData data = pause.PauseScreenData;
            string[] texts = PauseTexts(data);
            Check(texts.Length == want.Length && Enumerable.Range(0, want.Length).All(i => string.Equals(texts[i], want[i], StringComparison.OrdinalIgnoreCase)),
                  "the pause menu's buttons: " + string.Join(" | ", texts));
            UIButton button = PauseDeck.ButtonFor(data);
            Check(button != null, "...Customise Deck is one of them");
            if (button == null) yield break;
            IMenuInputController mi = VoteUi.PauseInput;
            int opened = PauseDeck.Opened;

            // 2. open it
            if (pad != null)
            {
                Selectable target = button.GetComponent<Selectable>();
                for (int i = 0; i < 6 && mi != null && mi.CurrentSelectable != target; i++) yield return Press(pad, InputControlType.DPadDown);
                Check(mi != null && mi.CurrentSelectable == target, "the D-pad moves down to Customise Deck");
                yield return Press(pad, InputControlType.Action1);
            }
            else button.GetComponent<Button>().onClick.Invoke();
            float t0 = Time.unscaledTime;
            while (!PauseDeck.IsShowing && Time.unscaledTime - t0 < 6f) yield return null;
            yield return Seconds(0.5f);
            Check(PauseDeck.IsShowing && PauseDeck.Opened == opened + 1, "Customise Deck opens over the match" + (pad != null ? " (A on a controller)" : " (the button's click)"));
            if (!PauseDeck.IsShowing) { if (pauseShowing()) R.Call(playing, "HidePauseScreen"); yield break; }
            CustomiseDeckScreenData copy = PauseDeck.Data;
            float alpha = PauseDeck.BackgroundOpacity(copy);
            Check(Mathf.Abs(alpha - PauseDeck.BackgroundAlpha) < 0.01f, "its background is see-through over the match (opacity " + alpha.ToString("0.00") + ")");
            CustomiseDeckScreenData original = Resources.Load<CustomiseDeckScreenData>(PauseDeck.ScreenPath);
            Transform origBg = original != null ? original.transform.Find("BackgroundAssets") : null;
            Check(origBg != null && origBg.GetComponent<CanvasGroup>() == null && PauseDeck.BackgroundOpacity(original) == 1f,
                  "the game's own screen, which the main menu's Customise Deck is made from, still has its solid background");
            Check(data.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf).All(t => { CanvasGroup g = t.GetComponent<CanvasGroup>(); return g != null && g.alpha == 0f && !g.blocksRaycasts; }),
                  "the pause menu steps aside (its buttons, music player and dark background faded out, not switched off)");
            List<Camera> cams = Camera.allCameras.Where(c => c != null && c.isActiveAndEnabled).ToList();
            Check(cams.Any(c => c.cullingMask == 1 << BoardLayer.Layer) && cams.All(c => !BoardLayer.DrawsWorldAndBoards(c.cullingMask)),
                  "only the board camera draws the screen's 3D board (the match cameras leave it out; it used to show up huge in the level): "
                  + string.Join(", ", cams.Select(c => c.name + (BoardLayer.DrawsWorldAndBoards(c.cullingMask) ? " (draws it!)" : "")).ToArray()));
            Check(!pause.CanClose, "the pause button can't close the pause menu from under it");
            Selectable sel = mi != null ? mi.CurrentSelectable : null;
            Check(sel != null && sel.transform.IsChildOf(copy.transform), "an item in the list is selected for the controller (" + (sel != null ? sel.name : "none") + ")");
            Shot("customise deck over the match - " + who);

            if (pad != null)
            {
                yield return Press(pad, InputControlType.Menu);
                yield return Seconds(1f);
                Check(pauseShowing() && PauseDeck.IsShowing, "pressing the controller's pause button there leaves both open");
            }

            // 2b. turn the board (right stick / mouse drag)
            BoardSpinner spin = copy.GetComponent<BoardSpinner>();
            Check(spin != null, "the board can be turned (turning attached to the screen)");
            if (spin != null)
            {
                Transform boardT = copy.VisualisationSkateboard.transform;
                yield return null;
                Quaternion r0 = boardT.rotation;
                if (pad != null) { pad.Set(InputControlType.RightStickRight, 1f); yield return Seconds(0.6f); pad.Set(InputControlType.RightStickRight, 0f); }
                else spin.Turn(90f, 0f);
                yield return Frames(3);
                float turned = spin.TurnedDegrees, moved = Quaternion.Angle(r0, boardT.rotation);
                Check(turned > 30f && moved > 30f, "the board turns " + (pad != null ? "with the right stick" : "(as a mouse drag does)") + ": " + turned.ToString("0") + " degrees");
                Shot("customise deck board turned - " + who);
            }

            // 3. equip
            string[] before = PauseDeck.Loadout;
            int equipped = PauseDeck.Equipped;
            if (pad != null)
            {
                yield return Press(pad, InputControlType.RightBumper);
                yield return Seconds(0.8f);
                object tab = R.Get<object>(PauseDeck.Screen, "_currentTab");
                Check(tab != null && tab.ToString() == "Trucks", "RB moves to the next tab (" + tab + ")");
                for (int i = 0; i < 4 && PauseDeck.Loadout[1] == before[1]; i++)
                {
                    yield return Press(pad, i % 2 == 0 ? InputControlType.DPadDown : InputControlType.DPadRight);
                    yield return Seconds(0.3f);
                    yield return Press(pad, InputControlType.Action1);
                    yield return Seconds(0.5f);
                }
                Check(PauseDeck.Loadout[1] != before[1], "the D-pad and A equip other trucks (" + before[1] + " -> " + PauseDeck.Loadout[1] + ")");
            }
            else
            {
                ItemData deck = OtherEntry("_deckEntries", before[0]);
                Check(deck != null, "there is another deck to pick");
                if (deck != null) deck.OnPointerClickAction.Invoke();
                yield return Seconds(0.5f);
                mi.NextTab.Invoke(); yield return Seconds(0.5f);
                mi.NextTab.Invoke(); yield return Seconds(0.8f);
                object tab = R.Get<object>(PauseDeck.Screen, "_currentTab");
                Check(tab != null && tab.ToString() == "Wheel", "Next Tab twice shows the wheels (" + tab + ")");
                ItemData wheel = OtherEntry("_wheelsEntries", before[2]);
                if (wheel != null) wheel.OnPointerClickAction.Invoke();
                yield return Seconds(0.5f);
                Check(deck != null && PauseDeck.Loadout[0] == deck.ItemId && wheel != null && PauseDeck.Loadout[2] == wheel.ItemId,
                      "a click equips a deck and wheels (" + before[0] + " -> " + PauseDeck.Loadout[0] + ", " + before[2] + " -> " + PauseDeck.Loadout[2] + ")");
            }
            if (spin != null) Check(spin.TurnedDegrees < 1f, "switching tabs puts the board back to the game's view for the tab");
            yield return Seconds(1f);
            string[] now = PauseDeck.Loadout;
            PhotonPlayer me = PhotonNetwork.player;
            Check(PauseDeck.Equipped > equipped && Prop(me, "playerDeckName") == now[0] && Prop(me, "playerTruckName") == now[1] && Prop(me, "playerWheelName") == now[2],
                  "the new board is sent to the match (" + Prop(me, "playerDeckName") + " / " + Prop(me, "playerTruckName") + " / " + Prop(me, "playerWheelName") + ")");
            List<PlayerDefinition> mine = MySkaters();
            Check(mine.Count > 0 && mine.All(d => R.Get<string>(d, "Decks") == now[0] && R.Get<string>(d, "Trucks") == now[1] && R.Get<string>(d, "Wheels") == now[2]
                                              && Next3(d, "_nextDeckName") == now[0] && Next3(d, "_nextTruckName") == now[1] && Next3(d, "_nextWheelName") == now[2]),
                  "your skater in the match gets it straight away (" + mine.Count + " skater" + (mine.Count == 1 ? "" : "s") + ")");
            Shot("customise deck equipped - " + who);

            // 4. back to the pause menu
            int closed = PauseDeck.Closed;
            if (pad != null) yield return Press(pad, InputControlType.Action2);
            else mi.OnCancel.Invoke();
            t0 = Time.unscaledTime;
            while (PauseDeck.IsOpen && Time.unscaledTime - t0 < 6f) yield return null;
            yield return Seconds(0.6f);
            Check(!PauseDeck.IsOpen && PauseDeck.Closed == closed + 1 && GameObject.Find(PauseDeck.CopyName) == null,
                  "Back" + (pad != null ? " (B)" : "") + " closes Customise Deck and its copy of the screen is gone");
            Check(pauseShowing() && data.transform.Cast<Transform>().Any(t => t.gameObject.activeSelf) && R.Get<RectTransform>(data, "_buttonParent").gameObject.activeInHierarchy,
                  "...back on the pause menu, all of it showing again");
            Check(mi != null && mi.CurrentSelectable == button.GetComponent<Selectable>(), "...with Customise Deck selected");
            Transform plain = button.transform.Find("Text");
            Check(plain != null && plain.gameObject.activeSelf, "...and its name still there for when it isn't selected (it used to vanish after a click)");
            if (pad != null && plain != null)
            {
                yield return Press(pad, InputControlType.DPadDown);
                yield return Seconds(0.6f);
                Text pt = plain.GetComponent<Text>();
                Check(mi.CurrentSelectable != button.GetComponent<Selectable>() && plain.gameObject.activeSelf && pt != null && pt.color.a > 0.5f,
                      "moving off it, Customise Deck still reads Customise Deck (" + (pt != null ? "alpha " + pt.color.a.ToString("0.0") : "no text") + ")");
                Shot("pause menu customise deck not selected - " + who);
                yield return Press(pad, InputControlType.DPadUp);
                yield return Seconds(0.3f);
            }
            t0 = Time.unscaledTime;
            while (!pause.CanClose && Time.unscaledTime - t0 < 3f) yield return null;
            Check(pause.CanClose, "...and the pause button closes the pause menu again");
            Shot("pause menu after customise deck - " + who);
            _deckPicked = now;

            // 5. shut the pause menu
            if (pad != null) yield return Press(pad, InputControlType.Menu);
            else R.Call(playing, "HidePauseScreen");
            yield return Seconds(1.5f);
            Check(!pauseShowing(), "the pause menu closes");
        }

        // ---------------- 1.9.21, test 10, before split-screen: the main menu's Customise Deck and Free Skate ----------------
        static IEnumerator MenuDeckAndFreeSkateRun(TestPad pad)
        {
            // the main menu's Customise Deck: unchanged look, the board turns
            UI.Screens.MainMenuScreenData md = GetMenu("_data") as UI.Screens.MainMenuScreenData;
            if (md == null || md.OnCustomiseDeck == null) { Fail("main menu: Customise Deck couldn't be opened"); yield break; }
            md.OnCustomiseDeck();
            float t0 = Time.unscaledTime;
            while ((BoardSpinner.Current == null || BoardSpinner.Current.Data == null || !BoardSpinner.Current.Data.gameObject.activeInHierarchy) && Time.unscaledTime - t0 < 20f) yield return null;
            yield return Seconds(1.5f);
            BoardSpinner spin = BoardSpinner.Current;
            Check(spin != null && spin.Data != null && spin.Data.name != PauseDeck.CopyName, "main menu > Customise Deck opens, with board turning attached");
            if (spin != null && spin.Data != null)
            {
                Check(PauseDeck.BackgroundOpacity(spin.Data) == 1f, "the main menu's Customise Deck keeps its solid background");
                List<Camera> cams = Camera.allCameras.Where(c => c != null && c.isActiveAndEnabled).ToList();
                Check(cams.All(c => !BoardLayer.DrawsWorldAndBoards(c.cullingMask)), "only the board camera draws the board on the main menu too");
                Transform boardT = spin.Data.VisualisationSkateboard.transform;
                Quaternion r0 = boardT.rotation;
                pad.Set(InputControlType.RightStickUp, 1f); yield return Seconds(0.5f); pad.Set(InputControlType.RightStickUp, 0f);
                pad.Set(InputControlType.RightStickLeft, 1f); yield return Seconds(0.5f); pad.Set(InputControlType.RightStickLeft, 0f);
                yield return Frames(3);
                Check(spin.TurnedDegrees > 30f && Quaternion.Angle(r0, boardT.rotation) > 30f, "the right stick turns the main menu's board (" + spin.TurnedDegrees.ToString("0") + " degrees)");
                Shot("main menu customise deck board turned");
                yield return Press(pad, InputControlType.RightBumper);
                yield return Seconds(0.8f);
                Check(spin.TurnedDegrees < 1f, "...and the next tab shows the board the game's way again");
            }
            yield return Press(pad, InputControlType.Action2);
            t0 = Time.unscaledTime;
            while (!MainMenuReady && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(2f);

            // Play > Free Skate: the grid of maps
            CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
            yield return Seconds(1f);
            CallMenu("OnPlayChoice", 3);
            t0 = Time.unscaledTime;
            while (FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(2.5f);
            FreeSkateGrid.View v = FreeSkateGrid.Current;
            Check(v != null, "Play > Free Skate shows the map grid");
            if (v == null) yield break;
            string[] names = v.Maps.Select(m => m.ReadableName).ToArray();
            Check(v.Cards.Count == names.Length && names.Length >= 13 && v.RandomCard != null && v.PageCount == 1
                  && names.Contains("The Strip") && names.Contains("Prism") && names.Contains("Trinity"),
                  "a tile for every Free Skate map plus Random, all on one page, the finished developer maps too (" + names.Length + ": " + string.Join(", ", names) + ")");
            List<string> noPicture = v.Cards.Where(c => { RawImage r = c.GetComponentInChildren<RawImage>(true); return r == null || r.texture == null; }).Select(c => c.Name.text).ToList();
            Check(noPicture.Count == 0, "every map tile has its picture" + (noPicture.Count > 0 ? " (missing: " + string.Join(", ", noPicture.ToArray()) + ")" : ""));
            Check(v.Cards.All(c => c.Name != null && c.Name.text.Length > 0), "...and its name under it");
            CanvasGroup listGroup = v.Data.FreeSkateButtonsParent.GetComponent<CanvasGroup>();
            Check(listGroup != null && listGroup.alpha == 0f, "the game's text list is faded out underneath");
            Check(v.Selected == v.Cards[0], "the first map is selected (" + (v.Selected != null ? v.Selected.Name.text : "none") + ")");
            Shot("free skate map grid");
            yield return Press(pad, InputControlType.DPadRight); yield return Seconds(0.3f);
            bool right = v.Selected == v.Cards[1];
            yield return Press(pad, InputControlType.DPadDown); yield return Seconds(0.3f);
            bool down = v.Selected == v.Cards[Math.Min(1 + MapGridLayout.Columns, v.Cards.Count - 1)];
            yield return Press(pad, InputControlType.DPadLeft); yield return Seconds(0.3f);
            yield return Press(pad, InputControlType.DPadLeft); yield return Seconds(0.3f);
            bool random = v.Selected == v.RandomCard;
            string footer = v.FooterName.text;
            yield return Press(pad, InputControlType.DPadRight); yield return Seconds(0.3f);
            bool back = v.Selected == v.Cards[0];
            Check(right && down && random && back && footer == "RANDOM", "the D-pad moves around the grid: right, down, left to Random (footer: " + footer + "), right back to the first map");
            Shot("free skate map grid moved");

            // skate Punchbowl Plaza (quick to load) with A, then Customise Deck in Free Skate's pause menu
            MapCard plaza = v.Cards.FirstOrDefault(c => v.Maps[c.Index].Scene != null && v.Maps[c.Index].Scene.Contains("Plaza") && v.Maps[c.Index].ReadableName == "Punchbowl Plaza")
                            ?? v.Cards.FirstOrDefault(c => v.Maps[c.Index].Scene != null && v.Maps[c.Index].Scene.Contains("Plaza"));
            if (plaza == null) { Say("note: Punchbowl Plaza isn't in the list; Free Skate's pause menu wasn't tried"); yield return Press(pad, InputControlType.Action2); yield break; }
            Session.CurrentSinglePlayer = null;
            v.Input.CurrentSelectable = plaza.Button;
            yield return Seconds(0.3f);
            yield return Press(pad, InputControlType.Action1);
            t0 = Time.unscaledTime;
            object single = null;
            float pressed = 0f;
            while (Time.unscaledTime - t0 < 150f)
            {
                single = Session.CurrentSinglePlayer;
                object ps = null;
                if (single != null) { try { ps = R.Get<object>(single, "_pauseScreen"); } catch { } }
                if (ps != null) break;
                if (AskingToStart() && Time.unscaledTime - pressed > 1.5f) { pressed = Time.unscaledTime; yield return Press(pad, InputControlType.Action1); }
                yield return null;
            }
            Check(single != null, "A on a map tile starts Free Skate there (" + plaza.Name.text + ")");
            Check(FreeSkateGrid.Current == null, "...and the grid and its pictures are gone with the menu");
            if (single == null) yield break;
            yield return Seconds(4f);
            Shot("free skate started");
            IEnumerator deck = PauseDeckRun(single, "free skate", pad, PauseFreeSkate);
            while (deck.MoveNext()) yield return deck.Current;
            try { R.Call(single, "Quit"); } catch (Exception e) { Fail("couldn't leave Free Skate: " + e.Message); yield break; }
            IEnumerator leave = LeaveFreeSkateGrid(pad);
            while (leave.MoveNext()) yield return leave.Current;
            Check(MainMenuReady, "left Free Skate, back at the main menu");
            yield return Seconds(2f);

            // 1.9.21: the developers' unfinished maps, finished: skate each one in Free Skate
            foreach (string mapName in new[] { "The Strip", "Prism", "Trinity" })
            {
                IEnumerator one = SkateFinishedMap(pad, mapName);
                while (one.MoveNext()) yield return one.Current;
                if (!MainMenuReady) yield break;
            }
        }

        /// <summary>1.9.25: Free Skate's "press A to start" screen (after loading) waits for A, as a player presses it.</summary>
        static bool AskingToStart()
        {
            object pre = Session.CurrentPreSingle;
            try { return pre != null && Session.CurrentSinglePlayer == null && R.Get<bool>(pre, "_canGoToNextState"); } catch { return false; }
        }

        /// <summary>1.9.25: leaving Free Skate comes back to its map grid (the game's own way); B there goes on to the main menu.</summary>
        static IEnumerator LeaveFreeSkateGrid(TestPad pad)
        {
            float t0 = Time.unscaledTime;
            while (!MainMenuReady && FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 90f) yield return null;
            t0 = Time.unscaledTime;
            while (!MainMenuReady && Time.unscaledTime - t0 < 30f)
            {
                yield return Seconds(1.5f);
                if (!MainMenuReady && pad != null) yield return Press(pad, InputControlType.Action2);
            }
        }

        static IEnumerator SkateFinishedMap(TestPad pad, string mapName)
        {
            CallMenu("OpenPanel", Kind("Play"), GetMenu("_play"));
            yield return Seconds(1f);
            CallMenu("OnPlayChoice", 3);
            float t0 = Time.unscaledTime;
            while (FreeSkateGrid.Current == null && Time.unscaledTime - t0 < 30f) yield return null;
            yield return Seconds(1.5f);
            FreeSkateGrid.View gv = FreeSkateGrid.Current;
            MapCard card = gv != null ? gv.Cards.FirstOrDefault(c => gv.Maps[c.Index].ReadableName == mapName) : null;
            if (card == null)
            {
                Fail(mapName + " isn't in Free Skate's map grid");
                yield return Press(pad, InputControlType.Action2);
                t0 = Time.unscaledTime;
                while (!MainMenuReady && Time.unscaledTime - t0 < 30f) yield return null;
                yield break;
            }
            Session.CurrentSinglePlayer = null;
            int builds = CustomMaps.BuildCount;
            gv.Input.CurrentSelectable = card.Button;
            yield return Seconds(0.3f);
            yield return Press(pad, InputControlType.Action1);
            t0 = Time.unscaledTime;
            object single = null;
            float pressed = 0f;
            while (Time.unscaledTime - t0 < 150f)
            {
                single = Session.CurrentSinglePlayer;
                object ps = null;
                if (single != null) { try { ps = R.Get<object>(single, "_pauseScreen"); } catch { } }
                if (ps != null) break;
                if (AskingToStart() && Time.unscaledTime - pressed > 1.5f) { pressed = Time.unscaledTime; yield return Press(pad, InputControlType.Action1); }
                yield return null;
            }
            Check(single != null, "Free Skate on " + mapName + " starts");
            if (single == null) yield break;
            yield return Seconds(4f);
            MapGen.MapDef act = CustomMaps.Active;
            Check(act != null && act.Name == mapName && CustomMaps.BuildCount == builds + 1, mapName + " is built (" + (act != null ? act.Name : "nothing") + ", builds " + builds + " -> " + CustomMaps.BuildCount + ")");
            Player player = UnityEngine.Object.FindObjectsOfType<Player>().FirstOrDefault();
            Rigidbody body = player != null ? player.GetComponentInChildren<Rigidbody>() : null;
            Vector3 p0 = body != null ? body.position : player != null ? player.transform.position : Vector3.zero;
            yield return Seconds(3f);
            Vector3 p1 = body != null ? body.position : player != null ? player.transform.position : Vector3.zero;
            Check(player != null && p1.y > -2f && Mathf.Abs(p1.y - p0.y) < 3f, "the skater stands on " + mapName + " (at " + p1.ToString("0.0") + ")");
            GameObject root = GameObject.Find("DSR_" + mapName);
            Renderer[] rs = root != null ? root.GetComponentsInChildren<Renderer>() : new Renderer[0];
            Check(rs.Length > 0 && rs.All(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.isSupported),
                  mapName + ": every part has a working material (" + rs.Length + " renderers)");
            if (mapName == "The Strip")
            {
                bool whitebox = false;
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    whitebox |= UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name.IndexOf("Whitebox", StringComparison.OrdinalIgnoreCase) >= 0;
                Check(!whitebox, "The Strip is the finished map on the Plaza island, not the developers' whitebox scene (" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ")");
                Material glass = rs.Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && m.name == "DSR glass");
                Check(glass != null && glass.renderQueue == 3000 && glass.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON"), "The Strip's glass is see-through");
                Check(CustomMaps.Tilted >= 16, "The Strip's boosts lie on its slopes (" + CustomMaps.Tilted + " tilted to their slope)");
            }
            Shot("free skate " + mapName);
            try { R.Call(single, "Quit"); } catch (Exception e) { Fail("couldn't leave Free Skate: " + e.Message); yield break; }
            IEnumerator back = LeaveFreeSkateGrid(pad);
            while (back.MoveNext()) yield return back.Current;
            Check(MainMenuReady, "left " + mapName + ", back at the main menu");
            yield return Seconds(2f);
        }

        // ---------------- test 1, the joining copy ----------------
        static IEnumerator PauseDeckOnline()
        {
            object playing = PlayingState();
            if (playing == null) { Fail("Customise Deck: the match's playing state wasn't found"); yield break; }
            IEnumerator run = PauseDeckRun(playing, _role, null, PauseOnline);
            while (run.MoveNext()) yield return run.Current;
            if (_deckPicked != null)
            {
                try { File.WriteAllText(Path.Combine(_dir, DeckDoneFile), string.Join("|", _deckPicked)); }
                catch (Exception e) { Say("couldn't tell the host: " + e.Message); }
            }
        }

        // ---------------- test 1, the hosting copy ----------------
        static int _hostDeckPhase;
        static float _hostDeckAt;
        static string _joinerSpawnDeck;

        /// <summary>True once the other player's new board has been checked on this screen (or given up on).</summary>
        static bool HostDeckChecks()
        {
            switch (_hostDeckPhase)
            {
                case 0:
                    {
                        PhotonPlayer other = PhotonNetwork.otherPlayers.FirstOrDefault();
                        _joinerSpawnDeck = other != null ? Prop(other, "playerDeckName") : null;
                        _hostDeckPhase = 1; _hostDeckAt = Time.unscaledTime;
                        Say("waiting for the other player to change their board from their pause menu (was " + _joinerSpawnDeck + ")");
                        return false;
                    }
                case 1:
                    if (File.Exists(Path.Combine(_dir, DeckDoneFile))) { _hostDeckPhase = 2; _hostDeckAt = Time.unscaledTime; }
                    else if (Time.unscaledTime - _hostDeckAt > 90f) { Fail("the other player didn't finish Customise Deck in 90 s"); _hostDeckPhase = 3; return true; }
                    return false;
                case 2:
                    {
                        if (Time.unscaledTime - _hostDeckAt < 2f) return false;
                        _hostDeckPhase = 3;
                        string[] want = File.ReadAllText(Path.Combine(_dir, DeckDoneFile)).Trim().Split('|');
                        PhotonPlayer other = PhotonNetwork.otherPlayers.FirstOrDefault();
                        PlayerDefinition pd = other == null ? null : UnityEngine.Object.FindObjectsOfType<PlayerDefinition>().FirstOrDefault(d => d != null && d.Owner == other.userId);
                        if (want.Length != 3 || other == null) { Fail("couldn't read what the other player picked"); return true; }
                        Check(want[0] != _joinerSpawnDeck, "the other player picked another deck in their pause menu (" + _joinerSpawnDeck + " -> " + want[0] + ")");
                        Check(Prop(other, "playerDeckName") == want[0] && Prop(other, "playerWheelName") == want[2], "...this copy heard about it");
                        Check(pd != null && R.Get<string>(pd, "Decks") == want[0] && R.Get<string>(pd, "Trucks") == want[1] && R.Get<string>(pd, "Wheels") == want[2]
                              && Next3(pd, "_nextDeckName") == want[0] && Next3(pd, "_nextWheelName") == want[2],
                              "...and their skater on this screen was given the new board mid-match (" + (pd != null ? R.Get<string>(pd, "Decks") + " / " + R.Get<string>(pd, "Wheels") : "no skater") + ")");
                        Check(BoardSync.Changed > 0, "boards changed on other players' skaters here: " + BoardSync.Changed + (BoardSync.LastChange != null ? " (" + BoardSync.LastChange + ")" : ""));
                        Shot("the other player's new board - host");
                        return true;
                    }
                default:
                    return true;
            }
        }
    }
}
