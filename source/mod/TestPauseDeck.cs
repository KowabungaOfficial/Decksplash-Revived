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
        static IEnumerator PauseDeckRun(object playing, string who, TestPad pad, bool online)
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
            string[] want = online ? new[] { "Resume", "Customise Deck", "Vote to Kick", "Options", "Exit" } : new[] { "Resume", "Customise Deck", "Options", "Exit" };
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
            Check(data.transform.Cast<Transform>().All(t => !t.gameObject.activeSelf), "the pause menu steps aside (its buttons, music player and dark background are hidden)");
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

        // ---------------- test 1, the joining copy ----------------
        static IEnumerator PauseDeckOnline()
        {
            object playing = PlayingState();
            if (playing == null) { Fail("Customise Deck: the match's playing state wasn't found"); yield break; }
            IEnumerator run = PauseDeckRun(playing, _role, null, true);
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
