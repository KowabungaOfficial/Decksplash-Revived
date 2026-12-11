// Tests for the P2P network (mod/Net/World.cs + the native dsr_net library) together with the real match server
// (mod/Net/HostServer.cs) and the real Photon client library, the way the game uses them:
//   * stand-ins for the public services (examples/testserver: a Nostr relay for the match list and an iroh relay,
//     both on 127.0.0.1),
//   * a HOST process: match server + its own player + a P2P node announcing the match,
//   * a JOIN process: finds the match in the world list / by invite code, connects (straight or through a P2P tunnel),
//     and plays in the room; then runs a standby server that the host reaches through P2P (host migration).
// Scenario "p2p": neither node has any direct path (like two players behind carrier-grade NAT whose networks block
// UDP): everything goes through the relay.
// One P2P node per process (like the game), so each role is its own process.
//   dotnet run -p:GameManaged=<Managed folder> -p:NativeLib=<libdsr_net.so or dsr_net.dll> -- run <testserver binary>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using ExitGames.Client.Photon;
using Newtonsoft.Json.Linq;
using DeckSplashRevival.Net;

class Client : IPhotonPeerListener
{
    public readonly string Name;
    public PhotonPeer Peer;
    public readonly List<OperationResponse> Responses = new List<OperationResponse>();
    public readonly List<EventData> Events = new List<EventData>();
    public readonly List<StatusCode> Statuses = new List<StatusCode>();
    public Client(string name) { Name = name; Peer = new PhotonPeer(this, ConnectionProtocol.Tcp); }
    public bool Op(byte code, Dictionary<byte, object> p) { bool ok = Peer.OpCustom(code, p, true); Peer.SendOutgoingCommands(); return ok; }
    public void DebugReturn(DebugLevel level, string message) { }
    public void OnOperationResponse(OperationResponse r) { lock (Responses) Responses.Add(r); }
    public void OnStatusChanged(StatusCode s) { lock (Statuses) Statuses.Add(s); }
    public void OnEvent(EventData e) { lock (Events) Events.Add(e); }
    public void Pump(int ms) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Peer.Service(); Thread.Sleep(5); } }
    public bool WaitStatus(StatusCode s, int ms = 8000) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Peer.Service(); lock (Statuses) if (Statuses.Contains(s)) return true; Thread.Sleep(5); } return false; }
    public OperationResponse WaitResponse(byte op, int ms = 8000) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Peer.Service(); lock (Responses) { var r = Responses.FirstOrDefault(x => x.OperationCode == op); if (r != null) { Responses.Remove(r); return r; } } Thread.Sleep(5); } return null; }
    public EventData WaitEvent(byte code, int ms = 8000, Func<EventData, bool> pred = null) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Peer.Service(); lock (Events) { var e = Events.FirstOrDefault(x => x.Code == code && (pred == null || pred(x))); if (e != null) { Events.Remove(e); return e; } } Thread.Sleep(5); } return null; }

    public bool ConnectAndAuth(int port, string version, string userId, string code, out OperationResponse auth)
    {
        auth = null;
        lock (Statuses) Statuses.Clear();
        if (!Peer.Connect("127.0.0.1:" + port, "DecksplashRevived")) return false;
        if (!WaitStatus(StatusCode.Connect)) return false;
        Peer.EstablishEncryption();
        if (!WaitStatus(StatusCode.EncryptionEstablished)) return false;
        // the version exactly as the game's PUN sends it: "<gameVersion>_<PUN version>" (NetworkingPeer.AppVersion)
        var p = new Dictionary<byte, object> { { 220, version + "_1.76" }, { 224, "DecksplashRevived" }, { 225, userId }, { 217, (byte)0 }, { 216, code == null ? "dsr=1" : "dsr=1&code=" + code } };
        if (!Peer.OpCustom(230, p, true, 0, true)) return false;
        auth = WaitResponse(230);
        return auth != null;
    }
    public void Disconnect() { Peer.Disconnect(); WaitStatus(StatusCode.Disconnect, 3000); }
}

static class P
{
    const string Ver = "1.0+maps1";
    static int fails;
    static string Role = "";
    static void Check(string what, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + (Role.Length > 0 ? "[" + Role + "] " : "") + what); if (!ok) fails++; }
    static void Say(string s) { Console.WriteLine(s); Console.Out.Flush(); }

    // master: JoinRandom / Create -> address; then game server: Create / Join (what PUN does)
    static OperationResponse EnterRoom(Client c, int port, string userId, string code, bool create, string room, Hashtable roomProps = null)
    {
        OperationResponse auth;
        if (!c.ConnectAndAuth(port, Ver, userId, code, out auth) || auth.ReturnCode != 0) return auth;
        OperationResponse m;
        if (create) { c.Op(227, new Dictionary<byte, object> { { 255, room } }); m = c.WaitResponse(227); }
        else { c.Op(225, new Dictionary<byte, object>()); m = c.WaitResponse(225); }
        if (m == null || m.ReturnCode != 0) { c.Disconnect(); return m; }
        string name = (string)m.Parameters[255];
        c.Disconnect();
        if (!c.ConnectAndAuth(port, Ver, userId, code, out auth) || auth.ReturnCode != 0) return auth;
        var prm = new Dictionary<byte, object> { { 255, name }, { 249, new Hashtable { { (byte)255, c.Name }, { "dsrPic", PicFor(userId) } } }, { 250, true } };   // 1.9.18: a 32 KB profile picture
        if (create) { prm[248] = roomProps; prm[241] = true; c.Op(227, prm); return c.WaitResponse(227); }
        c.Op(226, prm);
        return c.WaitResponse(226);
    }

    /// <summary>1.9.18: the largest profile picture allowed, made from the player id (both sides can check it).</summary>
    static byte[] PicFor(string userId)
    {
        var b = new byte[32 * 1024];
        int seed = 12345; foreach (char ch in userId) seed = seed * 31 + ch;   // (string.GetHashCode differs between processes)
        new Random(seed & 0x7fffffff).NextBytes(b);
        for (int i = 0; i < userId.Length && i < b.Length; i++) b[i] = (byte)userId[i];
        return b;
    }

    static int NodePort = 0;
    static WorldSettings Settings(string[] boot, bool behindRouter) => new WorldSettings
    {
        Port = NodePort, Version = "test-1", ListRelays = new[] { boot[0] }, Relays = new[] { boot[1] }, Lookup = false,
        Upnp = false, AllowPrivate = true, ListenIp = "127.0.0.1", ForceRelay = behindRouter,
    };

    static void StartWorld(string[] boot, bool behindRouter)
    {
        string err;
        Check("P2P library loads (dsr_net version " + World.NativeVersion + ")", World.Available);
        Check("P2P node starts", World.Start(Settings(boot, behindRouter), out err));
        if (err != null) Say("   " + err);
        var end = Environment.TickCount + 20000;
        while (!World.Bootstrapped && Environment.TickCount < end) Thread.Sleep(50);
        Check("P2P node connects to the (test) match list", World.Bootstrapped);
        new Thread(() => { while (true) { foreach (var l in World.TakeLog()) Say("   [p2p] " + l); Thread.Sleep(200); } }) { IsBackground = true }.Start();
    }

    static bool WaitFor(Func<bool> f, int ms) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { if (f()) return true; Thread.Sleep(50); } return f(); }

    static int Main(string[] args)
    {
        try
        {
            switch (args.Length > 0 ? args[0] : "")
            {
                case "run": return Run(args[1]);
                case "host": Role = "host " + args[1]; return Host(args[1] == "p2p", new[] { args[2], args[3] });
                case "join": Role = "join " + args[1]; return Join(args[1] == "p2p", new[] { args[2], args[3] }, args[4]);
                case "unit": return Unit();
            }
            Console.WriteLine("usage: run <testserver> | unit");
            return 2;
        }
        catch (Exception e) { Console.WriteLine("FAIL [" + Role + "] crashed: " + e); return 1; }
    }

    // ---------------------------------------------------------------------------------------------
    const string Node = "3b6a27bcceb6a42d62a3a8d02a6f0d73653215771de243a63ac048a18b59da29";   // an iroh node id

    static int Unit()
    {
        Role = "unit";
        // a "match" event as the node sends it
        var m = WorldMatch.From(JObject.Parse("{\"ev\":\"match\",\"peer\":\"" + Node + "\",\"addrs\":[\"https://relay.example.net./\"]," +
            "\"info\":{\"name\":\"Hosty\",\"map\":\"Level_Beach\",\"players\":3,\"max\":8,\"open\":true,\"mode\":\"Internet\",\"addr\":\"5.6.7.8\",\"port\":46700,\"version\":\"1.0\"}}"));
        Check("world match: name, map, players, address and port read", m.Name == "Hosty" && m.Map == "Level_Beach" && m.Players == 3 && m.Max == 8 && m.Address == "5.6.7.8" && m.Port == 46700 && m.Joinable && m.Addrs.Count == 1);
        var full = WorldMatch.From(JObject.Parse("{\"peer\":\"p\",\"info\":{\"players\":8,\"max\":8,\"open\":true}}"));
        var started = WorldMatch.From(JObject.Parse("{\"peer\":\"p\",\"info\":{\"players\":2,\"max\":8,\"open\":false}}"));
        var junk = WorldMatch.From(JObject.Parse("{\"peer\":\"p\",\"info\":{\"players\":\"lots\",\"name\":5,\"addr\":\"\"}}"));
        Check("full / started matches aren't joinable", !full.Joinable && full.Full && !started.Joinable);
        Check("bad info from a host is ignored, not a crash", junk.Players == 0 && junk.Name == "" && junk.Address == null);
        string peer, addr;
        Check("p2p endpoint: relay and node id read", World.ReadEndpoint("p2p:https://relay.example.net./p2p/" + Node, out peer, out addr) && peer == Node && addr == "https://relay.example.net.");
        Check("p2p endpoint: a direct address and node id", World.ReadEndpoint("p2p:1.2.3.4:46731/p2p/" + Node, out peer, out addr) && peer == Node && addr == "1.2.3.4:46731");
        Check("p2p endpoint: just the node id", World.ReadEndpoint("p2p:/p2p/" + Node, out peer, out addr) && peer == Node && addr == null);
        Check("other endpoints aren't p2p ones", !World.ReadEndpoint("1.2.3.4:46700", out peer, out addr) && !World.ReadEndpoint("p2p:garbage", out peer, out addr));
        // events from the node change the state
        World.On(JObject.Parse("{\"ev\":\"tunnel_in\",\"peer\":\"12D3KooWJoiner\",\"target\":0,\"local_port\":51234}"));
        Check("tunnel_in: the match server can tell a P2P player from one on this PC", World.TunnelPeer(51234) == "12D3KooWJoiner" && World.TunnelPeer(51235) == null);
        World.On(JObject.Parse("{\"ev\":\"tunnel_in_closed\",\"peer\":\"12D3KooWJoiner\",\"local_port\":51234}"));
        Check("tunnel_in_closed forgets it", World.TunnelPeer(51234) == null);
        Check("without the node: no address to give out, searching reports failure", World.ReachMe == null && !World.Search() && World.SearchDone);
        // invite codes for P2P: no address in them
        string sec = InviteCode.NewSecret();
        string code = InviteCode.Make(System.Net.IPAddress.Any, 46700, sec);
        System.Net.IPAddress ip; int port; string secret, problem;
        Check("P2P invite code reads back as 0.0.0.0 + the secret", InviteCode.TryRead(code, out ip, out port, out secret, out problem) && ip.Equals(System.Net.IPAddress.Any) && secret == sec && port == 46700);
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        return fails == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------------------------------------
    static int Run(string testserver)
    {
        string me = typeof(P).Assembly.Location;
        var ts = Process.Start(new ProcessStartInfo(testserver) { RedirectStandardOutput = true, UseShellExecute = false });
        string b1 = ts.StandardOutput.ReadLine(), b2 = ts.StandardOutput.ReadLine();
        Console.WriteLine("test match list: " + b1 + ", test relay: " + b2);
        int total = 0;
        try
        {
            foreach (string sc in new[] { "internet", "p2p" })
            {
                Console.WriteLine("== " + (sc == "p2p" ? "P2P: both players behind CGNAT, no direct path (everything through the relay)" : "Internet: the host's port is open"));
                var host = Spawn(me, "host " + sc + " " + b1 + " " + b2);
                string ready = null;
                for (string l; (l = host.StandardOutput.ReadLine()) != null;) { Echo(l, ref total); if (l.StartsWith("READY ")) { ready = l; break; } }
                if (ready == null) { Console.WriteLine("FAIL host didn't start"); total++; host.WaitForExit(5000); continue; }
                string secret = ready.Split(' ')[1];
                var join = Spawn(me, "join " + sc + " " + b1 + " " + b2 + " " + secret);
                // pass lines between the two (the joiner's standby address to the host, the host's "kicked" to the joiner)
                var t1 = new Thread(() => { for (string l; (l = join.StandardOutput.ReadLine()) != null;) { Echo(l, ref total); if (l.StartsWith("TO-HOST ")) { host.StandardInput.WriteLine(l.Substring(8)); host.StandardInput.Flush(); } } });
                var t2 = new Thread(() => { for (string l; (l = host.StandardOutput.ReadLine()) != null;) { Echo(l, ref total); if (l.StartsWith("TO-JOIN ")) { try { join.StandardInput.WriteLine(l.Substring(8)); join.StandardInput.Flush(); } catch { } } } });
                t1.Start(); t2.Start();
                if (!join.WaitForExit(240000)) { Console.WriteLine("FAIL joiner timed out"); total++; join.Kill(); }
                if (!host.WaitForExit(60000)) { Console.WriteLine("FAIL host timed out"); total++; host.Kill(); }
                t1.Join(2000); t2.Join(2000);
                if (join.ExitCode != 0 && join.ExitCode != 1) { Console.WriteLine("FAIL joiner exit code " + join.ExitCode); total++; }
                if (host.ExitCode != 0 && host.ExitCode != 1) { Console.WriteLine("FAIL host exit code " + host.ExitCode); total++; }
            }
        }
        finally { try { ts.Kill(); } catch { } }
        Console.WriteLine(total == 0 ? "ALL PASS" : total + " FAILED");
        return total == 0 ? 0 : 1;
    }

    static readonly object _echo = new object();
    static void Echo(string l, ref int total)
    {
        lock (_echo)
        {
            if (l.StartsWith("TO-HOST ") || l.StartsWith("TO-JOIN ")) return;
            Console.WriteLine(l);
            if (l.StartsWith("FAIL")) total++;
        }
    }

    static Process Spawn(string dll, string args)
    {
        var psi = new ProcessStartInfo("dotnet", "\"" + dll + "\" " + args) { RedirectStandardOutput = true, RedirectStandardInput = true, UseShellExecute = false };
        return Process.Start(psi);
    }

    // ---------------------------------------------------------------------------------------------
    static int Host(bool p2p, string[] boot)
    {
        HostServer.Info = s => Say("   [server] " + s);
        HostServer.Warn = s => Say("   [server WARN] " + s);
        int port = p2p ? 46861 : 46851;
        string secret = InviteCode.NewSecret();
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, JoinCode = p2p ? secret : null, HostUserId = "host-1", HostName = "Hosty", MaxPlayers = 8 });
        string err;
        Check("match server starts", server.Start(out err));
        var H = new Client("Hosty");
        var roomProps = new Hashtable { { (byte)255, (byte)8 }, { (byte)253, true }, { (byte)254, true }, { (byte)250, new[] { "map" } }, { "map", "Level_Beach" } };
        var created = EnterRoom(H, port, "host-1", null, true, "room-1", roomProps);
        Check("the host's own player creates the room (from this PC)", created != null && created.ReturnCode == 0);
        H.WaitEvent(255, 2000);

        NodePort = p2p ? 47746 : 47745;
        Check("the P2P port is free before the node starts", World.PortFree(NodePort));
        StartWorld(boot, p2p);
        if (!p2p) Check("a second copy of the game would see the P2P port taken (and use another)", !World.PortFree(NodePort));   // (p2p: no direct paths, no port)
        var snap = server.Snapshot;
        var info = new JObject { { "name", "Hosty" }, { "map", snap.Map ?? "" }, { "players", snap.Players }, { "max", 8 }, { "open", snap.RoomExists && snap.Open }, { "mode", p2p ? "P2P" : "Internet" }, { "version", Ver } };
        if (!p2p) { info["addr"] = "127.0.0.1"; info["port"] = port; }
        // public: on the world list; invite-only (P2P scenario): only under its invite code
        World.Host(!p2p, secret, port, p2p, info);
        if (p2p) Check("a host behind CGNAT gets a relay address (" + World.ReachMe + ")", WaitFor(() => World.ReachMe != null && World.ReachMe.StartsWith("http://127.0.0.1"), 40000));
        Thread.Sleep(1500);
        Say("READY " + secret);

        // the joiner arrives
        bool joinedOverP2P = false, joinedDirect = false;
        string joinLine = null;
        HostServer.Info = s => { Say("   [server] " + s); if (s.Contains("joined as player 2")) { joinLine = s; if (s.Contains("over P2P")) joinedOverP2P = true; else joinedDirect = true; } };
        WaitFor(() => joinLine != null, 120000);
        H.Pump(500);
        if (p2p) Check("the joiner reached the match server through a P2P tunnel and the server knows it", joinedOverP2P);
        else Check("the joiner reached the match server straight at its open port", joinedDirect);
        var je = H.WaitEvent(255, 3000, e => (int)e.Parameters[254] == 2);
        Check("the host's player sees the joiner's join event", je != null);
        var jp = je != null ? je.Parameters[249] as Hashtable : null;
        var jpic = jp != null ? jp["dsrPic"] as byte[] : null;
        Check("...with the joiner's 32 KB profile picture intact" + (p2p ? " (through the tunnel)" : ""), jpic != null && jpic.SequenceEqual(PicFor("join-2")));
        // the match runs: an event from the host to the joiner and back (the joiner answers to every event 201)
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)201 }, { 245, new byte[20000] } });
        var back = H.WaitEvent(202, 15000);
        Check("events go both ways during the match" + (p2p ? " (through the tunnel)" : ""), back != null && ((byte[])back.Parameters[245]).Length == 20000);
        World.UpdateInfo(new JObject(info) { ["players"] = 2 });

        if (p2p)
        {
            // host migration: the joiner's standby server, reached through the P2P network
            string reach = Console.ReadLine();   // "STANDBY p2p:<address>"
            Check("the joiner reports a P2P address for its standby server", reach != null && reach.StartsWith("STANDBY p2p:"));
            if (reach != null && reach.StartsWith("STANDBY "))
            {
                string ep = reach.Substring(8), peer, addr;
                Check("the endpoint reads", World.ReadEndpoint(ep, out peer, out addr));
                string terr;
                int tp = World.JoinAndWait(peer, addr != null ? new[] { addr } : null, 1, 40000, out terr);
                Check("a tunnel to the joiner's standby server opens (" + (terr ?? "ok") + ")", tp > 0);
                byte st; string tx;
                Check("the standby server answers through it (host migration can reach it)", tp > 0 && HostServer.Query("127.0.0.1", tp, "room-1", 5000, out st, out tx) && st == HostStatus.Standby);
            }
            // removing the P2P player bans its node, not 127.0.0.1 (which would ban every P2P player and this PC)
            server.Kick(2, "test", "kicked for the test");
            var banned = (HashSet<string>)typeof(HostServer).GetField("_bannedIps", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(server);
            Check("a removed P2P player is banned by its P2P node", banned.Count == 1 && banned.First().StartsWith("p2p:") && banned.First().Length == 68);
            Check("127.0.0.1 isn't banned", !banned.Contains("127.0.0.1"));
            Say("TO-JOIN KICKED");
            Console.ReadLine();   // "REJOINED"
            // a player on this PC (another copy of the game) is still welcome
            var L = new Client("Local");
            var lr = EnterRoom(L, port, "local-3", secret, false, null);
            Check("a player on this PC still gets in after the P2P ban", lr != null && lr.ReturnCode == 0);
            L.Disconnect();
        }
        else Console.ReadLine();   // "DONE"
        World.Unhost();
        World.Stop();
        server.Stop("test over");
        Say(fails == 0 ? "host: all passed" : "host: " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------------------------------------
    static int Join(bool p2p, string[] boot, string secret)
    {
        StartWorld(boot, p2p);
        WorldMatch target = null;
        if (!p2p)
        {
            Check("a search starts", World.Search());
            WaitFor(() => World.Matches.Count > 0, 60000);
            var ms = World.Matches;
            target = ms.FirstOrDefault();
            Check("the world list has the public match with its details", target != null && target.Name == "Hosty" && target.Map == "Level_Beach" && target.Players == 1 && target.Max == 8 && target.Joinable);
            Check("an Internet host gives its address and match port", target != null && target.Mode == "Internet" && target.Address == "127.0.0.1" && target.Port == 46851);
            World.StopSearch();
        }
        // the invite code finds the host too (public or invite-only)
        string id = World.FindInvite(secret);
        bool done = false; List<WorldMatch> found = null;
        WaitFor(() => { found = World.LookupResult(id, out done); return found != null && found.Count > 0; }, 60000);
        Check("the invite code's secret finds the host on the P2P network", found != null && found.Count == 1 && found[0].Name == "Hosty");
        if (p2p) target = found != null ? found.FirstOrDefault() : null;
        if (target == null) { Say("TO-HOST DONE"); return 1; }

        int port; string via;
        if (!p2p) { port = target.Port; via = "straight to the host's port"; }
        else
        {
            var t = World.Join(target.Peer, target.Addrs, 0);
            WaitFor(() => t.Done, 50000);
            Check("a P2P tunnel to the host opens (" + (t.Error ?? (t.Direct ? "direct" : "through the relay")) + ")", t.Port > 0);
            Check("with no direct path on either side, it goes through the relay", !t.Direct);
            port = t.Port; via = "through the tunnel";
            if (port <= 0) { Say("TO-HOST STANDBY none"); Console.ReadLine(); Say("TO-HOST REJOINED"); return 1; }
            // wrong invite code over the tunnel: refused (and counted against this node, not 127.0.0.1)
            var X = new Client("Wrong");
            var wr = EnterRoom(X, port, "wrong-1", "ZZZZZ", false, null);
            Check("a wrong invite code through the tunnel is refused", wr != null && wr.ReturnCode != 0 && wr.DebugMessage.Contains("Wrong"));
        }
        var J = new Client("Joey");
        var joined = EnterRoom(J, port, "join-2", p2p ? secret : null, false, null);
        Check("the joiner gets into the room " + via + " as player 2", joined != null && joined.ReturnCode == 0 && (int)joined.Parameters[254] == 2);
        var ev = J.WaitEvent(201, 15000);
        Check("the host's event arrives", ev != null && ((byte[])ev.Parameters[245]).Length == 20000);
        J.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new byte[20000] } });
        J.Pump(1500);

        if (p2p)
        {
            // this player's standby server, for host migration, reachable through P2P (relay address, then hole punching)
            HostServer.Info = s => Say("   [standby] " + s);
            var standby = new HostServer(new HostSettings { Port = 46871, AppVersion = Ver, HostUserId = "join-2", HostName = "Joey", MaxPlayers = 8, Standby = true,
                StandbyStatus = room => new KeyValuePair<byte, string>(HostStatus.Standby, "") });
            string err;
            Check("standby server starts", standby.Start(out err));
            World.Standby(46871, true);
            Check("the standby gets a P2P address (relay)", WaitFor(() => World.ReachMe != null && World.ReachMe.StartsWith("http://127.0.0.1"), 40000));
            Say("TO-HOST STANDBY p2p:" + World.ReachMe);
            string k = Console.ReadLine();   // "KICKED"
            var removed = J.WaitEvent(DsrEvents.Removed, 5000);
            Check("the host's removal reaches the player through the tunnel", removed != null);
            J.Disconnect();
            var again = new Client("Joey");
            var ar = EnterRoom(again, port, "join-2-new-id", secret, false, null);
            Check("coming back through P2P with a new player id: still refused (the node is banned)", ar != null && ar.ReturnCode != 0 && (ar.DebugMessage ?? "").Contains("removed"));
            Say("TO-HOST REJOINED");
            standby.Stop("test over");
        }
        else { J.Disconnect(); Say("TO-HOST DONE"); }
        Thread.Sleep(500);
        World.Stop();
        Say(fails == 0 ? "join: all passed" : "join: " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}
