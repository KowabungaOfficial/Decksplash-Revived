// Decksplash Revived 1.8 - host migration, server side. Pure .NET 3.5 (tested outside the game).
//
// While a match runs, the host's server keeps every player supplied with a copy of the match as the server holds it
// (room and player properties, the event cache that recreates the skaters and the game's state objects, bans, the
// invite code) plus the order in which players should take over hosting. Each player's game also runs a "standby"
// server on its own port. If the host goes away, the first reachable player in that order restores the copy into its
// standby server and everyone reconnects to it, keeping their player numbers: the game itself only sees the old host
// leave and a new master client take over. The game's own state (scores, paint, timers) is already copied to every
// player continuously by the game, so the new host carries on from there.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DeckSplashRevival.Net
{
    /// <summary>A player's copy of the match, and who hosts next.</summary>
    public sealed class MatchBackup
    {
        public string Room = "", HostUserId = "", JoinCode = "";
        public int Master, NextActor;
        public bool Cleanup, PublishUserId, Internet;
        public byte[] RoomProps;
        public List<BActor> Actors = new List<BActor>();
        public List<BEvent> Cache = new List<BEvent>();
        public List<string> BannedUsers = new List<string>(), BannedIps = new List<string>();
        public List<Candidate> Succession = new List<Candidate>();

        public sealed class BActor { public int Nr; public string UserId = "", Ip = "", Name = ""; public byte[] Props; }
        public sealed class BEvent { public byte Code; public int Actor; public bool Global; public byte[] Data; }
        public sealed class Candidate
        {
            public int Nr;
            public string UserId = "", Name = "";
            public List<string> Endpoints = new List<string>();   // "ip:port", best first
        }

        const string Magic = "DSRB1";

        public byte[] ToBytes()
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m, Encoding.UTF8);
            w.Write(Magic); w.Write(Room); w.Write(HostUserId); w.Write(JoinCode ?? "");
            w.Write(Master); w.Write(NextActor); w.Write(Cleanup); w.Write(PublishUserId); w.Write(Internet);
            Blob(w, RoomProps);
            w.Write(Actors.Count);
            foreach (BActor a in Actors) { w.Write(a.Nr); w.Write(a.UserId ?? ""); w.Write(a.Ip ?? ""); w.Write(a.Name ?? ""); Blob(w, a.Props); }
            w.Write(Cache.Count);
            foreach (BEvent e in Cache) { w.Write(e.Code); w.Write(e.Actor); w.Write(e.Global); Blob(w, e.Data); }
            Strings(w, BannedUsers); Strings(w, BannedIps);
            w.Write(Succession.Count);
            foreach (Candidate c in Succession) { w.Write(c.Nr); w.Write(c.UserId ?? ""); w.Write(c.Name ?? ""); Strings(w, c.Endpoints); }
            w.Flush();
            return m.ToArray();
        }

        public static byte[] Zip(byte[] raw)
        {
            MemoryStream m = new MemoryStream();
            using (GZipStream z = new GZipStream(m, CompressionMode.Compress, true)) z.Write(raw, 0, raw.Length);
            return m.ToArray();
        }

        public static MatchBackup Read(byte[] gz)
        {
            MemoryStream raw = new MemoryStream();
            using (GZipStream z = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress))
            {
                byte[] buf = new byte[8192];
                int n;
                while ((n = z.Read(buf, 0, buf.Length)) > 0) { raw.Write(buf, 0, n); if (raw.Length > 64 * 1024 * 1024) throw new InvalidDataException("backup too big"); }
            }
            raw.Position = 0;
            BinaryReader r = new BinaryReader(raw, Encoding.UTF8);
            if (r.ReadString() != Magic) throw new InvalidDataException("not a match backup");
            MatchBackup b = new MatchBackup();
            b.Room = r.ReadString(); b.HostUserId = r.ReadString(); b.JoinCode = r.ReadString();
            b.Master = r.ReadInt32(); b.NextActor = r.ReadInt32(); b.Cleanup = r.ReadBoolean(); b.PublishUserId = r.ReadBoolean(); b.Internet = r.ReadBoolean();
            b.RoomProps = ReadBlob(r);
            int na = r.ReadInt32();
            for (int i = 0; i < na; i++) b.Actors.Add(new BActor { Nr = r.ReadInt32(), UserId = r.ReadString(), Ip = r.ReadString(), Name = r.ReadString(), Props = ReadBlob(r) });
            int nc = r.ReadInt32();
            for (int i = 0; i < nc; i++) b.Cache.Add(new BEvent { Code = r.ReadByte(), Actor = r.ReadInt32(), Global = r.ReadBoolean(), Data = ReadBlob(r) });
            b.BannedUsers = ReadStrings(r); b.BannedIps = ReadStrings(r);
            int ns = r.ReadInt32();
            for (int i = 0; i < ns; i++) b.Succession.Add(new Candidate { Nr = r.ReadInt32(), UserId = r.ReadString(), Name = r.ReadString(), Endpoints = ReadStrings(r) });
            return b;
        }

        static void Blob(BinaryWriter w, byte[] b) { if (b == null) { w.Write(-1); return; } w.Write(b.Length); w.Write(b); }
        static byte[] ReadBlob(BinaryReader r) { int n = r.ReadInt32(); return n < 0 ? null : r.ReadBytes(n); }
        static void Strings(BinaryWriter w, List<string> l) { w.Write(l.Count); foreach (string s in l) w.Write(s ?? ""); }
        static List<string> ReadStrings(BinaryReader r) { int n = r.ReadInt32(); List<string> l = new List<string>(n); for (int i = 0; i < n; i++) l.Add(r.ReadString()); return l; }

        public bool HasPlayer(string userId) { return Actors.Any(a => a.UserId == userId); }
    }

    public sealed partial class HostServer
    {
        sealed class MigrationInfo { public DateTime Started; public int OldHost; public bool Done; }
        MigrationInfo _migration;
        DateTime _lastBackup = DateTime.MinValue, _lastBackupSent = DateTime.MinValue;
        byte[] _lastBackupRaw;
        readonly Queue<Action> _jobs = new Queue<Action>();
        readonly object _lostLock = new object();
        readonly List<KeyValuePair<DateTime, List<string>>> _lost = new List<KeyValuePair<DateTime, List<string>>>();

        bool IsHostActor(Actor a)
        {
            if (a.UserId != _s.HostUserId) return false;
            return a.Peer == null || a.Peer.IsLocal || _s.AllowRemoteCreate;
        }

        /// <summary>Runs on the server thread and waits for it (state changes from the game's thread).</summary>
        bool OnWorker(Action job, int timeoutMs = 3000)
        {
            ManualResetEvent done = new ManualResetEvent(false);
            Exception failure = null;
            lock (_inbox)
            {
                _jobs.Enqueue(() => { try { job(); } catch (Exception e) { failure = e; } finally { done.Set(); } });
                Monitor.Pulse(_inbox);
            }
            bool ok = done.WaitOne(timeoutMs);
            if (failure != null) throw failure;
            return ok;
        }

        void RunJobs()
        {
            while (true)
            {
                Action a;
                lock (_inbox) { if (_jobs.Count == 0) return; a = _jobs.Dequeue(); }
                a();
            }
        }

        // ---------------- "are you hosting this match?" ----------------
        internal byte[] StatusReply(string room)
        {
            byte status;
            string text = "";
            Room cur = _room;
            if (cur != null && cur.Name == room && !_s.Standby) status = HostStatus.Hosting;
            else if (_s.Standby && _s.StandbyStatus != null)
            {
                KeyValuePair<byte, string> r;
                try { r = _s.StandbyStatus(room); } catch { r = new KeyValuePair<byte, string>(HostStatus.Standby, ""); }
                status = r.Key; text = r.Value ?? "";
            }
            else status = _s.Standby ? HostStatus.Standby : HostStatus.None;
            byte[] t = Encoding.UTF8.GetBytes(text);
            byte[] reply = new byte[4 + t.Length];
            reply[0] = 0xD5; reply[1] = status; reply[2] = (byte)(t.Length >> 8); reply[3] = (byte)t.Length;
            Buffer.BlockCopy(t, 0, reply, 4, t.Length);
            return reply;
        }

        /// <summary>Asks the game at host:port about a match. False if nothing answered in time.</summary>
        public static bool Query(string host, int port, string room, int timeoutMs, out byte status, out string text)
        {
            status = HostStatus.None; text = "";
            try
            {
                using (TcpClient c = new TcpClient())
                {
                    IAsyncResult ar = c.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                    c.EndConnect(ar);
                    c.ReceiveTimeout = timeoutMs; c.SendTimeout = timeoutMs; c.NoDelay = true;
                    NetworkStream ns = c.GetStream();
                    byte[] q = Encoding.UTF8.GetBytes(room ?? "");
                    byte[] msg = new byte[3 + q.Length];
                    msg[0] = 0xD5; msg[1] = (byte)(q.Length >> 8); msg[2] = (byte)q.Length;
                    Buffer.BlockCopy(q, 0, msg, 3, q.Length);
                    ns.Write(msg, 0, msg.Length);
                    byte[] head = new byte[4];
                    if (!ReadAll(ns, head, 4) || head[0] != 0xD5) return false;
                    int n = (head[2] << 8) | head[3];
                    byte[] t = new byte[n];
                    if (!ReadAll(ns, t, n)) return false;
                    status = head[1];
                    text = Encoding.UTF8.GetString(t);
                    return true;
                }
            }
            catch { return false; }
        }

        static bool ReadAll(Stream s, byte[] b, int n)
        {
            int off = 0;
            while (off < n) { int got = s.Read(b, off, n - off); if (got <= 0) return false; off += got; }
            return true;
        }

        // ---------------- what players tell us about themselves ----------------
        void OnReport(Actor a, string report)
        {
            if (string.IsNullOrEmpty(report)) return;
            int oldPort = a.StandbyPort;
            foreach (string part in report.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq), v = part.Substring(eq + 1);
                int n;
                switch (k)
                {
                    case "port": if (int.TryParse(v, out n) && n > 0 && n < 65536) a.StandbyPort = n; break;
                    case "lan": IPAddress ip; if (IPAddress.TryParse(v, out ip)) a.LanIp = v; break;
                    case "ext": if (IPAddress.TryParse(v, out ip)) a.ExtIp = v; break;
                    case "p2p": if (v.StartsWith("/") && v.IndexOf("/p2p/", StringComparison.Ordinal) >= 0 && v.Length < 400) a.P2p = v; break;
                    case "rtt": if (int.TryParse(v, out n)) a.Rtt = n; break;
                    case "var": if (int.TryParse(v, out n)) a.RttVar = n; break;
                }
            }
            if (a.StandbyPort > 0 && a.Peer != null && a.Peer.TunnelPeer != null) a.Reachable = 0;   // over P2P: no address to check
            else if (a.StandbyPort > 0 && (a.StandbyPort != oldPort || a.Reachable < 0))
            {
                // can the host reach this player's standby server? (a fair sign that other players can too)
                Actor target = a;
                string ip = a.Peer != null && a.Peer.IsLocal ? "127.0.0.1" : a.Ip;
                int port = a.StandbyPort;
                new Thread(() =>
                {
                    byte st; string tx;
                    target.Reachable = Query(ip, port, "", 1500, out st, out tx) ? 1 : 0;
                }) { IsBackground = true, Name = "DSR reach check" }.Start();
            }
        }

        static List<string> Endpoints(Actor a)
        {
            List<string> l = new List<string>();
            if (a.StandbyPort <= 0) return l;
            string port = ":" + a.StandbyPort;
            bool loop = a.Peer != null && a.Peer.IsLoopback, local = loop && a.Peer.IsLocal;
            if (!loop && !string.IsNullOrEmpty(a.Ip) && a.Ip != "?") l.Add(a.Ip + port);
            if (!string.IsNullOrEmpty(a.LanIp)) l.Add(a.LanIp + port);
            if (!string.IsNullOrEmpty(a.ExtIp)) l.Add(a.ExtIp + port);
            if (local) l.Add("127.0.0.1" + port);
            if (!string.IsNullOrEmpty(a.P2p)) l.Add("p2p:" + a.P2p);   // through the P2P network (last: it takes longer)
            return l.Distinct().ToList();
        }

        /// <summary>Who should host next, best first: reachable, enough upload speed, steady low ping, longest in the match.</summary>
        List<Actor> Succession(Room room)
        {
            return room.Actors.Values
                .Where(a => !a.Away && !IsHostActor(a) && a.StandbyPort > 0)
                .OrderByDescending(a => a.Reachable == 1)
                .ThenByDescending(a => a.UploadKbps < 0 || a.UploadKbps >= 1500)
                .ThenBy(a => a.Rtt < 0 ? 100000 : a.Rtt + 2 * a.RttVar)
                .ThenBy(a => a.Joined)
                .ThenBy(a => a.Nr)
                .ToList();
        }

        MatchBackup BuildBackup(Room room)
        {
            MatchBackup b = new MatchBackup
            {
                Room = room.Name, HostUserId = _s.HostUserId, JoinCode = _s.JoinCode ?? "", Master = room.Master, NextActor = room.NextActor,
                Cleanup = room.Cleanup, PublishUserId = room.PublishUserId, Internet = _s.Internet, RoomProps = P16.Encode(room.Props),
                BannedUsers = _bannedUsers.ToList(), BannedIps = _bannedIps.ToList(),
            };
            foreach (Actor a in room.Actors.Values)
                b.Actors.Add(new MatchBackup.BActor { Nr = a.Nr, UserId = a.UserId, Ip = a.Ip, Name = a.Name, Props = P16.Encode(a.Props) });
            foreach (CachedEvent e in room.Cache)
                b.Cache.Add(new MatchBackup.BEvent { Code = e.Code, Actor = e.Actor, Global = e.Global, Data = P16.Encode(e.Data) });
            foreach (Actor a in Succession(room))
                b.Succession.Add(new MatchBackup.Candidate { Nr = a.Nr, UserId = a.UserId, Name = a.Name, Endpoints = Endpoints(a) });
            return b;
        }

        void SendBackup(Room room, bool force)
        {
            byte[] raw = BuildBackup(room).ToBytes();
            bool same = _lastBackupRaw != null && raw.Length == _lastBackupRaw.Length && raw.SequenceEqual(_lastBackupRaw);
            if (same && !force && (DateTime.UtcNow - _lastBackupSent).TotalSeconds < 5) return;
            _lastBackupRaw = raw;
            _lastBackupSent = DateTime.UtcNow;
            byte[] frame = EventFrame(DsrEvents.Backup, new Dictionary<byte, object> { { 245, MatchBackup.Zip(raw) }, { 254, 0 } });
            foreach (Actor a in room.Actors.Values)
                if (!a.Away && !IsHostActor(a)) a.Send(frame);
        }

        void MigrationTick()
        {
            RunJobs();
            Room room = _room;
            if (room == null || _s.Standby) return;
            if ((DateTime.UtcNow - _lastBackup).TotalMilliseconds >= _s.BackupMillis)
            {
                _lastBackup = DateTime.UtcNow;
                if (room.Actors.Values.Count(x => !x.Away) >= 2) SendBackup(room, false);
            }
            MigrationInfo m = _migration;
            if (m != null && !m.Done)
            {
                bool allBack = room.Actors.Values.All(x => !x.Away);
                if (allBack || (DateTime.UtcNow - m.Started).TotalSeconds > _s.MigrationGraceSeconds)
                {
                    m.Done = true;
                    foreach (Actor x in room.Actors.Values.Where(x => x.Away).ToArray()) RemoveActor(x, "didn't come back after the host change");
                    if (_room != null) Info("Host change complete: " + _room.Actors.Count + " player(s) in the match");
                }
            }
        }

        // ---------------- taking over ----------------
        /// <summary>Turns this standby server into the match's new host, from a player's copy of the match.</summary>
        public bool Restore(MatchBackup b, string myUserId, out string error)
        {
            string err = null;
            bool ran = OnWorker(() => err = RestoreNow(b, myUserId));
            error = ran ? err : "the server didn't respond";
            return ran && err == null;
        }

        string RestoreNow(MatchBackup b, string myUserId)
        {
            if (_room != null) return "already hosting a match";
            if (!b.HasPlayer(myUserId)) return "you aren't in that match";
            Room room = new Room { Name = b.Room, NextActor = b.NextActor, Cleanup = b.Cleanup, PublishUserId = b.PublishUserId };
            room.Props = (b.RoomProps != null ? new P16.Reader(b.RoomProps, 0).Typed() as PHash : null) ?? new PHash();
            foreach (MatchBackup.BActor x in b.Actors)
            {
                PHash props = x.Props != null ? new P16.Reader(x.Props, 0).Typed() as PHash : null;
                room.Actors[x.Nr] = new Actor { Nr = x.Nr, UserId = x.UserId, Ip = x.Ip, Props = props ?? new PHash(), Peer = null };
            }
            foreach (MatchBackup.BEvent e in b.Cache)
                room.Cache.Add(new CachedEvent { Code = e.Code, Actor = e.Actor, Global = e.Global, Data = e.Data != null ? new P16.Reader(e.Data, 0).Typed() : null, FromBackup = true });
            int oldHost = 0;
            Actor old = room.Actors.Values.FirstOrDefault(a => a.UserId == b.HostUserId);
            if (old != null)
            {
                oldHost = old.Nr;
                room.Actors.Remove(old.Nr);
                if (room.Cleanup) room.Cache.RemoveAll(e => e.Actor == old.Nr && !e.Global);
            }
            Actor me = room.Actors.Values.First(a => a.UserId == myUserId);
            room.Master = me.Nr;
            room.Props.Set((byte)248, me.Nr);
            _s.HostUserId = myUserId;
            _s.JoinCode = b.JoinCode;
            _s.Internet = b.Internet;
            _s.Standby = false;
            foreach (string u in b.BannedUsers) _bannedUsers.Add(u);
            foreach (string ip in b.BannedIps) _bannedIps.Add(ip);
            _room = room;
            _migration = new MigrationInfo { Started = DateTime.UtcNow, OldHost = oldHost };
            _lastBackup = DateTime.MinValue;
            _lastBackupRaw = null;
            _vote.Reset();
            Info("Took over the match " + room.Name + " as the new host: " + room.Actors.Count + " player(s) to come back, " + room.Cache.Count + " cached event(s)");
            UpdateSnapshot();
            return null;
        }

        Actor AwayActor(Peer p, string roomName)
        {
            Room room = _room;
            MigrationInfo m = _migration;
            if (room == null || m == null || m.Done || p.UserId == null) return null;
            if (roomName != null && roomName != room.Name) return null;
            return room.Actors.Values.FirstOrDefault(a => a.Away && a.UserId == p.UserId);
        }

        /// <summary>A player coming back after the host change: same player number, the old host's departure so their game
        /// hands the match to the new master, and of the cached events only those this server got while the player was
        /// still away (their game already has everything from before the change; replaying that would double skaters).</summary>
        void Rejoin(Peer p, Actor a, byte op)
        {
            Room room = _room;
            a.Peer = p;
            p.Actor = a;
            a.Ip = p.Ip;
            a.Joined = DateTime.UtcNow;
            a.Reachable = -1;
            PHash actorProps = new PHash();
            foreach (Actor x in room.Actors.Values) actorProps.Set(x.Nr, x.Props);
            Respond(p, op, 0, null, new Dictionary<byte, object> { { 254, a.Nr }, { 252, room.ActorList }, { 249, actorProps }, { 248, room.Props }, { DsrEvents.MatchClock, ServerTime } });
            if (_migration != null && _migration.OldHost > 0)
                p.Send(EventFrame(EvLeave, new Dictionary<byte, object> { { 254, _migration.OldHost }, { 252, room.ActorList }, { 203, room.Master } }));
            int missed = 0;
            foreach (CachedEvent ev in room.Cache)
            {
                if (ev.FromBackup) continue;
                Dictionary<byte, object> e = new Dictionary<byte, object> { { 254, ev.Actor } };
                if (ev.Data != null) e[245] = ev.Data;
                p.Send(EventFrame(ev.Code, e));
                missed++;
            }
            Info(a.Name + " is back as player " + a.Nr + " after the host change" + (missed > 0 ? " (" + missed + " event(s) from while they were away)" : "") + p.From);
            _vote.ActorsChanged();
            UpdateSnapshot();
        }

        // ---------------- the old host noticing it was left behind ----------------
        void NoteLost(Actor a)
        {
            List<string> e = Endpoints(a);
            if (e.Count == 0) return;
            lock (_lostLock)
            {
                _lost.RemoveAll(x => (DateTime.UtcNow - x.Key).TotalSeconds > 60);
                _lost.Add(new KeyValuePair<DateTime, List<string>>(DateTime.UtcNow, e));
            }
        }

        /// <summary>Standby addresses of players whose connection dropped (not left) in the last <paramref name="seconds"/>.</summary>
        public List<string> RecentlyLost(int seconds)
        {
            lock (_lostLock) return _lost.Where(x => (DateTime.UtcNow - x.Key).TotalSeconds <= seconds).SelectMany(x => x.Value).Distinct().ToList();
        }

        /// <summary>Players connected right now, not counting the host.</summary>
        public int RemotePlayers
        {
            get
            {
                Room r = _room;
                if (r == null) return 0;
                try { return r.Actors.Values.Count(a => !a.Away && !IsHostActor(a)); } catch { return 0; }
            }
        }

        public string RoomName { get { Room r = _room; return r != null ? r.Name : null; } }
        public bool MigrationPending { get { MigrationInfo m = _migration; return m != null && !m.Done; } }
    }
}
