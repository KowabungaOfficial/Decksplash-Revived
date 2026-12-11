// Decksplash Revived 1.9.5/1.9.6 - fixes for game code that breaks in online play (found by "Test Online Play.bat"):
//  * leaving a match after losing the connection (voted out, host gone): the game's InGameState.OnExitState stopped
//    the sound of every skater, and a skater the disconnect had already removed threw an exception there. The switch
//    to the next screen was abandoned, so the game stayed on a dead match and never got back to the main menu.
//  * the minimap has one dot per player in a fixed list made for the original match size: with more players
//    (8 by default, up to 12) it threw every frame, and after a player left it threw on the removed skater.
//  * a state machine disposed before its first update (nothing running yet) threw, which skipped the rest of the
//    clean-up after it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Bossa.Decksplash.Game.Logic;
using Game.Multiplayer.Player;

namespace DeckSplashRevival
{
    public static class Robust
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Step(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { try { Log.Exception("leaving the match: " + what, e); } catch { } }   // nothing may stop the way back to the menu
        }

        /// <summary>InGameState.OnExitState, the same steps, each one safe on its own (PrefixSkip: always true).</summary>
        public static bool InGameExit(object state)
        {
            Step("mod clean-up", () => Hooks.OnInGameExit(state));
            Step("stopping skaters", () =>
            {
                foreach (PlayerDefinition d in UnityEngine.Object.FindObjectsOfType<PlayerDefinition>())
                {
                    if (d == null) continue;
                    try { d.ForceStop(); } catch (Exception e) { try { Log.Exception("leaving the match: stopping a skater", e); } catch { } }
                }
            });
            Bossa.Skateyboard.Player[] players = null;
            Step("players", () => players = R.Get<Bossa.Skateyboard.Player[]>(state, "_players"));
            if (players != null)
                foreach (Bossa.Skateyboard.Player p in players)
                {
                    Bossa.Skateyboard.Player skater = p;
                    Step("a skater", () => StopSkater(skater));
                }
            Step("match states", () => { object sm = R.Get<object>(state, "_internalStateMachine"); if (sm != null) R.Call(sm, "Dispose"); });
            Step("mode screen", () =>
            {
                object screen = R.Get<object>(state, "_modeScreen");
                if (screen != null) R.Call(screen, "Dispose", R.Get<object>(state, "_menuInputController"));
            });
            Step("HUD", () => { object hud = R.Get<object>(state, "_inGameHud"); if (hud != null) R.Call(hud, "Dispose"); });
            return true;
        }

        /// <summary>A skater's sounds and shockwave off (what the game did for each one), unless it's gone already.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void StopSkater(Bossa.Skateyboard.Player p)
        {
            if (p == null) return;   // removed already (Unity's null check covers destroyed objects)
            Bossa.Skateyboard.PlayerSFX sfx = p.SFX;
            if (sfx != null)
            {
                try { sfx.StopAllSfx(); } catch (Exception e) { try { Log.Warn("leaving the match: a skater's sounds: " + e.Message); } catch { } }
                sfx.enabled = false;
            }
            if (p.ShockwaveController != null) p.ShockwaveController.enabled = false;
        }

        /// <summary>StateMachine.Dispose with nothing running yet: nothing to do (PrefixSkip).</summary>
        public static bool SkipEmptyDispose(object machine)
        {
            try { return R.Get<object>(machine, "<CurrentState>k__BackingField") == null; }
            catch { return false; }
        }

        // ---------------- after an online match ----------------
        static string _lastMatchId;

        /// <summary>PhotonRoomCustomPropertiesExtensions.GetMatchId: the game threw when the room was already gone (a player
        /// removed mid-match), which stopped the results screen from opening. Now: the last match's id.</summary>
        public static string MatchId()
        {
            try
            {
                if (PhotonNetwork.inRoom && PhotonNetwork.room != null)
                {
                    ExitGames.Client.Photon.Hashtable props = PhotonNetwork.room.customProperties;
                    if (props != null && props.ContainsKey("matchId"))
                    {
                        string id = props["matchId"] as string;
                        if (!string.IsNullOrEmpty(id)) { _lastMatchId = id; return id; }
                    }
                }
            }
            catch { }
            return _lastMatchId ?? "dsr-no-match";
        }

        /// <summary>UserInfoLoader.GetUserInfo: the game kept the player's name and id in PlayerPrefs, which every copy of the
        /// game on one PC shares, so a second copy (the online self-test) changed the first one's id under it and its main
        /// menu couldn't find its own player after a match. The mod's identity of this copy is the answer.</summary>
        public static Bossa.Skateyboard.Data.UserInfo UserInfo()
        {
            return new Bossa.Skateyboard.Data.UserInfo { Name = Identity.Name, ID = Identity.Id };
        }

        /// <summary>MainMenuContainerState's start-up promise failed. The game sent that to its "unrecoverable error" screen
        /// (it was meant for a failed version check with Bossa's servers, which the mod always passes); the steps that can
        /// fail there only set player card details. Log it and keep the menu.</summary>
        public static void MenuStartFailed(object container, Exception e)
        {
            try { Log.Warn("A main menu start-up step failed; the menu carries on: " + e); } catch { }
        }

        // ---------------- the minimap ----------------
        static FieldInfo _fBoards, _fArrows, _fScaler, _fOffset, _fRot, _fTeams, _fMe;
        static bool _mapWarned;

        static FieldInfo F(Type t, string n) { return t.GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); }

        /// <summary>MiniMapController.Update: one dot per player, more dots when there are more players than the HUD
        /// has, and players who left are hidden instead of breaking the update (PrefixSkip: always true).</summary>
        public static bool MiniMapUpdate(object self)
        {
            try
            {
                Type t = self.GetType();
                if (_fBoards == null)
                {
                    _fBoards = F(t, "_miniBoards"); _fArrows = F(t, "_miniArrows"); _fScaler = F(t, "_positionScaler");
                    _fOffset = F(t, "_positionOffset"); _fRot = F(t, "_rotationOffset"); _fTeams = F(t, "_teams"); _fMe = F(t, "_myDefinition");
                }
                IEnumerable<IGrouping<Team, PlayerDefinition>> teams = _fTeams.GetValue(self) as IEnumerable<IGrouping<Team, PlayerDefinition>>;
                RectTransform[] boards = _fBoards.GetValue(self) as RectTransform[];
                Image[] arrows = _fArrows.GetValue(self) as Image[];
                if (teams == null || boards == null || arrows == null || boards.Length == 0 || arrows.Length == 0) return true;
                List<KeyValuePair<Team, PlayerDefinition>> all = new List<KeyValuePair<Team, PlayerDefinition>>();
                foreach (IGrouping<Team, PlayerDefinition> g in teams) foreach (PlayerDefinition d in g) all.Add(new KeyValuePair<Team, PlayerDefinition>(g.Key, d));
                if (boards.Length < all.Count || arrows.Length < all.Count) Grow(self, ref boards, ref arrows, all.Count);
                float scaler = (float)_fScaler.GetValue(self);
                Vector2 offset = (Vector2)_fOffset.GetValue(self);
                float rot = (float)_fRot.GetValue(self);
                PlayerDefinition me = _fMe.GetValue(self) as PlayerDefinition;
                int n = Math.Min(all.Count, Math.Min(boards.Length, arrows.Length));
                for (int i = 0; i < n; i++)
                {
                    RectTransform b = boards[i];
                    Image a = arrows[i];
                    PlayerDefinition d = all[i].Value;
                    if (b == null) continue;
                    if (d == null) { if (b.gameObject.activeSelf) b.gameObject.SetActive(false); continue; }   // left the match
                    if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
                    Transform tr = d.transform;
                    Vector3 p = tr.position;
                    b.localPosition = (Vector3)(new Vector2(p.x, p.z) * scaler + offset) - Vector3.forward;
                    b.localEulerAngles = new Vector3(0f, 0f, -tr.eulerAngles.y + rot);
                    Bossa.Skateyboard.Player pl = d.GetComponent<Bossa.Skateyboard.Player>();
                    if (pl != null && pl.MovementController != null && pl.MovementController.ThrustInverted) b.Rotate(Vector3.forward, 180f);
                    if (a != null)
                    {
                        Color c = d == me ? Color.white : global::Game.Extensions.TeamExtensions.ColorFromTeam(all[i].Key);
                        c.a = 1f;
                        a.color = c;
                    }
                }
            }
            catch (Exception e)
            {
                if (!_mapWarned) { _mapWarned = true; Log.Exception("minimap", e); }   // once, not every frame
            }
            return true;
        }

        static FieldInfo _fIndicators;
        static bool _indicatorsWarned;

        /// <summary>
        /// PlayerIndicatorHUDWidget.UpdatePlayerIndicators (the names over other skaters' heads) never forgets a player:
        /// once a skater object is gone (seen when this player is removed from a match, in the frame before the match
        /// screen closes) the game's update threw NullReferenceException. Indicators of skaters that no longer exist are
        /// removed first; then the game's own update runs (PrefixSkip: always false).
        /// </summary>
        public static bool PruneIndicators(object widget)
        {
            try
            {
                if (_fIndicators == null) _fIndicators = F(widget.GetType(), "_playerIndicatorEntries");
                System.Collections.IDictionary entries = _fIndicators.GetValue(widget) as System.Collections.IDictionary;
                if (entries == null || entries.Count == 0) return false;
                List<object> gone = null;
                foreach (System.Collections.DictionaryEntry e in entries)
                    if (Gone(e.Key)) (gone ?? (gone = new List<object>())).Add(e.Key);
                if (gone == null) return false;
                foreach (object key in gone)
                {
                    Component indicator = entries[key] as Component;
                    entries.Remove(key);
                    if (!Gone(indicator)) DestroyObjectOf(indicator);
                }
            }
            catch (Exception e)
            {
                if (!_indicatorsWarned) { _indicatorsWarned = true; Log.Exception("player indicators", e); }
            }
            return false;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void DestroyObjectOf(Component c) { UnityEngine.Object.Destroy(c.gameObject); }

        /// <summary>
        /// CommonScreenElements.SetPartyButtons (postfix): the game's INVITE and LEAVE buttons were for Steam parties, which
        /// don't exist any more (invites do nothing, there's no party to leave). They are hidden; online play has its
        /// own invite codes and Leave in the match menus.
        /// </summary>
        public static void HidePartyButtons(object elements)
        {
            try
            {
                object data = R.Get<object>(elements, "Data");
                if (data == null) return;
                foreach (string f in new[] { "InviteButton", "LeaveButton" })
                {
                    Component b = R.Get<object>(data, f) as Component;
                    if (!Gone(b)) Hide(b);
                }
            }
            catch (Exception e) { if (!_partyWarned) { _partyWarned = true; Log.Exception("party buttons", e); } }
        }
        static bool _partyWarned;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Hide(Component c) { c.gameObject.SetActive(false); }

        /// <summary>No object, or a Unity object that has been destroyed.</summary>
        public static bool Gone(object o)
        {
            if (ReferenceEquals(o, null)) return true;
            UnityEngine.Object u = o as UnityEngine.Object;
            return !ReferenceEquals(u, null) && DestroyedCheck(u);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool DestroyedCheck(UnityEngine.Object u) { return u == null; }

        /// <summary>More dots: copies of the last one (its arrow comes along if it's part of the dot).</summary>
        static void Grow(object self, ref RectTransform[] boards, ref Image[] arrows, int count)
        {
            int before = Math.Min(boards.Length, arrows.Length);
            RectTransform lastBoard = boards[boards.Length - 1];
            Image lastArrow = arrows[arrows.Length - 1];
            if (lastBoard == null || lastArrow == null) return;
            string arrowPath = lastArrow.transform.IsChildOf(lastBoard) ? PathBelow(lastBoard, lastArrow.transform) : null;
            List<RectTransform> nb = boards.ToList();
            List<Image> na = arrows.ToList();
            while (nb.Count < count || na.Count < count)
            {
                RectTransform b = UnityEngine.Object.Instantiate(lastBoard, lastBoard.parent, false);
                b.name = lastBoard.name + " (DSR " + nb.Count + ")";
                Image a = null;
                if (arrowPath != null)
                {
                    Transform at = arrowPath.Length == 0 ? b : b.Find(arrowPath);
                    if (at != null) a = at.GetComponent<Image>();
                }
                if (a == null)
                {
                    a = UnityEngine.Object.Instantiate(lastArrow, lastArrow.transform.parent, false);
                    a.name = lastArrow.name + " (DSR " + na.Count + ")";
                }
                if (nb.Count < count) nb.Add(b);
                if (na.Count < count) na.Add(a);
            }
            boards = nb.ToArray();
            arrows = na.ToArray();
            _fBoards.SetValue(self, boards);
            _fArrows.SetValue(self, arrows);
            Log.Info("Minimap: " + count + " players; the HUD had dots for " + before + ", " + (count - before) + " added");
        }

        static string PathBelow(Transform root, Transform t)
        {
            List<string> parts = new List<string>();
            for (Transform x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts.ToArray());
        }
    }
}
