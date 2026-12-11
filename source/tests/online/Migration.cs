using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExitGames.Client.Photon;
using DeckSplashRevival.Net;

// Host migration, server side: backups reach the players, the host dies, a player's standby server takes over from
// its backup and everyone comes back with the same player numbers - with the real Photon client library.
static partial class P
{
    static MatchBackup LatestBackup(Client c, int ms = 4000, Func<MatchBackup, bool> pred = null)
    {
        MatchBackup last = null;
        var end = Environment.TickCount + ms;
        while (Environment.TickCount < end)
        {
            var e = c.WaitEvent(DsrEvents.Backup, 100);
            if (e != null)
            {
                last = MatchBackup.Read((byte[])e.Parameters[245]);
                if (pred == null || pred(last)) return last;
            }
        }
        return pred == null ? last : null;
    }

    static OperationResponse Rejoin(Client c, int port, string userId, string room)
    {
        OperationResponse auth;
        if (!c.ConnectAndAuth(port, Ver, userId, null, out auth) || auth.ReturnCode != 0) return auth;
        c.Op(226, new Dictionary<byte, object> { { 255, room }, { 249, PlayerProps(c.Name) }, { 250, true } });
        return c.WaitResponse(226);
    }

    static System.Reflection.FieldInfo Field(Type t, string name)
    {
        for (; t != null; t = t.BaseType) { var f = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly); if (f != null) return f; }
        return null;
    }
    // the same reflection as mod/Migration.cs (Pun.ClockOffset)
    static object PeerBase(PhotonPeer p) { return Field(typeof(PhotonPeer), "peerBase").GetValue(p); }
    static int ClockOffset(PhotonPeer p) { var b = PeerBase(p); return (int)Field(b.GetType(), "serverTimeOffset").GetValue(b); }
    static void SetClockOffset(PhotonPeer p, int v) { var b = PeerBase(p); Field(b.GetType(), "serverTimeOffset").SetValue(b, v); Field(b.GetType(), "serverTimeOffsetIsAvailable").SetValue(b, true); }

    static HostServer Standby(int port, string userId, Func<string, KeyValuePair<byte, string>> status = null)
    {
        var s = new HostServer(new HostSettings { Port = port, AppVersion = Ver, HostUserId = userId, HostName = userId, MaxPlayers = 8, Standby = true, MigrationGraceSeconds = 4, StandbyStatus = status });
        string err;
        if (!s.Start(out err)) throw new Exception(err);
        return s;
    }

    static void MigrationTests()
    {
        Console.WriteLine("== host migration");
        int portA = 46830, portB1 = 46831, portB2 = 46832, portB3 = 46833;
        var A = new HostServer(new HostSettings { Port = portA, AppVersion = Ver, JoinCode = "K7Q2M", HostUserId = "mh", HostName = "Hosty", MaxPlayers = 8, BackupMillis = 300, MigrationGraceSeconds = 4 });
        string err;
        A.Start(out err);
        var B1 = Standby(portB1, "mj1", q => new KeyValuePair<byte, string>(HostStatus.Standby, ""));
        var B2 = Standby(portB2, "mj2");
        var B3 = Standby(portB3, "mj3");

        var H = new Client("Hosty");
        var J1 = new Client("Jay");
        var J2 = new Client("Kim");
        var J3 = new Client("Lou");
        var roomProps = new Hashtable { { (byte)255, (byte)8 }, { (byte)253, true }, { (byte)254, true }, { "map", "Coral Lagoon" }, { "teamDistribution", "{\"mh\":0,\"mj1\":1}" } };
        EnterRoom(H, portA, "mh", null, true, "room-m", roomProps);
        var r1 = EnterRoom(J1, portA, "mj1", "K7Q2M", false, null);
        var r2 = EnterRoom(J2, portA, "mj2", "K7Q2M", false, null);
        var r3 = EnterRoom(J3, portA, "mj3", "K7Q2M", false, null);
        Check("migration: three players join the host (players 2, 3, 4)", r1 != null && r1.ReturnCode == 0 && (int)r1.Parameters[254] == 2 && (int)r2.Parameters[254] == 3 && (int)r3.Parameters[254] == 4);

        // the game's state objects and skaters (cached instantiation events), from the host and from the players
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)0, "GameStateCommunicator" }, { (byte)7, 1 } } }, { 247, (byte)5 } });   // scene object: global
        H.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)0, "Hosty skater" }, { (byte)7, 1001 } } }, { 247, (byte)4 } });           // the host's own skater
        J1.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)0, "Jay skater" }, { (byte)7, 2001 } } }, { 247, (byte)4 } });
        J2.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)0, "Kim skater" }, { (byte)7, 3001 } } }, { 247, (byte)4 } });
        // the match starts: the room closes
        H.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { (byte)253, false } } }, { 250, true } });
        H.Pump(300);

        // players describe themselves: Jay has the best connection, Kim second; Lou never reports (can't host)
        J1.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.Report }, { 245, "port=" + portB1 + ";lan=127.0.0.1;rtt=12;var=2" } });
        J2.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.Report }, { 245, "port=" + portB2 + ";lan=127.0.0.1;rtt=60;var=9" } });
        J1.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.Probe }, { 245, new byte[32 * 1024] } });
        H.ClearEvents();
        var b1 = LatestBackup(J1, 4000, b => b.Succession.Count == 2);
        var b2 = LatestBackup(J2, 4000, b => b.Succession.Count == 2);
        Check("migration: players get a copy of the match with the takeover order (best connection first)",
            b1 != null && b2 != null && b1.Succession[0].UserId == "mj1" && b1.Succession[1].UserId == "mj2" && b1.Succession[0].Endpoints.Contains("127.0.0.1:" + portB1));
        Check("migration: the copy holds the room, all four players and the cached events",
            b1 != null && b1.Room == "room-m" && b1.HostUserId == "mh" && b1.Actors.Count == 4 && b1.Cache.Count == 4 && b1.JoinCode == "K7Q2M");
        Check("migration: the host itself doesn't get copies", H.WaitEvent(DsrEvents.Backup, 700) == null);
        byte st; string tx;
        Check("migration: 'are you hosting room-m?' - the host says yes, a player's standby server says standby",
            HostServer.Query("127.0.0.1", portA, "room-m", 1000, out st, out tx) && st == HostStatus.Hosting &&
            HostServer.Query("127.0.0.1", portB1, "room-m", 1000, out st, out tx) && st == HostStatus.Standby);
        Check("migration: nothing listening means no answer", !HostServer.Query("127.0.0.1", 46899, "room-m", 500, out st, out tx));

        // ---- the host's game crashes ----
        int clockBefore = J1.Peer.ServerTimeInMilliSeconds;
        int tickBefore = Environment.TickCount;
        A.Stop("crash");
        bool d1 = J1.WaitStatus(StatusCode.Disconnect, 3000) || J1.WaitStatus(StatusCode.DisconnectByServer, 10) || J1.WaitStatus(StatusCode.DisconnectByServerLogic, 10);
        J2.WaitStatus(StatusCode.Disconnect, 2000); J3.WaitStatus(StatusCode.Disconnect, 2000);
        Check("migration: the players notice the host is gone", d1);

        // Jay is first in line: his standby server takes over, carrying on the match clock
        B1.SetClock(clockBefore + (Environment.TickCount - tickBefore));
        bool restored = B1.Restore(b1, "mj1", out err);
        Check("migration: Jay's standby server takes over from his copy" + (err != null ? " (" + err + ")" : ""), restored);
        Check("migration: the new host now answers 'hosting room-m'", HostServer.Query("127.0.0.1", portB1, "room-m", 1000, out st, out tx) && st == HostStatus.Hosting);
        J1.ClearEvents(); J2.ClearEvents();
        var back1 = Rejoin(J1, portB1, "mj1", "room-m");
        var props1 = back1 != null && back1.ReturnCode == 0 ? (Hashtable)back1.Parameters[248] : null;
        Check("migration: Jay comes back as player 2 and is the new master client",
            back1 != null && back1.ReturnCode == 0 && (int)back1.Parameters[254] == 2 && props1 != null && (int)props1[(byte)248] == 2 && (string)props1["map"] == "Coral Lagoon" && (bool)props1[(byte)253] == false);
        var leave1 = J1.WaitEvent(254, 2000);
        Check("migration: ...and is told the old host left, naming the new master (his game hands over the match)",
            leave1 != null && (int)leave1.Parameters[254] == 1 && (int)leave1.Parameters[203] == 2);
        Thread.Sleep(300);
        J1.Pump(300);
        Check("migration: nothing is replayed to a returning player (no duplicate skaters)", !J1.Events.Any(e => e.Code == 202) && !J1.Events.Any(e => e.Code == 255));

        // the new host's game makes something (a bot's shockwave) before Kim is back: she must still get it (1.9.10)
        J1.Op(253, new Dictionary<byte, object> { { 244, (byte)202 }, { 245, new Hashtable { { (byte)0, "Jay's shockwave" }, { (byte)7, 2002 } } }, { 247, (byte)4 } });
        J1.Pump(200);

        // Kim's reconnect the way the mod does it in the game: same client object, the match clock kept across the reconnect
        int savedOffset = ClockOffset(J2.Peer);
        lock (J2.Statuses) J2.Statuses.Clear();
        J2.Peer.Connect("127.0.0.1:" + portB1, "DecksplashRevived");
        int resetClock = J2.Peer.ServerTimeInMilliSeconds;
        SetClockOffset(J2.Peer, savedOffset);
        int keptClock = J2.Peer.ServerTimeInMilliSeconds;
        int shouldBe = clockBefore + (Environment.TickCount - tickBefore);
        Check("migration: reconnecting resets the client's match clock, and the mod's fix keeps it (" + resetClock + " -> " + (keptClock - shouldBe) + " ms off)", Math.Abs(keptClock - shouldBe) < 300);
        J2.WaitStatus(StatusCode.Connect);
        J2.Peer.EstablishEncryption();
        J2.WaitStatus(StatusCode.EncryptionEstablished);
        J2.Peer.OpCustom(230, new Dictionary<byte, object> { { 220, Ver }, { 224, "DecksplashRevived" }, { 225, "mj2" }, { 217, (byte)0 }, { 216, "dsr=1" } }, true, 0, true);
        J2.WaitResponse(230);
        J2.Op(226, new Dictionary<byte, object> { { 255, "room-m" }, { 249, PlayerProps(J2.Name) }, { 250, true } });
        var back2 = J2.WaitResponse(226);
        int back2Tick = Environment.TickCount;
        Check("migration: Kim comes back as player 3", back2 != null && back2.ReturnCode == 0 && (int)back2.Parameters[254] == 3 && ((int[])back2.Parameters[252]).SequenceEqual(new[] { 2, 3, 4 }));
        Check("migration: Kim is told the old host left too", J2.WaitEvent(254, 2000, e => (int)e.Parameters[254] == 1) != null);
        J2.Pump(300);
        var made = J2.Events.Where(e => e.Code == 202).ToList();
        Check("migration: Kim gets what the new host made while she was away (" + made.Count + " instantiation(s)), and nothing she already had",
            made.Count == 1 && (int)made[0].Parameters[254] == 2 && (string)((Hashtable)made[0].Parameters[245])[(byte)0] == "Jay's shockwave");
        J1.Pump(300);
        Check("migration: Jay sees no 'joined' for Kim (she never left as far as the game knows)", !J1.Events.Any(e => e.Code == 255));
        // the rejoin answer carries the new host's match clock; Kim's kept clock agrees with it, so nothing changes
        int expected = clockBefore + (back2Tick - tickBefore);
        object hostClock = back2 != null ? (back2.Parameters.ContainsKey(DsrEvents.MatchClock) ? back2.Parameters[DsrEvents.MatchClock] : null) : null;
        Check("migration: the rejoin answer carries the new host's match clock (" + (hostClock is int ? ((int)hostClock - expected) + " ms off" : "missing") + ")",
            hostClock is int && Math.Abs((int)hostClock - expected) < 400);
        int kept = ClockOffset(J2.Peer), newOffset, diff = 0;
        bool changed = hostClock is int && MatchClock.Resync(kept, (int)hostClock, back2Tick, J2.Peer.RoundTripTime, out newOffset, out diff);
        Check("migration: Kim's kept clock agrees with the new host's (" + diff + " ms), so it isn't touched (no jump)", hostClock is int && !changed);
        expected = clockBefore + (Environment.TickCount - tickBefore);
        int clockAfter = J2.Peer.ServerTimeInMilliSeconds;
        Check("migration: the match clock carries on (" + (clockAfter - expected) + " ms off)", clockAfter != 0 && Math.Abs(clockAfter - expected) < 400);
        // a player whose copy of the clock was lost takes the new host's (once, in one step)
        Check("migration: a clock that's 56 s off is corrected to the new host's",
            MatchClock.Resync(kept - 56190, (int)(hostClock ?? 0), back2Tick, 40, out newOffset, out diff) && Math.Abs(newOffset + back2Tick - (clockBefore + (back2Tick - tickBefore))) < 400 && diff > 55000);
        Check("migration: ...and a small difference (a round trip) is left alone",
            !MatchClock.Resync(kept, unchecked(kept + Environment.TickCount + 300), Environment.TickCount, 0, out newOffset, out diff) && newOffset == kept);
        // why the mod doesn't refetch the clock after a host change: PUN reads 0 until the answer comes back
        J2.Peer.FetchServerTimestamp();
        int during = J2.Peer.ServerTimeInMilliSeconds;
        J2.Pump(600);
        Check("migration: (PUN's FetchServerTimestamp reads 0 until the host answers: " + during + " ms, which is why the mod avoids it)", during == 0);
        clockAfter = J2.Peer.ServerTimeInMilliSeconds;
        expected = clockBefore + (Environment.TickCount - tickBefore);
        Check("migration: the new host's clock is the same match clock (" + (clockAfter - expected) + " ms off)", Math.Abs(clockAfter - expected) < 400);

        J2.ClearEvents();
        J1.Op(253, new Dictionary<byte, object> { { 244, (byte)7 }, { 245, "after the host change" } });
        var ev = J2.WaitEvent(7, 2000);
        Check("migration: the match goes on (events reach the other player)", ev != null && (string)ev.Parameters[245] == "after the host change" && (int)ev.Parameters[254] == 2);

        // a stranger can't sneak in, even with the code (the match is running)
        var S = new Client("Stranger");
        var sr = EnterRoom(S, portB1, "stranger", "K7Q2M", false, null);
        Check("migration: a stranger can't get into the moved match", sr != null && sr.ReturnCode != 0);
        S.Disconnect();

        // Lou never comes back: after the grace time everyone sees Lou leave (his skater is removed)
        var gone = J1.WaitEvent(254, 7000, e => (int)e.Parameters[254] == 4);
        Check("migration: a player who doesn't come back is removed after the grace time", gone != null && J2.WaitEvent(254, 1000, e => (int)e.Parameters[254] == 4) != null);

        // the new host keeps backups going, and Kim is next in line
        var b3 = LatestBackup(J2, 4000, b => b.HostUserId == "mj1");
        J2.Op(253, new Dictionary<byte, object> { { 244, DsrEvents.Report }, { 245, "port=" + portB2 + ";lan=127.0.0.1;rtt=30;var=3" } });
        b3 = LatestBackup(J2, 4000, b => b.HostUserId == "mj1" && b.Succession.Count == 1);
        Check("migration: the new host sends copies naming the next in line (Kim)", b3 != null && b3.Succession[0].UserId == "mj2" && b3.Actors.Count == 2 && b3.Cache.Count == 4);

        // ---- the new host leaves the match on purpose ----
        J2.ClearEvents();
        J1.Op(254, null);
        var leaving = J2.WaitEvent(DsrEvents.HostLeaving, 2000);
        Check("migration: a host leaving a running match tells the players to move it (not just 'the host left')", leaving != null);
        var b4 = LatestBackup(J2, 300);
        Check("migration: ...right after a last copy that still lists the leaving host", b4 != null && b4.HostUserId == "mj1" && b4.HasPlayer("mj1"));
        J2.WaitStatus(StatusCode.Disconnect, 3000);
        B1.Stop("left");
        b4 = b4 ?? b3;
        B2.SetClock(J2.Peer.ServerTimeInMilliSeconds);
        Check("migration: a second host change works (Kim takes over)", B2.Restore(b4, "mj2", out err));
        var back3 = Rejoin(J2, portB2, "mj2", "room-m");
        Check("migration: Kim is back as player 3 and master", back3 != null && back3.ReturnCode == 0 && (int)back3.Parameters[254] == 3 && (int)((Hashtable)back3.Parameters[248])[(byte)248] == 3);
        Check("migration: Kim's game hears Jay (the last host) left", J2.WaitEvent(254, 2000, e => (int)e.Parameters[254] == 2 && (int)e.Parameters[203] == 3) != null);

        // a standby server that isn't hosting refuses joins plainly
        var R = new Client("Rando");
        var rr = Rejoin(R, portB3, "mj3", "room-m");
        Check("migration: a player's standby server refuses joins with a clear message", rr != null && rr.ReturnCode != 0 && rr.DebugMessage.Contains("isn't hosting"));
        R.Disconnect(); J1.Disconnect(); J2.Disconnect(); J3.Disconnect(); H.Disconnect();
        B2.Stop("test over"); B3.Stop("test over");

        // the self-test's "network cable pulled" switch: other PCs get nothing, the host's own game still does
        var lan = NetAddresses.LanAddress();
        if (!System.Net.IPAddress.IsLoopback(lan))
        {
            var C = Standby(46834, "cut");
            byte s1, s2; string t1, t2;
            bool before = HostServer.Query(lan.ToString(), 46834, "x", 800, out s1, out t1);
            C.CutOffRemote = true;
            bool remote = HostServer.Query(lan.ToString(), 46834, "x", 800, out s1, out t1);
            bool local = HostServer.Query("127.0.0.1", 46834, "x", 800, out s2, out t2);
            Check("self-test network cut: other PCs (" + lan + ") get no answer, the host's own game still does", before && !remote && local);
            C.Stop("test over");
        }
        else Console.WriteLine("   (no network address here: skipped the network-cut check)");
    }
}
