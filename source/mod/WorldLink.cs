// Decksplash Revived 1.9.2 - the game side of the P2P network (mod/Net/World.cs): settings, announcing the match the
// player hosts, and the node's log lines.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    public static class WorldLink
    {
        static bool _warned;
        static bool _hosting, _listed;
        static string _secret, _mode, _publicAddr, _lastInfo;
        static int _port;
        static float _nextInfo;

        /// <summary>Hosting and searching use the P2P network (Internet or P2P setting).</summary>
        public static bool Wanted { get { return Config.NormalNetwork(Config.Network) != "LAN"; } }

        public static WorldSettings Settings()
        {
            Config.EnsureLoaded();
            string[] lists = (Config.WorldListRelays ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            string[] relays = (Config.WorldRelays ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            return new WorldSettings
            {
                Port = PortOrAny(Config.WorldPort > 0 ? Config.WorldPort : Config.HostPort + 31),
                Version = Runtime.NetVersion,
                ListRelays = lists.Length > 0 ? lists : null,
                Relays = relays.Length > 0 ? relays : null,
                Upnp = Config.WorldUpnp,
                ForceRelay = Config.WorldRelayOnly,
                AllowPrivate = Config.WorldAllowPrivate,
            };
        }

        /// <summary>The port, or any free one if it's taken (a second copy of the game on this PC).</summary>
        static int PortOrAny(int port)
        {
            if (World.PortFree(port)) return port;
            Log.Info("P2P port " + port + " is in use (another copy of the game?): using any free port");
            return 0;
        }

        /// <summary>Starts the P2P node if it isn't running. False (the reason is in the log, and in Problem) if it can't.</summary>
        public static bool Ensure()
        {
            if (World.Running) return true;
            string err;
            if (World.Start(Settings(), out err)) { Log.Info("P2P networking started (match list on Nostr relays; connections direct through routers, or through a relay)"); _warned = false; return true; }
            _problem = err;
            if (!_warned) { _warned = true; Log.Warn("P2P networking isn't available: " + err); }
            return false;
        }

        static string _problem;
        public static string Problem { get { return World.Problem ?? _problem; } }

        /// <summary>Started early (Play menu) so the world list answers faster.</summary>
        public static void Prewarm() { if (Wanted) Ensure(); }

        // ---------------- hosting ----------------
        public static void StartHosting(bool inviteOnly, string secret, int port, string mode)
        {
            if (!Ensure()) return;
            _hosting = true; _listed = !inviteOnly; _secret = secret; _port = port; _mode = mode; _lastInfo = null;
            World.Host(_listed, secret, port, mode == "P2P", Info());
            Log.Info("P2P: announcing the " + (inviteOnly ? "invite-only" : "public") + " match (" + mode + ")");
        }

        /// <summary>Internet hosts whose router opened the port: players connect straight to this address.</summary>
        public static void SetPublicAddress(string address) { _publicAddr = address; _nextInfo = 0f; }

        public static void StopHosting()
        {
            if (!_hosting) return;
            _hosting = false; _publicAddr = null;
            if (World.Running) World.Unhost();
        }

        static JObject Info()
        {
            HostServer s = NetLink.Server;
            ServerSnapshot snap = s != null ? s.Snapshot : null;
            JObject o = new JObject
            {
                { "name", Identity.Name ?? "" },
                { "map", snap != null && snap.Map != null ? snap.Map : "" },
                { "players", snap != null ? snap.Players : 0 },
                { "max", snap != null && snap.MaxPlayers > 0 ? snap.MaxPlayers : 12 },
                { "open", snap != null && snap.RoomExists && snap.Open },
                { "mode", _mode ?? "" },
                { "version", Runtime.NetVersion },
            };
            if (_mode == "Internet" && !string.IsNullOrEmpty(_publicAddr)) { o["addr"] = _publicAddr; o["port"] = _port; }
            return o;
        }

        // ---------------- tunnels the game's connection uses ----------------
        static readonly System.Collections.Generic.List<WorldTunnel> _kept = new System.Collections.Generic.List<WorldTunnel>();
        public static void KeepTunnel(WorldTunnel t) { if (t != null && !_kept.Contains(t)) _kept.Add(t); }

        public static void Tick()
        {
            foreach (string l in World.TakeLog()) Log.Info(l);
            // the online session is over: close the P2P connections it used
            if (_kept.Count > 0 && !NetLink.Active && !Migration.Active)
            {
                foreach (WorldTunnel t in _kept) World.CloseTunnel(t);
                _kept.Clear();
            }
            if (!_hosting || !World.Running || Time.unscaledTime < _nextInfo) return;
            _nextInfo = Time.unscaledTime + 2f;
            JObject info = Info();
            string text = info.ToString(Newtonsoft.Json.Formatting.None);
            if (text == _lastInfo) return;
            _lastInfo = text;
            World.UpdateInfo(info);
        }

        public static void OnApplicationQuit()
        {
            try
            {
                if (_hosting && World.Running) System.Threading.Thread.Sleep(300);   // the match server's goodbye is still in the tunnels
                World.Stop();
            }
            catch { }
        }
    }
}
