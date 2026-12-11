// Decksplash Revived 1.9.2 - one search for public matches: on your network (UDP broadcast, instant) and, unless the
// network setting is LAN, in the world match list (the P2P network, mod/Net/World.cs; takes a few seconds).
using System;
using System.Collections.Generic;
using System.Linq;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    /// <summary>A match to join: on this network (Lan) or anywhere (World).</summary>
    public sealed class MatchTarget
    {
        public LanMatch Lan;
        public WorldMatch World;
        public string Name { get { return Lan != null ? (string.IsNullOrEmpty(Lan.HostName) ? Lan.Address : Lan.HostName) : World.Name; } }
        public string Map { get { return Lan != null ? Lan.Map : World.Map; } }
        public int Players { get { return Lan != null ? Lan.Players : World.Players; } }
        public int Max { get { return Lan != null ? Lan.MaxPlayers : World.Max; } }
        public bool Open { get { return Lan != null ? Lan.Open : World.Open; } }
        public bool Full { get { return Max > 0 && Players >= Max; } }
        public bool Joinable { get { return Open && !Full; } }
        public string Where { get { return Lan != null ? "your network" : (World.Mode == "P2P" ? "P2P" : "Internet"); } }
    }

    public sealed class PublicSearch
    {
        public const int WorldSeconds = 40;       // give up on the world list after this
        readonly LanQuery _lan;
        readonly bool _world;
        readonly int _started = Environment.TickCount;

        PublicSearch(LanQuery lan, bool world) { _lan = lan; _world = world; }

        /// <param name="world">also search the world list (when the P2P network can be used)</param>
        public static PublicSearch Start(bool world)
        {
            LanQuery lan = LanQuery.Start(1200);
            bool w = world && WorldLink.Ensure() && DeckSplashRevival.Net.World.Search();
            return new PublicSearch(lan, w);
        }

        public bool UsesWorld { get { return _world; } }
        public int Seconds { get { return (Environment.TickCount - _started) / 1000; } }
        public bool LanDone { get { return _lan.Done; } }
        bool WorldDone { get { return !_world || DeckSplashRevival.Net.World.SearchDone || Seconds >= WorldSeconds || !DeckSplashRevival.Net.World.Running; } }
        public bool Done { get { return LanDone && WorldDone; } }

        /// <summary>Everything found so far: this network first, then the world list (without matches already listed).</summary>
        public List<MatchTarget> Results
        {
            get
            {
                List<MatchTarget> l = new List<MatchTarget>();
                List<LanMatch> lan = _lan.Result;
                if (lan != null) l.AddRange(lan.Select(m => new MatchTarget { Lan = m }));
                if (_world)
                    foreach (WorldMatch w in DeckSplashRevival.Net.World.Matches.OrderByDescending(x => x.Joinable).ThenByDescending(x => x.Players))
                        if (!l.Any(x => x.Lan != null && x.Lan.HostName == w.Name && x.Lan.Map == w.Map)) l.Add(new MatchTarget { World = w });
                return l;
            }
        }

        /// <summary>The match Quick Match joins: one on this network if there is one, otherwise the fullest open one in the world list.</summary>
        public MatchTarget Best
        {
            get
            {
                List<LanMatch> lan = _lan.Result;
                if (lan == null) return null;                       // this network answers first (it takes a second)
                LanMatch b = LanQuery.Best(lan);
                if (b != null) return new MatchTarget { Lan = b };
                if (!_world) return null;
                return Results.Where(t => t.World != null && t.Joinable).OrderByDescending(t => t.Players).FirstOrDefault();
            }
        }

        public void Stop() { if (_world) DeckSplashRevival.Net.World.StopSearch(); }
    }
}
