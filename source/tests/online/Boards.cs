// 1.9.20: a board changed from the pause menu mid-match goes out as one player-property change with the three board
// keys (PauseDeck.Apply). Checks that the match server hands it to everyone at once, keeps the player's other
// properties (name, picture, level) as they were, and that someone joining afterwards gets the new board.
using System;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using DeckSplashRevival.Net;

static partial class P
{
    static void BoardTests()
    {
        int port = 46794;
        var server = new HostServer(new HostSettings { Port = port, AppVersion = Ver, HostUserId = "board-host", HostName = "Pat", MaxPlayers = 12 });
        string err;
        Check("boards: server starts", server.Start(out err));
        byte[] picJ = Pic(7, 9000);

        var H = new Client("BoardHost");
        var hc = PunEnter(H, port, "board-host", Me("Pat", Pic(6, 5000), "deck_pat"), true);
        var J = new Client("BoardJoin");
        var jr = PunEnter(J, port, "board-join", Me("Jo", picJ, "deck_jo"), false);
        Check("boards: host and a player are in the match", hc != null && hc.ReturnCode == 0 && jr != null && jr.ReturnCode == 0);
        H.WaitEvent(255, 3000, e => (int)e.Parameters[254] == 2);

        // Jo opens Customise Deck from the pause menu and equips another deck, trucks and wheels
        var board = new Hashtable { { "playerDeckName", "deck_new" }, { "playerTruckName", "truck_new" }, { "playerWheelName", "wheel_new" } };
        J.Op(252, new Dictionary<byte, object> { { 251, board }, { 254, 2 }, { 250, true } });
        var ch = H.WaitEvent(253, 3000, e => e.Parameters.ContainsKey(253) && (int)e.Parameters[253] == 2);
        var got = ch != null ? ch.Parameters[251] as Hashtable : null;
        Check("boards: a board changed mid-match reaches the others at once (deck, trucks and wheels in one go)",
              got != null && (string)got["playerDeckName"] == "deck_new" && (string)got["playerTruckName"] == "truck_new" && (string)got["playerWheelName"] == "wheel_new");
        Check("boards: ...and only the board: the name and picture aren't sent again or cleared", got != null && !got.ContainsKey("dsrPic") && !got.ContainsKey((byte)255));

        // twice more, quickly (equipping one item after another): the last one wins
        J.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { "playerDeckName", "deck_2" }, { "playerTruckName", "truck_new" }, { "playerWheelName", "wheel_new" } } }, { 254, 2 }, { 250, true } });
        J.Op(252, new Dictionary<byte, object> { { 251, new Hashtable { { "playerDeckName", "deck_2" }, { "playerTruckName", "truck_new" }, { "playerWheelName", "wheel_3" } } }, { 254, 2 }, { 250, true } });
        var c2 = H.WaitEvent(253, 3000, e => e.Parameters.ContainsKey(253) && (int)e.Parameters[253] == 2 && (string)((Hashtable)e.Parameters[251])["playerWheelName"] == "wheel_3");
        Check("boards: changes one after another arrive in order, the last one last", c2 != null && (string)((Hashtable)c2.Parameters[251])["playerDeckName"] == "deck_2");

        // someone joins after the change: they get the new board with Jo's name and picture intact
        var L = new Client("BoardLate");
        var lr = PunEnter(L, port, "board-late", Me("Lu", null, "deck_lu"), false);
        var la = lr != null && lr.Parameters.ContainsKey(249) ? lr.Parameters[249] as Hashtable : null;
        var lj = la != null ? la[2] as Hashtable : null;
        Check("boards: a later joiner gets the changed board, with the name, picture and level as they were",
              lj != null && (string)lj["playerDeckName"] == "deck_2" && (string)lj["playerTruckName"] == "truck_new" && (string)lj["playerWheelName"] == "wheel_3"
              && (string)lj[(byte)255] == "Jo" && SameBytes(lj["dsrPic"], picJ) && Convert.ToInt32(lj["playerLevel"]) == 7);
        L.Disconnect(); J.Disconnect(); H.Disconnect();
        server.Stop("test over");
    }
}
