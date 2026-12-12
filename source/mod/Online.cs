// Decksplash Revived - online play hosted by the players themselves (no Photon Cloud, no outside servers).
// The host's game runs a small match server (mod/Net/HostServer.cs) that speaks the same protocol as Photon's,
// so the game's own netcode (PUN) is unchanged: it just connects to a player's PC instead of the cloud.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using UnityEngine;
using ExitGames.Client.Photon;
using Framework.Core.FSM;
using Networking;
using Networking.Setup;
using MatchMakingStateMachine;
using DeckSplashRevival.Net;

namespace DeckSplashRevival
{
    public enum OnlineIntent { None, HostPublic, HostInvite, Join }

    public static class NetLink
    {
        public const string AppId = "DecksplashRevived";

        // ---- what the next Play > Online does (set by the menu) ----
        public static OnlineIntent Intent;
        public static string JoinHost, JoinCode;
        public static int JoinPort;
        public static WorldMatch JoinWorld;       // a match from the world list (joined directly or through P2P)

        // ---- connection ----
        public static bool Active { get; private set; }   // PUN is pointed at a player-hosted match server
        public static string MasterAddress { get; private set; }
        static bool _wasConnected, _expectDisconnect;
        public static string LastError;      // the host's reason for refusing our last request
        static string _notice, _removed, _lostOverride;
        public static string LostReason;     // why the last online session ended unexpectedly
        public static bool ExpectingDisconnect { get { return _expectDisconnect; } }
        public static bool Removed { get { return _removed != null; } }
        public static bool MatchRunning { get { return MatchRunningNow(); } }

        // ---- hosting ----
        public static HostServer Server { get; private set; }
        static LanResponder _responder;
        static readonly object _upnpLock = new object();
        static UpnpResult _upnp, _upnpDone;
        static bool _upnpBusy;
        static int _hostPort;
        static string _secret;
        static IPAddress _lan;
        public static bool HostInviteOnly { get; private set; }
        public static string LanCode { get; private set; }        // invite code with this PC's network address
        public static string InternetCode { get; private set; }   // invite code with the internet address (if known)
        public static string HostNote { get; private set; }       // one line about the router / internet for the lobby
        public static bool RouterBusy { get { lock (_upnpLock) return _upnpBusy; } }

        // ---- the match in progress, and a message to show when the main menu is back ----
        static object _inGame;
        static string _pendingTitle, _pendingText;
        static float _idleSince = -1f;

        public static bool Hosting { get { return Server != null; } }
        public static bool Online { get { return Active && !PhotonNetwork.offlineMode; } }
        public static string BestCode { get { return InternetCode ?? LanCode; } }
        /// <summary>The invite code is a P2P one (found through the P2P network from anywhere, no address in it).</summary>
        public static bool CodeIsWorld { get { IPAddress a; int p; string s, pr; return InternetCode != null && InviteCode.TryRead(InternetCode, out a, out p, out s, out pr) && a.Equals(IPAddress.Any); } }

        // =====================================================================================
        // connecting
        public static bool Connect(string host, int port, string code, out string error)
        {
            error = null;
            try
            {
                if (PhotonNetwork.offlineMode)
                {
                    if (PhotonNetwork.inRoom) PhotonNetwork.LeaveRoom();
                    PhotonNetwork.offlineMode = false;
                }
                if (PhotonNetwork.connectionState != ConnectionState.Disconnected) { error = "Still disconnecting from the last match. Try again in a moment."; return false; }
                PhotonNetwork.SwitchToProtocol(ConnectionProtocol.Tcp);
                AuthenticationValues auth = new AuthenticationValues(Identity.Id);
                auth.AuthType = CustomAuthenticationType.Custom;   // makes PUN send our parameters (encrypted)
                auth.AuthGetParameters = "dsr=1" + (Util.Blank(code) ? "" : "&code=" + Uri.EscapeDataString(code.Trim()));
                PhotonNetwork.AuthValues = auth;
                Identity.ApplyToPhotonPlayer();
                Identity.ApplyLoadout();
                LastError = null; _notice = null; _removed = null; LostReason = null; _lostOverride = null;
                Standby.Stop("new connection");
                MasterAddress = host + ":" + port;
                Active = true; _wasConnected = false; _expectDisconnect = false;
                VoteUi.Reset();
                Log.Info("Connecting to " + MasterAddress + " (version " + Runtime.NetVersion + ")");
                if (!PhotonNetwork.ConnectToMaster(host, port, AppId, Runtime.NetVersion))
                {
                    Active = false;
                    error = "The game couldn't start connecting to " + MasterAddress + ".";
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Active = false;
                Log.Exception("connect", e);
                error = e.Message;
                return false;
            }
        }

        /// <summary>Leave the host on purpose (no error message).</summary>
        public static void Disconnect(string why)
        {
            if (!Active || _expectDisconnect) return;   // not connected, or already leaving
            _expectDisconnect = true;
            Log.Info("Leaving the online session (" + why + ")");
            try { if (PhotonNetwork.connectionState != ConnectionState.Disconnected && !PhotonNetwork.offlineMode) PhotonNetwork.Disconnect(); }
            catch (Exception e) { Log.Exception("disconnect", e); }
        }

        public static bool Disconnected { get { return PhotonNetwork.connectionState == ConnectionState.Disconnected; } }

        // =====================================================================================
        // hosting
        public static bool StartHosting(bool inviteOnly, out string error)
        {
            StopHosting("starting a new match");
            Config.EnsureLoaded();
            _hostPort = Config.HostPort;
            if (_secret == null) _secret = InviteCode.NewSecret();   // one per game session: the same code works for the next match too
            HostSettings s = new HostSettings
            {
                Port = _hostPort,
                AppVersion = Runtime.NetVersion,
                JoinCode = inviteOnly ? _secret : null,
                HostUserId = Identity.Id,
                HostName = Identity.Name,
                MaxPlayers = 12,
            };
            HostServer server = new HostServer(s);
            if (!server.Start(out error))
            {
                error = "Couldn't host on port " + _hostPort + ": " + error;
                return false;
            }
            Server = server;
            HostInviteOnly = inviteOnly;
            _responder = new LanResponder(_hostPort + 1, () => { HostServer sv = Server; return sv != null ? sv.Snapshot : null; }) { Secret = _secret };
            string rerr;
            if (!_responder.Start(out rerr)) { Log.Warn(rerr + " - players on your network can still join with the invite code."); _responder = null; }
            _lan = NetAddresses.LanAddress();
            LanCode = InviteCode.Make(_lan, _hostPort, _secret);
            InternetCode = null;
            HostNote = null;
            IPAddress pub;
            if (!Util.Blank(Config.PublicAddress) && IPAddress.TryParse(Config.PublicAddress, out pub))
                InternetCode = InviteCode.Make(pub, _hostPort, _secret);
            string mode = Config.NormalNetwork(Config.Network);
            if (mode != "LAN")
            {
                // the world list and P2P connections: players anywhere can find the match and reach it through their routers
                WorldLink.StartHosting(inviteOnly, _secret, _hostPort, mode);
                if (World.Running && InternetCode == null) InternetCode = InviteCode.Make(IPAddress.Any, _hostPort, _secret);
            }
            if (mode == "Internet") OpenRouterPort();
            else if (mode == "P2P")
                HostNote = World.Running ? (inviteOnly ? "P2P: players anywhere can join with the invite code. No router ports needed." : "P2P: no router ports needed.")
                                         : "P2P isn't available (" + WorldLink.Problem + "). Only players on your network can join.";
            else HostNote = "Players on your network can join (same router / Wi-Fi).";
            Log.Info("Hosting " + (inviteOnly ? "an invite-only" : "a public") + " match on " + _lan + ":" + _hostPort + ". Invite code " + BestCode);
            return true;
        }

        static void OpenRouterPort()
        {
            lock (_upnpLock) { _upnpBusy = true; _upnpDone = null; }
            HostNote = "Asking your router to open port " + _hostPort + "...";
            int port = _hostPort;
            IPAddress lan = _lan;
            Thread t = new Thread(() =>
            {
                UpnpResult r;
                try { r = Upnp.Open(port, lan, 2500, port + 1); }
                catch (Exception e) { r = new UpnpResult { Problem = e.Message }; }
                lock (_upnpLock) { _upnpDone = r; _upnpBusy = false; }
            }) { IsBackground = true, Name = "DSR UPnP" };
            t.Start();
        }

        static void PumpRouter()
        {
            UpnpResult r;
            lock (_upnpLock) { r = _upnpDone; _upnpDone = null; }
            if (r == null) return;
            if (Server == null) { CloseRouterPort(r, false); return; }   // hosting already stopped
            _upnp = r;
            IPAddress ext;
            bool hasExt = !Util.Blank(r.ExternalIp) && IPAddress.TryParse(r.ExternalIp, out ext) && !IPAddress.Any.Equals(ext);
            IPAddress configured;
            bool hasConfigured = !Util.Blank(Config.PublicAddress) && IPAddress.TryParse(Config.PublicAddress, out configured);
            if (r.Mapped)
            {
                if (hasExt && !hasConfigured) InternetCode = InviteCode.Make(IPAddress.Parse(r.ExternalIp), _hostPort, _secret);
                if (hasExt && !NetAddresses.IsPrivate(IPAddress.Parse(r.ExternalIp))) WorldLink.SetPublicAddress(hasConfigured ? Config.PublicAddress : r.ExternalIp);
                if (hasExt && NetAddresses.IsPrivate(IPAddress.Parse(r.ExternalIp)) && !hasConfigured)
                    HostNote = "Your router opened the port, but it is itself behind another network (CGNAT or a second router): players outside may not reach you.";
                else if (InternetCode != null)
                    HostNote = "Router port " + _hostPort + " opened (UPnP): friends anywhere can join with the invite code.";
                else
                    HostNote = "Router port " + _hostPort + " opened, but your internet address is unknown: set PublicAddress in DeckSplashRevival.ini.";
                Log.Info("UPnP: forwarded port " + _hostPort + (r.UdpPort > 0 ? " (and " + r.UdpPort + " UDP)" : "") + ", internet address " + (r.ExternalIp ?? "unknown"));
            }
            else
            {
                HostNote = World.Running
                    ? r.Problem + " Players outside your network connect through P2P instead (or forward TCP " + _hostPort + " to " + _lan + ")."
                    : r.Problem + " Forward TCP " + _hostPort + " and UDP " + (_hostPort + 1) + " to " + _lan + " for players outside your network.";
                Log.Warn("UPnP: " + r.Problem);
            }
        }

        static void CloseRouterPort(UpnpResult r, bool wait)
        {
            if (r == null || !r.Mapped) return;
            int port = _hostPort;
            Thread t = new Thread(() => { try { Upnp.Close(r, port); } catch { } }) { IsBackground = true, Name = "DSR UPnP close" };
            t.Start();
            if (wait) t.Join(1500);
        }

        public static void StopHosting(string why)
        {
            _lostCheck = null; _lostCheckNext = 0f;
            if (Server == null) return;
            WorldLink.StopHosting();
            try { Server.Stop(why); } catch (Exception e) { Log.Exception("stop hosting", e); }
            Server = null;
            if (_responder != null) { _responder.Stop(); _responder = null; }
            CloseRouterPort(_upnp, false);
            _upnp = null;
            LanCode = InternetCode = HostNote = null;
        }

        /// <summary>Host migration made this PC the host: its standby server is the match server now.</summary>
        public static void BecomeHost(HostServer s)
        {
            Server = s;
            _hostPort = s.Port;
            HostInviteOnly = !string.IsNullOrEmpty(s.Settings.JoinCode);
            LanCode = InternetCode = null;
            HostNote = null;
            _lostCheck = null;
            // still on the world list (and reachable through P2P) with the new host
            string mode = Config.NormalNetwork(Config.Network);
            if (World.Running && mode != "LAN") WorldLink.StartHosting(HostInviteOnly, s.Settings.JoinCode, s.Port, mode);
        }

        /// <summary>Host migration moved us to a new host at this address.</summary>
        public static void MovedTo(string address) { MasterAddress = address; _wasConnected = true; }

        public static void SetLostReason(string reason) { _lostOverride = reason; }

        public static void OnApplicationQuit()
        {
            Standby.OnApplicationQuit();
            try
            {
                if (Server != null) { Server.Stop("game closing"); Server = null; }
                if (_responder != null) { _responder.Stop(); _responder = null; }
                CloseRouterPort(_upnp, true);
                _upnp = null;
            }
            catch { }
            WorldLink.OnApplicationQuit();   // last: players reached through P2P hear "host leaving" first
        }

        // =====================================================================================
        // PUN hooks
        /// <summary>The host's server says "the game server is at (its own local address)"; over the internet that address
        /// means nothing to us, so always come back to the address we reached it on.</summary>
        public static string GameServerAddress(object peer, object value)
        {
            if (Active && !PhotonNetwork.offlineMode && !Util.Blank(MasterAddress)) return MasterAddress;
            return value as string;
        }

        public static bool OnOperationResponse(object peer, object respObj)
        {
            OperationResponse r = respObj as OperationResponse;
            if (r == null) return false;
            if (Migration.Active) return Migration.OnOpResponse(r);
            if (!Active || r.ReturnCode == 0) return false;
            if (r.OperationCode == 230 || r.OperationCode == 225 || r.OperationCode == 226 || r.OperationCode == 227)
            {
                LastError = Util.Blank(r.DebugMessage) ? "The host refused (code " + r.ReturnCode + ")." : r.DebugMessage;
                Log.Warn("Host refused: " + LastError);
            }
            return false;
        }

        public static void OnEvent(object peer, object evObj)
        {
            EventData e = evObj as EventData;
            if (e == null || e.Code < DsrEvents.VoteRequest || e.Code > DsrEvents.HostLeaving || !Active) return;
            object content = e.Parameters != null && e.Parameters.ContainsKey(245) ? e.Parameters[245] : null;
            try
            {
                switch (e.Code)
                {
                    case DsrEvents.VoteStatus: VoteUi.OnStatus(content as object[]); break;
                    case DsrEvents.Removed: _removed = content as string ?? "You were removed from the match."; Log.Warn(_removed); break;
                    case DsrEvents.Notice: _notice = content as string; Log.Info("Host: " + _notice); break;
                    case DsrEvents.Backup: if (content is byte[]) Standby.OnBackup((byte[])content); break;
                    case DsrEvents.HostLeaving: Standby.HostLeaving = true; _notice = content as string; Log.Info("Host: " + _notice + " (moving the match to a new host)"); break;
                }
            }
            catch (Exception ex) { Log.Exception("match server message " + e.Code, ex); }
        }

        // =====================================================================================
        // the match, the main menu, and losing the connection
        public static void OnInGameEnter(object state) { _inGame = state; }
        public static void OnInGameExit(object state) { _inGame = null; VoteUi.Reset(); }

        /// <summary>An error box now if the main menu is up, otherwise the next time it is (e.g. from Free Skate).</summary>
        public static void ShowOrKeep(string title, string text)
        {
            if (Session.CurrentMainMenu != null) Session.ShowError(title, text);
            else { Log.Warn(title + ": " + text); _pendingTitle = title; _pendingText = text; }
        }

        public static void OnMainMenuEnter()
        {
            _idleSince = -1f;
            if (_pendingText == null) return;
            string title = _pendingTitle, text = _pendingText;
            _pendingTitle = _pendingText = null;
            Runtime.Defer(delegate { Session.ShowError(title, text); });
        }

        static bool MatchRunningNow()
        {
            if (_inGame == null) return false;
            try
            {
                object logic = R.Get<object>(_inGame, "_netGameLogic");
                if (logic == null) return false;
                object end = R.Get<object>(logic, "EndResult");
                return end == null || end.GetType().Name == "InComplete";
            }
            catch { return false; }
        }

        static void QuitMatch()
        {
            try { R.Call(R.Get<object>(_inGame, "_netGameLogic"), "Quit"); }
            catch (Exception e) { Log.Exception("leave the match", e); }
        }

        static IMatchmaker MainMenuMatchmaker()
        {
            object s = Session.CurrentMainMenu;
            return s == null ? null : R.Get<IMatchmaker>(s, "_matchmaker");
        }

        /// <summary>The game's matchmaker, remembered when an online search starts (also works from Free Skate).</summary>
        public static IMatchmaker Matchmaker;

        static void OnLost()
        {
            bool removed = _removed != null;
            string reason = removed ? _removed : (_lostOverride ?? _notice ?? "Lost the connection to the host.");
            string title = removed ? "Removed from the Match" : "Disconnected";
            LostReason = reason;
            Log.Warn("Online session ended: " + reason);
            if (Server != null) StopHosting("connection lost");
            VoteUi.Reset();
            Standby.Stop("connection lost");
            if (MatchRunningNow())
            {
                _pendingTitle = title; _pendingText = reason;
                QuitMatch();
                return;
            }
            IMatchmaker mm = MainMenuMatchmaker() ?? Matchmaker;
            if (mm != null && mm.FindingAMatch && Session.Active == PlayMode.Online)
            {
                try { mm.StopMatchMaking(); } catch (Exception e) { Log.Exception("stop matchmaking", e); }
                ShowOrKeep(title, reason);   // from Free Skate: shown back at the main menu
            }
            // otherwise: results screen or loading between screens; the loading screens' own error shows LostReason
        }

        public static void Tick()
        {
            PumpRouter();
            Migration.Tick();
            if (Migration.Active) { VoteUi.Tick(); return; }   // the old host is gone: the migration handles the connection
            if (Active)
            {
                if (PhotonNetwork.offlineMode) Active = false;
                else
                {
                    ClientState st = PhotonNetwork.connectionStateDetailed;
                    if (st == ClientState.ConnectedToMaster || st == ClientState.JoinedLobby || st == ClientState.Joined) _wasConnected = true;
                    else if (PhotonNetwork.connectionState == ConnectionState.Disconnected)
                    {
                        bool expected = _expectDisconnect, was = _wasConnected;
                        Active = false; _wasConnected = false; _expectDisconnect = false;
                        if (was && !expected) OnLost();
                    }
                }
            }
            CheckIdle();
            Standby.Tick();
            CheckLeftBehind();
            VoteUi.Tick();
        }

        // ---- a host whose players all dropped at once: did they carry on without us? ----
        sealed class LostCheck { public List<string> Endpoints; public string Room; public volatile bool Done, Moved; public float At; }
        static LostCheck _lostCheck;
        static float _lostCheckNext;

        static void CheckLeftBehind()
        {
            HostServer s = Server;
            if (s == null || !MatchRunningNow() || s.RemotePlayers > 0) { if (s == null || s.RemotePlayers > 0) _lostCheck = null; return; }
            if (_lostCheck != null && _lostCheck.Done && _lostCheck.Moved)
            {
                _lostCheck = null;
                Log.Warn("The other players carried on the match with a new host: leaving it");
                _pendingTitle = "Disconnected";
                _pendingText = "You lost the connection to the other players, and they carried on the match with a new host.";
                QuitMatch();
                return;
            }
            if (Time.unscaledTime < _lostCheckNext) return;
            List<string> lost = s.RecentlyLost(60);
            if (lost.Count == 0) return;
            if (_lostCheck != null && !_lostCheck.Done) return;
            if (_lostCheck != null && Time.unscaledTime - _lostCheck.At > 45f) { _lostCheckNext = float.MaxValue; return; }   // nobody answers: keep playing
            _lostCheckNext = Time.unscaledTime + 5f;
            LostCheck c = _lostCheck ?? new LostCheck { At = Time.unscaledTime };
            c.Endpoints = lost; c.Room = s.RoomName; c.Done = false;
            _lostCheck = c;
            string me = Identity.Id;
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (string ep in c.Endpoints)
                {
                    string h; int p; byte st; string tx;
                    if (!InviteCode.TryReadAddress(ep, 0, out h, out p) || p <= 0) continue;
                    if (HostServer.Query(h, p, c.Room, 1200, out st, out tx) && (st == HostStatus.Hosting || (st == HostStatus.Elsewhere && !tx.StartsWith(me + "|")))) { c.Moved = true; break; }
                }
                c.Done = true;
            });
        }

        /// <summary>Back at the main menu and not matchmaking: stop hosting and leave the host.</summary>
        static void CheckIdle()
        {
            IMatchmaker mm = MainMenuMatchmaker();
            bool idle = mm != null && !mm.FindingAMatch && !PhotonNetwork.inRoom && (Hosting || Active);
            if (!idle) { _idleSince = -1f; return; }
            if (_idleSince < 0) { _idleSince = Time.unscaledTime; return; }
            if (Time.unscaledTime - _idleSince < 1f) return;
            _idleSince = -1f;
            if (Active) Disconnect("back at the main menu");
            if (Hosting) StopHosting("back at the main menu");
        }

        /// <summary>Remember an internet host (Quick Match asks it next time).</summary>
        public static void RememberHost(string host, int port)
        {
            IPAddress ip;
            if (!IPAddress.TryParse(host, out ip) || NetAddresses.IsPrivate(ip)) return;
            string entry = ip + ":" + port;
            List<string> l = (Config.RecentHosts ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0 && x != entry).ToList();
            l.Insert(0, entry);
            Config.RecentHosts = string.Join(",", l.Take(8).ToArray());
            Config.Save();
        }

        public static List<IPEndPoint> RecentHostFinders()
        {
            List<IPEndPoint> l = new List<IPEndPoint>();
            foreach (string e in (Config.RecentHosts ?? "").Split(','))
            {
                string h; int p;
                IPAddress ip;
                if (InviteCode.TryReadAddress(e, Config.HostPort, out h, out p) && IPAddress.TryParse(h, out ip) && p < 65535) l.Add(new IPEndPoint(ip, p + 1));
            }
            return l;
        }
    }

    /// <summary>Keeps the match server tidy when the game closes (router port closed, players told).</summary>
    public class NetLifetime : MonoBehaviour
    {
        static NetLifetime _instance;
        public static void Ensure()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("DSR_Net");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _instance = go.AddComponent<NetLifetime>();
        }
        void OnApplicationQuit()
        {
            Display.OnQuit();   // first: the next start opens its window the way the game wants it
            StartupLogo.OnQuit();
            try { Gamepads.Shutdown(); } catch { }
            NetLink.OnApplicationQuit();
        }
    }

    /// <summary>One background search for matches on the network (and recent internet hosts).</summary>
    public sealed class LanQuery
    {
        readonly object _lock = new object();
        List<LanMatch> _result;
        public bool Done { get { lock (_lock) return _result != null; } }
        /// <summary>The matches found, or null while still searching.</summary>
        public List<LanMatch> Result { get { lock (_lock) return _result; } }

        /// <param name="secret">find one invite-only match by its invite code's secret (on this network only)</param>
        /// <param name="hostPort">the host's match port, if known (its finding port is the next one)</param>
        public static LanQuery Start(int millis, string secret = null, int hostPort = 0)
        {
            LanQuery q = new LanQuery();
            int port = (hostPort > 0 ? hostPort : Config.HostPort) + 1;
            string version = Runtime.NetVersion;
            List<IPEndPoint> extra = secret == null ? NetLink.RecentHostFinders() : null;
            Thread t = new Thread(() =>
            {
                List<LanMatch> r;
                try { r = LanSearch.Search(port, millis, version, extra, secret); }
                catch (Exception e) { Debug.LogWarning("[DSR] match search failed: " + e.Message); r = new List<LanMatch>(); }
                lock (q._lock) q._result = r;
            }) { IsBackground = true, Name = "DSR match search" };
            t.Start();
            return q;
        }

        public static LanMatch Best(List<LanMatch> l)
        {
            return l.Where(m => m.Open && (m.MaxPlayers <= 0 || m.Players < m.MaxPlayers))
                    .OrderByDescending(m => m.Players).ThenBy(m => m.PingMs).FirstOrDefault();
        }
    }

    // =========================================================================================
    // matchmaking states (replace the old "connect to Photon Cloud" state)
    public abstract class OnlineStateBase : IState, Framework.Core.FSM.IUpdateable
    {
        protected readonly IMatchmaker _mm;
        protected readonly IPartyHandler _ph;
        protected IState _next;
        protected float _t;
        protected bool _failed;

        protected OnlineStateBase(IMatchmaker mm, IPartyHandler ph) { _mm = mm; _ph = ph; }

        public virtual void OnEnterState()
        {
            NetLink.Matchmaker = _mm;
            _mm.OnMatchMakingStopped = (Action)Delegate.Combine(_mm.OnMatchMakingStopped, new Action(Stopped));
        }
        public virtual void OnExitState() { _mm.OnMatchMakingStopped = (Action)Delegate.Remove(_mm.OnMatchMakingStopped, new Action(Stopped)); }
        public bool CanTransition() { return _next != null; }
        public IState GetNextState() { return _next; }
        public abstract void Update(float dt);

        protected virtual void Stopped()
        {
            if (_next != null) return;
            _next = new WaitForStartState(_mm, _ph);
            NetLink.Disconnect("matchmaking cancelled");
            NetLink.StopHosting("matchmaking cancelled");
        }

        protected void Fail(string title, string message)
        {
            if (_failed) return;
            _failed = true;
            NetLink.Disconnect("couldn't continue");
            NetLink.StopHosting("couldn't continue");
            _next = new WaitForStartState(_mm, _ph);
            try { _mm.StopMatchMaking(); } catch (Exception e) { Log.Exception("StopMatchMaking", e); }
            NetLink.ShowOrKeep(title, message);
        }

        /// <summary>Step 1 of both: leftover connections from a previous match are closed first.</summary>
        protected bool WaitForCleanSlate()
        {
            if (NetLink.Disconnected && !PhotonNetwork.offlineMode) return true;
            if (PhotonNetwork.offlineMode) { if (PhotonNetwork.inRoom) PhotonNetwork.LeaveRoom(); PhotonNetwork.offlineMode = false; return false; }
            if (NetLink.Active) NetLink.Disconnect("starting again");
            else if (PhotonNetwork.connectionState == ConnectionState.Connected) PhotonNetwork.Disconnect();
            return false;
        }
    }

    /// <summary>Play Online from Free Skate's pause menu: join a public match (this network first, then the world list) if there is one, otherwise host one.</summary>
    public class QuickOnlineState : OnlineStateBase
    {
        PublicSearch _q;
        public QuickOnlineState(IMatchmaker mm, IPartyHandler ph) : base(mm, ph) { }
        public override void OnEnterState() { base.OnEnterState(); _q = PublicSearch.Start(WorldLink.Wanted); }
        public override void OnExitState() { base.OnExitState(); if (_q != null) _q.Stop(); }

        public override void Update(float dt)
        {
            if (_next != null || _failed || _q == null) return;
            MatchTarget best = _q.Best;
            if (best != null)
            {
                Log.Info("Quick match: joining " + best.Name + " (" + best.Where + ")");
                _q.Stop();
                _next = best.Lan != null ? new JoinOnlineState(_mm, _ph, best.Lan.Address, best.Lan.Port, null) : new JoinOnlineState(_mm, _ph, best.World);
                return;
            }
            if (!_q.Done) return;
            Log.Info("Quick match: no public match found, hosting one");
            _next = new HostOnlineState(_mm, _ph, false);
        }
    }

    /// <summary>Host: start this PC's match server, connect to it, then the game's own "create a room" flow runs.</summary>
    public class HostOnlineState : OnlineStateBase
    {
        readonly bool _inviteOnly;
        bool _started, _connecting;

        public HostOnlineState(IMatchmaker mm, IPartyHandler ph, bool inviteOnly) : base(mm, ph) { _inviteOnly = inviteOnly; }

        public override void Update(float dt)
        {
            if (_next != null || _failed) return;
            _t += dt;
            try
            {
                if (!_started)
                {
                    if (!WaitForCleanSlate()) { if (_t > 6f) Fail("Couldn't Host", "The last online session didn't close. Try again."); return; }
                    _started = true;
                    string error;
                    if (!NetLink.StartHosting(_inviteOnly, out error)) { Fail("Couldn't Host", error + "\nIs another copy of the game already hosting? You can change HostPort in DeckSplashRevival.ini."); return; }
                    if (!NetLink.Connect("127.0.0.1", Config.HostPort, null, out error)) { Fail("Couldn't Host", error); return; }
                    _connecting = true;
                    _t = 0f;
                    return;
                }
                if (_connecting && PhotonNetwork.connectedAndReady && !PhotonNetwork.inRoom)
                {
                    _connecting = false;
                    Log.Info("Connected to our own match server. Opening the " + (_inviteOnly ? "invite-only" : "public") + " lobby.");
                    Identity.ApplyLoadout();
                    _ph.StartMatchMaking();
                    _next = (IState)R.New("MatchMakingStateMachine.PartyHostCreateRoomState", _mm, _ph, true);
                    return;
                }
                if (_connecting && _t > 1f && NetLink.Disconnected)
                    Fail("Couldn't Host", NetLink.LastError ?? "Your game couldn't connect to its own match server (a firewall or security program may be blocking it).");
                else if (_t > 15f)
                    Fail("Couldn't Host", "Timed out starting the match.");
            }
            catch (Exception e) { Log.Exception("host", e); Fail("Couldn't Host", e.Message); }
        }
    }

    /// <summary>Join: connect to the host's PC (straight there, or through the P2P network), ask for its match, then
    /// wait in its lobby like any other player.</summary>
    public class JoinOnlineState : OnlineStateBase
    {
        string _host;
        int _port;
        readonly string _code;                    // an invite code's secret (null for public matches)
        WorldMatch _world;                        // a match from the world list / found by its invite code
        WorldTunnel _tunnel;
        string _lookup;                           // finding an invite code's host on the P2P network
        bool _started, _connecting, _joining, _triedNetwork, _triedWorld, _triedDirect, _viaTunnel;
        LanQuery _search;
        float _joinT, _connectLimit = 12f;
        object _promise;

        public JoinOnlineState(IMatchmaker mm, IPartyHandler ph, string host, int port, string code) : base(mm, ph) { _host = host; _port = port; _code = code; }
        public JoinOnlineState(IMatchmaker mm, IPartyHandler ph, WorldMatch world) : base(mm, ph) { _world = world; _code = null; }

        string Where { get { return _viaTunnel ? (_world != null && !string.IsNullOrEmpty(_world.Name) ? _world.Name + " (P2P)" : "the host (P2P)") : _host + ":" + _port; } }
        bool NoAddress { get { return _host == "0.0.0.0" || string.IsNullOrEmpty(_host); } }   // a P2P invite code

        public override void OnExitState()
        {
            base.OnExitState();
            if (_failed && _tunnel != null) { World.CloseTunnel(_tunnel); _tunnel = null; }
        }

        public override void Update(float dt)
        {
            if (_next != null || _failed) return;
            _t += dt;
            try
            {
                if (!_started)
                {
                    if (!WaitForCleanSlate()) { if (_t > 6f) Fail("Couldn't Join", "The last online session didn't close. Try again."); return; }
                    _started = true;
                    Begin();
                    return;
                }
                if (_search != null || _lookup != null) { Finding(); return; }
                if (_tunnel != null && _tunnel.Port <= 0)
                {
                    if (_tunnel.Error != null) { string e = _tunnel.Error; _tunnel = null; Fail("Couldn't Join", "Couldn't connect to " + Where + " through P2P: " + e); return; }
                    if (_t > 45f) { World.CloseTunnel(_tunnel); _tunnel = null; Fail("Couldn't Join", "Timed out connecting to the host through P2P."); }
                    return;
                }
                if (_tunnel != null && !_connecting && !_joining)
                {
                    if (!NetLink.Disconnected && _t < 50f) return;   // the direct try is still closing
                    Log.Info("P2P: connected to the host (" + (_tunnel.Direct ? "direct" : "relayed") + "), local port " + _tunnel.Port);
                    _host = "127.0.0.1"; _port = _tunnel.Port; _viaTunnel = true;
                    Connect(20f);
                    return;
                }
                if (_connecting)
                {
                    if (PhotonNetwork.connectedAndReady && !PhotonNetwork.inRoom)
                    {
                        _connecting = false;
                        _joining = true;
                        _joinT = 0f;
                        Identity.ApplyLoadout();
                        _ph.StartMatchMaking();
                        Log.Info("Connected to the host. Joining its match.");
                        _promise = _mm.FindAndJoinMatch(_t)
                            .Then(new Action<string>(OnJoined))
                            .Catch(new Action<Exception>(e => { if (_next == null && !_failed) Fail("Couldn't Join", NetLink.LastError ?? "The host didn't let you in."); }));
                        return;
                    }
                    if (_t > 1f && NetLink.Disconnected)
                    {
                        _connecting = false;
                        if (NetLink.LastError != null) { Fail("Couldn't Join", NetLink.LastError); return; }
                        NextRoute();
                        return;
                    }
                    if (_t > _connectLimit) { NetLink.Disconnect("timed out"); _connecting = false; NextRoute(); }
                    return;
                }
                if (_joining)
                {
                    _joinT += dt;
                    if (NetLink.LastError != null) { Fail("Couldn't Join", NetLink.LastError); return; }
                    if (NetLink.Disconnected) { Fail("Couldn't Join", "The host closed the connection."); return; }
                    if (_joinT > (_viaTunnel ? 20f : 12f)) Fail("Couldn't Join", "The host didn't answer in time.");
                }
            }
            catch (Exception e) { Log.Exception("join", e); Fail("Couldn't Join", e.Message); }
        }

        void Begin()
        {
            _t = 0f;
            if (_world != null) { JoinWorldMatch(); return; }
            if (NoAddress)
            {
                // a P2P invite code: look for the match here and on the P2P network at the same time
                SearchNetwork();
                StartLookup();
                return;
            }
            _triedDirect = true;   // (if the P2P network finds this host later, go straight to a P2P connection)
            Connect(12f);
        }

        void Connect(float limit)
        {
            string error;
            _t = 0f;
            _connectLimit = limit;
            if (!NetLink.Connect(_host, _port, _code, out error)) { Fail("Couldn't Join", error); return; }
            _connecting = true;
        }

        /// <summary>A world-list match: an Internet host with an open port is joined straight away, others through P2P.</summary>
        void JoinWorldMatch()
        {
            if (!_triedDirect && _world.Mode == "Internet" && !string.IsNullOrEmpty(_world.Address) && _world.Port > 0)
            {
                _triedDirect = true;
                _host = _world.Address; _port = _world.Port;
                Log.Info("Joining " + _world.Name + " at " + _host + ":" + _port);
                Connect(8f);
                return;
            }
            OpenTunnel();
        }

        void OpenTunnel()
        {
            if (!WorldLink.Ensure()) { Fail("Couldn't Join", "P2P networking isn't available: " + WorldLink.Problem); return; }
            Log.Info("P2P: connecting to " + (string.IsNullOrEmpty(_world.Name) ? "the host" : _world.Name) + " (through both routers)...");
            _t = 0f;
            _tunnel = World.Join(_world.Peer, _world.Addrs, 0);
        }

        /// <summary>The way we tried didn't reach the host: try the next one.</summary>
        void NextRoute()
        {
            if (_viaTunnel) { FailUnreachable(); return; }
            if (_world != null && _tunnel == null) { OpenTunnel(); return; }             // its open port didn't answer: P2P
            if (!Util.Blank(_code) && !_triedNetwork) { SearchNetwork(); if (!_triedWorld) StartLookup(); return; }   // the code's internet address may not work from inside the host's own network
            if (!Util.Blank(_code) && !_triedWorld && StartLookup()) return;
            FailUnreachable();
        }

        void SearchNetwork()
        {
            _triedNetwork = true;
            Log.Info((NoAddress ? "Looking" : "Couldn't reach " + Where + "; looking") + " for the match on your own network");
            _t = 0f;
            _search = LanQuery.Start(800, _code, _port);   // _code is the invite code's secret
        }

        bool StartLookup()
        {
            _triedWorld = true;
            if (Util.Blank(_code) || !WorldLink.Ensure()) return false;
            Log.Info("Looking for the match on the P2P network (invite code)");
            _t = 0f;
            _lookup = World.FindInvite(_code);
            return true;
        }

        /// <summary>Waiting for this network's answer and/or the P2P network's.</summary>
        void Finding()
        {
            if (_search != null)
            {
                List<LanMatch> found = _search.Result;
                if (found != null)
                {
                    _search = null;
                    LanMatch m = found.FirstOrDefault();
                    if (m != null)
                    {
                        _lookup = null;
                        Log.Info("Found the host on your network at " + m.Address + ":" + m.Port);
                        _host = m.Address; _port = m.Port;
                        Connect(12f);
                        return;
                    }
                }
                else if (_t > 5f) _search = null;
            }
            if (_lookup != null)
            {
                bool done;
                List<WorldMatch> hosts = World.LookupResult(_lookup, out done);
                WorldMatch w = hosts != null ? hosts.FirstOrDefault() : null;
                if (w != null && _search == null)
                {
                    _lookup = null;
                    Log.Info("Found the host on the P2P network");
                    _world = w;
                    JoinWorldMatch();
                    return;
                }
                if (done && w == null) _lookup = null;
                else if (_t > 60f) _lookup = null;
            }
            if (_search == null && _lookup == null) FailUnreachable();
        }

        void OnJoined(string matchId)
        {
            if (_next != null || _failed) return;
            _joining = false;
            Log.Info("Joined the match " + matchId + " on " + Where);
            if (!_viaTunnel) NetLink.RememberHost(_host, _port);
            else WorldLink.KeepTunnel(_tunnel);   // closed when this online session ends
            _ph.FoundMatch(matchId);
            _next = (IState)R.New("MatchMakingStateMachine.PartyHostWaitForPlayersReady", _mm, _ph);
        }

        void FailUnreachable()
        {
            if (_viaTunnel || _world != null)
                Fail("Couldn't Join", "Couldn't reach " + Where + ".\nThe host may have closed the match, or both routers blocked a direct connection.");
            else if (NoAddress)
                Fail("Couldn't Join", "Couldn't find that match.\nCheck the invite code and that the host is still in their lobby." + (World.Running ? "" : "\n(P2P networking isn't available: " + WorldLink.Problem + ")"));
            else
                Fail("Couldn't Join", "Couldn't reach a match at " + Where + ".\nCheck the invite code, that the host is still in their lobby, and (over the internet) that the host's router port is open.");
        }
    }
}
