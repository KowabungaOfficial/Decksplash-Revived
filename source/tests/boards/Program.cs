using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Data.Customisation;
using DeckSplashRevival;
using DeckSplashRevival.MapGen;

static class P
{
    static int fails, passes;
    static void Check(bool ok, string what) { if (ok) passes++; else fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }

    static int Main()
    {
        // a stock-like item list (the real one has 115/53/59 entries; a few are enough here)
        var lookup = new BoardVisualisationDataLookup();
        lookup.Decks = new Dictionary<string, BoardVisualisationData> { { "default", D("deck/common/default") }, { "deck_arrows", D("deck/common/arrows") } };
        lookup.Trucks = new Dictionary<string, BoardVisualisationData> { { "default", D("truck/common/default") }, { "truck_colour_amber", D("truck/common/commontruck001") } };
        lookup.Wheels = new Dictionary<string, BoardVisualisationData> { { "default", D("wheel/common/default") }, { "wheel_colour001", D("wheel/common/comwheel001a") } };

        object back = Hooks.AugmentBoardLookup(lookup);
        Check(ReferenceEquals(back, lookup), "the hook hands back the same list");
        Check(lookup.Decks.Count == 27 && lookup.Trucks.Count == 27 && lookup.Wheels.Count == 27, "25 decks, 25 trucks and 25 wheels added (" + lookup.Decks.Count + "/" + lookup.Trucks.Count + "/" + lookup.Wheels.Count + ")");
        Check(lookup.Decks.Keys.First() == "default", "stock default stays first (the game falls back to the first entry)");
        Hooks.AugmentBoardLookupFrom(lookup, null);
        Check(lookup.Decks.Count == 27, "adding twice does not duplicate");

        var names = new HashSet<string>();
        foreach (var kind in new[] { "deck", "truck", "wheel" })
        {
            var dict = kind == "deck" ? lookup.Decks : kind == "truck" ? lookup.Trucks : lookup.Wheels;
            int ok = 0;
            for (int i = 0; i < Boards.Count; i++)
            {
                string id = Boards.Id(kind, i);
                BoardVisualisationData d;
                if (!dict.TryGetValue(id, out d)) continue;
                string k; int n; string tk; int tn;
                bool a = Boards.Parse(d.AssetPath, out k, out n) && k == kind && n == i;
                bool b = Boards.Parse(d.ThumbnailPath, out tk, out tn) && tk == kind && tn == i;
                bool c = Boards.IndexOf(id) == i && Boards.IsOurs(id) && Boards.DisplayName(id) == Boards.Names[i];
                if (a && b && c) ok++;
                names.Add(id);
            }
            Check(ok == 25, kind + ": every item has a resolvable piece path, thumbnail path and name (" + ok + ")");
        }
        Check(names.Count == 75, "75 unique item ids");
        Check(Boards.Rarity("deck_dsr_skatewindows") == "epic" && Boards.Rarity("truck_dsr_skatewindows") == "rare" && Boards.Rarity("wheel_dsr_lordbearings") == "rare", "rarities: decks epic, trucks and wheels rare");
        Check(Boards.Rarity("deck_arrows") == null && !Boards.IsOurs("deck_arrows") && Boards.DisplayName("deck_arrows") == null, "stock items untouched");
        Check(LocalBackend.RarityOf("deck_dsr_pizzahurt") == "epic", "catalog rarity uses the new item rarity");
        string pk; int pi;
        Check(!Boards.Parse("Data/Customisation/Inventory/deck/common/arrows", out pk, out pi), "stock paths are not taken");
        Check(!Boards.Parse("dsr:deck:25", out pk, out pi) && !Boards.Parse("dsr:deck:-1", out pk, out pi) && !Boards.Parse("dsr:hat:1", out pk, out pi), "bad dsr paths are rejected");
        Check(Boards.Names.Length == 25 && Boards.Slugs.Length == 25 && Boards.Slugs.Distinct().Count() == 25, "25 names and 25 unique slugs");

        // every texture the code asks for is embedded
        var res = new HashSet<string>(typeof(Boards).Assembly.GetManifestResourceNames());
        int missing = 0;
        foreach (var kind in new[] { "deck", "truck", "wheel" })
            for (int i = 0; i < 25; i++) if (!res.Contains("DSR.board_" + kind + "_" + i.ToString("00") + ".jpg")) missing++;
        Check(missing == 0, "all 75 piece textures embedded (" + missing + " missing)");
        Check(res.Contains("DSR.board_thumbs.jpg") && res.Contains("DSR.board_thumbs_a.png"), "thumbnail atlas embedded");
        // 1.9.1: every custom map has its own loading picture, embedded
        int pics = 0, maps = 0;
        foreach (MapDef d in Designs.All) { maps++; if (LoadingArt.Has(d.Name)) pics++; }
        Check(maps == 7 && pics == maps, "every custom map has a loading picture (" + pics + "/" + maps + ")");
        Check(res.Count(r => r.StartsWith("DSR.loading_") && r.EndsWith(".jpg")) == 7, "7 loading pictures embedded");
        Check(!LoadingArt.Has("Plaza") && !LoadingArt.Has("Beach") && !LoadingArt.Has(null), "the stock arenas keep their own pictures");
        Check(LoadingArt.MatchFound(null) == null, "game-found screen: nothing to swap gives back what it got");

        // 1.9.2: what the game reads is the edited art: every embedded picture is byte-for-byte the file in res/
        // (dumped to embedded/ so the art checks can look at the DLL's own bytes)
        string resDir = Environment.GetEnvironmentVariable("DSR_RES") ?? "../../res";
        string dump = Environment.GetEnvironmentVariable("DSR_DUMP");
        if (dump != null) System.IO.Directory.CreateDirectory(dump);
        int same = 0, pictures = 0;
        var asm = typeof(Boards).Assembly;
        foreach (string r in res.Where(r => r.StartsWith("DSR.board_") || r.StartsWith("DSR.loading_")).OrderBy(r => r))
        {
            pictures++;
            byte[] b;
            using (var st = asm.GetManifestResourceStream(r)) { var ms = new System.IO.MemoryStream(); st.CopyTo(ms); b = ms.ToArray(); }
            string f = System.IO.Path.Combine(resDir, r.Substring(4));
            if (System.IO.File.Exists(f) && System.IO.File.ReadAllBytes(f).SequenceEqual(b)) same++;
            else Console.WriteLine("  differs: " + r);
            if (dump != null) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dump, r.Substring(4)), b);
        }
        Check(pictures == 84 && same == pictures, "embedded deck/truck/wheel/thumbnail/loading pictures are the current art files (" + same + "/" + pictures + ")");

        // 1.9.2: every place the game shows a board piece, a thumbnail or a map picture goes through the mod
        var graph = Coverage.CallGraph(Environment.GetEnvironmentVariable("DSR_GAME_DLL") ?? typeof(BoardVisualisationDataLookup).Assembly.Location);
        Func<string, string, bool> calls = (m, target) => graph.ContainsKey(m) && graph[m].Contains("DeckSplashRevival.Hooks::" + target);
        const string DC = "Data.Customisation.";
        var expected = new List<string[]>
        {
            new[] { DC + "BoardVisualisationDataLookup::Create", "AugmentBoardLookup" },
            new[] { DC + "BoardVisualisationDataLookup::<Load>m__0", "AugmentBoardLookupFrom" },
            new[] { DC + "SkateboardCustomisationNodes::LoadDeck", "LoadBoardOption" },
            new[] { DC + "SkateboardCustomisationNodes::LoadTruck", "LoadBoardTrucks" },
            new[] { DC + "SkateboardCustomisationNodes::LoadWheel", "LoadBoardOption" },
            new[] { DC + "SkateboardCustomisationPieceNode::LoadDeck", "LoadBoardOption" },
            new[] { DC + "SkateboardCustomisationPieceNode::LoadTruck", "LoadBoardTrucks" },
            new[] { DC + "SkateboardCustomisationPieceNode::LoadWheel", "LoadBoardOption" },
            new[] { "UI.Screens.CustomiseDeckScreen::LoadThumbnail", "LoadBoardThumbnail" },
            new[] { "GameStateMachine.Multiplayer.PreMatchState::get_Screen", "MatchLoadingScreen" },
            new[] { "GameStateMachine.PrepareForGameState::get_Screen", "MatchLoadingScreen" },
            new[] { "GameStateMachine.SinglePlayerStates.PreSinglePlayerState::get_Screen", "FreeSkateLoadingScreen" },
            new[] { "UI.LoadingScreen::Show", "LoadingScreenShown" },
            new[] { "UI.Screens.CommonScreenElements::StartMatchMakingCountdown", "MatchFoundPicture" },
        };
        var missingHooks = expected.Where(e => !calls(e[0], e[1])).Select(e => e[0]).ToList();
        Check(missingHooks.Count == 0, "all 14 display paths call the mod (" + (missingHooks.Count == 0 ? "ok" : "missing: " + string.Join(", ", missingHooks)) + ")");
        // ...and there are no other ones: nothing else in the game reads a piece path, a thumbnail path or a loading picture
        Func<string, HashSet<string>> readers = member => new HashSet<string>(graph.Where(kv => kv.Value.Contains(member)).Select(kv => kv.Key));
        var pieceReaders = readers(DC + "BoardVisualisationData::get_AssetPath");
        var thumbReaders = readers(DC + "BoardVisualisationData::get_ThumbnailPath");
        var pictureReaders = readers("Data.LoadingScreenDefinition::get_Asset");
        var screenUsers = readers("Framework.Core.FSM.IForceLoadingScreen::get_Screen");
        var pieceAllowed = new HashSet<string>(expected.Skip(2).Take(6).Select(e => e[0]));
        Check(pieceReaders.Count > 0 && pieceReaders.IsSubsetOf(pieceAllowed), "no other code loads board pieces (" + string.Join(", ", pieceReaders.Except(pieceAllowed)) + ")");
        Check(thumbReaders.SetEquals(new[] { "UI.Screens.CustomiseDeckScreen::LoadThumbnail" }), "no other code loads board thumbnails (" + string.Join(", ", thumbReaders) + ")");
        Check(pictureReaders.SetEquals(new[] { "UI.LoadingScreen::Show", "UI.Screens.CommonScreenElements::StartMatchMakingCountdown" }), "no other code shows a loading picture (" + string.Join(", ", pictureReaders) + ")");
        Check(screenUsers.SetEquals(new[] { "Framework.Core.FSM.StateMachine::SwitchStateWithLoading" }), "loading screens are only picked in one place (" + string.Join(", ", screenUsers) + ")");
        // every state that can ask for an arena picture tells the mod which map it loads (start-up states ask for the start-up picture)
        var screenStates = graph.Keys.Where(k => k.EndsWith("::get_Screen") && graph[k].Count > 0 && !k.StartsWith("Data.LoadingScreenDefinition")).ToList();
        var arenaStates = screenStates.Where(k => graph[k].Contains("Bossa.Skateyboard.MapInfo::get_MapType") || graph[k].Contains("SinglePlayer.Challenges.SingleLevelData::get_LoadingScreen")).ToList();
        Check(arenaStates.Count == 3 && arenaStates.All(k => calls(k, "MatchLoadingScreen") || calls(k, "FreeSkateLoadingScreen")), "every state that shows an arena picture is covered (" + string.Join(", ", arenaStates) + ")");
        Console.WriteLine($"{passes} passed, {fails} failed");
        return fails == 0 ? 0 : 1;
    }

    static BoardVisualisationData D(string p) { var d = new BoardVisualisationData(); d.AssetPath = "Data/Customisation/Inventory/" + p; d.ThumbnailPath = p; return d; }
}
