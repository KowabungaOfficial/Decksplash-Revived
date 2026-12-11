// Decksplash Revived - the world match list and P2P connections, through the native dsr_net.dll (version 2):
//   * the match list and invite codes: public Nostr relays (secure WebSockets on port 443, like any web site);
//   * connections between players: iroh (QUIC). Straight through both routers when they allow it (hole punching,
//     UPnP/NAT-PMP/PCP), otherwise through an iroh relay over HTTPS (port 443): that works behind carrier-grade NAT
//     and firewalls that only let web traffic out. A relayed connection switches to direct by itself once one works.
// No servers of our own: free public relays (several Nostr relays; iroh's relays by n0), or your own ones (settings).
//
// One node per game. Everything here is thread-safe: a background thread reads the node's events.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace DeckSplashRevival.Net
{
    /// <summary>A public match somewhere in the world (or one found by its invite code).</summary>
    public sealed class WorldMatch
    {
        public string Peer;                       // the host's node
        public List<string> Addrs = new List<string>();
        public string Name = "", Map = "", Mode = "", Version = "";
        public int Players, Max;
        public bool Open = true;
        public string Address;                    // "Internet" hosts: their internet address and match port
        public int Port;
        public bool Full { get { return Max > 0 && Players >= Max; } }
        public bool Joinable { get { return Open && !Full; } }

        public static WorldMatch From(JObject e)
        {
            JObject info = e["info"] as JObject ?? new JObject();
            WorldMatch m = new WorldMatch
            {
                Peer = (string)e["peer"] ?? "",
                Name = Str(info, "name"), Map = Str(info, "map"), Mode = Str(info, "mode"), Version = Str(info, "version"),
                Players = Int(info, "players"), Max = Int(info, "max"),
                Open = info["open"] == null || info["open"].Type != JTokenType.Boolean || (bool)info["open"],
                Address = Str(info, "addr"), Port = Int(info, "port"),
            };
            JArray a = e["addrs"] as JArray;
            if (a != null) foreach (JToken t in a) if (t.Type == JTokenType.String) m.Addrs.Add((string)t);
            if (m.Address.Length == 0) m.Address = null;
            return m;
        }

        static string Str(JObject o, string k) { JToken t = o[k]; return t != null && t.Type == JTokenType.String ? (string)t : ""; }
        static int Int(JObject o, string k) { JToken t = o[k]; return t != null && t.Type == JTokenType.Integer ? (int)t : 0; }
    }

    /// <summary>A local port that leads to another player's match server (or standby server).</summary>
    public sealed class WorldTunnel
    {
        public string Id, Peer;
        volatile int _port;
        volatile string _error;
        public int Port { get { return _port; } internal set { _port = value; } }
        public string Error { get { return _error; } internal set { _error = value; } }
        public bool Direct { get; internal set; }
        public bool Done { get { return _port > 0 || _error != null; } }
    }

    public sealed class WorldSettings
    {
        public int Port;                          // the node's UDP port (0 = any)
        public string Version = "";               // only matches of this version are found
        public string[] ListRelays;               // Nostr relays for the match list (null = the built-in public ones)
        public string[] Relays;                   // iroh relays for connections through routers (null = n0's public ones)
        public bool Lookup = true;                // find a player by node id alone (n0's address lookup); off in the tests
        public bool Upnp = true;
        public bool AllowPrivate;                 // tests / LAN parties: private addresses are published too
        public bool ForceRelay;                   // tests: no direct paths at all (like CGNAT on both sides with UDP blocked)
        public string ListenIp;                   // tests: 127.0.0.1
        public int Seed;                          // tests: a fixed identity
    }

    public static class World
    {
        const string Lib = "dsr_net";
        public const int NativeVersion = 2;

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_net_version();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_net_start(byte[] json);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_net_command(byte[] json);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_net_poll(byte[] buf, int cap);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern void dsr_net_stop();
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int dsr_net_tunnel_peer(int port, byte[] buf, int cap);

        static readonly object _lock = new object();
        static int _available = -1;               // -1 unknown, 0 no, 1 yes
        static string _problem;
        static bool _running;
        static Thread _thread;
        static volatile bool _stop;
        static int _next;

        // state (under _lock)
        static string _peerId, _nat = "unknown", _lastError;
        static bool _bootstrapped;
        static readonly List<string> _relayAddrs = new List<string>(), _directAddrs = new List<string>();
        static string _searchId;
        static bool _searchDone;
        static readonly Dictionary<string, WorldMatch> _matches = new Dictionary<string, WorldMatch>();
        static readonly Dictionary<string, Lookup> _lookups = new Dictionary<string, Lookup>();
        static readonly Dictionary<string, WorldTunnel> _tunnels = new Dictionary<string, WorldTunnel>();
        static readonly Dictionary<int, string> _tunnelIn = new Dictionary<int, string>();
        static readonly List<string> _log = new List<string>();

        sealed class Lookup { public bool Done; public readonly List<WorldMatch> Found = new List<WorldMatch>(); }

        /// <summary>Messages for the game's log (read and cleared by the game every frame).</summary>
        public static Action<string> LogLine;

        // =====================================================================================
        /// <summary>Is dsr_net.dll there and the right version? (checked once)</summary>
        public static bool Available
        {
            get
            {
                lock (_lock)
                {
                    if (_available >= 0) return _available == 1;
                    try
                    {
                        int v = dsr_net_version();
                        if (v == NativeVersion) _available = 1;
                        else { _available = 0; _problem = "dsr_net.dll is version " + v + ", this game needs " + NativeVersion + "."; }
                    }
                    catch (DllNotFoundException) { _available = 0; _problem = "dsr_net.dll is missing from Decksplash_Data\\Plugins (run the installer again)."; }
                    catch (EntryPointNotFoundException) { _available = 0; _problem = "dsr_net.dll is the wrong file (run the installer again)."; }
                    catch (BadImageFormatException) { _available = 0; _problem = "dsr_net.dll couldn't be loaded (it needs Windows 10 or later)."; }
                    catch (Exception e) { _available = 0; _problem = "dsr_net.dll couldn't be loaded: " + e.Message; }
                    return _available == 1;
                }
            }
        }

        /// <summary>Why the world network can't be used (null when it can).</summary>
        public static string Problem { get { lock (_lock) return _problem; } }
        public static bool Running { get { lock (_lock) return _running; } }
        public static bool Bootstrapped { get { lock (_lock) return _bootstrapped; } }
        public static string PeerId { get { lock (_lock) return _peerId; } }
        public static string Nat { get { lock (_lock) return _nat; } }
        public static string LastError { get { lock (_lock) return _lastError; } }
        /// <summary>Whether the last tunnel opened went straight to the other player (null: none yet).</summary>
        public static bool? LastTunnelDirect { get { lock (_lock) return _lastTunnelDirect; } }
        static bool? _lastTunnelDirect;

        public static bool Start(WorldSettings s, out string error)
        {
            error = null;
            if (!Available) { error = Problem; return false; }
            lock (_lock) if (_running) return true;
            JObject cfg = new JObject
            {
                { "port", s.Port }, { "version", s.Version ?? "" }, { "upnp", s.Upnp }, { "allow_private", s.AllowPrivate },
                { "force_relay", s.ForceRelay }, { "lookup", s.Lookup },
            };
            if (s.ListRelays != null && s.ListRelays.Length > 0) cfg["list_relays"] = new JArray(s.ListRelays.Cast<object>().ToArray());
            if (s.Relays != null && s.Relays.Length > 0) cfg["relays"] = new JArray(s.Relays.Cast<object>().ToArray());
            if (!string.IsNullOrEmpty(s.ListenIp)) cfg["listen_ip"] = s.ListenIp;
            if (s.Seed != 0) cfg["seed"] = s.Seed;
            int r;
            try { r = dsr_net_start(Z(cfg.ToString(Newtonsoft.Json.Formatting.None))); }
            catch (Exception e) { error = "The network library failed: " + e.Message; return false; }
            if (r != 0 && r != 1)
            {
                // the reason is in the event queue
                string why = null;
                foreach (JObject e in Drain()) if ((string)e["ev"] == "error") why = (string)e["msg"];
                error = "Couldn't start P2P networking" + (why != null ? ": " + why : ".");
                return false;
            }
            lock (_lock)
            {
                _running = true; _stop = false;
                _thread = new Thread(Pump) { IsBackground = true, Name = "DSR world network" };
                _thread.Start();
            }
            return true;
        }

        public static void Stop()
        {
            Thread t;
            lock (_lock)
            {
                if (!_running) return;
                _running = false; _stop = true; t = _thread; _thread = null;
            }
            try { dsr_net_stop(); } catch { }
            if (t != null) t.Join(3000);
            lock (_lock)
            {
                _peerId = null; _bootstrapped = false; _relayAddrs.Clear(); _directAddrs.Clear();
                _searchId = null; _matches.Clear(); _lookups.Clear(); _tunnelIn.Clear();
                foreach (WorldTunnel w in _tunnels.Values) if (!w.Done) w.Error = "The network stopped.";
                _tunnels.Clear();
            }
        }

        // =====================================================================================
        // finding matches
        /// <summary>Starts a new search for public matches (the old results are dropped).</summary>
        public static bool Search()
        {
            string id = "s" + Interlocked.Increment(ref _next);
            lock (_lock) { _searchId = id; _searchDone = false; _matches.Clear(); }
            if (Send(new JObject { { "cmd", "search" }, { "id", id } })) return true;
            lock (_lock) _searchDone = true;
            return false;
        }

        public static void StopSearch()
        {
            lock (_lock) { if (_searchId == null) return; _searchDone = true; }
            Send(new JObject { { "cmd", "stop_search" } });
        }

        public static bool Searching { get { lock (_lock) return _searchId != null && !_searchDone; } }
        public static bool SearchDone { get { lock (_lock) return _searchId != null && _searchDone; } }

        /// <summary>The public matches found so far by the current search.</summary>
        public static List<WorldMatch> Matches { get { lock (_lock) return _matches.Values.ToList(); } }

        /// <summary>Starts looking up an invite code's secret; read the answer with LookupResult.</summary>
        public static string FindInvite(string secret)
        {
            string id = "i" + Interlocked.Increment(ref _next);
            Lookup l = new Lookup();
            lock (_lock) _lookups[id] = l;
            if (!Send(new JObject { { "cmd", "find_invite" }, { "id", id }, { "secret", (secret ?? "").ToUpperInvariant() } })) lock (_lock) l.Done = true;
            return id;
        }

        /// <summary>The hosts found for an invite lookup (null while it's still running and nothing was found).</summary>
        public static List<WorldMatch> LookupResult(string id, out bool done)
        {
            lock (_lock)
            {
                Lookup l;
                if (!_lookups.TryGetValue(id, out l)) { done = true; return new List<WorldMatch>(); }
                done = l.Done;
                return l.Found.Count > 0 || l.Done ? l.Found.ToList() : null;
            }
        }

        // =====================================================================================
        // hosting
        /// <summary>Announces this PC's match: public ones in the world list, and (with a secret) under its invite code.</summary>
        public static void Host(bool listed, string inviteSecret, int gamePort, bool relay, JObject info)
        {
            Send(new JObject
            {
                { "cmd", "host" }, { "public", listed }, { "invite", string.IsNullOrEmpty(inviteSecret) ? "" : inviteSecret.ToUpperInvariant() },
                { "game_port", gamePort }, { "relay", relay }, { "info", info ?? new JObject() },
            });
        }

        /// <summary>What others see about the match (players, map, open...).</summary>
        public static void UpdateInfo(JObject info) { Send(new JObject { { "cmd", "info" }, { "info", info ?? new JObject() } }); }

        public static void Unhost() { Send(new JObject { { "cmd", "unhost" } }); }

        /// <summary>This player's standby server (host migration): others can reach it through the node.</summary>
        public static void Standby(int port, bool relay) { Send(new JObject { { "cmd", "standby" }, { "port", port }, { "relay", relay } }); }

        // =====================================================================================
        // connecting
        /// <summary>Opens a local port that leads to the player's match server (target 0) or standby server (1).</summary>
        public static WorldTunnel Join(string peer, IEnumerable<string> addrs, int target, bool needDirect = true)
        {
            string id = "t" + Interlocked.Increment(ref _next);
            WorldTunnel t = new WorldTunnel { Id = id, Peer = peer };
            lock (_lock) _tunnels[id] = t;
            JArray a = new JArray((addrs ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).Cast<object>().ToArray());
            if (!Send(new JObject { { "cmd", "join" }, { "id", id }, { "peer", peer ?? "" }, { "addrs", a }, { "target", target }, { "need_direct", needDirect } }))
                t.Error = Running ? "The network library refused the request." : "P2P networking isn't running.";
            return t;
        }

        /// <summary>Blocking version for worker threads (host migration).</summary>
        public static int JoinAndWait(string peer, IEnumerable<string> addrs, int target, int timeoutMs, out string error)
        {
            WorldTunnel t = Join(peer, addrs, target);
            int end = Environment.TickCount + timeoutMs;
            while (!t.Done && Environment.TickCount - end < 0) Thread.Sleep(30);
            error = t.Done ? t.Error : "timed out";
            if (t.Port <= 0) CloseTunnel(t);
            return t.Port;
        }

        public static void CloseTunnel(WorldTunnel t)
        {
            if (t == null) return;
            lock (_lock) _tunnels.Remove(t.Id);
            Send(new JObject { { "cmd", "close_tunnel" }, { "id", t.Id } });
        }

        /// <summary>The player (node id) behind a connection to our match server from 127.0.0.1:port, or null if it isn't a tunnel.</summary>
        /// 1.9.16: asked from the library at that moment (it records the player before passing on any of their data); the
        /// "tunnel_in" events alone could arrive after the player's first message, and the connection then looked local.
        public static string TunnelPeer(int localPort)
        {
            if (Running && _directPeer)
            {
                try
                {
                    byte[] buf = new byte[128];
                    int n = dsr_net_tunnel_peer(localPort, buf, buf.Length);
                    if (n < 0) { buf = new byte[-n]; n = dsr_net_tunnel_peer(localPort, buf, buf.Length); }
                    if (n > 0) return Encoding.UTF8.GetString(buf, 0, n);
                }
                catch (Exception e) { _directPeer = false; Note("the network library can't be asked who is behind a tunnel (" + e.GetType().Name + "); using its events"); }
            }
            lock (_lock) { string p; return _tunnelIn.TryGetValue(localPort, out p) ? p : null; }
        }

        static volatile bool _directPeer = true;

        /// <summary>How other players reach this node: "&lt;its relay&gt;/p2p/&lt;node id&gt;" (or a direct address); null if none yet.</summary>
        public static string ReachMe
        {
            get
            {
                lock (_lock)
                {
                    if (_peerId == null) return null;
                    string a = _relayAddrs.FirstOrDefault() ?? _directAddrs.FirstOrDefault();
                    if (a == null) return null;
                    return a.TrimEnd('/') + "/p2p/" + _peerId;
                }
            }
        }

        /// <summary>"p2p:&lt;relay or address&gt;/p2p/&lt;node id&gt;" endpoint strings (host migration) → node id and address.</summary>
        public static bool ReadEndpoint(string endpoint, out string peer, out string addr)
        {
            peer = addr = null;
            if (endpoint == null || !endpoint.StartsWith("p2p:", StringComparison.Ordinal)) return false;
            addr = endpoint.Substring(4);
            int i = addr.LastIndexOf("/p2p/", StringComparison.Ordinal);
            if (i < 0) return false;
            peer = addr.Substring(i + 5);
            if (peer.Length < 20 || peer.IndexOf('/') >= 0) { peer = null; return false; }
            addr = i > 0 ? addr.Substring(0, i) : null;   // no address: only the id (the node looks it up)
            return true;
        }

        /// <summary>Is this port free for the node (TCP and UDP)? The node's sockets allow address reuse, so a second copy
        /// of the game would share the port with the first instead of failing: check with plain sockets first.</summary>
        public static bool PortFree(int port)
        {
            if (port <= 0) return true;
            try
            {
                System.Net.Sockets.TcpListener l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Any, port);
                l.Start(); l.Stop();
                System.Net.Sockets.UdpClient u = new System.Net.Sockets.UdpClient(port);
                u.Close();
                return true;
            }
            catch { return false; }
        }

        // =====================================================================================
        static byte[] Z(string s) { byte[] b = Encoding.UTF8.GetBytes(s); Array.Resize(ref b, b.Length + 1); return b; }

        static bool Send(JObject cmd)
        {
            lock (_lock) if (!_running) return false;
            try { return dsr_net_command(Z(cmd.ToString(Newtonsoft.Json.Formatting.None))) == 0; }
            catch (Exception e) { Note("network command failed: " + e.Message); return false; }
        }

        static byte[] _buf = new byte[16384];

        static List<JObject> Drain()
        {
            List<JObject> l = new List<JObject>();
            for (int guard = 0; guard < 500; guard++)
            {
                int n;
                try { n = dsr_net_poll(_buf, _buf.Length); } catch { break; }
                if (n == 0) break;
                if (n < 0) { _buf = new byte[-n + 1024]; continue; }
                try { l.Add(JObject.Parse(Encoding.UTF8.GetString(_buf, 0, n))); } catch { }
            }
            return l;
        }

        static void Pump()
        {
            while (!_stop)
            {
                try { foreach (JObject e in Drain()) On(e); }
                catch (Exception e) { Note("network events: " + e.Message); }
                Thread.Sleep(25);
            }
        }

        /// <summary>One event from the node (public for the tests).</summary>
        public static void On(JObject e)
        {
            string ev = (string)e["ev"] ?? "";
            string id = (string)e["id"];
            lock (_lock)
            {
                switch (ev)
                {
                    case "started": _peerId = (string)e["peer"]; Note("P2P node " + _peerId); break;
                    case "bootstrapped": _bootstrapped = true; Note("P2P: connected to the match list (" + (int?)e["peers"] + " of " + ((int?)e["relays"] ?? 0) + " list relays so far)"); break;
                    case "nat": _nat = (string)e["status"] ?? "unknown"; Note("P2P: router check says " + _nat); break;
                    case "relay_listen": { string a = (string)e["addr"]; if (a != null && !_relayAddrs.Contains(a)) _relayAddrs.Insert(0, a); Note("P2P: reachable through relay " + a); break; }
                    case "relay_closed": _relayAddrs.Remove((string)e["addr"]); break;
                    case "external": case "upnp":
                        {
                            string a = (string)e["addr"];
                            if (a != null && !_directAddrs.Contains(a)) _directAddrs.Add(a);
                            break;
                        }
                    case "match":
                        if ((string)e["search"] == _searchId)
                        {
                            WorldMatch m = WorldMatch.From(e);
                            if (!string.IsNullOrEmpty(m.Peer) && m.Peer != _peerId) _matches[m.Peer] = m;
                        }
                        break;
                    case "search_done": if ((string)e["search"] == _searchId) _searchDone = true; break;
                    case "invite_found":
                        {
                            Lookup l;
                            if (_lookups.TryGetValue((string)e["search"] ?? "", out l)) { WorldMatch m = WorldMatch.From(e); if (m.Peer != _peerId && !l.Found.Any(x => x.Peer == m.Peer)) l.Found.Add(m); }
                            break;
                        }
                    case "invite_done": { Lookup l; if (_lookups.TryGetValue((string)e["search"] ?? "", out l)) l.Done = true; break; }
                    case "tunnel":
                        {
                            WorldTunnel t;
                            if (id != null && _tunnels.TryGetValue(id, out t)) { t.Direct = (bool?)e["direct"] ?? false; t.Port = (int?)e["port"] ?? 0; _lastTunnelDirect = t.Direct; }
                            break;
                        }
                    case "tunnel_in": { int p = (int?)e["local_port"] ?? 0; if (p > 0) _tunnelIn[p] = (string)e["peer"]; break; }
                    case "tunnel_in_closed": { int p = (int?)e["local_port"] ?? 0; _tunnelIn.Remove(p); break; }
                    case "holepunch": Note("P2P: connection to " + Short((string)e["peer"]) + (((bool?)e["ok"] ?? false) ? " is now direct (through both routers)" : " goes through the relay")); break;
                    case "announced": Note("P2P: the match is on the match list"); break;
                    case "error":
                        {
                            string msg = (string)e["msg"] ?? "error";
                            WorldTunnel t;
                            if (id != null && _tunnels.TryGetValue(id, out t)) { if (t.Port <= 0) t.Error = msg; }
                            else { _lastError = msg; Note("P2P: " + msg); }
                            Lookup l;
                            if (id != null && _lookups.TryGetValue(id, out l)) l.Done = true;
                            break;
                        }
                    case "log": Note("P2P: " + (string)e["msg"]); break;
                    case "stopped": break;
                }
            }
        }

        static string Short(string peer) { return peer != null && peer.Length > 10 ? "…" + peer.Substring(peer.Length - 6) : peer; }

        static void Note(string s) { lock (_log) { _log.Add(s); if (_log.Count > 200) _log.RemoveAt(0); } }

        /// <summary>Log lines since the last call (the game writes them to its log on the main thread).</summary>
        public static List<string> TakeLog() { lock (_log) { List<string> l = _log.ToList(); _log.Clear(); return l; } }
    }
}
