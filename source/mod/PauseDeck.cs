// Decksplash Revived 1.9.20 - Customise Deck from the pause menu, in any match: online, offline against bots,
// split-screen and Free Skate. The game's own Customise Deck screen opens over the running match, its background
// see-through so the match shows behind it. The main menu's Customise Deck screen is a separate copy that this file
// never touches, so it looks exactly as it always did.
// What you equip shows on your skater straight away and is sent to everyone in the match; the other copies of the
// game put it on your skater on their screens too (BoardSync, below).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UI.Screens;
using Bossa.Skateyboard;
using Bossa.Skateyboard.UI;
using Game.Multiplayer.Player;

namespace DeckSplashRevival
{
    /// <summary>The extra buttons in every pause menu: Customise Deck (all matches) and Vote to Kick (online).</summary>
    public static class PauseButtonsExtra
    {
        /// <summary>The texts the pause menu asks for, with ours put in before "Options" (1.9.25: Free Skate's has Change Map too).</summary>
        public static List<string> Texts(string[] texts, bool vote, out int at, out int added)
        {
            List<string> all = new List<string>(texts ?? new string[0]);
            bool freeSkate = FreeSkatePause.IsFreeSkate(all);
            at = all.IndexOf("Options");
            if (at < 0) at = Math.Min(1, all.Count);
            List<string> ours = new List<string> { PauseDeck.ButtonText };
            if (vote) ours.Add(VoteUi.ButtonText);
            if (freeSkate) ours.Add(FreeSkatePause.ButtonText);
            all.InsertRange(at, ours);
            added = ours.Count;
            return all;
        }

        /// <summary>1.9.26: buttons made (the game wires them up) but not shown: Free Skate's and the tutorials' "Play
        /// Online" (you are offline there; Exit and the main menu lead online).</summary>
        public static readonly string[] Hidden = { "Play Online" };

        public static bool IsHidden(string text) { return Array.IndexOf(Hidden, text) >= 0; }

        static void HideButtons(PauseScreenData data, List<string> texts, List<UIButton> created)
        {
            bool any = false;
            for (int i = 0; i < texts.Count && i < created.Count; i++)
                if (IsHidden(texts[i]) && created[i] != null) { created[i].gameObject.SetActive(false); any = true; }
            if (!any) return;
            List<Selectable> shown = new List<Selectable>();
            for (int i = 0; i < created.Count; i++)
                if (created[i] != null && !(i < texts.Count && IsHidden(texts[i]))) { Selectable sel = created[i].GetComponent<Selectable>(); if (sel != null) shown.Add(sel); }
            R.Set(data, "Buttons", shown.ToArray());
        }

        /// <summary>PauseScreen constructors (both: matches, and Free Skate with its "Play Online"). Returns the buttons the
        /// game asked for, in its order, so it wires Resume / Options / Exit to the right ones.</summary>
        public static object Build(object dataObj, string[] texts)
        {
            PauseScreenData data = (PauseScreenData)dataObj;
            try
            {
                bool vote = VoteUi.Available;
                int at, added;
                List<string> all = Texts(texts, vote, out at, out added);
                List<UIButton> created = data.SetButtonTexts(all.ToArray());
                PauseDeck.AttachButton(data, created[at]);
                if (vote) VoteUi.AttachButton(data, created[at + 1]);
                if (FreeSkatePause.IsFreeSkate(texts))
                {
                    int exit = all.LastIndexOf("Exit");
                    FreeSkatePause.AttachButton(data, created[at + added - 1], exit >= 0 ? created[exit] : null);
                }
                try { HideButtons(data, all, created); } catch (Exception e) { Log.Exception("pause menu hidden buttons", e); }
                created.RemoveRange(at, added);
                try { PauseMapName.Attach(data); } catch (Exception e) { Log.Exception("pause menu map name", e); }
                return created;
            }
            catch (Exception e)
            {
                Log.Exception("pause menu buttons", e);
                return data.SetButtonTexts(texts);
            }
        }
    }

    /// <summary>A part of a menu faded out with a CanvasGroup of its own (and put back exactly as it was).</summary>
    public sealed class Faded
    {
        CanvasGroup _group;
        bool _added;
        float _alpha;
        bool _interactable, _blocks;
        public GameObject Target;

        public static Faded Out(GameObject go)
        {
            Faded f = new Faded { Target = go };
            f._group = go.GetComponent<CanvasGroup>();
            if (f._group == null) { f._group = go.AddComponent<CanvasGroup>(); f._added = true; }
            f._alpha = f._group.alpha; f._interactable = f._group.interactable; f._blocks = f._group.blocksRaycasts;
            f._group.alpha = 0f; f._group.interactable = false; f._group.blocksRaycasts = false;
            return f;
        }

        public bool Hidden { get { return _group != null && _group.alpha == 0f; } }

        public void Back()
        {
            if (_group == null) return;
            if (_added) { _group.alpha = 1f; _group.interactable = true; _group.blocksRaycasts = true; UnityEngine.Object.Destroy(_group); }
            else { _group.alpha = _alpha; _group.interactable = _interactable; _group.blocksRaycasts = _blocks; }
            _group = null;
        }
    }

    public static class PauseDeck
    {
        public const string ButtonText = "Customise Deck";
        /// <summary>How solid the screen's own background is over a match (the main menu's copy stays fully solid).</summary>
        public const float BackgroundAlpha = 0.5f;
        public const string ScreenPath = "Screens/CustomiseDeckScreen";
        public const string CopyName = "DSR_PauseCustomiseDeck";

        // the pause menu that is showing (PauseScreen.Show)
        static IPauseScreen _shownPause;
        static IMenuInputController _shownInput;
        static readonly Dictionary<int, UIButton> _buttons = new Dictionary<int, UIButton>();   // pause menu -> its button

        // the open screen
        static IPauseScreen _pause;
        static IMenuInputController _mi;
        static CustomiseDeckScreen _screen;
        static CustomiseDeckScreenData _data;
        static UIButton _button;
        static Action _cancel, _savedCancel;
        static readonly List<Faded> _hidden = new List<Faded>();
        static object _lock;                 // in the pause menu's _promiseLock while we are open: Start / Esc can't close it
        static bool _closing, _closeWhenShown, _forced, _unlockPending;
        static IPauseScreen _unlockPause;
        static string _deck, _truck, _wheel, _openDeck, _openTruck, _openWheel;
        static string _memDeck, _memTruck, _memWheel;   // what was picked this session (a self-test never writes the save)
        static int _unloadWanted;
        static float _unloadAt;

        public static bool IsOpen { get { return _screen != null; } }
        public static bool IsShowing { get { try { return _screen != null && _screen.IsShowing && !_closing; } catch { return false; } } }
        public static CustomiseDeckScreen Screen { get { return _screen; } }
        public static CustomiseDeckScreenData Data { get { return _data; } }
        public static IMenuInputController Input { get { return _mi; } }
        public static UIButton ButtonFor(PauseScreenData data) { UIButton b; return data != null && _buttons.TryGetValue(data.GetInstanceID(), out b) && b ? b : null; }
        public static string[] Loadout { get { return new[] { _deck, _truck, _wheel }; } }
        public static int Opened, Closed, Equipped, Published;
        public static string LastProblem;

        public static void AttachButton(PauseScreenData data, UIButton button)
        {
            if (data == null || button == null) return;
            foreach (int k in _buttons.Keys.ToList()) if (!_buttons[k]) _buttons.Remove(k);
            _buttons[data.GetInstanceID()] = button;
            button.GetComponent<Button>().onClick.AddListener(delegate { Open(data); });
        }

        /// <summary>PauseScreen.Show (prefix).</summary>
        public static void OnPauseShow(object screen, object menuInput)
        {
            _shownPause = screen as IPauseScreen;
            _shownInput = menuInput as IMenuInputController;
        }

        /// <summary>PauseScreen.Hide (prefix): the pause menu is going away (the match ended, or the game closed it).</summary>
        public static void OnPauseHide(object screen)
        {
            if (_screen == null || _closing && _pause == null) return;
            if (!ReferenceEquals(screen, _pause)) return;
            try { Close(true); } catch (Exception e) { Log.Exception("customise deck (pause closing)", e); }
        }

        // ---------------- open ----------------
        public static void Open(PauseScreenData data)
        {
            try
            {
                if (_screen != null) return;
                IPauseScreen pause = _shownPause;
                IMenuInputController mi = _shownInput;
                if (pause == null || mi == null || !pause.IsShowing || !pause.CanClose || !ReferenceEquals(pause.PauseScreenData, data)) return;
                CustomiseDeckScreenData prefab = Resources.Load<CustomiseDeckScreenData>(ScreenPath);
                if (prefab == null) { LastProblem = "the game's Customise Deck screen wasn't found"; Log.Info("Customise Deck: " + LastProblem); return; }

                SaveData.PlayerData pd = SaveData.PlayerData.Load();
                _openDeck = _deck = _memDeck ?? pd.CurrentDeck;
                _openTruck = _truck = _memTruck ?? pd.CurrentTruck;
                _openWheel = _wheel = _memWheel ?? pd.CurrentWheel;

                _pause = pause; _mi = mi; _button = ButtonFor(data);
                _lock = new object();
                R.Set(pause, "_promiseLock", _lock);
                _closing = false; _closeWhenShown = false; _forced = false; _unlockPending = false;

                _data = UI.CanvasExtensions.Instantiate<CustomiseDeckScreenData>(prefab);
                _data.name = CopyName;
                _data.transform.SetAsLastSibling();
                SeeThrough(_data);
                _screen = new CustomiseDeckScreen(_data, Tab.Decks, LocalBackend.BuildCatalog(), _deck, _truck, _wheel, mi);
                _screen.OnEntryClick = (Action<CustomisationDataDefinition, bool>)Delegate.Combine(_screen.OnEntryClick, new Action<CustomisationDataDefinition, bool>(OnEntryClick));

                // the pause menu (its buttons, the music player, the controls picture) steps aside so the match shows through
                // (faded out, not switched off: a button switched off mid-press loses its text for good - 1.9.21 fix)
                _hidden.Clear();
                foreach (Transform ch in data.transform)
                    if (ch.gameObject.activeSelf) _hidden.Add(Faded.Out(ch.gameObject));
                Selectable cur = mi.CurrentSelectable;
                if (cur) cur.OnDeselect(new BaseEventData(EventSystem.current));
                _savedCancel = mi.OnCancel;
                _cancel = OnCancel;
                mi.OnCancel = _cancel;
                _screen.Show(mi);
                Opened++;
                Log.Info("Customise Deck opened from the pause menu (" + _deck + " / " + _truck + " / " + _wheel + ")");
            }
            catch (Exception e)
            {
                LastProblem = e.Message;
                Log.Exception("open Customise Deck from the pause menu", e);
                Abandon();
            }
        }

        /// <summary>Only this copy's background (white plus the blue vignette) is made see-through.</summary>
        static void SeeThrough(CustomiseDeckScreenData data)
        {
            Transform bg = data.transform.Find("BackgroundAssets");
            if (bg == null) { Log.Info("Customise Deck: no BackgroundAssets in the screen; its background stays solid"); return; }
            CanvasGroup g = bg.GetComponent<CanvasGroup>();
            if (g == null) g = bg.gameObject.AddComponent<CanvasGroup>();
            g.alpha = BackgroundAlpha;
        }

        /// <summary>How see-through a copy's background is (1 = solid).</summary>
        public static float BackgroundOpacity(CustomiseDeckScreenData data)
        {
            if (data == null) return -1f;
            Transform bg = data.transform.Find("BackgroundAssets");
            if (bg == null) return -1f;
            CanvasGroup g = bg.GetComponent<CanvasGroup>();
            return g != null ? g.alpha : 1f;
        }

        // ---------------- equipping ----------------
        static void OnEntryClick(CustomisationDataDefinition d, bool canEquip)
        {
            try
            {
                if (!canEquip || d == null || _closing) return;
                switch (d.Tab)
                {
                    case Tab.Decks: _deck = d.ItemName; break;
                    case Tab.Trucks: _truck = d.ItemName; break;
                    case Tab.Wheel: _wheel = d.ItemName; break;
                    default: return;
                }
                Equipped++;
                Apply(_deck, _truck, _wheel);
            }
            catch (Exception e) { Log.Exception("customise deck: equip", e); }
        }

        /// <summary>On your skater now, and to everyone in the match.</summary>
        public static void Apply(string deck, string truck, string wheel)
        {
            _memDeck = deck; _memTruck = truck; _memWheel = wheel;
            int n = BoardSync.OnMine(deck, truck, wheel);
            try
            {
                PhotonPlayer me = PhotonNetwork.player;
                if (me != null)
                {
                    var props = new ExitGames.Client.Photon.Hashtable();
                    props["playerDeckName"] = deck ?? "";
                    props["playerTruckName"] = truck ?? "";
                    props["playerWheelName"] = wheel ?? "";
                    me.SetCustomProperties(props);
                    Published++;
                }
            }
            catch (Exception e) { Log.Exception("customise deck: tell the match", e); }
            Log.Info("Board changed mid-match: " + deck + " / " + truck + " / " + wheel + " (" + n + " skater" + (n == 1 ? "" : "s") + " of yours)");
        }

        static void Save()
        {
            if (_deck == _openDeck && _truck == _openTruck && _wheel == _openWheel) return;
            if (TestDriver.Active) { Log.Info("Customise Deck: self-test, so the save file is left as it was"); return; }
            try
            {
                SaveData.PlayerData pd = SaveData.PlayerData.Load();
                pd.CurrentDeck = _deck; pd.CurrentTruck = _truck; pd.CurrentWheel = _wheel;
                SaveData.PlayerData.Save(pd);
                PlayerPrefs.Save();
                _memDeck = _memTruck = _memWheel = null;   // the save has it now
            }
            catch (Exception e) { Log.Exception("customise deck: save", e); }
        }

        // ---------------- close ----------------
        static void OnCancel() { Close(false); }

        /// <summary>Back / Esc / B, or (forced) the pause menu itself is closing.</summary>
        public static void Close(bool forced)
        {
            if (_screen == null) return;
            if (forced)
            {
                // the pause menu goes away now: give it back everything at once (its Hide takes Resume off Cancel itself)
                _forced = true;
                RestorePause(true);
                if (_pause != null && ReferenceEquals(SafeLock(_pause), _lock)) R.Set(_pause, "_promiseLock", null);
                _pause = null;
                _unlockPending = false;
            }
            if (_closing) return;
            if (!_screen.IsShowing) { _closeWhenShown = true; return; }   // still sliding in: close when it's in
            _closing = true;
            try { _screen.OnEntryClick = (Action<CustomisationDataDefinition, bool>)Delegate.Remove(_screen.OnEntryClick, new Action<CustomisationDataDefinition, bool>(OnEntryClick)); } catch { }
            Save();
            CustomiseDeckScreen screen = _screen;
            try
            {
                screen.Dispose(_mi).Then(delegate { Closed2(); });
            }
            catch (Exception e) { Log.Exception("customise deck: close", e); Closed2(); }
        }

        /// <summary>The screen has slid out and is gone.</summary>
        static void Closed2()
        {
            if (_screen == null) return;
            _screen = null; _data = null;
            Closed++;
            if (!_forced && _pause != null)
            {
                RestorePause(false);
                _unlockPending = true; _unlockPause = _pause;   // the lock comes off once Start / Esc / B are let go
            }
            _pause = null;
            try { Resources.UnloadUnusedAssets(); } catch { }
            _unloadWanted = 0;
            Log.Info("Customise Deck closed (" + _deck + " / " + _truck + " / " + _wheel + ")");
        }

        /// <summary>The pause menu's own parts back, Cancel back to Resume, and the Customise Deck button selected.</summary>
        static void RestorePause(bool forced)
        {
            foreach (Faded f in _hidden) f.Back();
            _hidden.Clear();
            if (_mi != null)
            {
                if (ReferenceEquals(_mi.OnCancel, _cancel) || _mi.OnCancel == null || forced) _mi.OnCancel = _savedCancel;
                else _mi.OnCancel = (Action)Delegate.Remove(_mi.OnCancel, _cancel);
                if (!forced && _button) _mi.CurrentSelectable = _button.GetComponent<Selectable>();
            }
            _savedCancel = null;
        }

        static bool PauseAlive(IPauseScreen p) { try { PauseScreenData d = p.PauseScreenData; return d != null && d.gameObject.activeInHierarchy; } catch { return false; } }

        static object SafeLock(IPauseScreen p) { try { return R.Get<object>(p, "_promiseLock"); } catch { return null; } }

        /// <summary>Something went wrong (or the scene went away under us): leave nothing of ours behind.</summary>
        static void Abandon()
        {
            try
            {
                if (_mi != null && _screen != null)
                {
                    foreach (string name in new[] { "SwitchToNextTab", "SwitchToPreviousTab" })
                    {
                        System.Reflection.MethodInfo m = typeof(CustomiseDeckScreen).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (m == null) continue;
                        Action a = (Action)Delegate.CreateDelegate(typeof(Action), _screen, m, false);
                        if (a == null) continue;
                        if (name == "SwitchToNextTab") _mi.NextTab = (Action)Delegate.Remove(_mi.NextTab, a);
                        else _mi.PreviousTab = (Action)Delegate.Remove(_mi.PreviousTab, a);
                    }
                }
            }
            catch (Exception e) { Log.Exception("customise deck: tabs", e); }
            try
            {
                foreach (Faded f in _hidden) f.Back();
                _hidden.Clear();
                if (_mi != null && _cancel != null) _mi.OnCancel = (Action)Delegate.Remove(_mi.OnCancel, _cancel);
                if (_mi != null && _savedCancel != null && _mi.OnCancel == null && _pause != null && _pause.IsShowing) _mi.OnCancel = _savedCancel;
                if (_pause != null && ReferenceEquals(SafeLock(_pause), _lock)) R.Set(_pause, "_promiseLock", null);
                if (_data) UnityEngine.Object.Destroy(_data.gameObject);
            }
            catch (Exception e) { Log.Exception("customise deck: tidy up", e); }
            _screen = null; _data = null; _pause = null; _savedCancel = null;
            _closing = false; _closeWhenShown = false; _unlockPending = false;
        }

        // ---------------- every frame ----------------
        public static void Tick()
        {
            BoardSync.Tick();
            if (_unlockPending) Unlock();
            if (_screen == null) return;
            if (ReferenceEquals(_data, null) || !_data)
            {
                if (!_closing) { Save(); Log.Info("Customise Deck: the screen went away with the match"); }
                Abandon();
                return;
            }
            if (_closeWhenShown && !_closing && _screen.IsShowing) { _closeWhenShown = false; Close(false); return; }
            if (!_closing && !_forced && _pause != null && (!PauseAlive(_pause) || !_pause.IsShowing)) { Close(true); return; }
            if (_closing || !_screen.IsShowing || _mi == null) return;
            try
            {
                if ((int)_mi.LastInputType != 3) _screen.ScrollScrollRectToSelected(_mi.CurrentSelectable);   // 3 = mouse
            }
            catch { }
            if (_unloadWanted > 0 && (Time.unscaledTime - _unloadAt > 0.6f || _unloadWanted >= 6))
            {
                _unloadWanted = 0;
                Resources.UnloadUnusedAssets();
            }
        }

        static void Unlock()
        {
            IPauseScreen p = _unlockPause;
            if (p == null) { _unlockPending = false; return; }
            try
            {
                MainMenuInputBindings.MainMenuInputActionSet m = _mi != null ? _mi.MenuInput : null;
                if (m != null && new[] { m.Start, m.Escape, m.Cancel, m.B, m.Back }.Any(a => a != null && (a.IsPressed || a.WasReleased))) return;
                if (ReferenceEquals(SafeLock(p), _lock)) R.Set(p, "_promiseLock", null);
            }
            catch (Exception e) { Log.Exception("customise deck: unlock", e); }
            _unlockPending = false; _unlockPause = null;
        }

        /// <summary>SkateboardCustomisationNodes clears out unused assets after every board it shows. In the middle of a
        /// match that is a hitch for every item you scroll past, so while this screen is open it is done once you stop.</summary>
        public static AsyncOperation BoardUnload()
        {
            if (_screen != null && !_closing)
            {
                _unloadWanted++;
                _unloadAt = Time.unscaledTime;
                return null;
            }
            return Resources.UnloadUnusedAssets();
        }
    }

    /// <summary>A board changed in the middle of a match shows on that player's skater on every screen.</summary>
    public static class BoardSync
    {
        static float _next;
        public static int Changed;          // skaters given a new board (other players')
        public static string LastChange;

        static string Prop(PhotonPlayer p, string key)
        {
            object v;
            return p != null && p.customProperties != null && p.customProperties.TryGetValue(key, out v) ? v as string : null;
        }

        /// <summary>Your own skater(s): online by your player id; in Free Skate the only one there is.</summary>
        public static int OnMine(string deck, string truck, string wheel)
        {
            int n = 0;
            string me = PhotonNetwork.player != null ? PhotonNetwork.player.userId : null;
            foreach (PlayerDefinition pd in UnityEngine.Object.FindObjectsOfType<PlayerDefinition>())
            {
                if (pd == null) continue;
                bool mine = pd.IsOnlineGame ? (!Util.Blank(me) && pd.Owner == me) : true;
                if (!mine) continue;
                Bring(pd, deck, truck, wheel);
                n++;
            }
            return n;
        }

        /// <summary>Twice a second in a match: anyone whose board (as they told the match) isn't the one on their skater here.</summary>
        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            if (!PhotonNetwork.inRoom) return;
            PhotonPlayer[] players = PhotonNetwork.playerList;
            if (players == null || players.Length == 0) return;
            PlayerDefinition[] skaters = UnityEngine.Object.FindObjectsOfType<PlayerDefinition>();
            foreach (PlayerDefinition pd in skaters)
            {
                if (pd == null || !pd.IsOnlineGame || Util.Blank(pd.Owner)) continue;
                PhotonPlayer p = null;
                foreach (PhotonPlayer q in players) if (q != null && q.userId == pd.Owner) { p = q; break; }
                if (p == null) continue;   // a bot or a split-screen player: the host's match chose their boards
                if (Bring(pd, Prop(p, "playerDeckName"), Prop(p, "playerTruckName"), Prop(p, "playerWheelName")))
                {
                    Changed++;
                    LastChange = p.name + ": " + R.Get<string>(pd, "Decks") + " / " + R.Get<string>(pd, "Trucks") + " / " + R.Get<string>(pd, "Wheels");
                    Log.Info("Board changed mid-match: " + LastChange);
                }
            }
        }

        /// <summary>Puts a board on a skater if it isn't already on it. Returns true if anything changed.</summary>
        public static bool Bring(PlayerDefinition pd, string deck, string truck, string wheel)
        {
            Player sk = pd.GetComponent<Player>();
            if (sk == null || sk.CustomisationNodes == null) return false;
            bool changed = false;
            if (!Util.Blank(deck) && deck != R.Get<string>(pd, "Decks")) { R.Set(pd, "Decks", deck); sk.CustomisationNodes.SetDeckMaterial(deck); changed = true; }
            if (!Util.Blank(truck) && truck != R.Get<string>(pd, "Trucks")) { R.Set(pd, "Trucks", truck); sk.CustomisationNodes.SetTrucksMaterials(truck); changed = true; }
            if (!Util.Blank(wheel) && wheel != R.Get<string>(pd, "Wheels")) { R.Set(pd, "Wheels", wheel); sk.CustomisationNodes.SetWheelMaterial(wheel); changed = true; }
            return changed;
        }
    }
}
