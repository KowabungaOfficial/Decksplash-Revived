// Decksplash Revived 1.9.18 - self-test checks: every player's name, board and profile picture reach everyone.
// Each test copy has a picture of its own (left half its colour, right half white; see Avatars.TestColor), so a copy
// can tell that the picture it shows is the other copy's and the right way round.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Game.Multiplayer.Player;

namespace DeckSplashRevival
{
    public static partial class TestDriver
    {
        static bool _lobbyShareChecked, _matchShareChecked;
        static string _dueShot;
        static float _dueAt;
        static int _preMatchShots;

        /// <summary>The pre-match screen was just made: take a picture of it once it has come in.</summary>
        public static void PreMatchShown()
        {
            if (!Active || _done) return;
            _dueShot = "pre-match " + (++_preMatchShots) + " - " + _role;
            _dueAt = Time.unscaledTime + 2.5f;
        }

        static void TakeDueShot()
        {
            if (_dueShot == null || Time.unscaledTime < _dueAt) return;
            Shot(_dueShot);
            Say("saved a picture of the pre-match screen: " + _dueShot + ".png");
            _dueShot = null;
        }

        static string Prop(PhotonPlayer p, string key)
        {
            object v = p != null && p.customProperties != null ? p.customProperties[key] : null;
            return v as string;
        }

        static Color Average(Texture2D t, float x0, float x1, float y0, float y1)
        {
            Color sum = Color.clear;
            int n = 0;
            for (float y = y0; y <= y1; y += 0.05f)
                for (float x = x0; x <= x1; x += 0.05f) { sum += t.GetPixelBilinear(x, y); n++; }
            return n > 0 ? sum / n : Color.clear;
        }

        static bool Close(Color a, Color b) { return Mathf.Abs(a.r - b.r) < 0.12f && Mathf.Abs(a.g - b.g) < 0.12f && Mathf.Abs(a.b - b.b) < 0.12f; }
        static string Rgb(Color c) { return "(" + c.r.ToString("0.00") + ", " + c.g.ToString("0.00") + ", " + c.b.ToString("0.00") + ")"; }

        /// <summary>The picture is the test picture of that copy: its colour on the left, white on the right.</summary>
        static bool LooksLike(Texture2D t, string role, out string seen)
        {
            seen = "?";
            if (t == null) return false;
            try
            {
                Color l = Average(t, 0.1f, 0.4f, 0.3f, 0.7f), r = Average(t, 0.6f, 0.9f, 0.3f, 0.7f);
                seen = "left " + Rgb(l) + ", right " + Rgb(r);
                return Close(l, Avatars.TestColor(role)) && Close(r, Color.white);
            }
            catch (Exception e) { seen = e.Message; return false; }
        }

        /// <summary>In the lobby: each other player's name, board and picture have arrived here.</summary>
        static void CheckOthersShared()
        {
            if (_lobbyShareChecked) return;
            _lobbyShareChecked = true;
            foreach (PhotonPlayer o in PhotonNetwork.otherPlayers)
            {
                string role = ProfilePictures.TestRoleOf(o.userId);
                Check(!Util.Blank(o.name) && (role == null || o.name == "Test " + role), "the other player's name arrived: '" + o.name + "'");
                string deck = Prop(o, "playerDeckName"), truck = Prop(o, "playerTruckName"), wheel = Prop(o, "playerWheelName");
                Check(!Util.Blank(deck) && !Util.Blank(truck) && !Util.Blank(wheel), o.name + "'s board arrived: " + deck + " / " + truck + " / " + wheel);
                byte[] b = o.customProperties != null ? o.customProperties[ProfilePictures.Key] as byte[] : null;
                Texture2D t = ProfilePictures.For(o.userId);
                string seen;
                bool like = LooksLike(t, role, out seen);
                Check(b != null && b.Length > 0 && t != null && t.width == ProfilePictures.SendSize && t.height == ProfilePictures.SendSize && like,
                      o.name + "'s profile picture arrived: " + (b == null ? "none" : b.Length + " bytes") + (t != null ? ", " + t.width + "x" + t.height + ", " + seen : ""));
            }
        }

        static string TagName(UI.PlayerIndicator ind)
        {
            Text t = R.Get<Text>(ind, "_name");
            return t != null ? t.text : null;
        }

        static PictureView TagPicture(UI.PlayerIndicator ind)
        {
            Text t = R.Get<Text>(ind, "_name");
            Transform p = t != null ? t.transform.Find(ProfilePictures.ObjName) : null;
            return p != null ? p.GetComponent<PictureView>() : null;
        }

        /// <summary>In the match: the pre-match screen, the skaters and the name tags show everyone's name, board and picture.</summary>
        static void CheckMatchShowsEveryone()
        {
            if (_matchShareChecked) return;
            _matchShareChecked = true;
            Shot("name tags - " + _role);
            List<ProfilePictures.ShownEntry> pre;
            ProfilePictures.Shown.TryGetValue("pre-match", out pre);
            Check(pre != null && pre.Count > 0, "the pre-match screen listed " + (pre != null ? pre.Count : 0) + " player(s): "
                  + (pre != null ? string.Join(", ", pre.Select(e => e.Name + (e.Picture ? " (picture)" : "")).ToArray()) : "-"));
            PlayerDefinition[] skaters = UnityEngine.Object.FindObjectsOfType<PlayerDefinition>();
            UI.PlayerIndicator[] tags = UnityEngine.Object.FindObjectsOfType<UI.PlayerIndicator>();   // shown ones only
            foreach (PhotonPlayer p in PhotonNetwork.playerList)
            {
                string deck = Prop(p, "playerDeckName"), truck = Prop(p, "playerTruckName"), wheel = Prop(p, "playerWheelName");
                ProfilePictures.ShownEntry e = pre != null ? pre.FirstOrDefault(x => x.UserId == p.userId) : null;
                Check(e != null && e.Name == p.name && e.Deck == deck && e.Picture,
                      "pre-match screen: " + p.name + (e == null ? " missing" : " with board " + e.Deck + (e.Picture ? " and their picture" : ", NO picture")));
                PlayerDefinition pd = skaters.FirstOrDefault(d => d != null && d.Owner == p.userId);
                string pdDeck = pd != null ? R.Get<string>(pd, "Decks") : null, pdTruck = pd != null ? R.Get<string>(pd, "Trucks") : null, pdWheel = pd != null ? R.Get<string>(pd, "Wheels") : null;
                Check(pd != null && pd.Name == p.name && pdDeck == deck && pdTruck == truck && pdWheel == wheel,
                      p.name + "'s skater carries their name and board" + (pd != null ? " (" + pd.Name + ": " + pdDeck + " / " + pdTruck + " / " + pdWheel + ")" : " (no skater)"));
                if (p.isLocal)
                {
                    Check(!tags.Any(t => TagName(t) == (p.name ?? "").ToUpper()), "no name tag over your own skater on your screen");
                    continue;
                }
                UI.PlayerIndicator tag = tags.FirstOrDefault(t => TagName(t) == (p.name ?? "").ToUpper());
                PictureView pic = tag != null ? TagPicture(tag) : null;
                Check(tag != null, "the name tag over " + p.name + "'s skater is shown");
                Check(pic != null && pic.gameObject.activeInHierarchy && pic.Shown != null && ReferenceEquals(pic.Shown, ProfilePictures.For(p.userId)),
                      "...with their profile picture beside it");
            }
            List<BotInfo> bots = BotRegistry.Current;
            if (bots != null && bots.Count > 0)
            {
                List<string> missing = bots.Where(b => !tags.Any(t => TagName(t) == (b.Name ?? "").ToUpper())).Select(b => b.Name).ToList();
                Check(missing.Count == 0, "the bots' names show over their skaters (" + bots.Count + " bot(s)" + (missing.Count > 0 ? "; missing: " + string.Join(", ", missing.ToArray()) : "") + ")");
            }
        }

        /// <summary>Split-screen: every player's screen shows name tags over the other players (not their own), and
        /// Player 1's profile picture beside Player 1's tag.</summary>
        static void CheckSplitTags(int n, UI.Player.HUD p1Hud)
        {
            List<KeyValuePair<int, Component>> huds = new List<KeyValuePair<int, Component>>();
            if (p1Hud != null) huds.Add(new KeyValuePair<int, Component>(0, p1Hud));
            foreach (SplitScreen.Rig r in SplitScreen.Rigs) if (r.Hud != null) huds.Add(new KeyValuePair<int, Component>(r.Seat, r.Hud));
            bool p1Picture = Avatars.Current != null;
            foreach (KeyValuePair<int, Component> h in huds)
            {
                UI.PlayerIndicator[] tags = h.Value.GetComponentsInChildren<UI.PlayerIndicator>(false);
                List<string> names = tags.Select(TagName).ToList();
                string own = SplitScreen.NameOf(h.Key).ToUpper();
                List<string> want = Enumerable.Range(0, n).Where(s => s != h.Key).Select(s => SplitScreen.NameOf(s).ToUpper()).ToList();
                Check(want.All(names.Contains) && !names.Contains(own),
                      "Player " + (h.Key + 1) + "'s screen shows name tags over the other players: " + string.Join(", ", names.ToArray()));
                if (h.Key != 0 && p1Picture)
                {
                    UI.PlayerIndicator t1 = tags.FirstOrDefault(t => TagName(t) == SplitScreen.NameOf(0).ToUpper());
                    PictureView pic = t1 != null ? TagPicture(t1) : null;
                    Check(pic != null && pic.gameObject.activeInHierarchy && ReferenceEquals(pic.Shown, Avatars.Current),
                          "...with Player 1's profile picture beside Player 1's name");
                }
            }
            List<ProfilePictures.ShownEntry> pre;
            if (ProfilePictures.Shown.TryGetValue("pre-match", out pre))
            {
                ProfilePictures.ShownEntry e = pre.FirstOrDefault(x => ProfilePictures.IsMe(x.UserId));
                Check(e != null && e.Picture == p1Picture, "the pre-match screen showed Player 1" + (p1Picture ? " with their profile picture" : "") + " (" + pre.Count + " player(s) listed)");
            }
            else Say("(this match had no pre-match screen)");
        }
    }
}
