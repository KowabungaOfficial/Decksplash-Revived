// Decksplash Revived 1.9.2 - the victory screen puts the winning team's top scorer in the middle.
// The winners stand in three slots, top to bottom Board1 / Board2 / Board3 (the screen's animation places them by
// name). The game fills the slots in list order, so the winners are sorted by score (most first) and the slot lists
// are put in the order middle, top, bottom: the best player lands in the middle, the next two above and below.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Data;

namespace DeckSplashRevival
{
    public static class Results
    {
        static object _tracker;
        static int _team = -1;

        /// <summary>PostMatchState.OnEnterState (before the result screens are made): remember the scores and our team.</summary>
        public static void BeforePostMatch(object state)
        {
            try
            {
                _tracker = R.Get<object>(state, "_statsTracker");
                _team = Convert.ToInt32(R.Get<object>(state, "_team"));
            }
            catch (Exception e) { Log.Exception("results: scores", e); _tracker = null; _team = -1; }
        }

        public static int Score(ExpectedPlayer p)
        {
            Bossa.Decksplash.Game.Stats.StatsTracker t = _tracker as Bossa.Decksplash.Game.Stats.StatsTracker;
            if (t == null || p == null) return 0;
            try { Bossa.Decksplash.Game.Stats.PlayerStats s = t.StatsForPlayer(p.PlayerId); return s != null ? s.ScoreLanded : 0; }
            catch { return 0; }
        }

        /// <summary>Most points first; equal scores keep their order (humans before bots).</summary>
        public static List<T> ByScore<T>(IEnumerable<T> players, Func<T, int> score)
        {
            return players.Select((p, i) => new { p, i, s = score(p) }).OrderByDescending(x => x.s).ThenBy(x => x.i).Select(x => x.p).ToList();
        }

        /// <summary>The order to fill slots named Board1..BoardN in: the middle one first, then outwards (upper first).
        /// Returns null if the names aren't BoardN.</summary>
        public static int[] MiddleFirst(IList<string> names)
        {
            int n = names.Count;
            int[] num = new int[n];
            for (int i = 0; i < n; i++)
            {
                string s = names[i] ?? "";
                int k;
                if (!s.StartsWith("Board", StringComparison.Ordinal) || !int.TryParse(s.Substring(5), out k)) return null;
                num[i] = k;
            }
            int[] byNumber = Enumerable.Range(0, n).OrderBy(i => num[i]).ToArray();   // top to bottom
            int mid = (n - 1) / 2;
            List<int> order = new List<int> { byNumber[mid] };
            for (int d = 1; order.Count < n; d++)
            {
                if (mid - d >= 0) order.Add(byNumber[mid - d]);
                if (mid + d < n) order.Add(byNumber[mid + d]);
            }
            return order.ToArray();
        }

        static string SlotName(Component c)
        {
            for (Transform t = c != null ? c.transform : null; t != null; t = t.parent)
                if (t.name.StartsWith("Board", StringComparison.Ordinal)) return t.name;
            return null;
        }

        static void Reorder<T>(List<T> slots) where T : Component
        {
            if (slots == null || slots.Count < 2) return;
            int[] order = MiddleFirst(slots.Select(SlotName).ToList());
            if (order == null) return;
            List<T> copy = order.Select(i => slots[i]).ToList();
            slots.Clear();
            slots.AddRange(copy);
        }

        /// <summary>The victory screen's player lists: the winning team by score, its slots middle first.</summary>
        public static IGrouping<int, ExpectedPlayer> Winners(IGrouping<int, ExpectedPlayer> g, object data)
        {
            UI.Screens.Multiplayer.VictoryScreenData v = data as UI.Screens.Multiplayer.VictoryScreenData;
            if (v == null || g == null || g.Key != _team || _tracker == null) return g;
            try
            {
                List<ExpectedPlayer> sorted = ByScore(g, Score);
                Reorder(v.Team1Boards);
                Reorder(v.Team1Names);
                if (sorted.Count > 0) Log.Info("Victory screen: " + sorted[0].Name + " (" + Score(sorted[0]) + " points) in the middle");
                return new TeamGroup(g.Key, sorted);
            }
            catch (Exception e) { Log.Exception("victory order", e); return g; }
        }
    }
}
