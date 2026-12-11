// Decksplash Revived - the player-hosted match server ("listen server").
// Runs inside the host's game. Speaks the Photon LoadBalancing protocol over TCP, so the game's own networking
// (PUN 1.76: rooms, RPCs, instantiation, properties) works unchanged with no Photon Cloud and no outside server:
// every player (the host too, over 127.0.0.1) connects straight to the host's PC.
// It plays both Photon server roles on one port (master: auth / matchmaking, game: the room). One room per server.
// Pure .NET 3.5 (no Unity), so it is tested outside the game with the real Photon client library.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Reflection;

namespace DeckSplashRevival.Net
{
    public sealed class HostSettings
    {
        public int Port = 46700;
        public string AppVersion = "";
        public string JoinCode;              // empty: public match; otherwise players need this code (invite-only)
        public string HostUserId = "";       // the hosting player: creates the room, is the master client, can't be kicked
        public string HostName = "Host";
        public int MaxPlayers = 8;
        public int VoteMinSecondsInMatch = 10;   // a player who just joined can't start a vote straight away
        public bool AllowRemoteCreate;        // tests only: let a non-loopback / non-host peer create the room
        // ---- host migration (1.8) ----
        public int TimeBase;                  // the match clock starts here (a new host carries on the old host's clock)
        public bool Standby;                  // a player's standby server: answers "who's hosting?" and can take over the match
        public Func<string, KeyValuePair<byte, string>> StandbyStatus;   // standby: what to answer about a match (see HostStatus)
        public int BackupMillis = 1000;       // how often players get a copy of the match (if it changed)
        public int MigrationGraceSeconds = 20;   // after a host change: how long to wait for each player to come back
        public bool Internet;                 // the match is played over the internet (players open their standby port too)
    }

    /// <summary>Answers to "are you hosting this match?" (a tiny query on the match port, used during host migration).</summary>
    public static class HostStatus
    {
        public const byte None = 0;        // no such match here
        public const byte Standby = 1;     // a player's game, alive, not hosting (yet)
        public const byte Hosting = 2;     // hosting this match: rejoin here
        public const byte Elsewhere = 3;   // a player in this match, now hosted at the address in the text
        public const byte StillConnected = 4;   // a player still hearing from the old host (so the old host isn't gone)
    }

    public sealed class ServerSnapshot
    {
        public bool RoomExists, Open, Private;
        public int Players, MaxPlayers, Port;
        public string RoomName, HostName, Map, AppVersion;
    }

    public static class DsrEvents
    {
        public const byte VoteRequest = 181;   // client -> server: int[] { 1 = start vote, target actor } / { 2 = vote, 1 yes or 0 no }
        public const byte VoteStatus = 182;    // server -> everyone: object[] (see VoteKick.Status)
        public const byte Removed = 183;       // server -> the removed player: string reason
        public const byte Notice = 184;        // server -> everyone: string (e.g. the host left)
        public const byte Backup = 185;        // server -> players: byte[] (gzip) copy of the match + who hosts next
        public const byte Report = 186;        // player -> server: string "port=..;lan=..;ext=..;rtt=..;var=.." (host candidate info)
        public const byte Probe = 187;         // player -> server: byte[] (upload speed sample)
        public const byte HostLeaving = 188;   // server -> players: string; the host is leaving a match in progress: move it now
        public const byte MatchClock = 190;    // parameter of the rejoin answer after a host change: int, the new host's match clock (ms)
    }

    /// <summary>Keeping a player's match clock steady across a host change.</summary>
    public static class MatchClock
    {
        /// <summary>How far a player's own clock may be from the new host's before it is corrected (ms).</summary>
        public const int Tolerance = 750;

        /// <summary>
        /// Compares the clock a player kept across the reconnect (<paramref name="offset"/> + tick) with the new host's
        /// (<paramref name="serverTime"/>, sent about half a round trip ago). Normally they agree and nothing changes, so the
        /// clock never jumps; if they don't (the player's copy of the clock was lost), the new host's clock is taken.
        /// </summary>
        public static bool Resync(int offset, int serverTime, int tickNow, int roundTrip, out int newOffset, out int diff)
        {
            int rtt = Math.Max(0, Math.Min(roundTrip, 2000));
            int estimate = unchecked(serverTime + rtt / 2);
            diff = unchecked(estimate - (offset + tickNow));
            newOffset = offset;
            if (Math.Abs((long)diff) <= Tolerance) return false;
            newOffset = unchecked(estimate - tickNow);
            return true;
        }
    }

    public sealed partial class HostServer
    {
        public static Action<string> Info = delegate { }, Warn = delegate { };

        // Photon codes
        const byte MsgInit = 0, MsgInitResponse = 1, MsgOperation = 2, MsgResponse = 3, MsgEvent = 4, MsgInternalOp = 6, MsgInternalResponse = 7;
        const byte OpAuth = 230, OpAuthOnce = 231, OpJoinLobby = 229, OpLeaveLobby = 228, OpCreate = 227, OpJoin = 226, OpJoinRandom = 225,
                   OpLeave = 254, OpRaiseEvent = 253, OpSetProps = 252, OpGetProps = 251, OpChangeGroups = 248,
                   OpGetRegions = 220, OpFindFriends = 222, OpLobbyStats = 221, OpSettings = 218, OpWebRpc = 219;
        const short ErrInvalidOp = -2, ErrNotAllowed = -3, ErrGameExists = 32766, ErrGameFull = 32765, ErrGameClosed = 32764,
                    ErrNoRandomMatch = 32760, ErrNoGame = 32758, ErrCustomAuth = 32755;
        const byte EvJoin = 255, EvLeave = 254, EvPropsChanged = 253, EvGameList = 230, EvAppStats = 226;

        readonly HostSettings _s;
        TcpListener _listener;
        Thread _acceptThread, _worker;
        volatile bool _running;
        readonly Queue<KeyValuePair<Peer, byte[]>> _inbox = new Queue<KeyValuePair<Peer, byte[]>>();
        readonly List<Peer> _peers = new List<Peer>();
        int _nextPeerId;
        Room _room;
        readonly Dictionary<string, KeyValuePair<string, DateTime>> _redirects = new Dictionary<string, KeyValuePair<string, DateTime>>();
        readonly HashSet<string> _bannedUsers = new HashSet<string>(), _bannedIps = new HashSet<string>();
        VoteKick _vote;
        readonly object _snapLock = new object();
        ServerSnapshot _snap = new ServerSnapshot();
        DateTime _lastTick = DateTime.UtcNow;

        public HostServer(HostSettings s) { _s = s; _vote = new VoteKick(this); }
        public HostSettings Settings { get { return _s; } }
        /// <summary>Self-test only: behave as if this PC's network cable was pulled (other PCs hear nothing; nothing they
        /// send arrives), while the host's own game, on this PC, stays connected.</summary>
        public volatile bool CutOffRemote;
        public bool Running { get { return _running; } }
        public int Port { get { return _s.Port; } }
        readonly int _startTick = Environment.TickCount;
        /// <summary>The match clock (what players see as PhotonNetwork.time), continuous across host changes.</summary>
        public int ServerTime { get { return unchecked(_s.TimeBase + (Environment.TickCount - _startTick)); } }
        /// <summary>Sets the match clock so that it reads <paramref name="now"/> at this moment.</summary>
        public void SetClock(int now) { _s.TimeBase = unchecked(now - (Environment.TickCount - _startTick)); }

        // ---------------- start / stop ----------------
        public bool Start(out string error)
        {
            error = null;
            try
            {
                _listener = new TcpListener(IPAddress.Any, _s.Port);
                _listener.Start(16);
            }
            catch (SocketException e)
            {
                error = e.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? "Port " + _s.Port + " is already in use (is another copy of the game hosting?)."
                    : "Couldn't open port " + _s.Port + ": " + e.Message;
                return false;
            }
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "DSR host accept" };
            _acceptThread.Start();
            _worker = new Thread(WorkLoop) { IsBackground = true, Name = "DSR host server" };
            _worker.Start();
            UpdateSnapshot();
            Info((_s.Standby ? "Standby server" : "Host server") + " listening on port " + _s.Port + (_s.Standby ? "" : string.IsNullOrEmpty(_s.JoinCode) ? " (public match)" : " (invite-only match)"));
            return true;
        }

        public void Stop(string why)
        {
            if (!_running) return;
            _running = false;
            Info("Host server stopping (" + why + ")");
            try { _listener.Stop(); } catch { }
            lock (_inbox) Monitor.PulseAll(_inbox);
            Peer[] all;
            lock (_peers) all = _peers.ToArray();
            foreach (Peer p in all) p.Close();
            UpdateSnapshot();
        }

        public ServerSnapshot Snapshot { get { lock (_snapLock) return _snap; } }

        void UpdateSnapshot()
        {
            ServerSnapshot s = new ServerSnapshot { Port = _s.Port, HostName = _s.HostName, AppVersion = _s.AppVersion, Private = !string.IsNullOrEmpty(_s.JoinCode), MaxPlayers = _s.MaxPlayers };
            Room r = _room;
            if (r != null && _running)
            {
                s.RoomExists = true;
                s.RoomName = r.Name;
                s.Players = r.Actors.Count;
                s.MaxPlayers = r.MaxPlayers > 0 ? r.MaxPlayers : _s.MaxPlayers;
                s.Open = r.IsOpen;
                s.Map = r.Props.GetDecoded("map") as string;
            }
            lock (_snapLock) _snap = s;
        }

        // ---------------- network threads ----------------
        void AcceptLoop()
        {
            while (_running)
            {
                Socket sock;
                try { sock = _listener.AcceptSocket(); }
                catch { if (_running) Thread.Sleep(50); continue; }
                try
                {
                    sock.NoDelay = true;
                    sock.ReceiveTimeout = 30000;
                    sock.SendTimeout = 10000;
                    Peer p = new Peer(this, sock, Interlocked.Increment(ref _nextPeerId));
                    lock (_peers) _peers.Add(p);
                    p.Start();
                }
                catch (Exception e) { Warn("accept: " + e.Message); try { sock.Close(); } catch { } }
            }
        }

        void Enqueue(Peer p, byte[] msg)
        {
            lock (_inbox) { _inbox.Enqueue(new KeyValuePair<Peer, byte[]>(p, msg)); Monitor.Pulse(_inbox); }
        }

        void WorkLoop()
        {
            while (_running)
            {
                KeyValuePair<Peer, byte[]> item;
                lock (_inbox)
                {
                    if (_inbox.Count == 0 && _jobs.Count == 0 && _running) Monitor.Wait(_inbox, 250);   // wake at least 4x a second for timers
                    if (!_running) break;
                    item = _inbox.Count > 0 ? _inbox.Dequeue() : default(KeyValuePair<Peer, byte[]>);
                }
                try
                {
                    RunJobs();
                    if (item.Key != null)
                    {
                        if (item.Value == null) Disconnected(item.Key);
                        else Handle(item.Key, item.Value);
                    }
                    if ((DateTime.UtcNow - _lastTick).TotalMilliseconds >= 250) { _lastTick = DateTime.UtcNow; _vote.Tick(); MigrationTick(); UpdateSnapshot(); }
                }
                catch (Exception e)
                {
                    Warn("server: " + e);
                    if (item.Key != null) item.Key.Close();
                }
            }
        }

        // ---------------- peers ----------------
        sealed class Peer
        {
            public readonly HostServer S;
            public readonly Socket Sock;
            public readonly int Id;
            public readonly string Ip;
            public readonly int RemotePort;
            public PhotonCrypto Crypto;
            public bool Authed;
            public string UserId, Code, Version;
            public Actor Actor;
            public volatile int UploadKbps = -1;
            volatile bool _closed;
            readonly Queue<byte[]> _out = new Queue<byte[]>();
            int _queued;

            public Peer(HostServer s, Socket sock, int id)
            {
                S = s; Sock = sock; Id = id;
                try { IPEndPoint ep = (IPEndPoint)sock.RemoteEndPoint; Ip = ep.Address.ToString(); RemotePort = ep.Port; } catch { Ip = "?"; }
            }

            public bool Closed { get { return _closed; } }
            /// <summary>From 127.0.0.1: a player on this PC, or a player anywhere coming through a P2P tunnel.</summary>
            public bool IsLoopback { get { IPAddress a; return IPAddress.TryParse(Ip, out a) && IPAddress.IsLoopback(a); } }
            /// <summary>The P2P node of a player who came through a tunnel (null for everyone else).</summary>
            public string TunnelPeer { get { return IsLoopback ? World.TunnelPeer(RemotePort) : null; } }
            /// <summary>A player on this very PC (the host's own game, or a second copy of the game).</summary>
            public bool IsLocal { get { return IsLoopback && TunnelPeer == null; } }
            /// <summary>What bans and invite-code limits go by: the address, or the P2P node (null for players on this PC).</summary>
            public string NetKey { get { if (IsLocal) return null; string t = TunnelPeer; return t != null ? "p2p:" + t : Ip; } }
            /// <summary>Where the player connects from, for the log.</summary>
            public string From { get { return TunnelPeer != null ? " over P2P" : IsLoopback ? "" : " from " + Ip; } }

            public void Start()
            {
                new Thread(ReceiveLoop) { IsBackground = true, Name = "DSR peer " + Id + " in" }.Start();
                new Thread(SendLoop) { IsBackground = true, Name = "DSR peer " + Id + " out" }.Start();
            }

            void ReadExactly(byte[] b, int off, int n)
            {
                while (n > 0)
                {
                    int got = Sock.Receive(b, off, n, SocketFlags.None);
                    if (got <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                    off += got; n -= got;
                }
            }

            void ReceiveLoop()
            {
                byte[] head = new byte[7];
                bool first = true;
                try
                {
                    while (!_closed)
                    {
                        ReadExactly(head, 0, 1);
                        if (first && head[0] == 0xD5)
                        {
                            // "are you hosting this match?" (host migration): answer and hang up
                            ReadExactly(head, 1, 2);
                            int n = (head[1] << 8) | head[2];
                            byte[] q = new byte[Math.Min(n, 512)];
                            ReadExactly(q, 0, q.Length);
                            Send(S.StatusReply(System.Text.Encoding.UTF8.GetString(q)));
                            CloseSoon();
                            return;
                        }
                        first = false;
                        if (head[0] == 0xF0)
                        {
                            // ping: answer at once with the server time and the client's own time
                            ReadExactly(head, 1, 4);
                            byte[] pong = new byte[9];
                            pong[0] = 0xF0;
                            PutInt(pong, 1, S.ServerTime);
                            Buffer.BlockCopy(head, 1, pong, 5, 4);
                            Send(pong);
                            continue;
                        }
                        if (head[0] != 0xFB) throw new InvalidOperationException("not a Photon TCP frame (" + head[0] + ")");
                        ReadExactly(head, 1, 6);
                        int len = (head[1] << 24) | (head[2] << 16) | (head[3] << 8) | head[4];
                        if (len < 9 || len > 4 * 1024 * 1024) throw new InvalidOperationException("bad frame length " + len);
                        byte[] msg = new byte[len - 7];
                        int t0 = Environment.TickCount;
                        ReadExactly(msg, 0, msg.Length);
                        if (msg.Length >= 16 * 1024)   // only the upload sample is this big: time it
                            UploadKbps = (int)Math.Min(int.MaxValue, (long)msg.Length * 8 / Math.Max(1, Environment.TickCount - t0));
                        S.Enqueue(this, msg);
                    }
                }
                catch (Exception e)
                {
                    if (!_closed && S._running && !(e is SocketException || e is ObjectDisposedException)) Warn("peer " + Id + ": " + e.Message);
                }
                Close();
            }

            public void Send(byte[] data)
            {
                if (_closed || (S.CutOffRemote && !IsLocal)) return;
                lock (_out)
                {
                    _out.Enqueue(data);
                    _queued += data.Length;
                    if (_queued > 8 * 1024 * 1024) { Warn("peer " + Id + " can't keep up, dropping it"); _closed = true; }
                    Monitor.Pulse(_out);
                }
            }

            void SendLoop()
            {
                try
                {
                    while (true)
                    {
                        byte[] d;
                        lock (_out)
                        {
                            while (_out.Count == 0 && !_closed) Monitor.Wait(_out, 1000);
                            if (_out.Count == 0) break;
                            d = _out.Dequeue();
                            _queued -= d.Length;
                        }
                        int off = 0;
                        while (off < d.Length) off += Sock.Send(d, off, d.Length - off, SocketFlags.None);
                    }
                }
                catch { }
                Close();
            }

            /// <summary>Close after whatever is queued has gone out (for a last message).</summary>
            public void CloseSoon()
            {
                new Thread(() => { Thread.Sleep(400); Close(); }) { IsBackground = true }.Start();
            }

            public void Close()
            {
                bool was;
                lock (_out) { was = _closed; _closed = true; Monitor.PulseAll(_out); }
                try { Sock.Shutdown(SocketShutdown.Both); } catch { }
                try { Sock.Close(); } catch { }
                if (!_reported) { _reported = true; S.Enqueue(this, null); }
                if (!was) { }
            }
            bool _reported;
        }

        static void PutInt(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

        static byte[] Frame(byte msgType, byte[] payload)
        {
            byte[] f = new byte[9 + payload.Length];
            f[0] = 0xFB;
            PutInt(f, 1, f.Length);
            f[5] = 0; f[6] = 1;
            f[7] = 0xF3; f[8] = msgType;
            Buffer.BlockCopy(payload, 0, f, 9, payload.Length);
            return f;
        }

        static byte[] ResponseFrame(byte msgType, byte op, short code, string debug, Dictionary<byte, object> prm)
        {
            P16.Writer w = new P16.Writer();
            w.Byte(op);
            w.Short(code);
            if (string.IsNullOrEmpty(debug)) w.Byte(42); else { w.Byte((byte)'s'); w.Str(debug); }
            w.Params(prm);
            return Frame(msgType, w.ToArray());
        }

        static byte[] EventFrame(byte code, Dictionary<byte, object> prm)
        {
            P16.Writer w = new P16.Writer();
            w.Byte(code);
            w.Params(prm);
            return Frame(MsgEvent, w.ToArray());
        }

        void Respond(Peer p, byte op, short code, string debug, Dictionary<byte, object> prm = null)
        {
            p.Send(ResponseFrame(MsgResponse, op, code, debug, prm ?? new Dictionary<byte, object>()));
        }

        // ---------------- rooms ----------------
        sealed class Actor
        {
            public int Nr;
            public Peer Peer;
            public PHash Props = new PHash();
            public string UserId, Ip;
            public DateTime Joined = DateTime.UtcNow;
            public HashSet<byte> Groups = new HashSet<byte>();
            public bool AllGroups;
            // host migration: what this player told us about itself, and what we measured
            public int StandbyPort, Rtt = -1, RttVar;
            public string LanIp = "", ExtIp = "", P2p = "";
            public int UploadKbps = -1;
            public volatile int Reachable = -1;   // can we connect to its standby port? -1 not checked yet
            public bool Away { get { return Peer == null; } }   // restored after a host change, not back yet
            public void Send(byte[] f) { if (Peer != null) Peer.Send(f); }
            public string Name { get { return (Props.GetDecoded((byte)255) as string) ?? ("Player " + Nr); } }
        }

        sealed class CachedEvent { public byte Code; public int Actor; public bool Global; public object Data; public bool FromBackup; }

        sealed class Room
        {
            public string Name;
            public PHash Props = new PHash();
            public readonly SortedDictionary<int, Actor> Actors = new SortedDictionary<int, Actor>();
            public int NextActor = 1, Master;
            public readonly List<CachedEvent> Cache = new List<CachedEvent>();
            public bool Cleanup = true, PublishUserId;
            public bool IsOpen { get { object v = Props.GetDecoded((byte)253); return !(v is bool) || (bool)v; } }
            public int MaxPlayers { get { object v = Props.GetDecoded((byte)255); return v is byte ? (byte)v : v is int ? (int)v : 0; } }
            public int[] ActorList { get { return Actors.Keys.ToArray(); } }
        }

        // ---------------- message handling (server thread) ----------------
        void Handle(Peer p, byte[] msg)
        {
            if (p.Closed || (CutOffRemote && !p.IsLocal)) return;
            if (msg.Length < 2 || msg[0] != 0xF3) { Warn("peer " + p.Id + ": not a Photon message"); p.Close(); return; }
            byte type = (byte)(msg[1] & 0x7F);
            bool encrypted = (msg[1] & 0x80) != 0;
            if (type == MsgInit)
            {
                p.Send(Frame(MsgInitResponse, new byte[0]));
                return;
            }
            if (type != MsgOperation && type != MsgInternalOp) { Warn("peer " + p.Id + ": unexpected message type " + type); return; }
            byte[] body = msg;
            int off = 2;
            if (encrypted)
            {
                if (p.Crypto == null) { Warn("peer " + p.Id + ": encrypted message before key exchange"); p.Close(); return; }
                body = p.Crypto.Decrypt(msg, 2, msg.Length - 2);
                off = 0;
            }
            P16.Reader r = new P16.Reader(body, off);
            byte op = r.Byte();
            Dictionary<byte, object> prm = r.Params();
            if (type == MsgInternalOp) HandleInternal(p, op, prm);
            else HandleOp(p, op, prm);
        }

        void HandleInternal(Peer p, byte op, Dictionary<byte, object> prm)
        {
            if (op == 0)
            {
                // Diffie-Hellman key exchange, with the client library's own implementation on both ends
                byte[] clientKey = Get<byte[]>(prm, 1);
                if (clientKey == null) { p.Send(ResponseFrame(MsgInternalResponse, 0, 1, "no client key", null)); return; }
                p.Crypto = new PhotonCrypto();
                p.Crypto.DeriveSharedKey(clientKey);
                p.Send(ResponseFrame(MsgInternalResponse, 0, 0, null, new Dictionary<byte, object> { { 1, p.Crypto.PublicKey } }));
            }
            else if (op == 1)
            {
                object ct;
                prm.TryGetValue(1, out ct);
                p.Send(ResponseFrame(MsgInternalResponse, 1, 0, null, new Dictionary<byte, object> { { 1, ct is int ? (int)ct : 0 }, { 2, ServerTime } }));
            }
        }

        static T Get<T>(Dictionary<byte, object> prm, byte key) where T : class
        {
            object v;
            if (!prm.TryGetValue(key, out v)) return null;
            Raw raw = v as Raw;
            if (raw != null) v = P16.Decode(raw);
            return v as T;
        }

        static bool GetBool(Dictionary<byte, object> prm, byte key, bool def)
        {
            object v;
            return prm.TryGetValue(key, out v) && v is bool ? (bool)v : def;
        }

        static byte GetByte(Dictionary<byte, object> prm, byte key, byte def)
        {
            object v;
            if (!prm.TryGetValue(key, out v)) return def;
            if (v is byte) return (byte)v;
            if (v is int) return (byte)(int)v;
            if (v is short) return (byte)(short)v;
            return def;
        }

        void HandleOp(Peer p, byte op, Dictionary<byte, object> prm)
        {
            if (op != OpAuth && op != OpAuthOnce && !p.Authed)
            {
                // A player reconnecting mid-match (host migration) is still "in the room" as far as its game knows, so
                // positions and events (raise event, properties, groups) can arrive before its sign-in does: drop them
                // quietly. Anything else gets the error, as before.
                if (op == OpRaiseEvent || op == OpSetProps || op == OpChangeGroups) return;
                Respond(p, op, ErrNotAllowed, "Authenticate first");
                return;
            }
            switch (op)
            {
                case OpAuth: case OpAuthOnce: Authenticate(p, op, prm); break;
                case OpJoinLobby: Respond(p, op, 0, null); SendGameList(p); break;
                case OpLeaveLobby: Respond(p, op, 0, null); break;
                case OpCreate: Create(p, prm); break;
                case OpJoin: Join(p, prm); break;
                case OpJoinRandom: JoinRandom(p, prm); break;
                case OpLeave: if (p.Actor != null) RemoveActor(p.Actor, "left"); Respond(p, op, 0, null); break;
                case OpRaiseEvent: RaiseEvent(p, prm); break;
                case OpSetProps: SetProperties(p, prm); break;
                case OpGetProps: GetProperties(p); break;
                case OpChangeGroups: ChangeGroups(p, prm); break;
                case OpFindFriends:
                    {
                        string[] names = Get<string[]>(prm, 1) ?? new string[0];
                        Respond(p, op, 0, null, new Dictionary<byte, object> { { 1, new bool[names.Length] }, { 2, new string[names.Length].Select(x => "").ToArray() } });
                        break;
                    }
                case OpGetRegions: Respond(p, op, ErrInvalidOp, "No regions: this is a player-hosted match"); break;
                case OpSettings: case OpLobbyStats: Respond(p, op, 0, null); break;
                case OpWebRpc: Respond(p, op, ErrInvalidOp, "Not available in player-hosted matches"); break;
                default: Respond(p, op, ErrInvalidOp, "Operation " + op + " is not supported by the player-hosted server"); break;
            }
        }

        void Authenticate(Peer p, byte op, Dictionary<byte, object> prm)
        {
            p.Version = WithoutPunTag(Get<string>(prm, 220) ?? "");
            string uid = Get<string>(prm, 225);
            string query = Get<string>(prm, 216) ?? "";
            p.Code = null;
            foreach (string part in query.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && part.Substring(0, eq) == "code") p.Code = Uri.UnescapeDataString(part.Substring(eq + 1)).Trim().ToUpperInvariant();
            }
            if (!string.IsNullOrEmpty(_s.AppVersion) && p.Version != _s.AppVersion)
            {
                Respond(p, op, ErrCustomAuth, Ver(_s.AppVersion) != Ver(p.Version)
                    ? "The host is running a different version of Decksplash Revived (" + Ver(_s.AppVersion) + "; yours is " + Ver(p.Version) + ")."
                    : "The host has a different GameVersion setting in DeckSplashRevival.ini, so you can't play together.");
                p.CloseSoon();
                return;
            }
            bool generated = string.IsNullOrEmpty(uid);
            p.UserId = generated ? "guest-" + p.Id + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) : uid;
            if (_bannedUsers.Contains(p.UserId) || (p.NetKey != null && _bannedIps.Contains(p.NetKey)))
            {
                Respond(p, op, ErrCustomAuth, "You were removed from this match.");
                p.CloseSoon();
                return;
            }
            p.Authed = true;
            Dictionary<byte, object> res = new Dictionary<byte, object>();
            if (generated) res[225] = p.UserId;
            Respond(p, op, 0, null, res);
        }

        static string Ver(string v) { int plus = v.IndexOf('+'); return plus > 0 ? v.Substring(0, plus) : v; }

        /// <summary>PUN signs in with "gameVersion_PUNversion" (the game's PUN: "..._1.76"): compare the game's part only.</summary>
        public static string WithoutPunTag(string v)
        {
            int u = v.LastIndexOf('_');
            if (u <= 0 || u == v.Length - 1) return v;
            for (int i = u + 1; i < v.Length; i++) if (!char.IsDigit(v[i]) && v[i] != '.') return v;
            return v.Substring(0, u);
        }

        bool IsHost(Peer p) { return _s.AllowRemoteCreate || (p.IsLocal && p.UserId == _s.HostUserId); }

        string Address(Peer p)
        {
            try { IPEndPoint ep = (IPEndPoint)p.Sock.LocalEndPoint; return ep.Address + ":" + ep.Port; }
            catch { return "127.0.0.1:" + _s.Port; }
        }

        /// <summary>Create / Join on the "master" side only hand back the address of the game server (this same
        /// server); the client then reconnects and repeats the request with its player properties.</summary>
        bool IsGameServerRequest(Peer p, Dictionary<byte, object> prm, string room)
        {
            if (prm.ContainsKey(250) || prm.ContainsKey(249)) return true;
            KeyValuePair<string, DateTime> r;
            return p.UserId != null && _redirects.TryGetValue(p.UserId, out r) && r.Key == room && (DateTime.UtcNow - r.Value).TotalSeconds < 30;
        }

        void Redirect(Peer p, byte op, string room)
        {
            if (p.UserId != null) _redirects[p.UserId] = new KeyValuePair<string, DateTime>(room, DateTime.UtcNow);
            Respond(p, op, 0, null, new Dictionary<byte, object> { { 255, room }, { 230, Address(p) } });
        }

        /// <summary>Why this peer may not join the room (null if it may).</summary>
        readonly Dictionary<string, List<DateTime>> _codeFails = new Dictionary<string, List<DateTime>>();   // guessing invite codes

        string JoinProblem(Peer p, out short code)
        {
            code = ErrNoGame;
            if (_room == null && _s.Standby) { code = ErrNoRandomMatch; return "This player isn't hosting a match."; }
            if (_room == null) { code = ErrNoRandomMatch; return "The host hasn't opened the match yet."; }
            if (_bannedUsers.Contains(p.UserId) || (p.NetKey != null && _bannedIps.Contains(p.NetKey))) return "You were removed from this match.";
            if (!string.IsNullOrEmpty(_s.JoinCode) && !IsHost(p))
            {
                if (string.IsNullOrEmpty(p.Code)) return "This match is invite-only. Join it with the invite code from the host.";
                List<DateTime> fails;
                string key = p.NetKey ?? "local";
                if (!_codeFails.TryGetValue(key, out fails)) _codeFails[key] = fails = new List<DateTime>();
                fails.RemoveAll(t => (DateTime.UtcNow - t).TotalSeconds > 60);
                if (fails.Count >= 8) return "Too many wrong invite codes. Wait a minute, then try again.";
                if (p.Code != _s.JoinCode.ToUpperInvariant()) { fails.Add(DateTime.UtcNow); return "Wrong invite code for this match."; }
            }
            if (!_room.IsOpen) { code = ErrGameClosed; return "The match has already started."; }
            int max = _room.MaxPlayers;
            if (max > 0 && _room.Actors.Count >= max) { code = ErrGameFull; return "The match is full (" + max + " players)."; }
            foreach (Actor a in _room.Actors.Values)
                if (a.UserId == p.UserId && a.Peer != null && a.Peer != p && !a.Peer.Closed) { code = ErrGameFull; return "You're already in this match."; }
            return null;
        }

        void Create(Peer p, Dictionary<byte, object> prm)
        {
            string name = Get<string>(prm, 255);
            Actor back = AwayActor(p, name);
            if (back != null) { Rejoin(p, back, OpCreate); return; }
            if (_room != null) { Respond(p, OpCreate, ErrGameExists, "A match is already open on this host."); return; }
            if (!IsHost(p)) { Respond(p, OpCreate, ErrInvalidOp, "Only the host can open the match."); return; }
            if (string.IsNullOrEmpty(name)) name = "dsr-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            if (!IsGameServerRequest(p, prm, name)) { Redirect(p, OpCreate, name); return; }

            Room room = new Room { Name = name };
            PHash props = Get<PHash>(prm, 248);
            if (props != null) room.Props = props.Clone();
            room.Cleanup = GetBool(prm, 241, true);
            room.PublishUserId = GetBool(prm, 239, false);
            if (!room.Props.Contains((byte)255) && _s.MaxPlayers > 0) room.Props.Set((byte)255, (byte)Math.Min(255, _s.MaxPlayers));
            _room = room;
            Info("Match opened: " + name + " (max " + room.MaxPlayers + ")");
            AddActor(p, OpCreate, Get<PHash>(prm, 249));
        }

        void Join(Peer p, Dictionary<byte, object> prm)
        {
            string name = Get<string>(prm, 255);
            Actor back = AwayActor(p, name);
            if (back != null) { Rejoin(p, back, OpJoin); return; }
            short code;
            string problem = JoinProblem(p, out code);
            if (problem == null && name != _room.Name) { code = ErrNoGame; problem = "That match doesn't exist any more."; }
            if (problem != null) { if (code == ErrNoRandomMatch) code = ErrNoGame; Respond(p, OpJoin, code, problem); return; }
            if (!IsGameServerRequest(p, prm, name)) { Redirect(p, OpJoin, name); return; }
            AddActor(p, OpJoin, Get<PHash>(prm, 249));
        }

        void JoinRandom(Peer p, Dictionary<byte, object> prm)
        {
            short code;
            string problem = JoinProblem(p, out code);
            if (problem != null)
            {
                // invite-only / full / started all count as "no match found" for a random join
                Respond(p, OpJoinRandom, ErrNoRandomMatch, problem);
                return;
            }
            Redirect(p, OpJoinRandom, _room.Name);
        }

        void AddActor(Peer p, byte op, PHash props)
        {
            Room room = _room;
            // a stale connection of the same player (crashed and came back) makes room for the new one
            foreach (Actor old in room.Actors.Values.ToArray())
                if (old.UserId == p.UserId && old.Peer != null && old.Peer.Closed) RemoveActor(old, "reconnected");
            Actor a = new Actor { Nr = room.NextActor++, Peer = p, UserId = p.UserId, Ip = p.Ip, Props = props != null ? props.Clone() : new PHash() };
            if (room.PublishUserId) a.Props.Set((byte)253, p.UserId);
            room.Actors[a.Nr] = a;
            p.Actor = a;
            if (room.Master == 0 || IsHost(p) && p.UserId == _s.HostUserId) room.Master = a.Nr;
            room.Props.Set((byte)248, room.Master);     // the server picks the master client: the host

            PHash actorProps = new PHash();
            foreach (Actor x in room.Actors.Values) actorProps.Set(x.Nr, x.Props);
            Respond(p, op, 0, null, new Dictionary<byte, object>
            {
                { 254, a.Nr }, { 252, room.ActorList }, { 249, actorProps }, { 248, room.Props }
            });
            byte[] join = EventFrame(EvJoin, new Dictionary<byte, object> { { 254, a.Nr }, { 249, a.Props }, { 252, room.ActorList } });
            foreach (Actor x in room.Actors.Values) x.Send(join);
            // the room's cached events (instantiated objects, buffered RPCs, ...) for the newcomer
            foreach (CachedEvent ev in room.Cache)
            {
                Dictionary<byte, object> e = new Dictionary<byte, object> { { 254, ev.Actor } };
                if (ev.Data != null) e[245] = ev.Data;
                p.Send(EventFrame(ev.Code, e));
            }
            Info(a.Name + " joined as player " + a.Nr + " (" + room.Actors.Count + " in the match)" + p.From);
            _vote.ActorsChanged();
            UpdateSnapshot();
        }

        void RemoveActor(Actor a, string why)
        {
            Room room = _room;
            if (room == null || !room.Actors.ContainsKey(a.Nr) || room.Actors[a.Nr] != a) return;
            bool host = IsHostActor(a);
            // a match in progress moves to a new host (the players do it themselves); a lobby just closes
            bool migrate = host && !room.IsOpen && room.Actors.Values.Any(x => x != a && !x.Away);
            if (migrate) SendBackup(room, true);   // the freshest copy, still listing the leaving host
            room.Actors.Remove(a.Nr);
            if (a.Peer != null) a.Peer.Actor = null;
            if (room.Cleanup) room.Cache.RemoveAll(e => e.Actor == a.Nr && !e.Global);
            Info(a.Name + " " + why + " (" + room.Actors.Count + " left in the match)");
            if (!host && why == "disconnected") NoteLost(a);
            if (host || room.Actors.Count == 0)
            {
                CloseRoom(host ? "The host left the match." : null, migrate);
                return;
            }
            Dictionary<byte, object> ev = new Dictionary<byte, object> { { 254, a.Nr }, { 252, room.ActorList } };
            if (room.Master == a.Nr)
            {
                room.Master = room.Actors.Keys.First();
                room.Props.Set((byte)248, room.Master);
                ev[203] = room.Master;
            }
            byte[] leave = EventFrame(EvLeave, ev);
            foreach (Actor x in room.Actors.Values) x.Send(leave);
            _vote.ActorsChanged();
            UpdateSnapshot();
        }

        void CloseRoom(string notice, bool migrate = false)
        {
            Room room = _room;
            _room = null;
            if (room == null) return;
            Info("Match closed" + (notice != null ? ": " + notice : "") + (migrate ? " - the players move it to a new host" : ""));
            foreach (Actor x in room.Actors.Values)
            {
                if (x.Peer == null) continue;
                if (notice != null) x.Peer.Send(EventFrame(migrate ? DsrEvents.HostLeaving : DsrEvents.Notice, new Dictionary<byte, object> { { 245, notice }, { 254, 0 } }));
                x.Peer.Actor = null;
                x.Peer.CloseSoon();
            }
            room.Actors.Clear();
            _vote.Reset();
            UpdateSnapshot();
        }

        void Disconnected(Peer p)
        {
            lock (_peers) _peers.Remove(p);
            if (p.Actor != null) RemoveActor(p.Actor, "disconnected");
        }

        void SendGameList(Peer p)
        {
            PHash list = new PHash();
            Room r = _room;
            if (r != null && string.IsNullOrEmpty(_s.JoinCode))
            {
                PHash info = new PHash();
                info.Set((byte)255, (byte)Math.Min(255, r.MaxPlayers));
                info.Set((byte)253, r.IsOpen);
                info.Set((byte)254, true);
                info.Set((byte)252, (byte)Math.Min(255, r.Actors.Count));
                string[] listed = r.Props.GetDecoded((byte)250) as string[];
                if (listed != null) foreach (string k in listed) if (r.Props.Contains(k)) info.Set(k, r.Props.Get(k));
                list.Set(r.Name, info);
            }
            p.Send(EventFrame(EvGameList, new Dictionary<byte, object> { { 222, list } }));
            p.Send(EventFrame(EvAppStats, new Dictionary<byte, object> { { 229, r != null ? r.Actors.Count : 0 }, { 227, 0 }, { 228, r != null ? 1 : 0 } }));
        }

        // ---------------- in the room ----------------
        void RaiseEvent(Peer p, Dictionary<byte, object> prm)
        {
            Actor a = p.Actor;
            Room room = _room;
            if (a == null || room == null) return;
            byte code = GetByte(prm, 244, 0);
            object data;
            prm.TryGetValue(245, out data);
            byte cache = GetByte(prm, 247, 0), receivers = GetByte(prm, 246, 0), group = GetByte(prm, 240, 0);
            int[] targets = Get<int[]>(prm, 252);

            if (code == DsrEvents.VoteRequest) { _vote.Request(a.Nr, data as int[]); return; }
            if (code == DsrEvents.Report) { OnReport(a, data as string); return; }
            if (code == DsrEvents.Probe) { if (p.UploadKbps > 0) a.UploadKbps = p.UploadKbps; return; }
            if (code >= DsrEvents.VoteStatus && code <= DsrEvents.HostLeaving) return;   // only the server sends these

            if (cache == 6) { RemoveFromCache(code, targets, data as PHash); return; }
            if (cache == 7) { room.Cache.RemoveAll(e => !e.Global && !room.Actors.ContainsKey(e.Actor)); return; }
            if (cache >= 10) return;   // cache slices: not used by the game
            if (cache == 4 || cache == 5)
            {
                if (room.Cache.Count < 20000) room.Cache.Add(new CachedEvent { Code = code, Actor = a.Nr, Global = cache == 5, Data = data });
                else Warn("room cache full, event " + code + " not cached");
            }

            Dictionary<byte, object> ev = new Dictionary<byte, object> { { 254, a.Nr } };
            if (data != null) ev[245] = data;
            byte[] frame = EventFrame(code, ev);
            if (targets != null)
            {
                foreach (int t in targets) { Actor x; if (room.Actors.TryGetValue(t, out x)) x.Send(frame); }
                return;
            }
            foreach (Actor x in room.Actors.Values)
            {
                if (receivers == 0 && x == a) continue;
                if (receivers == 2 && x.Nr != room.Master) continue;
                if (group != 0 && !x.AllGroups && !x.Groups.Contains(group)) continue;
                x.Send(frame);
            }
        }

        void RemoveFromCache(byte code, int[] actors, PHash filter)
        {
            Room room = _room;
            room.Cache.RemoveAll(e =>
            {
                if (code != 0 && e.Code != code) return false;
                if (actors != null && Array.IndexOf(actors, e.Actor) < 0) return false;
                if (filter != null)
                {
                    PHash data = e.Data as PHash;
                    if (data == null) return false;
                    foreach (PHash.Entry f in filter.Entries)
                        if (!data.Contains(f.Key) || !P16.SameValue(data.Get(f.Key), f.Value)) return false;
                }
                return true;
            });
        }

        void SetProperties(Peer p, Dictionary<byte, object> prm)
        {
            Room room = _room;
            Actor a = p.Actor;
            if (room == null || a == null) { Respond(p, OpSetProps, ErrNotAllowed, "Not in a match"); return; }
            PHash props = Get<PHash>(prm, 251);
            if (props == null) { Respond(p, OpSetProps, ErrInvalidOp, "No properties"); return; }
            object nrObj;
            int target = prm.TryGetValue(254, out nrObj) && nrObj is int ? (int)nrObj : 0;
            PHash store;
            if (target == 0) store = room.Props;
            else
            {
                Actor t;
                if (!room.Actors.TryGetValue(target, out t)) { Respond(p, OpSetProps, ErrInvalidOp, "No such player"); return; }
                store = t.Props;
            }
            PHash expected = Get<PHash>(prm, 231);
            if (expected != null)
                foreach (PHash.Entry e in expected.Entries)
                    if (!P16.SameValue(store.Get(e.Key), e.Value)) { Respond(p, OpSetProps, ErrInvalidOp, "Expected values didn't match"); return; }
            foreach (PHash.Entry e in props.Entries)
            {
                Raw raw = e.Value as Raw;
                bool delete = e.Value == null || (raw != null && raw.Bytes.Length == 1 && raw.Bytes[0] == 42);
                if (delete) store.Remove(e.Key); else store.Set(e.Key, e.Value, e.KeyRaw);
            }
            if (target == 0 && props.Contains((byte)248))
            {
                object m = props.GetDecoded((byte)248);
                if (m is int && room.Actors.ContainsKey((int)m)) room.Master = (int)m;
                else room.Props.Set((byte)248, room.Master);
            }
            Respond(p, OpSetProps, 0, null);
            byte[] ev = EventFrame(EvPropsChanged, new Dictionary<byte, object> { { 253, target }, { 251, props }, { 254, a.Nr } });
            foreach (Actor x in room.Actors.Values)
                if (x != a || expected != null) x.Send(ev);
            UpdateSnapshot();
        }

        void GetProperties(Peer p)
        {
            Room room = _room;
            if (room == null) { Respond(p, OpGetProps, ErrNotAllowed, "Not in a match"); return; }
            PHash actorProps = new PHash();
            foreach (Actor x in room.Actors.Values) actorProps.Set(x.Nr, x.Props);
            Respond(p, OpGetProps, 0, null, new Dictionary<byte, object> { { 248, room.Props }, { 249, actorProps } });
        }

        void ChangeGroups(Peer p, Dictionary<byte, object> prm)
        {
            Actor a = p.Actor;
            if (a != null)
            {
                object rem, add;
                if (prm.TryGetValue(239, out rem))
                {
                    byte[] r = rem as byte[];
                    if (r == null || r.Length == 0) { a.Groups.Clear(); a.AllGroups = false; }
                    else foreach (byte g in r) a.Groups.Remove(g);
                }
                if (prm.TryGetValue(238, out add))
                {
                    byte[] ad = add as byte[];
                    if (ad == null || ad.Length == 0) a.AllGroups = true;
                    else foreach (byte g in ad) a.Groups.Add(g);
                }
            }
            Respond(p, OpChangeGroups, 0, null);
        }

        // ---------------- vote to kick (used by VoteKick) ----------------
        internal sealed class PlayerView { public int Nr; public string Name; public bool Host; public DateTime Joined; }

        internal List<PlayerView> Players()
        {
            List<PlayerView> l = new List<PlayerView>();
            Room room = _room;
            if (room == null) return l;
            foreach (Actor a in room.Actors.Values)
                if (!a.Away) l.Add(new PlayerView { Nr = a.Nr, Name = a.Name, Host = IsHostActor(a), Joined = a.Joined });
            return l;
        }

        internal void SendTo(int nr, byte code, object data)
        {
            Room room = _room;
            Actor a;
            if (room != null && room.Actors.TryGetValue(nr, out a))
                a.Send(EventFrame(code, new Dictionary<byte, object> { { 245, data }, { 254, 0 } }));
        }

        internal void Broadcast(byte code, object data)
        {
            Room room = _room;
            if (room == null) return;
            byte[] f = EventFrame(code, new Dictionary<byte, object> { { 245, data }, { 254, 0 } });
            foreach (Actor a in room.Actors.Values) a.Send(f);
        }

        /// <summary>Removes a player for the rest of this match (they can't come back in).</summary>
        internal void Kick(int nr, string reason, string logText)
        {
            Room room = _room;
            Actor a;
            if (room == null || !room.Actors.TryGetValue(nr, out a)) return;
            _bannedUsers.Add(a.UserId);
            if (a.Peer != null && a.Peer.NetKey != null) _bannedIps.Add(a.Peer.NetKey);
            a.Send(EventFrame(DsrEvents.Removed, new Dictionary<byte, object> { { 245, reason }, { 254, 0 } }));
            Peer peer = a.Peer;
            RemoveActor(a, logText);
            if (peer != null) peer.CloseSoon();
        }

        /// <summary>For tests: what the server holds.</summary>
        public int CachedEventCount { get { Room r = _room; return r != null ? r.Cache.Count : 0; } }
    }

    /// <summary>The Photon client library's own Diffie-Hellman + AES provider (internal to it, so reached by reflection):
    /// the same code on both ends, so the keys always match.</summary>
    public sealed class PhotonCrypto
    {
        static Type _type;
        static MethodInfo _derive, _decrypt, _encrypt;
        static PropertyInfo _publicKey;
        readonly object _p;

        static void Init()
        {
            if (_type != null) return;
            Type t = typeof(ExitGames.Client.Photon.PhotonPeer).Assembly.GetType("Photon.SocketServer.Security.DiffieHellmanCryptoProvider", true);
            BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _derive = t.GetMethod("DeriveSharedKey", f, null, new[] { typeof(byte[]) }, null);
            _decrypt = t.GetMethod("Decrypt", f, null, new[] { typeof(byte[]), typeof(int), typeof(int) }, null);
            _encrypt = t.GetMethod("Encrypt", f, null, new[] { typeof(byte[]), typeof(int), typeof(int) }, null);
            _publicKey = t.GetProperty("PublicKey", f);
            _type = t;
        }

        public PhotonCrypto()
        {
            Init();
            _p = Activator.CreateInstance(_type, true);
        }

        public byte[] PublicKey { get { return (byte[])_publicKey.GetValue(_p, null); } }
        public void DeriveSharedKey(byte[] other) { _derive.Invoke(_p, new object[] { other }); }
        public byte[] Decrypt(byte[] data, int offset, int count) { return (byte[])_decrypt.Invoke(_p, new object[] { data, offset, count }); }
        public byte[] Encrypt(byte[] data, int offset, int count) { return (byte[])_encrypt.Invoke(_p, new object[] { data, offset, count }); }
    }
}
