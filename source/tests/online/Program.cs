using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExitGames.Client.Photon;
using DeckSplashRevival.Net;

class V3 { public float x, y, z; }

class Client : IPhotonPeerListener
{
    public readonly string Name;
    public PhotonPeer Peer;
    public readonly List<OperationResponse> Responses = new List<OperationResponse>();
    public readonly List<EventData> Events = new List<EventData>();
    public readonly List<StatusCode> Statuses = new List<StatusCode>();
    public static readonly List<Client> All = new List<Client>();
    public Client(string name) { Name = name; Peer = new PhotonPeer(this, ConnectionProtocol.Tcp); lock (All) All.Add(this); }
    public static void ServiceAll() { Client[] a; lock (All) a = All.ToArray(); foreach (var c in a) c.Peer.Service(); }
    public bool Op(byte code, Dictionary<byte, object> p) { bool ok = Peer.OpCustom(code, p, true); Peer.SendOutgoingCommands(); return ok; }
    public void DebugReturn(DebugLevel level, string message) { if (level <= DebugLevel.WARNING) Console.WriteLine("   [" + Name + " debug " + level + "] " + message); }
    public void OnOperationResponse(OperationResponse r) { lock (Responses) Responses.Add(r); }
    public void OnStatusChanged(StatusCode s) { lock (Statuses) Statuses.Add(s); }
    public void OnEvent(EventData e) { lock (Events) Events.Add(e); }
    public void Pump(int ms) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Client.ServiceAll(); Thread.Sleep(5); } }
    public bool WaitStatus(StatusCode s, int ms = 3000) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Client.ServiceAll(); lock (Statuses) if (Statuses.Contains(s)) return true; Thread.Sleep(5); } return false; }
    public OperationResponse WaitResponse(byte op, int ms = 3000) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Client.ServiceAll(); lock (Responses) { var r = Responses.FirstOrDefault(x => x.OperationCode == op); if (r != null) { Responses.Remove(r); return r; } } Thread.Sleep(5); } return null; }
    public EventData WaitEvent(byte code, int ms = 3000, Func<EventData, bool> pred = null) { var end = Environment.TickCount + ms; while (Environment.TickCount < end) { Client.ServiceAll(); lock (Events) { var e = Events.FirstOrDefault(x => x.Code == code && (pred == null || pred(x))); if (e != null) { Events.Remove(e); return e; } } Thread.Sleep(5); } return null; }
    public void ClearEvents() { lock (Events) Events.Clear(); }

    // the PUN connection sequence: connect, key exchange, authenticate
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
    public void Disconnect() { Peer.Disconnect(); WaitStatus(StatusCode.Disconnect, 2000); }
}

static partial class P
{
    static int fails;
    static void Check(string what, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
    const string Ver = "1.0+maps1";

    static Hashtable PlayerProps(string name) { return new Hashtable { { (byte)255, name } }; }

    // master: JoinRandom / Create -> address; then game server: Create / Join with player properties (what PUN does)
    static OperationResponse EnterRoom(Client c, int port, string userId, string code, bool create, string room, Hashtable roomProps = null)
    {
        OperationResponse auth;
        if (!c.ConnectAndAuth(port, Ver, userId, code, out auth) || auth.ReturnCode != 0) return auth;
        OperationResponse m;
        if (create) { c.Op(227, new Dictionary<byte, object> { { 255, room } }); m = c.WaitResponse(227); }
        else { c.Op(225, new Dictionary<byte, object>()); m = c.WaitResponse(225); }
        if (m == null || m.ReturnCode != 0) { c.Disconnect(); return m; }
        string name = (string)m.Parameters[255];
        string addr = (string)m.Parameters[230];
        c.Disconnect();
        if (!c.ConnectAndAuth(port, Ver, userId, code, out auth) || auth.ReturnCode != 0) return auth;
        var prm = new Dictionary<byte, object> { { 255, name }, { 249, PlayerProps(c.Name) }, { 250, true } };
        if (create)
        {
            prm[248] = roomProps; prm[241] = true;
            c.Op(227, prm);
            return c.WaitResponse(227);
        }
        c.Op(226, prm);
        return c.WaitResponse(226);
    }

    static void Main()
    {
        HostServer.Info = s => Console.WriteLine("   [server] " + s);
        HostServer.Warn = s => Console.WriteLine("   [server WARN] " + s);
        VoteKick_MinSeconds();
        PhotonPeer.RegisterType(typeof(V3), (byte)'V', o => { var v = (V3)o; var b = new byte[12]; Buffer.BlockCopy(BitConverter.GetBytes(v.x), 0, b, 0, 4); Buffer.BlockCopy(BitConverter.GetBytes(v.y), 0, b, 4, 4); Buffer.BlockCopy(BitConverter.GetBytes(v.z), 0, b, 8, 4); return b; },
            b => new V3 { x = BitConverter.ToSingle(b, 0), y = BitConverter.ToSingle(b, 4), z = BitConverter.ToSingle(b, 8) });

        int port = 46790;
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, JoinCode = "ABCD", HostUserId = "host-1", HostName = "Hosty", MaxPlayers = 4, VoteMinSecondsInMatch = 0 });
        string err;
        Check("server starts", server.Start(out err));

        // ---- host creates the match
        var H = new Client("Hosty");
        var roomProps = new Hashtable { { (byte)255, (byte)4 }, { (byte)253, true }, { (byte)254, true }, { (byte)250, new[] { "map" } }, { "map", "Level_Beach" }, { (byte)249, true } };
        var created = EnterRoom(H, port, "host-1", null, true, "room-1", roomProps);
        Check("host creates the room on the game server", created != null && created.ReturnCode == 0);
        Check("host is actor 1", created != null && (int)created.Parameters[254] == 1);
        var gp = created != null ? created.Parameters[248] as Hashtable : null;
        Check("room properties come back with master client 1", gp != null && (string)gp["map"] == "Level_Beach" && (int)gp[(byte)248] == 1 && (byte)gp[(byte)255] == 4);
        Check("host gets its own join event", H.WaitEvent(255) != null);
        H.Pump(1200);
        Check("pings give server time", H.Peer.ServerTimeInMilliSeconds != 0 && H.Peer.RoundTripTime < 200);
        Check("server snapshot sees the room", server.Snapshot.RoomExists && server.Snapshot.Players == 1 && server.Snapshot.Private && server.Snapshot.Map == "Level_Beach");

        // ---- invite-only: no code / wrong code / version
        var X = new Client("Nocode");
        var r1 = EnterRoom(X, port, "x-9", null, false, null);
        Check("no invite code: refused with a message", r1 != null && r1.ReturnCode == 32760 && r1.DebugMessage.Contains("invite-only"));
        var r2 = EnterRoom(X, port, "x-9", "WRONG", false, null);
        Check("wrong invite code: refused", r2 != null && r2.ReturnCode == 32760 && r2.DebugMessage.Contains("Wrong"));
        OperationResponse va;
        X.ConnectAndAuth(port, "0.9+maps1", "x-9", "ABCD", out va);
        Check("other version: refused at sign-in with both versions named", va != null && va.ReturnCode == 32755 && va.DebugMessage.Contains("1.0") && va.DebugMessage.Contains("0.9"));
        X.Disconnect();
        Check("PUN's version tag is ignored, nothing else is",
              HostServer.WithoutPunTag("1.9.2+DSR-1+maps1_1.76") == "1.9.2+DSR-1+maps1" && HostServer.WithoutPunTag("1.9.2+DSR-1+maps1") == "1.9.2+DSR-1+maps1"
              && HostServer.WithoutPunTag("1.9.2+DSR_2+maps1") == "1.9.2+DSR_2+maps1" && HostServer.WithoutPunTag("1.0_beta") == "1.0_beta" && HostServer.WithoutPunTag("") == "");

        // ---- a game reconnecting mid-match (host migration) sends positions before its sign-in: dropped quietly
        {
            var E = new Client("Early");
            bool conn = E.Peer.Connect("127.0.0.1:" + port, "DecksplashRevived") && E.WaitStatus(StatusCode.Connect);
            E.Peer.EstablishEncryption();
            bool enc = E.WaitStatus(StatusCode.EncryptionEstablished);
            E.Op(253, new Dictionary<byte, object> { { 244, (byte)201 }, { 245, new byte[16] } });   // a position update
            E.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { (byte)255, "x" } } }, { 254, 1 } });
            Check("game traffic sent before signing in gets no error back (it used to fail the reconnect)", conn && enc && E.WaitResponse(253, 600) == null && E.WaitResponse(252, 300) == null);
            var p = new Dictionary<byte, object> { { 220, Ver + "_1.76" }, { 224, "DecksplashRevived" }, { 225, "early-1" }, { 217, (byte)0 }, { 216, "dsr=1&code=ABCD" } };
            E.Peer.OpCustom(230, p, true, 0, true);
            var ea = E.WaitResponse(230);
            Check("...and the sign-in after it works", ea != null && ea.ReturnCode == 0);
            E.Op(229, new Dictionary<byte, object>());   // other operations before... (here after) sign-in are answered as usual
            E.Disconnect();
            var F = new Client("Early2");
            F.Peer.Connect("127.0.0.1:" + port, "DecksplashRevived"); F.WaitStatus(StatusCode.Connect);
            F.Op(225, new Dictionary<byte, object>());
            var fr = F.WaitResponse(225, 1500);
            Check("joining a match before signing in is still refused", fr != null && fr.ReturnCode != 0 && fr.DebugMessage.Contains("Authenticate"));
            F.Disconnect();
        }

        // ---- a player joins with the code
        var J = new Client("Joey");
        var joined = EnterRoom(J, port, "join-2", "abcd", false, null);
        Check("joiner with the code gets in as actor 2", joined != null && joined.ReturnCode == 0 && (int)joined.Parameters[254] == 2);
        var ap = joined != null ? joined.Parameters[249] as Hashtable : null;
        Check("joiner sees both players' properties", ap != null && ap.ContainsKey(1) && ap.ContainsKey(2) && (string)((Hashtable)ap[1])[(byte)255] == "Hosty");
        var hj = H.WaitEvent(255, 2000, e => (int)e.Parameters[254] == 2);
        Check("host gets the join event with the joiner's name and the actor list", hj != null && (string)((Hashtable)hj.Parameters[249])[(byte)255] == "Joey" && ((int[])hj.Parameters[252]).SequenceEqual(new[] { 1, 2 }));
        J.WaitEvent(255);

        // ---- events: cached instantiation with a Unity-style custom type passes through untouched
        var inst = new Hashtable { { (byte)0, "PlayerBoard" }, { (byte)1, new V3 { x = 1.5f, y = 2, z = -3 } }, { (byte)7, 1001 } };
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, inst }, { 247, (byte)4 } });
        var got = J.WaitEvent(202);
        var gd = got != null ? got.Parameters[245] as Hashtable : null;
        Check("event reaches the other player with the sender's actor number", got != null && (int)got.Parameters[254] == 1);
        Check("custom type (Vector3-like) arrives byte-exact", gd != null && gd[(byte)1] is V3 && ((V3)gd[(byte)1]).x == 1.5f && ((V3)gd[(byte)1]).z == -3f && (int)gd[(byte)7] == 1001);
        Check("sender doesn't get its own event (Receivers = Others)", H.WaitEvent(202, 300) == null);
        Check("event is in the room cache", server.CachedEventCount == 1);
        // RPC to all, unbuffered
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)200 }, { 245, new Hashtable { { (byte)0, 5 }, { (byte)5, (byte)3 } } }, { 246, (byte)1 } });
        Check("Receivers = All reaches the sender too", H.WaitEvent(200) != null && J.WaitEvent(200) != null);
        // to a target actor
        J.Op(253, new Dictionary<byte, object> { { 244, (byte)0 }, { 245, new byte[] { 1, 2, 3 } }, { 252, new[] { 1 } } });
        var tgt = H.WaitEvent(0);
        Check("TargetActors event reaches only that player", tgt != null && ((byte[])tgt.Parameters[245]).Length == 3 && J.WaitEvent(0, 300) == null);

        // ---- a late joiner gets the cached instantiation
        var K = new Client("Kay");
        var kj = EnterRoom(K, port, "k-3", "ABCD", false, null);
        Check("third player joins", kj != null && kj.ReturnCode == 0 && (int)kj.Parameters[254] == 3);
        var kc = K.WaitEvent(202);
        Check("late joiner receives the cached instantiation", kc != null && (int)kc.Parameters[254] == 1 && ((V3)((Hashtable)kc.Parameters[245])[(byte)1]).y == 2f);
        H.WaitEvent(255); J.WaitEvent(255); K.WaitEvent(255);

        // ---- remove that instantiation from the cache (what PUN does when the object is destroyed)
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)7, 1001 } } }, { 247, (byte)6 }, { 252, new[] { 1 } } });
        H.Pump(200);
        Check("RemoveFromRoomCache with a content filter empties it", server.CachedEventCount == 0);

        // ---- properties
        K.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { "teamDistribution", "{}" }, { "score", 7 } } }, { 250, true } });
        Check("set room properties: ok", K.WaitResponse(252) != null);
        var pc = H.WaitEvent(253);
        Check("others get PropertiesChanged for the room", pc != null && (int)pc.Parameters[253] == 0 && (int)((Hashtable)pc.Parameters[251])["score"] == 7);
        Check("the sender doesn't get its own change back", K.WaitEvent(253, 300) == null);
        J.WaitEvent(253);
        H.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { (byte)253, false } } }, { 250, true } });
        H.WaitResponse(252); J.WaitEvent(253); K.WaitEvent(253);
        H.Pump(300);
        Check("closing the room shows in the snapshot", !server.Snapshot.Open);
        var late = new Client("Late");
        var lr = EnterRoom(late, port, "l-5", "ABCD", false, null);
        Check("a closed match refuses new players with a reason", lr != null && lr.ReturnCode == 32760 && lr.DebugMessage.Contains("started"));
        H.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { (byte)253, true } } }, { 250, true } });
        H.WaitResponse(252); J.WaitEvent(253); K.WaitEvent(253);

        // ---- vote to kick Joey: Kay starts, host agrees -> 2 of 2 needed out of 2 eligible (host, Kay)
        K.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 1, 2 } } });
        var vs = H.WaitEvent(DsrEvents.VoteStatus);
        object[] st = vs != null ? vs.Parameters[245] as object[] : null;
        Check("vote starts and everyone sees it", st != null && (int)st[0] == 1 && (int)st[1] == 2 && (string)st[2] == "Joey" && (int)st[4] == 1 && (int)st[6] == 2);
        // Kay can't vote twice; Joey can't vote
        K.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 2, 1 } } });
        J.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 2, 0 } } });
        H.Pump(300);
        Check("double votes and the target's vote are ignored (vote still running)", server.Snapshot.Players == 3);
        // Joey can't start a counter-vote against the host
        J.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 1, 1 } } });
        var deny = J.WaitEvent(DsrEvents.VoteStatus, 2000, e => (int)((object[])e.Parameters[245])[0] == 4);
        Check("a second vote at the same time is refused", deny != null);
        H.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 2, 1 } } });
        var removed = J.WaitEvent(DsrEvents.Removed, 3000);
        Check("majority reached: Joey is told he was removed", removed != null && ((string)removed.Parameters[245]).Contains("voted out"));
        Check("Joey's connection is closed", J.WaitStatus(StatusCode.DisconnectByServer, 3000) || J.WaitStatus(StatusCode.Disconnect, 3000));
        var lv = K.WaitEvent(254, 3000);
        Check("the others see Joey leave", lv != null && (int)lv.Parameters[254] == 2);
        var J2 = new Client("Joey");
        OperationResponse ja;
        J2.ConnectAndAuth(port, Ver, "join-2", "ABCD", out ja);
        Check("a removed player can't come back", ja != null && ja.ReturnCode == 32755 && ja.DebugMessage.Contains("removed"));
        J2.Disconnect();
        K.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.VoteRequest }, { 245, new[] { 1, 1 } } });
        var hostDeny = K.WaitEvent(DsrEvents.VoteStatus, 2000, e => (int)((object[])e.Parameters[245])[0] == 4 && ((string)((object[])e.Parameters[245])[10]).Contains("host"));
        Check("the host can't be voted out", hostDeny != null);

        // ---- full room
        var players = new List<Client>();
        for (int i = 0; i < 3; i++) { var c = new Client("Extra" + i); players.Add(c); }
        var e0 = EnterRoom(players[0], port, "e-0", "ABCD", false, null);
        var e1 = EnterRoom(players[1], port, "e-1", "ABCD", false, null);
        var e2 = EnterRoom(players[2], port, "e-2", "ABCD", false, null);
        Check("room fills up to 4, then says it's full", e0 != null && e0.ReturnCode == 0 && e1 != null && e1.ReturnCode == 0 && e2 != null && e2.ReturnCode == 32760 && e2.DebugMessage.Contains("full"));

        // ---- the host leaves: everyone is told and disconnected
        H.Op(254, new Dictionary<byte, object>());
        var note = K.WaitEvent(DsrEvents.Notice, 3000);
        Check("host leaving tells everyone", note != null && ((string)note.Parameters[245]).Contains("host left"));
        Check("and closes their connections", K.WaitStatus(StatusCode.DisconnectByServer, 3000) || K.WaitStatus(StatusCode.Disconnect, 3000));
        server.Stop("test over");
        GuessTests();
        PunExactFlow();
        PictureTests();
        BoardTests();
        MigrationTests();
        LanTests();
        InviteTests();
        UpnpTests();
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        Environment.Exit(fails == 0 ? 0 : 1);
    }

    static void VoteKick_MinSeconds() { }

    // the exact parameters PUN 1.76 sends (LoadBalancingPeer.OpAuthenticate / OpJoinLobby / OpCreateRoom / OpJoinRandomRoom / OpJoinRoom)
    static OperationResponse PunAuth(Client c, int port, string userId)
    {
        lock (c.Statuses) c.Statuses.Clear();
        if (!c.Peer.Connect("127.0.0.1:" + port, "DecksplashRevived")) return null;
        if (!c.WaitStatus(StatusCode.Connect)) return null;
        c.Peer.EstablishEncryption();
        if (!c.WaitStatus(StatusCode.EncryptionEstablished)) return null;
        c.Peer.OpCustom(230, new Dictionary<byte, object> { { 220, Ver }, { 224, "DecksplashRevived" }, { 210, "none" }, { 225, userId }, { 217, (byte)0 }, { 216, "dsr=1" } }, true, 0, true);
        c.Peer.SendOutgoingCommands();
        return c.WaitResponse(230);
    }

    static void PunExactFlow()
    {
        int port = 46792;
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, HostUserId = "host-x", HostName = "Pat", MaxPlayers = 12 });
        string err;
        server.Start(out err);
        var H = new Client("PunHost");
        var a1 = PunAuth(H, port, "host-x");
        H.Op(229, null);
        var lobby = H.WaitResponse(229);
        Check("PUN flow: sign-in and lobby join (autoJoinLobby)", a1 != null && a1.ReturnCode == 0 && lobby != null && lobby.ReturnCode == 0);
        H.Op(227, new Dictionary<byte, object> { { 255, "dsr-abc123" }, { 213, "TurfWars" }, { 212, (byte)2 } });
        var m = H.WaitResponse(227);
        Check("PUN flow: create on the master side hands back an address", m != null && m.ReturnCode == 0 && (string)m.Parameters[255] == "dsr-abc123" && ((string)m.Parameters[230]).EndsWith(":" + port));
        H.Disconnect();
        PunAuth(H, port, "host-x");
        var props = new Hashtable { { (byte)253, true }, { (byte)254, true }, { (byte)250, new[] { "C0", "C1", "C2", "C3" } }, { "gameMode", 1 }, { "map", "Coral Lagoon" },
                                    { "C0", 0 }, { "C1", 0 }, { "C2", 0 }, { "C3", 0 }, { (byte)255, (byte)8 }, { (byte)249, true } };
        // no player properties set yet: PUN then sends neither 249 nor 250
        H.Op(227, new Dictionary<byte, object> { { 255, "dsr-abc123" }, { 213, "TurfWars" }, { 212, (byte)2 }, { 248, props }, { 241, true }, { 239, true } });
        var c1 = H.WaitResponse(227);
        Check("PUN flow: create on the game side without player properties (recognised by the redirect)", c1 != null && c1.ReturnCode == 0 && (int)c1.Parameters[254] == 1);
        Check("PUN flow: snapshot shows the public match with its map", server.Snapshot.RoomExists && !server.Snapshot.Private && server.Snapshot.Map == "Coral Lagoon" && server.Snapshot.MaxPlayers == 8);

        var J = new Client("PunJoiner");
        PunAuth(J, port, "join-y");
        J.Op(229, null); J.WaitResponse(229);
        J.Op(225, new Dictionary<byte, object> { { 213, "TurfWars" }, { 212, (byte)2 }, { 245, "C0 = 0 AND C3 BETWEEN 0 AND 3000" } });
        var jr = J.WaitResponse(225);
        Check("PUN flow: random join with the game's SQL filter finds the match", jr != null && jr.ReturnCode == 0 && (string)jr.Parameters[255] == "dsr-abc123");
        J.Disconnect();
        PunAuth(J, port, "join-y");
        J.Op(226, new Dictionary<byte, object> { { 255, "dsr-abc123" }, { 249, new Hashtable { { (byte)255, "Jo" }, { "partyMembers", "[\"join-y\"]" } } }, { 250, true } });
        var jj = J.WaitResponse(226);
        var actors = jj != null ? jj.Parameters[249] as Hashtable : null;
        Check("PUN flow: joiner gets in and sees the host's published user id", jj != null && jj.ReturnCode == 0 && (int)jj.Parameters[254] == 2 && actors != null && (string)((Hashtable)actors[1])[(byte)253] == "host-x");
        var ev = H.WaitEvent(255, 3000, e => (int)e.Parameters[254] == 2);
        Check("PUN flow: host sees the joiner's user id and custom properties", ev != null && (string)((Hashtable)ev.Parameters[249])[(byte)253] == "join-y" && (string)((Hashtable)ev.Parameters[249])["partyMembers"] == "[\"join-y\"]");
        // the game closes the room when the match starts (IMatchmaker.CloseRoom: room.open = false, from any player)
        J.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { (byte)253, false } } }, { 250, true } });
        J.Pump(300);
        var L = new Client("Late");
        PunAuth(L, port, "late-z");
        L.Op(225, new Dictionary<byte, object> { { 213, "TurfWars" }, { 212, (byte)2 } });
        var lr = L.WaitResponse(225);
        Check("PUN flow: once the match starts nobody else can join, and finders see it as playing", lr != null && lr.ReturnCode != 0 && !server.Snapshot.Open);
        L.Disconnect(); J.Disconnect(); H.Disconnect();
        server.Stop("test over");
    }

    static void GuessTests()
    {
        int port = 46791;
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, JoinCode = "K7Q2M", HostUserId = "host-1", HostName = "Hosty", MaxPlayers = 4 });
        string err;
        server.Start(out err);
        var H = new Client("Hosty");
        var roomProps = new Hashtable { { (byte)255, (byte)4 }, { (byte)253, true }, { (byte)254, true }, { "map", "Level_Beach" } };
        EnterRoom(H, port, "host-1", null, true, "room-g", roomProps);
        var G = new Client("Guesser");
        string last = "";
        for (int i = 0; i < 8; i++) { var r = EnterRoom(G, port, "g-" + i, "AAAA" + i, false, null); last = r?.DebugMessage ?? "(none)"; G.Disconnect(); }
        var right = EnterRoom(G, port, "g-x", "K7Q2M", false, null);
        Check("guessing invite codes: after 8 wrong codes even the right one waits a minute", last.Contains("Wrong") && right != null && right.ReturnCode != 0 && right.DebugMessage.Contains("Too many"));
        G.Disconnect(); H.Disconnect();
        server.Stop("test over");
    }

    static void LanTests()
    {
        var pub = new ServerSnapshot { RoomExists = true, Open = true, Private = false, Players = 3, MaxPlayers = 12, Port = 46710, HostName = "Pat's PC", Map = "Level_Beach", AppVersion = "1.7" };
        var priv = new ServerSnapshot { RoomExists = true, Open = true, Private = true, Players = 1, MaxPlayers = 8, Port = 46720, HostName = "Secret", Map = "Level_Beach", AppVersion = "1.7" };
        var r1 = new LanResponder(46711, () => pub);
        string err;
        Check("LAN responder starts", r1.Start(out err));
        var found = LanSearch.Search(46711, 600, "1.7");
        var m = found.FirstOrDefault();
        Check("a public match is found on the network with its details", found.Count == 1 && m.HostName == "Pat's PC" && m.Players == 3 && m.MaxPlayers == 12 && m.Port == 46710 && m.Open && m.Map == "Level_Beach");
        Check("search filters out other versions", LanSearch.Search(46711, 400, "1.6").Count == 0);
        pub.Players = 4;
        Check("search sees live player counts", LanSearch.Search(46711, 400, "1.7").FirstOrDefault()?.Players == 4);
        r1.Stop();
        var r2 = new LanResponder(46721, () => priv);
        r2.Start(out err);
        Check("an invite-only match doesn't show up in searches", LanSearch.Search(46721, 500, "1.7").Count == 0);
        r2.Secret = "0K1QZ";
        Check("an invite-only match still hides from a wrong secret", LanSearch.Search(46721, 400, "1.7", null, "0K1QA").Count == 0);
        Check("but is found on the network with its own secret", LanSearch.Search(46721, 400, "1.7", null, "0K1QZ").FirstOrDefault()?.Port == 46720);
        r2.Stop();
        Check("nothing hosting: search comes back empty after its wait", LanSearch.Search(46731, 300, "1.7").Count == 0);
        Check("LAN address is a real IPv4 address", NetAddresses.LanAddress().AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
    }

    static void InviteTests()
    {
        var rnd = new Random(5);
        bool allRound = true, allTyposCaught = true;
        int typos = 0, caught = 0;
        for (int i = 0; i < 2000; i++)
        {
            var ip = new System.Net.IPAddress(new byte[] { (byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256) });
            int port = rnd.Next(1, 65536);
            string secret = InviteCode.NewSecret();
            string code = InviteCode.Make(ip, port, secret);
            System.Net.IPAddress a; int p; string s, prob;
            if (!(code.Length == 19 && InviteCode.TryRead(code, out a, out p, out s, out prob) && a.Equals(ip) && p == port && s == secret)) allRound = false;
            if (!InviteCode.TryRead(code.ToLowerInvariant().Replace("-", " "), out a, out p, out s, out prob) || !a.Equals(ip)) allRound = false;
            // one character changed
            string n = InviteCode.Normalize(code);
            int at = rnd.Next(16);
            char repl = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"[rnd.Next(32)];
            if (repl == n[at]) continue;
            typos++;
            string bad = n.Substring(0, at) + repl + n.Substring(at + 1);
            if (!InviteCode.TryRead(bad, out a, out p, out s, out prob)) caught++;
        }
        Check("2000 invite codes read back exactly (also lower case, spaces instead of dashes)", allRound);
        Check("single-character typos are caught (" + caught + "/" + typos + ")", caught >= typos * 99 / 100);
        System.Net.IPAddress a2; int p2; string s2, prob2;
        string c2 = InviteCode.Make(System.Net.IPAddress.Parse("192.168.1.20"), 46700, "0K1QZ");
        Check("O/I/L read as 0/1/1", InviteCode.TryRead(c2.Replace('0', 'O').Replace('1', 'L'), out a2, out p2, out s2, out prob2) && a2.ToString() == "192.168.1.20" && s2 == "0K1QZ");
        Check("too short: says what an invite code looks like", !InviteCode.TryRead("ABC", out a2, out p2, out s2, out prob2) && prob2.Contains("16"));
        string h; int pp;
        Check("address 10.0.0.5 uses the default port", InviteCode.TryReadAddress("10.0.0.5", 46700, out h, out pp) && h == "10.0.0.5" && pp == 46700);
        Check("address with port", InviteCode.TryReadAddress(" 10.0.0.5:5000 ", 46700, out h, out pp) && h == "10.0.0.5" && pp == 5000);
        Check("host name with port", InviteCode.TryReadAddress("my-pc.example.net:5000", 46700, out h, out pp) && h == "my-pc.example.net" && pp == 5000);
        Check("junk isn't an address", !InviteCode.TryReadAddress("hello there", 46700, out h, out pp) && !InviteCode.TryReadAddress("1.2.3.4:99999", 46700, out h, out pp) && !InviteCode.TryReadAddress("", 46700, out h, out pp));
    }

    static void UpnpTests()
    {
        var igd = new FakeIgd();
        igd.Start();
        Upnp.SsdpTarget = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, igd.SsdpPort);
        var r = Upnp.Open(46700, System.Net.IPAddress.Parse("192.168.1.20"), 1500, 46701);
        Check("UPnP: finds the router, reads its internet address, forwards the match port (TCP) and match-finding port (UDP)", r.Mapped && r.ExternalIp == "203.0.113.7" && igd.Mappings.Contains("46700 TCP -> 192.168.1.20:46700") && igd.Mappings.Contains("46701 UDP -> 192.168.1.20:46701") && r.UdpPort == 46701);
        Upnp.Close(r, 46700);
        Check("UPnP: both forwards are removed when hosting stops", igd.Mappings.Count == 0 && igd.Deletes == 2);
        igd.RefuseAdds = true;
        var r2 = Upnp.Open(46700, System.Net.IPAddress.Parse("192.168.1.20"), 1500);
        Check("UPnP: a refusal is reported with the router's reason", !r2.Mapped && r2.Problem != null && r2.Problem.Contains("ConflictInMappingEntry"));
        igd.Stop();
        Upnp.SsdpTarget = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 1);
        var r3 = Upnp.Open(46700, System.Net.IPAddress.Parse("192.168.1.20"), 400);
        Check("UPnP: no router answering is reported plainly", !r3.Mapped && r3.Problem.Contains("No UPnP router"));
    }
}

/// <summary>A pretend home router: answers SSDP, serves a device description, takes SOAP port-mapping calls.</summary>
class FakeIgd
{
    public int SsdpPort, HttpPort;
    public HashSet<string> Mappings = new HashSet<string>();
    public int Deletes;
    public bool RefuseAdds;
    System.Net.Sockets.UdpClient udp;
    System.Net.Sockets.TcpListener http;
    volatile bool run = true;

    public void Start()
    {
        udp = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        SsdpPort = ((System.Net.IPEndPoint)udp.Client.LocalEndPoint).Port;
        http = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        http.Start();
        HttpPort = ((System.Net.IPEndPoint)http.LocalEndpoint).Port;
        new System.Threading.Thread(() =>
        {
            while (run)
            {
                try
                {
                    var from = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
                    var q = System.Text.Encoding.ASCII.GetString(udp.Receive(ref from));
                    if (!q.StartsWith("M-SEARCH")) continue;
                    var a = System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\nLocation: http://127.0.0.1:" + HttpPort + "/rootDesc.xml\r\n\r\n");
                    udp.Send(a, a.Length, from);
                }
                catch { }
            }
        }) { IsBackground = true }.Start();
        new System.Threading.Thread(() =>
        {
            while (run)
            {
                System.Net.Sockets.TcpClient c;
                try { c = http.AcceptTcpClient(); } catch { break; }
                try { Serve(c); } catch { }
            }
        }) { IsBackground = true }.Start();
    }

    void Serve(System.Net.Sockets.TcpClient c)
    {
        using (c)
        {
            var ns = c.GetStream();
            var buf = new List<byte>();
            var b = new byte[4096];
            int contentLength = -1, headerEnd = -1;
            while (true)
            {
                int n = ns.Read(b, 0, b.Length);
                if (n <= 0) break;
                buf.AddRange(b.Take(n));
                var t = System.Text.Encoding.UTF8.GetString(buf.ToArray());
                if (headerEnd < 0 && (headerEnd = t.IndexOf("\r\n\r\n")) >= 0)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(t, "Content-Length: (\\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    contentLength = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                }
                if (headerEnd >= 0 && buf.Count >= headerEnd + 4 + contentLength) break;
            }
            var req = System.Text.Encoding.UTF8.GetString(buf.ToArray());
            string status = "200 OK", body;
            if (req.StartsWith("GET /rootDesc.xml"))
                body = "<?xml version=\"1.0\"?><root><device><deviceList><device><deviceList><device><serviceList>" +
                       "<service><serviceType>urn:schemas-upnp-org:service:WANCommonInterfaceConfig:1</serviceType><controlURL>/ctl/CmnIfCfg</controlURL></service>" +
                       "<service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><serviceId>urn:upnp-org:serviceId:WANIPConn1</serviceId><controlURL>/ctl/IPConn</controlURL></service>" +
                       "</serviceList></device></deviceList></device></deviceList></device></root>";
            else if (req.StartsWith("POST /ctl/IPConn") && req.Contains("#GetExternalIPAddress"))
                body = "<s:Envelope><s:Body><u:GetExternalIPAddressResponse><NewExternalIPAddress>203.0.113.7</NewExternalIPAddress></u:GetExternalIPAddressResponse></s:Body></s:Envelope>";
            else if (req.StartsWith("POST /ctl/IPConn") && req.Contains("#AddPortMapping"))
            {
                if (RefuseAdds) { status = "500 Internal Server Error"; body = "<s:Envelope><s:Body><s:Fault><detail><UPnPError><errorCode>718</errorCode><errorDescription>ConflictInMappingEntry</errorDescription></UPnPError></detail></s:Fault></s:Body></s:Envelope>"; }
                else
                {
                    string G(string tag) { var m = System.Text.RegularExpressions.Regex.Match(req, "<" + tag + ">([^<]*)</" + tag + ">"); return m.Groups[1].Value; }
                    Mappings.Add(G("NewExternalPort") + " " + G("NewProtocol") + " -> " + G("NewInternalClient") + ":" + G("NewInternalPort"));
                    body = "<s:Envelope><s:Body><u:AddPortMappingResponse/></s:Body></s:Envelope>";
                }
            }
            else if (req.StartsWith("POST /ctl/IPConn") && req.Contains("#DeletePortMapping"))
            {
                Deletes++;
                var port = System.Text.RegularExpressions.Regex.Match(req, "<NewExternalPort>(\\d+)</NewExternalPort>").Groups[1].Value;
                var proto = System.Text.RegularExpressions.Regex.Match(req, "<NewProtocol>(\\w+)</NewProtocol>").Groups[1].Value;
                Mappings.RemoveWhere(x => x.StartsWith(port + " " + proto + " "));
                body = "<s:Envelope><s:Body><u:DeletePortMappingResponse/></s:Body></s:Envelope>";
            }
            else { status = "404 Not Found"; body = ""; }
            var resp = System.Text.Encoding.UTF8.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: text/xml\r\nContent-Length: " + System.Text.Encoding.UTF8.GetByteCount(body) + "\r\nConnection: close\r\n\r\n" + body);
            ns.Write(resp, 0, resp.Length);
        }
    }

    public void Stop() { run = false; try { udp.Close(); } catch { } try { http.Stop(); } catch { } }
}
