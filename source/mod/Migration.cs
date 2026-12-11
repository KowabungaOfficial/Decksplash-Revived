// Decksplash Revived 1.8 - automatic host migration, game side.
//
// Every player in an online match runs a small standby server (the same match server the host runs, idle) and keeps
// the latest copy of the match the host sends (mod/Net/HostMigration.cs). When the connection to the host drops in
// the middle of a match, PUN would normally tear the room down; instead the mod keeps the game running, shows
// "Migrating Host...", and the players agree on the new host from the order in the copy (best connection first):
// the first player in that order who is still there restores the copy into their standby server, and everyone's PUN
// reconnects to it and re-enters the room with the same player number. The game then just sees the old host leave
// and a new master client take over, which it already handles (its state is mirrored to every player all along).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Threading;
using UnityEngine;
using ExitGames.Client.Photon;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    /// <summary>The bits of PUN that host migration needs, reached by reflection.</summary>
    static class Pun
    {
        static FieldInfo _npField;
        public static object Peer
        {
            get
            {
                if (_npField == null) _npField = typeof(PhotonNetwork).GetField("networkingPeer", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                return _npField != null ? _npField.GetValue(null) : null;
            }
        }
        public static PhotonPeer Photon { get { return Peer as PhotonPeer; } }

        public static FieldInfo Field(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        static PropertyInfo Prop(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (p != null) return p;
            }
            return null;
        }

        public static void SetState(ClientState s)
        {
            object np = Peer;
            Prop(np.GetType(), "State").GetSetMethod(true).Invoke(np, new object[] { s });
        }

        public static void SetMasterServerAddress(string address)
        {
            object np = Peer;
            PropertyInfo p = Prop(np.GetType(), "MasterServerAddress");
            if (p != null) p.GetSetMethod(true).Invoke(np, new object[] { address });
        }

        /// <summary>Connects PUN straight to a "game server" (the new host): PUN authenticates and re-enters its room by itself.</summary>
        public static bool ConnectGameServer(string address)
        {
            object np = Peer;
            Field(np.GetType(), "didAuthenticate").SetValue(np, false);
            MethodInfo m = np.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .First(x => x.Name == "Connect" && x.GetParameters().Length == 2 && x.GetParameters()[1].ParameterType.Name == "ServerConnection");
            return (bool)m.Invoke(np, new object[] { address, Enum.ToObject(m.GetParameters()[1].ParameterType, 1) });
        }

        static object PeerBase { get { PhotonPeer p = Photon; return p == null ? null : Field(typeof(PhotonPeer), "peerBase").GetValue(p); } }

        /// <summary>The offset that turns the local clock into the match clock (PUN resets it on every connect).</summary>
        public static int ClockOffset
        {
            get { object b = PeerBase; return (int)Field(b.GetType(), "serverTimeOffset").GetValue(b); }
            set
            {
                object b = PeerBase;
                Field(b.GetType(), "serverTimeOffset").SetValue(b, value);
                Field(b.GetType(), "serverTimeOffsetIsAvailable").SetValue(b, true);
            }
        }

        /// <summary>Lets PUN handle a connection status the normal way (used when giving up on a migration).</summary>
        public static void RaiseStatus(StatusCode code)
        {
            object np = Peer;
            np.GetType().GetMethod("OnStatusChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(np, new object[] { code });
        }

        /// <summary>Closes the connection without PUN treating it as leaving (its state is put back as it was).</summary>
        public static void DropConnection()
        {
            try
            {
                PhotonPeer p = Photon;
                if (p == null || p.PeerState == PeerStateValue.Disconnected) return;
                ClientState before = PhotonNetwork.connectionStateDetailed;
                p.Disconnect();
                SetState(before == ClientState.Disconnecting ? ClientState.Joined : before);
            }
            catch { }
        }
    }

    /// <summary>This player's standby server, the host's latest copy of the match, and what we tell the host about ourselves.</summary>
    public static class Standby
    {
        public static HostServer Server { get; private set; }
        public static MatchBackup Backup { get; private set; }
        public static string HostUserId;           // whose server we're playing on now
        /// <summary>The host told us it's leaving a running match.</summary>
        public static bool HostLeaving { get { return _stLeaving; } set { _stLeaving = value; } }
        static volatile bool _stLeaving;           // (the standby server's thread reads it too)
        static string _room;
        static float _enteredRoomAt = -1f, _nextReport;
        static bool _probeSent;
        static volatile string _ext = "";
        static volatile UpnpResult _upnp;
        static int _upnpPort;
        static bool _upnpTried;
        // what the server thread may read
        static volatile string _stRoom, _stHost, _stAddr;
        static volatile int _stHeardTick;
        static volatile bool _stMigrating;
        static int _worldStandby;                  // the standby port the P2P node passes players on to (0 = none)

        public static int Port { get { HostServer s = Server; return s != null ? s.Port : 0; } }

        public static void OnBackup(byte[] gz)
        {
            try
            {
                MatchBackup b = MatchBackup.Read(gz);
                if (PhotonNetwork.room != null && b.Room != PhotonNetwork.room.name) return;
                Backup = b;
                HostUserId = b.HostUserId;
            }
            catch (Exception e) { Log.Exception("match copy", e); }
        }

        static bool StartServer()
        {
            Config.EnsureLoaded();
            for (int i = 0; i < 12; i++)
            {
                int port = Config.HostPort + 2 * i;   // (HostPort + 1 is the match-finding port)
                HostServer s = new HostServer(new HostSettings
                {
                    Port = port, AppVersion = Runtime.NetVersion, HostUserId = Identity.Id, HostName = Identity.Name, MaxPlayers = 12,
                    Standby = true, StandbyStatus = Status,
                });
                string err;
                if (s.Start(out err)) { Server = s; return true; }
            }
            Log.Warn("No free port for a standby server: this PC can't take over as host if the host leaves");
            return false;
        }

        public static void Stop(string why)
        {
            if (Server != null) Server.Stop(why);
            Server = null;
            Backup = null;
            HostUserId = null;
            HostLeaving = false;
            _room = null; _enteredRoomAt = -1f; _probeSent = false;
            if (_upnp != null) { UpnpResult u = _upnp; int port = _upnpPort; _upnp = null; ThreadPool.QueueUserWorkItem(delegate { try { Upnp.Close(u, port); } catch { } }); }
            _upnpTried = false; _ext = "";
            if (_worldStandby != 0) { _worldStandby = 0; World.Standby(0, false); }
        }

        /// <summary>The standby server becomes the match's host (host migration): hand it over to NetLink.</summary>
        public static HostServer TakeServer() { HostServer s = Server; Server = null; return s; }

        static KeyValuePair<byte, string> Status(string room)
        {
            // moving the match, or the host said it's leaving: "I still hear the old host" would be out of date
            if (_stMigrating || _stLeaving) return new KeyValuePair<byte, string>(HostStatus.Standby, "");
            if (_stRoom != null && _stRoom == room && unchecked(Environment.TickCount - _stHeardTick) < 2500)
                return new KeyValuePair<byte, string>(HostStatus.Elsewhere, (_stHost ?? "") + "|" + (_stAddr ?? ""));
            return new KeyValuePair<byte, string>(HostStatus.Standby, "");
        }

        public static void Tick()
        {
            bool inMatchRoom = NetLink.Online && PhotonNetwork.inRoom && !NetLink.Hosting;
            if (Migration.Active) { _stMigrating = true; return; }
            _stMigrating = false;
            if (!inMatchRoom)
            {
                if (Server != null && !NetLink.Active) Stop("left the online match");
                _stRoom = null;
                return;
            }
            if (Server == null && !StartServer()) return;
            string room = PhotonNetwork.room.name;
            if (room != _room) { _room = room; _enteredRoomAt = Time.unscaledTime; _nextReport = Time.unscaledTime + 1f; _probeSent = false; }
            PhotonPeer peer = Pun.Photon;
            _stRoom = room;
            _stHost = HostUserId;
            _stAddr = NetLink.MasterAddress;
            if (peer != null) _stHeardTick = peer.TimestampOfLastSocketReceive;

            if (Backup != null && Backup.Internet && !_upnpTried) OpenRouterPort();
            // players behind a router (no open port) are reached through the P2P network
            if (World.Running && _worldStandby != Port) { _worldStandby = Port; World.Standby(Port, true); }
            if (Time.unscaledTime >= _nextReport)
            {
                _nextReport = Time.unscaledTime + 5f;
                int var = peer != null ? peer.RoundTripTimeVariance : 0;
                string reach = World.Running ? World.ReachMe : null;
                string report = "port=" + Port + ";lan=" + NetAddresses.LanAddress() + (_ext.Length > 0 ? ";ext=" + _ext : "") + ";rtt=" + PhotonNetwork.GetPing() + ";var=" + var
                              + (reach != null ? ";p2p=" + reach : "");
                PhotonNetwork.RaiseEvent(DsrEvents.Report, report, true, null);
            }
            if (!_probeSent && Time.unscaledTime - _enteredRoomAt > 3f)
            {
                _probeSent = true;
                PhotonNetwork.RaiseEvent(DsrEvents.Probe, new byte[32 * 1024], true, null);   // the host times it: upload speed
            }
        }

        static void OpenRouterPort()
        {
            _upnpTried = true;
            int port = Port;
            _upnpPort = port;
            IPAddress lan = NetAddresses.LanAddress();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    UpnpResult r = Upnp.Open(port, lan, 2500, 0);
                    if (r.Mapped) { _upnp = r; if (!string.IsNullOrEmpty(r.ExternalIp)) _ext = r.ExternalIp; Debug.Log("[DSR] Standby port " + port + " opened on the router (for taking over as host)"); }
                }
                catch { }
            });
        }

        public static void OnApplicationQuit()
        {
            try { if (Server != null) Server.Stop("game closing"); if (_upnp != null) Upnp.Close(_upnp, _upnpPort); } catch { }
        }
    }

    public static class Migration
    {
        enum Phase { CheckOldHost, Candidate, Connecting }

        public static bool Active { get; private set; }
        static Phase _phase;
        static MatchBackup _backup;
        static string _me, _oldHost, _why;
        static int _clockOffset;
        static float _started, _phaseStart, _candidateDeadline;
        static int _cand;
        static List<string> _targets = new List<string>();
        static string _target, _targetHostId;
        static int _attempts;
        static bool _joinOk, _attemptFailed, _iAmHost, _takeOverBots, _needConnect, _hostLeft;
        static float _connectStart;
        static Probe _probe;
        static readonly OverlayBanner _banner = new OverlayBanner("DSR_MigrationBanner", -200f);
        static string _bannerText;
        static float _bannerUntil;

        static readonly HashSet<int> LostCodes = new HashSet<int> { 1022, 1023, 1025, 1026, 1039, 1040, 1041, 1042, 1043 };

        // ---------------- PUN hooks ----------------
        /// <summary>NetworkingPeer.OnStatusChanged: true = PUN must not handle this one.</summary>
        static bool _givingUp;

        public static bool OnPeerStatus(object np, object statusObj)
        {
            int code = Convert.ToInt32(statusObj);
            if (_givingUp) return false;
            if (Active)
            {
                if (_phase != Phase.Connecting) return true;    // the old connection's leftovers, or sends while disconnected
                if (code == 1024 || code == 1048) return false; // connected / encrypted: PUN goes on to sign in and re-enter the room
                if (LostCodes.Contains(code) || code == 1049) { _attemptFailed = true; return true; }
                return true;
            }
            if (!LostCodes.Contains(code)) return false;
            string why;
            if (!ShouldMigrate(out why)) { if (why != null) Log.Info("Not moving the match: " + why); return false; }
            Begin(code);
            return true;
        }

        /// <summary>NetworkingPeer.OnOperationResponse during a migration: true = PUN must not handle it.</summary>
        public static bool OnOpResponse(OperationResponse r)
        {
            if (!Active || _phase != Phase.Connecting) return false;
            if (r.ReturnCode == 0)
            {
                if (r.OperationCode == 226 || r.OperationCode == 227) { _joinOk = true; ResyncClock(r); }
                return false;
            }
            if (r.OperationCode == 253 || r.OperationCode == 252 || r.OperationCode == 248)
            {
                Log.Info("New host turned away game traffic sent before signing in (op " + r.OperationCode + "): carrying on");
                return true;   // only sign-in and joining the room decide whether reconnecting worked
            }
            Log.Warn("New host refused: " + r.DebugMessage + " (op " + r.OperationCode + ")");
            _attemptFailed = true;
            return true;   // not PUN's usual "go back to the master server"
        }

        public static bool OnPeerDebug(object level, string message)
        {
            // while the old host is gone, every send fails: don't fill the log with it
            return Active && message != null && message.StartsWith("Cannot send");
        }

        static bool ShouldMigrate(out string why)
        {
            why = null;
            if (!NetLink.Active || PhotonNetwork.offlineMode) return false;
            if (NetLink.ExpectingDisconnect) return false;
            if (PhotonNetwork.connectionStateDetailed != ClientState.Joined) return false;
            if (NetLink.Hosting) { why = "this PC is the host"; return false; }
            if (NetLink.Removed) { why = "we were removed from the match"; return false; }
            if (!NetLink.MatchRunning) { why = "no match in progress"; return false; }
            MatchBackup b = Standby.Backup;
            if (b == null || PhotonNetwork.room == null || b.Room != PhotonNetwork.room.name) { why = "no copy of this match from the host yet"; return false; }
            if (Standby.Server == null && !b.Succession.Any(c => c.UserId != Identity.Id)) { why = "nobody can take over"; return false; }
            return true;
        }

        // ---------------- the migration ----------------
        static void Begin(int code)
        {
            Active = true;
            _backup = Standby.Backup;
            _me = Identity.Id;
            _oldHost = _backup.HostUserId;
            _hostLeft = Standby.HostLeaving;
            _why = _hostLeft ? "the host left" : "lost the connection to the host (" + (StatusCode)code + ")";
            _started = Time.unscaledTime;
            _iAmHost = false; _takeOverBots = false;
            _attempts = 0;
            try { _clockOffset = Pun.ClockOffset; } catch (Exception e) { Log.Exception("match clock", e); }
            Log.Warn("Host migration started: " + _why + ". Next in line: " + string.Join(", ", _backup.Succession.Select(c => c.Name).ToArray()));
            ShowBanner("<b>MIGRATING HOST...</b>\n" + (Standby.HostLeaving ? "The host left. " : "Lost the host. ") + "Moving the match to a new host.");
            _phase = Phase.CheckOldHost;
            _phaseStart = Time.unscaledTime;
            // (the work starts on the next frame, not inside PUN's callback)
            _probe = Standby.HostLeaving ? null : Probe.Start(new List<string> { NetLink.MasterAddress }, _backup.Room, 2);
        }

        static void StartCandidates() { _cand = -1; NextCandidate(); }

        static void NextCandidate()
        {
            _cand++;
            _phase = Phase.Candidate;
            _phaseStart = Time.unscaledTime;
            if (_cand >= _backup.Succession.Count) { Fail("Couldn't move the match to a new host."); return; }
            MatchBackup.Candidate c = _backup.Succession[_cand];
            if (c.UserId == _me) { TakeOver(); return; }
            _targets = c.Endpoints.ToList();
            bool p2pOnly = _targets.Count > 0 && _targets.All(x => x.StartsWith("p2p:"));
            _candidateDeadline = Time.unscaledTime + (p2pOnly ? 22f : _cand == 0 ? 10f : 6f);
            _targetHostId = c.UserId;
            ShowBanner("<b>MIGRATING HOST...</b>\nMoving the match to " + Esc(c.Name) + ".");
            _probe = Probe.Start(_targets, _backup.Room, 1);
        }

        static void TakeOver()
        {
            HostServer s = Standby.Server;
            if (s == null) { Log.Warn("Our turn to host, but there's no standby server"); NextCandidate(); return; }
            string err;
            s.SetClock(unchecked(_clockOffset + Environment.TickCount));
            if (!s.Restore(_backup, _me, out err)) { Log.Warn("Couldn't take over as host: " + err); NextCandidate(); return; }
            NetLink.BecomeHost(Standby.TakeServer());
            _iAmHost = true;
            _attempts = 0;
            ShowBanner("<b>MIGRATING HOST...</b>\nYou're the new host.");
            Connect("127.0.0.1:" + s.Port, _me);
        }

        static void Connect(string address, string hostId)
        {
            _phase = Phase.Connecting;
            _phaseStart = _connectStart = Time.unscaledTime;
            _target = address;
            _targetHostId = hostId;
            _joinOk = _attemptFailed = false;
            _needConnect = true;   // as soon as the old connection has fully closed
        }

        static void ConnectNow()
        {
            _needConnect = false;
            _connectStart = Time.unscaledTime;
            _attempts++;
            string address = _target;
            Log.Info("Reconnecting to the new host at " + address);
            try
            {
                if (!Pun.ConnectGameServer(address)) { _attemptFailed = true; return; }
                Pun.ClockOffset = _clockOffset;   // keep the match clock running smoothly (PUN resets it on connect)
            }
            catch (Exception e) { Log.Exception("reconnect", e); _attemptFailed = true; }
        }

        static void AttemptFailed()
        {
            Pun.DropConnection();
            try { Pun.SetState(ClientState.Joined); } catch (Exception e) { Log.Exception("PUN state", e); }
            if (_iAmHost)
            {
                if (_attempts < 4) { Connect(_target, _me); return; }
                Fail("Couldn't connect to your own new match server.");
                return;
            }
            // try the same new host a few more times (it may still be restoring), then go back to asking around
            _phase = Phase.Candidate;
            if (_attempts < 3) { Connect(_target, _targetHostId); return; }
            _probe = Probe.Start(_targets, _backup.Room, 1);
        }

        public static void Tick()
        {
            if (_bannerText != null && !Active && Time.unscaledTime > _bannerUntil) ShowBanner(null);
            if (_takeOverBots && PhotonNetwork.isMasterClient)
            {
                _takeOverBots = false;
                int n = Bots.TakeOver();
                if (n > 0) Log.Info("Took over " + n + " bot(s)");
            }
            if (!Active) return;
            try { Step(); }
            catch (Exception e) { Log.Exception("host migration", e); Fail("Couldn't move the match to a new host."); }
        }

        static void Step()
        {
            float timeLimit = _backup != null && _backup.Succession.Any(c => c.Endpoints.Any(x => x.StartsWith("p2p:"))) ? 100f : 60f;
            if (Time.unscaledTime - _started > timeLimit) { Fail("Couldn't move the match to a new host in time."); return; }
            if (!NetLink.MatchRunning && _phase != Phase.Connecting) { Fail("The match ended while moving to a new host."); return; }
            switch (_phase)
            {
                case Phase.CheckOldHost:
                    {
                        if (_probe == null) { StartCandidates(); return; }   // the host said it was leaving
                        if (!_probe.Done) return;
                        Probe.Answer a = _probe.Best;
                        if (a != null && a.Status == HostStatus.Hosting) { Fail("Lost the connection to the host."); return; }   // the host is fine: it's our connection
                        bool network = true;
                        try { network = NetworkInterface.GetIsNetworkAvailable(); } catch { }
                        if (!network) { Fail("Lost the connection: your network is down."); return; }
                        StartCandidates();
                        return;
                    }
                case Phase.Candidate:
                    {
                        if (_probe == null) return;
                        if (!_probe.Done) return;
                        Probe.Answer a = _probe.Best;
                        if (a != null && a.Status == HostStatus.Hosting) { _attempts = 0; Connect(a.Endpoint, _targetHostId); return; }
                        if (a != null && a.Status == HostStatus.Elsewhere)
                        {
                            string[] parts = a.Text.Split(new[] { '|' }, 2);
                            string hostId = parts[0], addr = parts.Length > 1 ? parts[1] : "";
                            if (hostId == _oldHost && !_hostLeft) { Fail("Lost the connection to the host."); return; }   // the others still hear the old host
                            if (hostId == _oldHost)
                            {
                                // the host said it was leaving, so this player just hasn't noticed yet: ask again
                                if (Time.unscaledTime < Mathf.Max(_candidateDeadline, _phaseStart + 20f)) { _probe = Probe.Start(_targets, _backup.Room, 1); return; }
                                Log.Info("No answer from " + _backup.Succession[_cand].Name + ": trying the next player in line");
                                NextCandidate();
                                return;
                            }
                            // the match already moved: find that host
                            MatchBackup.Candidate h = _backup.Succession.FirstOrDefault(c => c.UserId == hostId);
                            List<string> t = h != null ? h.Endpoints.ToList() : new List<string>();
                            if (addr.Length > 0 && !addr.StartsWith("127.")) t.Add(addr);
                            if (hostId == _me) { Fail("Couldn't move the match to a new host."); return; }
                            _targets = t.Distinct().ToList();
                            _targetHostId = hostId;
                            _probe = Probe.Start(_targets, _backup.Room, 1);
                            return;
                        }
                        bool alive = a != null && a.Status == HostStatus.Standby;   // still working out who's next: give it time
                        float limit = alive ? Mathf.Max(_candidateDeadline, _phaseStart + 20f) : _candidateDeadline;
                        if (Time.unscaledTime < limit) { _probe = Probe.Start(_targets, _backup.Room, 1); return; }
                        Log.Info("No answer from " + _backup.Succession[_cand].Name + ": trying the next player in line");
                        NextCandidate();
                        return;
                    }
                case Phase.Connecting:
                    {
                        if (_needConnect)
                        {
                            PhotonPeer peer = Pun.Photon;
                            if (peer == null || peer.PeerState == PeerStateValue.Disconnected) ConnectNow();
                            else if (Time.unscaledTime - _phaseStart > 2f) Pun.DropConnection();
                            return;
                        }
                        if (_joinOk && PhotonNetwork.connectionStateDetailed == ClientState.Joined) { Done(); return; }
                        if (_attemptFailed || Time.unscaledTime - _connectStart > 8f) { _attemptFailed = false; AttemptFailed(); }
                        return;
                    }
            }
        }

        static void Done()
        {
            Active = false;
            CloseP2p(_target);
            float took = Time.unscaledTime - _started;
            NetLink.MovedTo(_target);
            try { Pun.SetMasterServerAddress(_target); } catch (Exception e) { Log.Exception("PUN master address", e); }
            Standby.HostUserId = _targetHostId;
            Standby.HostLeaving = false;
            MatchBackup.Candidate c = _backup.Succession.FirstOrDefault(x => x.UserId == _targetHostId);
            string name = _iAmHost ? "You are" : (c != null ? Esc(c.Name) + " is" : "A new player is");
            Log.Info("Host migration done in " + took.ToString("0.0") + " s: " + (_iAmHost ? "this PC" : (c != null ? c.Name : _targetHostId)) + " hosts the match now");
            if (_iAmHost) _takeOverBots = true;
            ShowBanner("<b>HOST MIGRATED</b>\n" + name + " the new host.", 4f);
            // (no PhotonNetwork.FetchServerTimestamp() here: it zeroes the match clock until the answer arrives, and
            // everything that reads PhotonNetwork.time in that gap sees 0; the rejoin answer carries the clock instead)
        }

        /// <summary>The new host's rejoin answer carries its match clock: correct ours only if they really disagree.</summary>
        static void ResyncClock(OperationResponse r)
        {
            try
            {
                object v;
                if (r.Parameters == null || !r.Parameters.TryGetValue(DsrEvents.MatchClock, out v) || !(v is int)) return;
                int offset = Pun.ClockOffset, fixedOffset, diff;
                int rtt = Mathf.Clamp(Mathf.RoundToInt((Time.unscaledTime - _connectStart) * 1000f / 4f), 0, 2000);
                PhotonPeer peer = Pun.Photon;
                if (peer != null) rtt = Math.Min(rtt, peer.RoundTripTime);
                if (MatchClock.Resync(offset, (int)v, Environment.TickCount, rtt, out fixedOffset, out diff))
                {
                    Pun.ClockOffset = fixedOffset;
                    Log.Warn("Match clock: ours was " + diff + " ms off the new host's; took the new host's");
                }
                else Log.Info("Match clock agrees with the new host (" + diff + " ms)");
            }
            catch (Exception e) { Log.Exception("match clock", e); }
        }

        static void Fail(string reason)
        {
            if (!Active) return;
            Active = false;
            CloseP2p(null);
            Log.Warn("Host migration failed: " + reason);
            ShowBanner(null);
            if (_iAmHost) NetLink.StopHosting("migration failed");
            Pun.DropConnection();
            NetLink.SetLostReason(reason);
            try
            {
                _givingUp = true;
                Pun.SetState(ClientState.Joined);
                Pun.RaiseStatus(StatusCode.Disconnect);   // now let PUN close the room the normal way
            }
            catch (Exception e) { Log.Exception("closing the room", e); }
            finally { _givingUp = false; }
        }

        static void ShowBanner(string text, float seconds = 0f)
        {
            _bannerText = text;
            _bannerUntil = Time.unscaledTime + seconds;
            _banner.Show(text);
        }

        static string Esc(string s) { return (s ?? "").Replace("<", "‹").Replace(">", "›"); }

        public static void Reset() { if (Active) Fail("Left the match."); ShowBanner(null); }

        // ---------------- asking players' games who is hosting (background) ----------------
        // ---------------- other players' standby servers through the P2P network ----------------
        static readonly Dictionary<string, WorldTunnel> _p2p = new Dictionary<string, WorldTunnel>();

        /// <summary>A local port leading to the standby server behind a "p2p:" endpoint (0 = not reachable). Worker threads.</summary>
        static int P2pPort(string endpoint)
        {
            string peer, addr;
            if (!World.Running || !World.ReadEndpoint(endpoint, out peer, out addr)) return 0;
            WorldTunnel t;
            lock (_p2p)
            {
                if (!_p2p.TryGetValue(endpoint, out t) || (t.Error != null))
                {
                    t = World.Join(peer, addr != null ? new[] { addr } : null, 1);
                    _p2p[endpoint] = t;
                }
            }
            int end = Environment.TickCount + 15000;
            while (!t.Done && Environment.TickCount - end < 0) Thread.Sleep(30);
            return t.Port;
        }

        /// <summary>Closes the tunnels a migration opened, except the one PUN now uses.</summary>
        static void CloseP2p(string keep)
        {
            lock (_p2p)
            {
                foreach (KeyValuePair<string, WorldTunnel> kv in _p2p.ToList())
                {
                    if (keep != null && kv.Value.Port > 0 && keep == "127.0.0.1:" + kv.Value.Port) continue;
                    World.CloseTunnel(kv.Value);
                    _p2p.Remove(kv.Key);
                }
            }
        }

        sealed class Probe
        {
            public sealed class Answer { public string Endpoint, Text; public byte Status; }
            readonly object _lock = new object();
            bool _done;
            Answer _best;
            public bool Done { get { lock (_lock) return _done; } }
            public Answer Best { get { lock (_lock) return _best; } }

            static int Rank(byte s)
            {
                switch (s) { case HostStatus.Hosting: return 4; case HostStatus.Elsewhere: return 3; case HostStatus.Standby: return 2; default: return 1; }
            }

            public static Probe Start(List<string> endpoints, string room, int rounds)
            {
                Probe p = new Probe();
                List<string> eps = endpoints.Where(e => !string.IsNullOrEmpty(e)).ToList();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    for (int r = 0; r < rounds; r++)
                    {
                        int left = eps.Count;
                        if (left == 0) break;
                        ManualResetEvent all = new ManualResetEvent(false);
                        foreach (string ep in eps)
                        {
                            string e = ep;
                            ThreadPool.QueueUserWorkItem(delegate
                            {
                                try
                                {
                                    string host; int port;
                                    byte st; string tx;
                                    string at = e;
                                    if (e.StartsWith("p2p:")) { int tp = P2pPort(e); at = tp > 0 ? "127.0.0.1:" + tp : null; }   // through the P2P network
                                    if (at != null && InviteCode.TryReadAddress(at, 0, out host, out port) && port > 0 && HostServer.Query(host, port, room, 1200, out st, out tx))
                                        lock (p._lock) if (p._best == null || Rank(st) > Rank(p._best.Status)) p._best = new Answer { Endpoint = at, Status = st, Text = tx };
                                }
                                catch { }
                                if (Interlocked.Decrement(ref left) == 0) all.Set();
                            });
                        }
                        all.WaitOne(eps.Any(x => x.StartsWith("p2p:")) ? 16000 : 2500);
                        lock (p._lock) if (p._best != null && p._best.Status != HostStatus.None) break;
                        if (r + 1 < rounds) Thread.Sleep(400);
                    }
                    Thread.Sleep(150);
                    lock (p._lock) p._done = true;
                });
                return p;
            }
        }
    }
}
