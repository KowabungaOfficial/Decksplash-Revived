// 1.9.18: profile pictures travel as a byte[] player property ("dsrPic"), next to the name and board.
// Checks that the match server hands them on unchanged: at join (both ways), when changed, when cleared, to a late
// joiner, and for a full 12-player room of the largest allowed pictures.
using System;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using DeckSplashRevival.Net;

static partial class P
{
    static byte[] Pic(int seed, int size)
    {
        var r = new Random(seed);
        var b = new byte[size];
        r.NextBytes(b);
        b[0] = 0xFF; b[1] = 0xD8;   // looks like a JPG to a person reading a dump; the server doesn't care
        return b;
    }

    static Hashtable Me(string name, byte[] pic, string deck)
    {
        var h = new Hashtable { { (byte)255, name }, { "playerDeckName", deck }, { "playerTruckName", "truck_" + name }, { "playerWheelName", "wheel_" + name }, { "playerLevel", 7 } };
        if (pic != null) h["dsrPic"] = pic;   // older versions send no picture at all
        return h;
    }

    static bool SameBytes(object a, byte[] b) { var x = a as byte[]; return x != null && b != null && x.SequenceEqual(b); }

    static OperationResponse PunEnter(Client c, int port, string userId, Hashtable me, bool create)
    {
        PunAuth(c, port, userId);
        if (create) c.Op(227, new Dictionary<byte, object> { { 255, "dsr-pics" }, { 213, "TurfWars" }, { 212, (byte)2 } });
        else c.Op(225, new Dictionary<byte, object> { { 213, "TurfWars" }, { 212, (byte)2 } });
        var m = c.WaitResponse(create ? (byte)227 : (byte)225);
        if (m == null || m.ReturnCode != 0) return m;
        c.Disconnect();
        PunAuth(c, port, userId);
        var prm = new Dictionary<byte, object> { { 255, "dsr-pics" }, { 249, me }, { 250, true } };
        if (create)
        {
            prm[248] = new Hashtable { { (byte)253, true }, { (byte)254, true }, { (byte)255, (byte)12 }, { (byte)249, true }, { "map", "Plaza" } };
            prm[241] = true;
        }
        c.Op(create ? (byte)227 : (byte)226, prm);
        return c.WaitResponse(create ? (byte)227 : (byte)226, 8000);
    }

    static void PictureTests()
    {
        int port = 46793;
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, HostUserId = "pic-host", HostName = "Pat", MaxPlayers = 12 });
        string err;
        Check("pictures: server starts", server.Start(out err));
        byte[] picA = Pic(1, 6000), picB = Pic(2, 20000), picC = Pic(3, 4500);

        var H = new Client("PicHost");
        var hc = PunEnter(H, port, "pic-host", Me("Pat", picA, "deck_pat"), true);
        Check("pictures: host makes the match with its picture, name and board", hc != null && hc.ReturnCode == 0);

        var J = new Client("PicJoin");
        var jr = PunEnter(J, port, "pic-join", Me("Jo", picB, "deck_jo"), false);
        var actors = jr != null && jr.Parameters.ContainsKey(249) ? jr.Parameters[249] as Hashtable : null;
        var hostProps = actors != null ? actors[1] as Hashtable : null;
        Check("pictures: a joiner gets the host's picture (6000 bytes, unchanged), name and board",
              jr != null && jr.ReturnCode == 0 && hostProps != null && SameBytes(hostProps["dsrPic"], picA) && (string)hostProps[(byte)255] == "Pat" && (string)hostProps["playerDeckName"] == "deck_pat");
        var ev = H.WaitEvent(255, 3000, e => (int)e.Parameters[254] == 2);
        var joinProps = ev != null ? ev.Parameters[249] as Hashtable : null;
        Check("pictures: the host gets the joiner's picture (20000 bytes, unchanged), name and board",
              joinProps != null && SameBytes(joinProps["dsrPic"], picB) && (string)joinProps[(byte)255] == "Jo" && (string)joinProps["playerDeckName"] == "deck_jo");

        // a new picture chosen mid-lobby
        H.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { "dsrPic", picC } } }, { 254, 1 }, { 250, true } });
        var ch = J.WaitEvent(253, 3000, e => (int)e.Parameters[253] == 1);
        Check("pictures: a changed picture reaches the others", ch != null && SameBytes(((Hashtable)ch.Parameters[251])["dsrPic"], picC));
        // picture removed: an empty value
        H.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { "dsrPic", new byte[0] } } }, { 254, 1 }, { 250, true } });
        var cl = J.WaitEvent(253, 3000, e => (int)e.Parameters[253] == 1);
        var clv = cl != null ? ((Hashtable)cl.Parameters[251])["dsrPic"] as byte[] : null;
        Check("pictures: \"no picture\" (an empty value) reaches the others", clv != null && clv.Length == 0);

        // a late joiner sees the latest state
        var L = new Client("PicLate");
        var lr = PunEnter(L, port, "pic-late", Me("Lu", null, "deck_lu"), false);
        var la = lr != null && lr.Parameters.ContainsKey(249) ? lr.Parameters[249] as Hashtable : null;
        var lh = la != null ? la[1] as Hashtable : null;
        var lj = la != null ? la[2] as Hashtable : null;
        Check("pictures: a later joiner gets everyone's current pictures (host: none now, joiner: theirs)",
              lh != null && lj != null && lh["dsrPic"] is byte[] && ((byte[])lh["dsrPic"]).Length == 0 && SameBytes(lj["dsrPic"], picB));

        // a full room of the largest allowed pictures
        var many = new List<Client>();
        var pics = new Dictionary<int, byte[]>();
        bool allIn = true;
        for (int i = 0; i < 8; i++)
        {
            var c = new Client("Pic" + i);
            many.Add(c);
            byte[] p = Pic(100 + i, 32 * 1024);
            var r = PunEnter(c, port, "pic-" + i, Me("P" + i, p, "deck_" + i), false);
            allIn &= r != null && r.ReturnCode == 0;
            if (r != null && r.ReturnCode == 0) pics[(int)r.Parameters[254]] = p;
        }
        var last = new Client("PicLast");
        var lastR = PunEnter(last, port, "pic-last", Me("Zed", Pic(999, 32 * 1024), "deck_z"), false);
        var all = lastR != null && lastR.Parameters.ContainsKey(249) ? lastR.Parameters[249] as Hashtable : null;
        bool intact = all != null && pics.All(kv => all[kv.Key] is Hashtable && SameBytes(((Hashtable)all[kv.Key])["dsrPic"], kv.Value));
        Check("pictures: 12 players with 32 KB pictures each - the 12th gets all 11 others' pictures intact (" + (all != null ? all.Count : 0) + " players listed)",
              allIn && lastR != null && lastR.ReturnCode == 0 && intact && all.Count == 12);
        foreach (var c in many) c.Disconnect();
        last.Disconnect(); L.Disconnect(); J.Disconnect(); H.Disconnect();
        server.Stop("test over");
    }
}
