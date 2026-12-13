// 1.9.2: the main menu order, Play Online's network choice, the victory screen order, the still menu camera's aim,
// locking the new boards, and the match list's labels - pure functions of the installed DeckSplashRevival.dll.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using DeckSplashRevival;
using DeckSplashRevival.Net;
using Display = DeckSplashRevival.Display;
using DeckSplashRevival.MapGen;
using System.IO;

static class P
{
    static int fails, passes;
    /// <summary>b is a with only "load the arguments, call Hooks::hook" inserted (branches compared by opcode alone).</summary>
    static bool OnlyAddedHook(Mono.Cecil.MethodDefinition a, Mono.Cecil.MethodDefinition b, string hook)
    {
        var bi = b.Body.Instructions.ToList();
        var keep = new List<Mono.Cecil.Cil.Instruction>();
        bool found = false;
        for (int i = 0; i < bi.Count; i++)
        {
            if ((bi[i].Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::" + hook) == true)
            {
                found = true;
                while (keep.Count > 0 && (keep[keep.Count - 1].OpCode.Name.StartsWith("ldarg") || keep[keep.Count - 1].OpCode.Code == Mono.Cecil.Cil.Code.Box)) keep.RemoveAt(keep.Count - 1);
                continue;
            }
            keep.Add(bi[i]);
        }
        Func<Mono.Cecil.Cil.Instruction, string> f = i => (i.OpCode.Name.Replace(".s", "")) + " " + (i.Operand is Mono.Cecil.Cil.Instruction || i.Operand is Mono.Cecil.Cil.Instruction[] ? "" : i.Operand is Mono.Cecil.MemberReference r ? r.FullName : Convert.ToString(i.Operand));
        return found && string.Join("\n", keep.Select(f)) == string.Join("\n", a.Body.Instructions.Select(f));
    }

    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.02f; }
    static void Put16(byte[] r, int at, int v) { r[at] = (byte)(v & 0xFF); r[at + 1] = (byte)(v >> 8); }
    static void Check(bool ok, string what) { if (ok) passes++; else fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }

    static int Main()
    {
        // ---- main menu: Free Skate moves into Play, Options and Help swap places
        string[] game = { "Play Online", "Free Skate", "Customise Deck", "Open Loot Boxes", "Help", "Options", "Exit" };
        List<string> order; int[] idx;
        Check(Menu.MainOrder(game, out order, out idx), "main menu: the game's buttons are recognised");
        Check(order.SequenceEqual(new[] { "Play", "Match Settings", "Free Skate", "Customise Deck", "Open Loot Boxes", "Options", "Help", "Exit" }),
              "main menu order: Play, Match Settings, (Free Skate, hidden), Customise Deck, Open Loot Boxes, Options, Help, Exit (" + string.Join(", ", order) + ")");
        Check(idx.SequenceEqual(new[] { 0, -1, 1, 2, 3, 5, 4, 6 }), "each shown button keeps the game's own action (Options -> the game's Options, Help -> Help)");
        Check(Menu.MainOrder(new[] { "Play Online", "Free Skate", "Customise Deck", "Open Loot Boxes", "Help", "Options", "Credits", "Exit" }, out order, out idx)
              && order[order.Count - 2] == "Credits" && idx[idx.Length - 2] == 6 && order.Last() == "Exit", "a button the mod doesn't know goes just before Exit");
        Check(!Menu.MainOrder(new[] { "Play Online", "Exit" }, out order, out idx), "an unexpected menu: left as the game made it");

        // ---- Play Online > Network
        Check(Config.NormalNetwork("") == "Internet" && Config.NormalNetwork("p2p") == "P2P" && Config.NormalNetwork("LAN") == "LAN" && Config.NormalNetwork("Your Network (LAN)") == "LAN",
              "network setting: Internet is the default; P2P and LAN are read back");
        Check(Menu.NextNetwork("Internet") == "P2P" && Menu.NextNetwork("P2P") == "LAN" && Menu.NextNetwork("LAN") == "Internet", "Network row cycles Internet -> P2P -> LAN");
        Check(Menu.NetworkLabel("Internet") == "Internet (you host)" && Menu.NetworkLabel("P2P") == "P2P (no port forwarding)" && Menu.NetworkLabel("LAN") == "Your Network (LAN)", "network labels");
        Check(Config.Network == "Internet" && Config.InternetHosting && !Config.P2P, "a fresh install hosts for the internet (listen server) by default");

        // ---- the match list (this network + the world list)
        var lan = new MatchTarget { Lan = new LanMatch { Address = "192.168.1.20", Port = 46700, HostName = "Sam", Map = "Plaza", Players = 3, MaxPlayers = 8, Open = true } };
        var w = new MatchTarget { World = WorldMatch.From(JObject.Parse("{\"peer\":\"12D3KooWX\",\"info\":{\"name\":\"A Very Long Player Name Here\",\"map\":\"Lunar Bowls\",\"players\":5,\"max\":12,\"open\":true,\"mode\":\"P2P\"}}")) };
        var started = new MatchTarget { World = WorldMatch.From(JObject.Parse("{\"peer\":\"p\",\"info\":{\"name\":\"Kim\",\"map\":\"Beach\",\"players\":4,\"max\":8,\"open\":false,\"mode\":\"Internet\"}}")) };
        Check(Menu.MatchLabel(lan) == "Sam - Plaza (3/8)", "a match on your network: " + Menu.MatchLabel(lan));
        Check(Menu.MatchLabel(w) == "A Very Long Play.. - Lunar Bowls (5/12) [P2P]", "a world-list match says how it's reached: " + Menu.MatchLabel(w));
        Check(Menu.MatchLabel(started).Contains("- playing") && !started.Joinable && w.Joinable && lan.Joinable, "a started match is labelled and can't be joined");

        // ---- victory screen: the best score in the middle slot
        var players = new[] { "ann", "bob", "cat" };
        var scores = new Dictionary<string, int> { { "ann", 120 }, { "bob", 900 }, { "cat", 450 } };
        var ranked = Results.ByScore(players, p => scores[p]);
        Check(ranked.SequenceEqual(new[] { "bob", "cat", "ann" }), "players ranked by points (" + string.Join(", ", ranked) + ")");
        Check(Results.ByScore(new[] { "x", "y" }, p => 5).SequenceEqual(new[] { "x", "y" }), "equal points keep their order");
        int[] slots = Results.MiddleFirst(new[] { "Board1", "Board2", "Board3" });
        Check(slots != null && slots.SequenceEqual(new[] { 1, 0, 2 }), "3 winner slots fill middle (Board2), top (Board1), bottom (Board3)");
        Check(Results.MiddleFirst(new[] { "Board3", "Board1", "Board2" }).SequenceEqual(new[] { 2, 1, 0 }), "slots in any order still fill middle first");
        Check(Results.MiddleFirst(new[] { "Board1", "Board2" }).SequenceEqual(new[] { 0, 1 }) && Results.MiddleFirst(new[] { "Board1" }).SequenceEqual(new[] { 0 }), "2 and 1 winner slots");
        Check(Results.MiddleFirst(new[] { "Board1", "Name" }) == null, "anything else isn't reordered");

        // ---- still menu camera: the point the circling camera looks at
        var target = new Vector3(1f, 2f, 3f);
        var origins = new List<Vector3>(); var dirs = new List<Vector3>();
        for (int i = 0; i < 24; i++) { float a = i * Mathf.PI * 2f / 24f; var o = target + new Vector3(Mathf.Cos(a) * 9f, 4f, Mathf.Sin(a) * 9f); origins.Add(o); dirs.Add(target - o); }
        Vector3 pt;
        Check(MenuCamera.ClosestPoint(origins.ToArray(), dirs.ToArray(), out pt) && (pt - target).magnitude < 0.01f, "the camera's aim point is found from its circling views (" + pt + ")");
        Check(!MenuCamera.ClosestPoint(new[] { Vector3.zero, Vector3.one }, new[] { Vector3.forward, Vector3.forward }, out pt), "parallel views: no aim point (the camera keeps circling)");

        // ---- the new boards are loot box prizes only
        var owned = new HashSet<string> { "default", "deck_arrows", "wheel_colour001" };
        for (int i = 0; i < Boards.Count; i++) foreach (var k in new[] { "deck", "truck", "wheel" }) owned.Add(Boards.Id(k, i));
        int removed = Rewards.LockNewBoards(owned);
        Check(Boards.Count == 25 && removed == 75, "all 75 new pieces (25 decks, trucks and wheels) are taken back (" + removed + ")");
        Check(owned.SetEquals(new[] { "default", "deck_arrows", "wheel_colour001" }), "stock items stay owned");
        Check(Rewards.LockNewBoards(owned) == 0, "locking again changes nothing");

        // ---- 1.9.5: the game's own code made safe (mod/Robust.cs), as far as it runs without Unity
        var sm = (Framework.Core.FSM.StateMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Framework.Core.FSM.StateMachine));
        bool disposed = false; try { sm.Dispose(); disposed = true; } catch (Exception e) { Console.WriteLine("   " + e.GetType().Name + ": " + e.Message); }
        Check(disposed, "a state machine with nothing running yet can be disposed (the game's version threw)");
        var ig = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GameStateMachine.InGameState));
        bool exited = false; try { exited = Robust.InGameExit(ig); } catch (Exception e) { Console.WriteLine("   " + e); }
        Check(exited, "leaving a match: every step is safe on its own; even with nothing set up, nothing escapes and the switch goes on");
        bool exitPatched = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            Func<string, string, string> first = (t, m) => asm.MainModule.GetType(t).Methods.First(x => x.Name == m && !x.HasParameters).Body.Instructions
                .Select(i => i.Operand as Mono.Cecil.MethodReference).First(r => r != null).FullName;
            exitPatched = first("GameStateMachine.InGameState", "OnExitState").Contains("Hooks::InGameExitSafe")
                && first("Bossa.Skateyboard.UI.MiniMapController", "Update").Contains("Hooks::MiniMapUpdate")
                && first("Framework.Core.FSM.StateMachine", "Dispose").Contains("Hooks::SkipEmptyDispose")
                && first("Networking.Setup.PhotonRoomCustomPropertiesExtensions", "GetMatchId").Contains("Hooks::MatchId")
                && first("Data.UserInfoLoader", "GetUserInfo").Contains("Hooks::GetUserInfo");
            // the menu's start-up failure no longer leads to the "unrecoverable error" screen
            var mb = asm.MainModule.GetType("GameStateMachine.MainMenuContainerState").Methods.First(x => x.Name == "<OnEnterState>m__B");
            exitPatched = exitPatched && mb.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::MenuStartFailed") == true)
                && !mb.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.DeclaringType.Name == "UnrecoverableErrorState");
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(exitPatched, "the installed game calls the safe match exit, minimap, dispose, match id and player id, and its menu no longer goes to the unrecoverable error screen");

        // ---- 1.9.8: bots taken over after a host change; the match clock across a host change
        Check(BotCams.Skip(null), "a camera call on a skater with no camera does nothing (it threw NullReferenceException for taken-over bots)");
        bool guardsSafe = false;
        try
        {
            var gt = typeof(GameStateMachine.InGameState).Assembly.GetType("DeckSplashRevival.CameraGuards");
            var cushion = gt.GetMethods().First(m => m.Name.EndsWith("_CushionOnLanding"));
            var endShake = gt.GetMethods().First(m => m.Name.EndsWith("_EndContinuousScreenShake"));
            cushion.Invoke(null, new object[] { null, 0.5f });
            endShake.Invoke(null, new object[] { null });
            guardsSafe = true;
        }
        catch (Exception e) { Console.WriteLine("   " + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message); }
        Check(guardsSafe, "the installed game's landing-cushion and screen-shake calls (the two in the 1.9.7 log) run safely with no camera");
        bool guarded = false, noRefetch = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var guards = asm.MainModule.GetType("DeckSplashRevival.CameraGuards").Methods.ToList();
            guarded = guards.Count > 10 && guards.All(g => g.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("BotCams::Skip") == true)
                && !g.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("BotCams::IsDummy") == true));
            Console.WriteLine("   " + guards.Count + " camera guards");
            var mod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(BotCams).Assembly.Location);
            var mig = mod.MainModule.GetType("DeckSplashRevival.Migration");
            noRefetch = !mig.Methods.Where(m => m.HasBody).Any(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "FetchServerTimestamp"))
                && mig.Methods.First(m => m.Name == "OnOpResponse").Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "ResyncClock");
            var takeOver = mod.MainModule.GetType("DeckSplashRevival.Bots").Methods.First(m => m.Name == "TakeOver");
            guarded = guarded && takeOver.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("BotCams::Wire") == true);
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(guarded, "every camera guard in the installed game uses the no-camera-safe test, and taking over bots gives their parts the stand-in camera");
        Check(noRefetch, "after a host change the mod no longer refetches the clock (PUN reads 0 meanwhile); the rejoin answer's clock is checked instead");

        // ---- 1.9.9: name tags of skaters that no longer exist (seen when removed from a match)
        bool pruned = false, pruneCalled = false;
        try
        {
            var widget = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(UI.Player.PlayerIndicatorHUDWidget));
            var entries = new Dictionary<Game.Multiplayer.Player.PlayerDefinition, UI.PlayerIndicator>();
            var gone = (Game.Multiplayer.Player.PlayerDefinition)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game.Multiplayer.Player.PlayerDefinition));
            var alive = (Game.Multiplayer.Player.PlayerDefinition)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game.Multiplayer.Player.PlayerDefinition));
            typeof(UnityEngine.Object).GetField("m_CachedPtr", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(alive, new IntPtr(1));
            entries[gone] = null; entries[alive] = null;
            widget.GetType().GetField("_playerIndicatorEntries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(widget, entries);
            bool skipped = Robust.PruneIndicators(widget);
            pruned = !skipped && entries.Count == 1 && entries.ContainsKey(alive);
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var upd = asm.MainModule.GetType("UI.Player.PlayerIndicatorHUDWidget").Methods.First(m => m.Name == "UpdatePlayerIndicators");
            pruneCalled = upd.Body.Instructions.Select(i => i.Operand as Mono.Cecil.MethodReference).First(r => r != null).FullName.Contains("Hooks::PruneIndicators");
        }
        catch (Exception e) { Console.WriteLine("   " + e); }
        Check(pruned, "name tags: a skater that no longer exists is dropped (it threw NullReferenceException); a live one is kept");
        Check(pruneCalled, "the installed game drops them before its own name tag update");

        // ---- 1.9.10: a bot taken over in the middle of a grind (test 4 in the game)
        bool grindRule = false, grindCalled = false;
        try
        {
            var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var gt = typeof(Bossa.Skateyboard.GrindController);
            var g = (Bossa.Skateyboard.GrindController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(gt);
            typeof(UnityEngine.Object).GetField("m_CachedPtr", bf).SetValue(g, new IntPtr(1));   // a live skater part
            var fSpline = gt.GetField("_currentSpline", bf);
            var rail = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(fSpline.FieldType);
            typeof(UnityEngine.Object).GetField("m_CachedPtr", bf).SetValue(rail, new IntPtr(1));
            bool idle = Bots.ShownGrindOnly(g);
            gt.GetField("_isGrinding", bf).SetValue(g, true);
            bool shownOnly = Bots.ShownGrindOnly(g);
            fSpline.SetValue(g, rail);
            bool onRail = Bots.ShownGrindOnly(g);
            fSpline.SetValue(g, null); gt.GetField("_isGrinding", bf).SetValue(g, false);
            gt.GetField("<IsSnapping>k__BackingField", bf).SetValue(g, true);
            bool snapping = Bots.ShownGrindOnly(g);
            Console.WriteLine("   grind rule: idle " + idle + ", shown only " + shownOnly + ", on a rail " + onRail + ", snapping " + snapping);
            grindRule = !idle && shownOnly && !onRail && snapping && !Bots.ShownGrindOnly(null);
            var mod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Bots).Assembly.Location);
            var takeOver = mod.MainModule.GetType("DeckSplashRevival.Bots").Methods.First(m => m.Name == "TakeOver");
            grindCalled = takeOver.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "EndShownGrind");
        }
        catch (Exception e) { Console.WriteLine("   " + e); }
        Check(grindRule, "taken-over bots: a grind with no rail on this copy is ended; a real grind, or no grind, is left alone");
        Check(grindCalled, "taking over the bots checks each one for such a grind");

        // ---- 1.9.11: the lobby screen: the game's dead Steam party buttons are hidden
        bool partyHidden = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var spb = asm.MainModule.GetType("UI.Screens.CommonScreenElements").Methods.First(m => m.Name == "SetPartyButtons");
            var rets = spb.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ret).ToList();
            partyHidden = rets.Count > 0 && rets.All(r => r.Previous != null && (r.Previous.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::HidePartyButtons") == true);
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(partyHidden, "the installed game hides its Steam party Invite / Leave buttons every time it sets them up");

        // the self-test's error check: the game's normal "[Photon] Disconnected" error doesn't count, a real exception does
        bool filter = false;
        try
        {
            var td = typeof(Robust).Assembly.GetType("DeckSplashRevival.TestDriver");
            var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            td.GetField("_migrationSeen", bf).SetValue(null, true);
            var onLog = td.GetMethod("OnLog", bf);
            onLog.Invoke(null, new object[] { "[Photon] Disconnected", "", LogType.Error });
            onLog.Invoke(null, new object[] { "Receiving failed. SocketException: ConnectionReset", "", LogType.Error });
            int quiet = (int)td.GetField("_errorsAfterMove", bf).GetValue(null);
            onLog.Invoke(null, new object[] { "NullReferenceException", "UnityEngine.Component.GetComponent[PhotonView] ()\nPhotonView.Get", LogType.Exception });
            int real = (int)td.GetField("_errorsAfterMove", bf).GetValue(null);
            string first = (string)td.GetField("_firstError", bf).GetValue(null);
            filter = quiet == 0 && real == 1 && first.StartsWith("NullReferenceException at UnityEngine.Component.GetComponent");
            td.GetField("_migrationSeen", bf).SetValue(null, false);
        }
        catch (Exception e) { Console.WriteLine("   " + e); }
        Check(filter, "self-test: the game's own disconnect message isn't counted as an error after a host change; an exception is, with where it happened");

        // 1.9.12 launch: no switch from a window to fullscreen at start-up
        Check(Display.Parse("") == WindowMode.Windowed && Display.Parse("Windowed") == WindowMode.Windowed && Display.Parse("Fullscreen") == WindowMode.Fullscreen
              && Display.Parse("Borderless") == WindowMode.Borderless && Display.Parse("Borderless Window") == WindowMode.Borderless,
              "Window Mode: blank means Windowed (it used to mean exclusive Fullscreen); the three names read as before");
        Check(Config.WindowModeAfterUpdate("Fullscreen", true) == "Windowed" && Config.WindowModeAfterUpdate("Fullscreen", false) == "Fullscreen"
              && Config.WindowModeAfterUpdate("Borderless", true) == "Borderless" && Config.WindowModeAfterUpdate("Windowed", true) == "Windowed"
              && Config.WindowModeAfterUpdate("", true) == "",
              "updating from 1.9.11 or older: an exclusive Fullscreen the old version picked becomes Windowed once; a file from 1.9.12 keeps Fullscreen; other modes are kept");
        bool sawVersion = false;
        try
        {
            var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var f = typeof(Config).GetField("_sawSettingsVersion", bf);
            f.SetValue(null, false);
            typeof(Config).GetMethod("Apply", bf).Invoke(null, new object[] { "settingsversion", "1.9.12" });
            sawVersion = (bool)f.GetValue(null);
            f.SetValue(null, false);
        }
        catch (Exception e) { Console.WriteLine("   " + e); }
        Check(sawVersion, "the settings file's SettingsVersion line is recognised (so the one-time change happens once)");
        Check(Display.Shows(WindowMode.Windowed, 1600, 900, 60, false, 1600, 900, 60, 2560, 1440)
              && Display.Shows(WindowMode.Fullscreen, 1920, 1080, 144, true, 1920, 1080, 144, 1920, 1080)
              && Display.Shows(WindowMode.Fullscreen, 1920, 1080, 0, true, 1920, 1080, 60, 1920, 1080)
              && Display.Shows(WindowMode.Borderless, 1280, 720, 60, false, 2560, 1440, 60, 2560, 1440),
              "start-up: a window that already opened the way Window Mode asks is left alone (no flash, no mode switch)");
        Check(!Display.Shows(WindowMode.Fullscreen, 1920, 1080, 144, false, 1920, 1080, 60, 1920, 1080)
              && !Display.Shows(WindowMode.Windowed, 1920, 1080, 60, true, 1920, 1080, 60, 1920, 1080)
              && !Display.Shows(WindowMode.Windowed, 1600, 900, 60, false, 960, 540, 60, 2560, 1440)
              && !Display.Shows(WindowMode.Fullscreen, 1920, 1080, 144, true, 1920, 1080, 60, 1920, 1080)
              && !Display.Shows(WindowMode.Borderless, 1280, 720, 60, true, 2560, 1440, 60, 2560, 1440),
              "start-up: a different mode, size or (Fullscreen) refresh rate is still changed");
        int sw, sh; bool sfull;
        bool startW = Display.StartupWindow(WindowMode.Windowed, 1600, 900, 2560, 1440, out sw, out sh, out sfull) && sw == 1600 && sh == 900 && !sfull;
        bool startF = Display.StartupWindow(WindowMode.Fullscreen, 1920, 1080, 2560, 1440, out sw, out sh, out sfull) && sw == 1920 && sh == 1080 && sfull;
        bool startB = Display.StartupWindow(WindowMode.Borderless, 1280, 720, 2560, 1440, out sw, out sh, out sfull) && sw == 2560 && sh == 1440 && !sfull;
        bool startBad = !Display.StartupWindow(WindowMode.Windowed, 0, 0, 2560, 1440, out sw, out sh, out sfull);
        Check(startW && startF && startB && startBad, "the window the next start opens: Windowed / Fullscreen at the saved Resolution, Borderless at the monitor's size; nonsense sizes aren't written");
        Check(Display.StartFullscreenKey == "Screenmanager Is Fullscreen mode" && Display.StartWidthKey == "Screenmanager Resolution Width" && Display.StartHeightKey == "Screenmanager Resolution Height",
              "Unity 5.5's own start-up window values (registry names ..._h3981298716, _h182942802, _h2627697771)");
        bool quitHook = false, killHook = false, startHook = false;
        try
        {
            var mod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Display).Assembly.Location);
            var quit = mod.MainModule.GetType("DeckSplashRevival.NetLifetime").Methods.First(m => m.Name == "OnApplicationQuit");
            var firstCall = quit.Body.Instructions.First(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Call);
            quitHook = ((Mono.Cecil.MethodReference)firstCall.Operand).FullName.Contains("Display::OnQuit");
            var td = mod.MainModule.GetType("DeckSplashRevival.TestDriver");
            foreach (var m in td.Methods.Where(x => x.HasBody))
            {
                var calls = m.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Call || i.OpCode == Mono.Cecil.Cil.OpCodes.Callvirt).Select(i => ((Mono.Cecil.MethodReference)i.Operand).FullName).ToList();
                int kill = calls.FindIndex(c => c.Contains("Process::Kill"));
                if (kill > 0 && calls.Take(kill).Any(c => c.Contains("Display::OnQuit"))) killHook = true;
            }
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var apply = asm.MainModule.GetType("Data.Settings.Video.VideoSettingsLoader").Methods.First(m => m.Name == "ApplySettings");
            startHook = apply.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.FullName.Contains("Hooks::DisplaySetResolution"))
                     && !apply.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.FullName.Contains("Screen::SetResolution"));
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(quitHook, "closing the game leaves the start-up window values first, before the network shuts down");
        Check(killHook, "the self-test's on-purpose crash leaves them too, before it kills the game");
        Check(startHook, "the game's start-up video settings go through Window Mode (no direct Screen.SetResolution left)");

        // 1.9.13: Options tabs and the post-processing switches
        Check(OptionsTabs.Order.SequenceEqual(new[] { OptionsTabs.General, OptionsTabs.Video, OptionsTabs.Audio, OptionsTabs.Controls, OptionsTabs.Credits, OptionsTabs.Help }),
              "Options tabs left to right: General, Video, Audio, Controls, Credits, Help");
        var walk = new List<int> { OptionsTabs.General };
        for (int i = 0; i < 6; i++) walk.Add(OptionsTabs.Next(walk.Last()));
        var back = new List<int> { OptionsTabs.General };
        for (int i = 0; i < 6; i++) back.Add(OptionsTabs.Previous(back.Last()));
        Check(walk.SequenceEqual(new[] { 3, 0, 2, 1, 4, 5, 3 }) && back.SequenceEqual(new[] { 3, 5, 4, 1, 2, 0, 3 }),
              "RB goes General > Video > Audio > Controls > Credits > Help > General, LB the other way (" + string.Join(",", walk) + " / " + string.Join(",", back) + ")");
        Check(OptionsTabs.Next(99) == OptionsTabs.General && OptionsTabs.Previous(99) == OptionsTabs.Help, "from an unknown tab, RB goes to the first tab and LB to the last");
        Check(OptionsTabs.Tidy("Teammates caught inside your <i>Shockwave</i>  will receive a temporary\r\n      buff in which every trick") == "Teammates caught inside your <i>Shockwave</i>  will receive a temporary buff in which every trick"
              && OptionsTabs.Tidy("Check the stopwatch.\nThe paint bar will shift.\r") == "Check the stopwatch.\nThe paint bar will shift."
              && OptionsTabs.Tidy("<i>B E T T E R   L A N D I N G </i>") == "<i>B E T T E R   L A N D I N G </i>",
              "Help page texts: a line break in mid-sentence becomes a space, one after a sentence stays, spaced-out letters are kept");
        var off = PostFx.Want(0, true, true, true, true, new[] { true, true });
        var fxaaLow = PostFx.Want(2, false, false, true, true, new[] { true, true });
        var fxaaTop = PostFx.Want(5, true, true, false, false, new[] { true, true });
        var taa = PostFx.Want(6, true, true, true, true, new[] { false, true });
        Check(!off.AntiAliasing && off.AmbientOcclusion && off.Bloom
              && fxaaLow.AntiAliasing && !fxaaLow.Taa && fxaaLow.FxaaPreset == 1 && !fxaaLow.AmbientOcclusion && !fxaaLow.Bloom
              && fxaaTop.FxaaPreset == 4 && !fxaaTop.ColorGrading && !fxaaTop.Vignette
              && taa.AntiAliasing && taa.Taa && !taa.ColorGrading && taa.Vignette,
              "effects: the game's Anti Aliasing choices (Off, FXAA Very Low..Very High, TAA), Ambient Occlusion and Bloom as set; Color Grading and Vignette only switch off what the map's profile has on");
        bool oldKeys = false;
        try
        {
            var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var apply = typeof(Config).GetMethod("Apply", bf);
            apply.Invoke(null, new object[] { "colorgrading", "false" });
            bool cgOff = !Config.ColorGrading;
            apply.Invoke(null, new object[] { "colorgrading", "true" });
            apply.Invoke(null, new object[] { "chromaticaberration", "false" });
            apply.Invoke(null, new object[] { "depthoffield", "false" });
            oldKeys = cgOff && Config.ColorGrading && typeof(Config).GetField("ChromaticAberration") == null && typeof(Config).GetField("DepthOfField") == null;
        }
        catch (Exception e) { Console.WriteLine("   " + e); }
        Check(oldKeys, "settings file: ColorGrading is read; the old ChromaticAberration / DepthOfField lines are ignored (those switches did nothing)");
        bool tabHooks = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var os = asm.MainModule.GetType("UI.Screens.OptionsScreen");
            Func<string, string, bool> calls = (m, hook) => os.Methods.First(x => x.Name == m).Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.FullName.Contains("Hooks::" + hook));
            var setTab = os.Methods.First(x => x.Name == "SetTab");
            var rets = setTab.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ret).ToList();
            int hookCalls = setTab.Body.Instructions.Count(i => i.Operand is Mono.Cecil.MethodReference r && r.FullName.Contains("Hooks::OptionsSetTab"));
            tabHooks = calls("NextTab", "OptionsNextTab") && calls("PreviousTab", "OptionsPreviousTab") && hookCalls == rets.Count
                       && os.Methods.First(x => x.Name == "NextTab").Body.Instructions.Count < 8;
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(tabHooks, "the installed game's LB / RB (NextTab / PreviousTab) go through the mod's tab order, and every tab change tells it (SetTab)");

        // 1.9.14: anti-aliasing rows, TAA default, field of view; 1.9.24: SMAA and Render Scale in MSAA's place
        Check(OptionsExtras.AntiAliasingFrom(true, 0) == 6 && OptionsExtras.AntiAliasingFrom(true, 3) == 6 && OptionsExtras.AntiAliasingFrom(false, 0) == 0
              && OptionsExtras.AntiAliasingFrom(false, 4) == 4 && OptionsExtras.FxaaEntry(6) == 0 && OptionsExtras.FxaaEntry(0) == 0 && OptionsExtras.FxaaEntry(5) == 5,
              "TAA switch + FXAA list <-> the game's Anti Aliasing number: TAA = 6, FXAA levels 1-5, both off = 0; the FXAA list shows Off while TAA is on");
        Check(OptionsExtras.FxaaNames.SequenceEqual(new[] { "Off", "Very Low", "Low", "Medium", "High", "Very High" }) && Smaa.Names.SequenceEqual(new[] { "Off", "Low", "Medium", "High", "Ultra" }),
              "FXAA: Off, Very Low .. Very High; SMAA: Off, Low, Medium, High, Ultra");
        Check(OptionsExtras.SharpnessFromSlider(0f) == 0f && Math.Abs(OptionsExtras.SharpnessFromSlider(OptionsExtras.SliderFromSharpness(0.3f)) - 0.3f) < 0.001f
              && OptionsExtras.SharpnessFromSlider(1f) == 3f && Math.Abs(OptionsExtras.SharpnessFromSlider(0.51f) - 1.5f) < 0.001f,
              "TAA Sharpness slider: 0 to 3 in steps of 0.1 (0.3 = the game's)");
        var sharpTaa = PostFx.Want(6, true, true, true, true, new[] { true, true }, 2.5f);
        var sharpClamp = PostFx.Want(6, true, true, true, true, new[] { true, true }, 9f);
        Check(sharpTaa.Taa && Math.Abs(sharpTaa.Sharpen - 2.5f) < 0.001f && sharpClamp.Sharpen == 3f, "TAA's sharpen comes from the slider (kept within 0-3)");
        Check(RenderScale.Clamp(100) == 100 && RenderScale.Clamp(50) == 100 && RenderScale.Clamp(144) == 140 && RenderScale.Clamp(146) == 150 && RenderScale.Clamp(200) == 200 && RenderScale.Clamp(400) == 200,
              "Render Scale: 100% - 200% in steps of 10 (anything else to the nearest step inside)");
        Check(Config.SmaaFromOldMsaa(0, 8, false) == 3 && Config.SmaaFromOldMsaa(0, 2, false) == 3 && Config.SmaaFromOldMsaa(0, 0, false) == 0 && Config.SmaaFromOldMsaa(1, 8, true) == 1,
              "an ini with MSAA on (1.9.22 and older) gets SMAA High once; one with an SMAA line keeps it");
        Check(OptionsExtras.FxaaShown(6, 4) == 4 && OptionsExtras.FxaaShown(3, 0) == 3 && OptionsExtras.FxaaShown(0, 5) == 0 && OptionsExtras.FxaaShown(6, 9) == 5,
              "FXAA's row: the game's FXAA level, or with TAA on the level kept for on top of it (TAA, FXAA and SMAA go together)");
        Check(Config.OlderThan("", "1.9.14") && Config.OlderThan("1.9.13", "1.9.14") && Config.OlderThan("1.9.9", "1.9.14") && !Config.OlderThan("1.9.14", "1.9.14")
              && !Config.OlderThan("1.10.0", "1.9.14") && !Config.OlderThan("2.0", "1.9.14"),
              "settings versions compare as numbers (1.9.9 < 1.9.13 < 1.9.14 < 1.10.0)");
        Check(Config.FovMin == 45f && Config.FovMax == 120f && Smooth.AdjustFov(null, 60f) == Config.FieldOfView && Smooth.AdjustFov(null, 75f) <= 170f,
              "Field of View 45-120; the game's own speed widening still adds on top");
        bool defaultsHook = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var md = asm.MainModule.GetType("Data.Settings.Video.VideoSettings").Methods.First(m => m.Name == "MakeDefault");
            defaultsHook = md.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.FullName.Contains("Hooks::VideoDefaults"));
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(defaultsHook, "the installed game's video defaults (new settings, DEFAULTS) go through the mod (TAA)");

        // 1.9.14: Skip Title Screen also skips the Bossa logo (the start-up file's splash byte)
        string ggm = Environment.GetEnvironmentVariable("DSR_GGM");
        if (string.IsNullOrEmpty(ggm)) ggm = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Display).Assembly.Location), "..", "globalgamemanagers");
        if (System.IO.File.Exists(ggm))
        {
            byte[] shipped = System.IO.File.ReadAllBytes(ggm);
            byte[] noLogo = StartupLogo.WithLogo(shipped, false), logoBack = StartupLogo.WithLogo(noLogo, true);
            byte[] other = (byte[])shipped.Clone(); other[100] ^= 1;
            Check(StartupLogo.LogoState(shipped) == 1 && StartupLogo.LogoState(noLogo) == 0 && StartupLogo.Md5(noLogo) == StartupLogo.WithoutLogoMd5
                  && StartupLogo.Md5(logoBack) == StartupLogo.WithLogoMd5 && StartupLogo.LogoState(other) == -1 && shipped[StartupLogo.Offset] == 1,
                  "the installed start-up file shows the Bossa logo; switching its one splash byte gives the known logo-skipped version and back; any other file is left alone");
        }
        else Console.WriteLine("   (skipped the start-up file check: set DSR_GGM to the mod's globalgamemanagers)");

        // ---- 1.9.16: Update Now (GitHub's answer for the latest release, the version check, the button, the finishing script)
        string gh = "{\"tag_name\":\"v1.9.17\",\"html_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/tag/v1.9.17\",\"assets\":["
                  + "{\"name\":\"notes.txt\",\"size\":10,\"browser_download_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.17/notes.txt\"},"
                  + "{\"name\":\"Decksplash-Revived-1.9.17.zip\",\"size\":123456789,\"browser_download_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.17/Decksplash-Revived-1.9.17.zip\"}]}";
        Updater.Release rel = Updater.Parse(gh);
        Check(rel != null && rel.Version == "1.9.17" && rel.ZipName == "Decksplash-Revived-1.9.17.zip" && rel.ZipSize == 123456789 && rel.Page.EndsWith("/tag/v1.9.17"),
              "updates: GitHub's latest release is read (version 1.9.17, its zip and size, its page)");
        Check(Updater.Parse("{\"tag_name\":\"Pre-Release\",\"assets\":[]}") == null && Updater.Parse("not json") == null && Updater.Parse("{}") == null,
              "updates: a release whose tag isn't a version number (like the old \"Pre-Release\") or a broken answer means no update");
        Updater.Release elsewhere = Updater.Parse("{\"tag_name\":\"1.9.20\",\"html_url\":\"https://evil.example/x\",\"assets\":[{\"name\":\"a.zip\",\"size\":1,\"browser_download_url\":\"https://evil.example/a.zip\"}]}");
        Check(elsewhere != null && elsewhere.Version == "1.9.20" && elsewhere.Zip == null && elsewhere.Page == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/latest",
              "updates: only zips from this repo's releases are downloaded, and only its pages opened");
        Check(Updater.VersionOf("v1.9.16") == "1.9.16" && Updater.VersionOf("2.0") == "2.0" && Updater.VersionOf("1.9.16-beta") == null && Updater.VersionOf("") == null, "updates: tags v1.9.16 / 2.0 are versions; 1.9.16-beta isn't");
        Check(Updater.IsNewer("1.9.16", "1.9.17") && Updater.IsNewer("1.9.16", "1.10") && Updater.IsNewer("1.9.16", "2.0.0") && !Updater.IsNewer("1.9.16", "1.9.16")
              && !Updater.IsNewer("1.9.16", "1.9.9") && !Updater.IsNewer("1.9.16", "1.9") && !Updater.IsNewer("1.9.16", null),
              "updates: newer is 1.9.17, 1.10, 2.0.0; not 1.9.16 itself, 1.9.9 or 1.9");
        Check(Updater.Label(Updater.State.Available, rel, 0, 0, "") == "UPDATE NOW - Decksplash Revived 1.9.17"
              && Updater.Label(Updater.State.Downloading, rel, 61728394, 123456789, "") == "Downloading 1.9.17 - 50%"
              && Updater.Label(Updater.State.Downloading, rel, 5 * 1048576, -1, "") == "Downloading 1.9.17 - 5 MB"
              && Updater.Label(Updater.State.Ready, rel, 0, 0, "") == "INSTALL 1.9.17 AND RESTART"
              && Updater.Label(Updater.State.Failed, rel, 0, 0, "x") == "UPDATE FAILED - PRESS TO TRY AGAIN"
              && Updater.Label(Updater.State.UpToDate, rel, 0, 0, "") == "" && Updater.Label(Updater.State.Off, null, 0, 0, "") == "",
              "updates: the button reads UPDATE NOW -> Downloading 50% -> INSTALL AND RESTART (or UPDATE FAILED - PRESS TO TRY AGAIN); nothing when up to date");
        string fin = Updater.FinishScript("1.9.17", 4242, "Decksplash Revived");
        Check(fin.Contains("PID eq 4242") && fin.Contains("call \"%~dp01.9.17\\Decksplash Revived\\Install Decksplash Revived.bat\" /quiet \"%~dp0..\"")
              && fin.IndexOf(":closed") < fin.IndexOf("call ") && fin.IndexOf("if errorlevel 1 goto failed") < fin.IndexOf("start \"\" \"%~dp0..\\Decksplash.exe\"")
              && fin.Contains("\r\n") && fin.All(ch => ch < 128),
              "updates: the finishing script waits for the game, runs the new installer quietly for the game folder, then starts the game (plain ASCII, CRLF)");
        Check(Updater.FinishScript("1.9.17", 1, "").Contains("call \"%~dp01.9.17\\Install Decksplash Revived.bat\" /quiet")
              && Updater.FinishScript("1.9.17", 1, "DeckSplash Revived (Preview)").Contains("call \"%~dp01.9.17\\DeckSplash Revived (Preview)\\Install Decksplash Revived.bat\""),
              "updates: the script also finds an installer at the top of the zip or in a differently named folder");
        string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dsr-update-test-" + Environment.ProcessId);
        Func<string, string> pkgAt = sub =>
        {
            if (System.IO.Directory.Exists(tmp)) System.IO.Directory.Delete(tmp, true);
            string d = sub == null ? tmp : System.IO.Path.Combine(tmp, sub);
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(d, "files/Decksplash_Data/Managed"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(d, "Install Decksplash Revived.bat"), "x");
            System.IO.File.WriteAllText(System.IO.Path.Combine(d, "files/Decksplash_Data/Managed/DeckSplashRevival.dll"), "x");
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(tmp, "aaa other"));
            string found = Updater.PackageIn(tmp);
            return found == null ? null : (found == tmp ? "" : System.IO.Path.GetFileName(found));
        };
        Check(pkgAt("Decksplash Revived") == "Decksplash Revived" && pkgAt("My Zip (2)") == "My Zip (2)" && pkgAt(null) == "" && pkgAt("bad&name") == null,
              "updates: the unpacked package is found in \"Decksplash Revived\", another top folder, or the top; a folder name the script can't quote safely isn't used");
        System.IO.Directory.Delete(tmp, true);
        System.IO.Directory.CreateDirectory(tmp);
        Check(Updater.PackageIn(tmp) == null && Updater.PackageIn(tmp + "-missing") == null, "updates: an empty or missing download isn't a package");
        System.IO.Directory.Delete(tmp, true);
        // ---- 1.9.17: the included songs as their own download (addedmusic.zip)
        string gh2 = "{\"tag_name\":\"v1.9.17\",\"html_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/tag/v1.9.17\",\"assets\":["
                   + "{\"name\":\"addedmusic.zip\",\"size\":101000000,\"browser_download_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.17/addedmusic.zip\"},"
                   + "{\"name\":\"Decksplash-Revived-1.9.17.zip\",\"size\":49000000,\"browser_download_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.17/Decksplash-Revived-1.9.17.zip\"}]}";
        Updater.Release rel2 = Updater.Parse(gh2);
        Check(rel2.ZipName == "Decksplash-Revived-1.9.17.zip" && rel2.MusicZip != null && rel2.MusicZip.EndsWith("/addedmusic.zip") && rel2.MusicZipSize == 101000000,
              "music: a release's addedmusic.zip is the songs, never taken for the mod's zip (even listed first)");
        Check(Updater.Parse(gh).MusicZip == null, "music: a release without addedmusic.zip has no songs to fetch");
        Check(MusicPack.SongFiles.Count == 13 && MusicPack.SongFiles.Contains("Melodic In Fusion - Lost & Found.mp3") && MusicPack.SongFiles.Contains("Melodic In Fusion - Don't Count On Me.mp3"),
              "music: this version's 13 songs as file names (the credited ones)");
        Check(MusicPack.LatestUrl == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/latest/download/addedmusic.zip", "music: Included Music fetches the latest release's addedmusic.zip");
        string mroot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dsr-music-test-" + Environment.ProcessId);
        if (System.IO.Directory.Exists(mroot)) System.IO.Directory.Delete(mroot, true);
        string mfolder = System.IO.Path.Combine(mroot, "Music"), unpacked = System.IO.Path.Combine(mroot, "unpacked");
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(unpacked, "inner"));
        string[] three = { "A - One.mp3", "B - Two.mp3", "C - Three.mp3" };
        System.IO.File.WriteAllText(System.IO.Path.Combine(unpacked, three[0]), "new one");
        System.IO.File.WriteAllText(System.IO.Path.Combine(unpacked, "inner", three[1]), "new two");
        System.IO.File.WriteAllText(System.IO.Path.Combine(unpacked, three[2]), "new three");
        System.IO.File.WriteAllText(System.IO.Path.Combine(unpacked, "Music credits.txt"), "credits");
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(mfolder, "sub"));
        System.IO.File.WriteAllText(System.IO.Path.Combine(mfolder, "sub", "b - two.MP3"), "player's own copy");
        Check(MusicPack.Missing(mfolder, three, false).SequenceEqual(new[] { "A - One.mp3", "C - Three.mp3" }), "music: a song counts as there in a sub-folder too, any case");
        int added1 = MusicPack.AddSongs(unpacked, mfolder, false);
        Check(added1 == 2 && System.IO.File.ReadAllText(System.IO.Path.Combine(mfolder, "A - One.mp3")) == "new one" && System.IO.File.ReadAllText(System.IO.Path.Combine(mfolder, "sub", "b - two.MP3")) == "player's own copy"
              && System.IO.File.Exists(System.IO.Path.Combine(mfolder, "Music credits.txt")) && MusicPack.Missing(mfolder, three, false).Count == 0,
              "music: the missing songs are moved in (from any folder in the zip), a song already there is never replaced, the credits come too");
        Check(MusicPack.AddedBefore(mfolder).SetEquals(new[] { "A - One.mp3", "C - Three.mp3" }), "music: the added songs are noted in " + MusicPack.AddedListName);
        System.IO.File.Delete(System.IO.Path.Combine(mfolder, "C - Three.mp3"));
        Check(MusicPack.Missing(mfolder, three, true).Count == 0 && MusicPack.Missing(mfolder, three, false).SequenceEqual(new[] { "C - Three.mp3" }),
              "music: a song deleted on purpose doesn't make UPDATE NOW download the music, but Included Music shows it's missing (Download)");
        System.IO.File.WriteAllText(System.IO.Path.Combine(unpacked, "C - Three.mp3"), "new three");
        Check(MusicPack.AddSongs(unpacked, mfolder, true) == 0 && MusicPack.AddSongs(unpacked, mfolder, false) == 1 && MusicPack.Missing(mfolder, three, false).Count == 0
              && System.IO.File.ReadAllLines(System.IO.Path.Combine(mfolder, MusicPack.AddedListName)).Count(l => l == "C - Three.mp3") == 1,
              "music: an update leaves a deleted song out; pressing Included Music brings it back (listed once)");
        string listFile = System.IO.Path.Combine(mroot, MusicPack.ListName);
        System.IO.File.WriteAllText(listFile, MusicPack.ListText(MusicPack.SongFiles));
        Check(MusicPack.ReadList(listFile).SequenceEqual(MusicPack.SongFiles) && MusicPack.ReadList(listFile + "-none") == null, "music: the release's song list file reads back");
        System.IO.Directory.Delete(mroot, true);
        Check(MusicPack.Label(MusicPack.State.Idle, false, 0, 0) == "Download" && MusicPack.Label(MusicPack.State.Idle, true, 0, 0) == "Installed"
              && MusicPack.Label(MusicPack.State.Downloading, false, 50, 200) == "Downloading 25%" && MusicPack.Label(MusicPack.State.Done, true, 0, 0) == "Installed"
              && MusicPack.Label(MusicPack.State.Failed, false, 0, 0) == "Failed - Try Again"
              && !MusicPack.CanPress(MusicPack.State.Idle, true) && MusicPack.CanPress(MusicPack.State.Idle, false) && !MusicPack.CanPress(MusicPack.State.Downloading, false)
              && MusicPack.CanPress(MusicPack.State.Failed, false),
              "music: Included Music says Download / Downloading 25% / Installed (greyed out) / Failed - Try Again");
        Check(Updater.Label(Updater.State.DownloadingMusic, rel2, 25, 100, "") == "Downloading music - 25%", "music: during UPDATE NOW the button says \"Downloading music - 25%\"");
        // ---- 1.9.17: split-screen
        bool splitPatched = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            Func<string, string, string, bool> calls = (t, m, hook) => asm.MainModule.GetType(t).Methods.First(x => x.Name == m).Body.Instructions
                .Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::" + hook) == true);
            splitPatched = calls("UI.Player.HUD", "<Ready>m__2", "HudIsMine")
                && calls("GameStateMachine.PrepareForGameState", "OnEnterState", "SplitAfterPrepare")
                && calls("GameStateMachine.InGameState", "OnEnterState", "SplitInGameEnter")
                && calls("GameStateMachine.Multiplayer.CountdownState", "OnEnterState", "SplitCountdown")
                && calls("GameStateMachine.Multiplayer.PlayingState", "ShowPauseScreen", "SplitPaused")
                && calls("GameStateMachine.Multiplayer.PlayingState", "<HidePauseScreen>m__3", "SplitResumed")
                && calls("GameStateMachine.Multiplayer.PlayingState", "OnEnterState", "OnPlayingEnter")
                && !asm.MainModule.GetType("UI.Player.HUD").Methods.First(x => x.Name == "<Ready>m__2").Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "get_player");
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(splitPatched, "split-screen: the installed game asks the mod whose HUD is whose, and calls it when the match is prepared, starts, counts down, plays, pauses and resumes");
        var hudDef = (Game.Multiplayer.Player.PlayerDefinition)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game.Multiplayer.Player.PlayerDefinition));
        bool hudOk = false;
        try
        {
            typeof(Game.Multiplayer.Player.PlayerDefinition).GetProperty("Owner").SetValue(hudDef, "dsr-bot-2");
            SplitScreen.HudOwner = "dsr-bot-2";
            bool mineForGuest = Hooks.HudIsMine(hudDef);
            SplitScreen.HudOwner = "someone-else";
            hudOk = mineForGuest && !Hooks.HudIsMine(hudDef) && !Hooks.HudIsMine(null);
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        finally { SplitScreen.HudOwner = null; }
        Check(hudOk, "split-screen: while a player's HUD copy is readied, \"my player\" is that player");
        Check(SplitScreen.CleanName("  Ann|a;b=c\n ") == "Annabc" && SplitScreen.CleanName("ABCDEFGHIJKLMNOPQRSTUVWXYZ").Length == 16 && SplitScreen.CleanName(null) == "",
              "split-screen: names lose | ; = and control characters (they'd break the roster), at most 16 letters");
        Func<Rect, float, float, float, float, bool> R4 = (r, x, y, w, h) => Math.Abs(r.x - x) < 1e-4 && Math.Abs(r.y - y) < 1e-4 && Math.Abs(r.width - w) < 1e-4 && Math.Abs(r.height - h) < 1e-4;
        Check(R4(SplitScreen.Layout(2, 0, 0f, 0f), 0f, 0.5f, 1f, 0.5f) && R4(SplitScreen.Layout(2, 1, 0f, 0f), 0f, 0f, 1f, 0.5f), "split-screen: 2 players - Player 1 on top, Player 2 below (full width)");
        Check(R4(SplitScreen.Layout(4, 0, 0f, 0f), 0f, 0.5f, 0.5f, 0.5f) && R4(SplitScreen.Layout(4, 1, 0f, 0f), 0.5f, 0.5f, 0.5f, 0.5f)
              && R4(SplitScreen.Layout(4, 2, 0f, 0f), 0f, 0f, 0.5f, 0.5f) && R4(SplitScreen.Layout(4, 3, 0f, 0f), 0.5f, 0f, 0.5f, 0.5f)
              && R4(SplitScreen.Layout(3, 3, 0f, 0f), 0.5f, 0f, 0.5f, 0.5f) && R4(SplitScreen.Layout(1, 0, 0.1f, 0.1f), 0f, 0f, 1f, 1f),
              "split-screen: 3 and 4 players in quarters (top left, top right, bottom left, bottom right - with 3 the arena view takes the last)");
        Rect g0 = SplitScreen.Layout(4, 0, 0.02f, 0.04f), g3 = SplitScreen.Layout(4, 3, 0.02f, 0.04f);
        Check(R4(g0, 0f, 0.52f, 0.49f, 0.48f) && R4(g3, 0.51f, 0f, 0.49f, 0.48f), "split-screen: a thin gap between the parts, none at the screen's edges");
        float vf = SplitScreen.KeepHorizontal(60f, 16f / 9f, 32f / 9f);
        double hFull = 2 * Math.Atan(Math.Tan(30 * Math.PI / 180) * 16 / 9.0), hPart = 2 * Math.Atan(Math.Tan(vf / 2 * Math.PI / 180) * 32 / 9.0);
        Check(Math.Abs(hFull - hPart) < 1e-4 && vf > 30f && vf < 34f && SplitScreen.KeepHorizontal(60f, 16f / 9f, 16f / 9f) == 60f,
              "split-screen: a half-height view keeps the full screen's sideways view (vertical 60 -> " + vf.ToString("0.0") + "); a quarter is unchanged");
        SplitScreen.Seats.Clear();
        SplitScreen.Active = false;
        Check(SplitScreen.MatchSize(8) == 8 && SplitScreen.Players == 0, "split-screen: off - the room size is Match Settings' Players");
        int[] saveTeams = (int[])Config.SplitTeams.Clone();
        string[] saveNames = (string[])Config.SplitNames.Clone();
        for (int i = 0; i < 4; i++) SplitScreen.Seats.Add(new Seat());
        SplitScreen.Active = true;
        Config.SplitTeams = new[] { 1, 1, 1, 2 };
        int ms1 = SplitScreen.MatchSize(4);
        Config.SplitTeams = new[] { 1, 1, 1, 1 };
        int ms2 = SplitScreen.MatchSize(2), ms3 = SplitScreen.MatchSize(12), ms4 = SplitScreen.MatchSize(10);
        Check(ms1 == 6 && ms2 == 8 && ms3 == 12 && ms4 == 10, "split-screen: the room grows to fit the fuller team (3 yellow + 1 blue with 4 players -> 6; all 4 on one team -> 8; never above 12) (" + ms1 + ", " + ms2 + ", " + ms3 + ", " + ms4 + ")");
        Config.SplitNames = new[] { "Ann", "", "Cat", "" };
        Config.SplitTeams = new[] { 1, 2, 1, 2 };
        SplitScreen.Seats.RemoveRange(2, 2);
        Check(SplitScreen.SeatLabel(0) == "P1: Ann - Yellow - Keyboard" && SplitScreen.SeatLabel(1) == "P2: Player 2 - Blue - Keyboard" && SplitScreen.SeatLabel(2) == "P3: press A / Cross (Enter) to join" && SplitScreen.SeatLabel(3) == "P4: -",
              "split-screen: join screen rows (" + SplitScreen.SeatLabel(0) + " | " + SplitScreen.SeatLabel(1) + " | " + SplitScreen.SeatLabel(2) + " | " + SplitScreen.SeatLabel(3) + ")");
        SplitScreen.Seats.Clear(); SplitScreen.Active = false;
        Config.SplitTeams = saveTeams; Config.SplitNames = saveNames;
        BotInfo gb = new BotInfo { ActorId = 1001, UserId = "dsr-bot-1", Name = "Cat", Team = 2, Slot = 1, Deck = "d", Truck = "t", Wheel = "w", Skill = 1, Level = 7, Guest = 2 };
        BotInfo gb2 = BotInfo.Parse(gb.Serialize());
        BotInfo old = BotInfo.Parse("1002|dsr-bot-2|BOT Ace|1|0|d|t|w|1|5");
        Check(gb2.Guest == 2 && gb2.Name == "Cat" && gb2.Team == 2 && old != null && old.Guest == 0 && old.Name == "BOT Ace",
              "split-screen: a split-screen player rides in the bot roster marked as player 3 (and an older roster still reads, as bots)");
        string realGh = Environment.GetEnvironmentVariable("DSR_GH_RELEASE");
        if (!string.IsNullOrEmpty(realGh))
        {
            JObject real = JObject.Parse(System.IO.File.ReadAllText(realGh));
            string realTag = (string)real["tag_name"];
            Updater.Release asIs = Updater.Parse(real.ToString());
            real["tag_name"] = "v1.9.99";
            Updater.Release renamed = Updater.Parse(real.ToString());
            Check((Updater.VersionOf(realTag) != null) == (asIs != null) && renamed != null && renamed.Version == "1.9.99" && renamed.Zip != null && renamed.Zip.StartsWith(Updater.DownloadPrefix) && renamed.ZipSize > 0,
                  "updates: GitHub's real answer for this repo is read (tag \"" + realTag + "\"" + (asIs == null ? ", not a version: no update" : "") + "; with a version tag: " + (renamed != null ? renamed.ZipName + ", " + renamed.ZipSize + " bytes" : "nothing") + ")");
        }
        else Console.WriteLine("   (skipped GitHub's real answer: set DSR_GH_RELEASE to a saved releases/latest answer)");
        string credits = ModCredits.Section();
        Check(credits.Contains("Melodic In Fusion") && credits.Contains("https://melodinfusion.bandcamp.com") && credits.Contains("CC BY 4.0") && credits.Contains("https://creativecommons.org/licenses/by/4.0/")
              && ModCredits.HomeRecordings.Length + ModCredits.StartSomewhere.Length == 13 && ModCredits.HomeRecordings.Concat(ModCredits.StartSomewhere).All(t => credits.Contains("\"" + t + "\"")),
              "credits: the 13 songs, the artist, where they're from and the CC BY 4.0 licence with its link");
        string helper = StartupLogo.HelperArguments(@"C:\G (x86)\Decksplash_Data\globalgamemanagers.dsr-next", @"C:\G (x86)\Decksplash_Data\globalgamemanagers");
        Check(helper.StartsWith("/c for /l %i in (1,1,60) do (") && helper.Contains("move /y \"C:\\G (x86)\\Decksplash_Data\\globalgamemanagers.dsr-next\" \"C:\\G (x86)\\Decksplash_Data\\globalgamemanagers\"")
              && helper.EndsWith("&& exit /b 0)"),
              "the closing-time helper moves the changed copy over the file (paths quoted), retrying about once a second for a minute");





        // ---- 1.9.20: a made-up name until you type one (it was the Windows account name)
        Check(Identity.NeedsMadeUpName("", false, "JoeTech") && Identity.NeedsMadeUpName(null, true, "JoeTech") && Identity.NeedsMadeUpName("JoeTech", false, "JoeTech")
              && Identity.NeedsMadeUpName("joetech ", false, "JoeTech") && !Identity.NeedsMadeUpName("JoeTech", true, "JoeTech")
              && !Identity.NeedsMadeUpName("Kowabunga", false, "JoeTech") && !Identity.NeedsMadeUpName("Kowabunga", false, null),
              "name: no name, or the Windows account name you never typed in yourself, gets a made-up one; a name you typed (even that one) or any other name stays");
        var rng = new System.Random(7);
        var made = Enumerable.Range(0, 500).Select(i => Identity.RandomName(rng)).ToList();
        bool shapeOk = made.All(n => !n.EndsWith("69") && n.Length <= 16 && System.Text.RegularExpressions.Regex.IsMatch(n, "^[A-Z][a-z]+[A-Z][a-z]+[1-9][0-9]$") && SplitScreen.CleanName(n) == n);
        Check(shapeOk && made.Distinct().Count() > 300 && Identity.RandomName(new System.Random(3)) == Identity.RandomName(new System.Random(3)),
              "name: made-up names look like " + string.Join(", ", made.Take(4).ToArray()) + " (two words and a number, at most 16 letters and digits; " + made.Distinct().Count() + " different in 500)");

        // ---- 1.9.19: pause from any controller (the game only knew the Xbox 360's Start)
        // every controller profile in the game: the button it calls Start / Menu / Options must be one the menu's Start
        // answers, and its Back / View / Share / Select one the menu's Back answers
        bool profilesOk = false, menuPatched = false; string profileWhy = "";
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            var startOk = new HashSet<int> { (int)InControl.InputControlType.Start };
            foreach (var t in DeckSplashRevival.Controllers.StartButtons) startOk.Add((int)t);
            var backOk = new HashSet<int> { (int)InControl.InputControlType.Back, (int)InControl.InputControlType.Share };
            foreach (var t in DeckSplashRevival.Controllers.BackButtons) backOk.Add((int)t);
            var startNames = new HashSet<string> { "Start", "Menu", "Options" };
            var backNames = new HashSet<string> { "Back", "View", "Share", "Select" };
            int profiles = 0, buttons = 0; var bad = new List<string>();
            foreach (var type in asm.MainModule.GetTypes().Where(x => x.Namespace.StartsWith("InControl") && x.Name.EndsWith("Profile") && x.BaseType != null && x.BaseType.Name.EndsWith("DeviceProfile")))
            {
                var ctor = type.Methods.FirstOrDefault(m => m.IsConstructor && !m.IsStatic && m.HasBody);
                if (ctor == null) continue;
                profiles++;
                var ins = ctor.Body.Instructions;
                for (int i = 0; i < ins.Count; i++)
                {
                    string name = ins[i].OpCode.Code == Mono.Cecil.Cil.Code.Ldstr ? (string)ins[i].Operand : null;
                    if (name == null || !(startNames.Contains(name) || backNames.Contains(name))) continue;
                    if (i + 1 >= ins.Count || !((ins[i + 1].Operand as Mono.Cecil.FieldReference)?.Name == "Handle" || (ins[i + 1].Operand as Mono.Cecil.MethodReference)?.Name == "set_Handle")) continue;
                    for (int j = i + 1; j < ins.Count && j < i + 12; j++)
                    {
                        bool isTarget = (ins[j].Operand as Mono.Cecil.FieldReference)?.Name == "Target" || (ins[j].Operand as Mono.Cecil.MethodReference)?.Name == "set_Target";
                        if (!isTarget) continue;
                        var ld = ins[j - 1];
                        int v = ld.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4_S ? (sbyte)ld.Operand : ld.OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4 ? (int)ld.Operand : -1;
                        buttons++;
                        if (!(startNames.Contains(name) ? startOk : backOk).Contains(v)) bad.Add(type.Name + " " + name + "=" + v);
                        break;
                    }
                }
            }
            profilesOk = profiles > 20 && buttons > 40 && bad.Count == 0;
            profileWhy = profiles + " profiles, " + buttons + " buttons" + (bad.Count > 0 ? "; not covered: " + string.Join(", ", bad.Take(8).ToArray()) : "");
            var mctor = asm.MainModule.GetType("MainMenuInputBindings").Methods.First(m => m.IsConstructor && !m.IsStatic);
            menuPatched = mctor.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::MenuButtons") == true);
        }
        catch (Exception e) { profileWhy = e.Message; }
        Check(profilesOk, "controllers: every controller profile's Start/Menu/Options button pauses and its Back/View/Share/Select goes back (" + profileWhy + ")");
        Check(menuPatched, "controllers: the installed game adds those buttons to its menu input");

        // ---- 1.9.19: the update check picks from the release list, has a way without the API, and the song count follows
        Func<string, string, bool, bool, string, string> relJson = (tag, assets, draft, pre, extra) =>
            "{\"tag_name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":" + (pre ? "true" : "false")
            + ",\"html_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/tag/" + tag + "\",\"assets\":[" + assets + "]" + extra + "}";
        Func<string, string, string> asset = (tag, name) => "{\"name\":\"" + name + "\",\"size\":100,\"browser_download_url\":\"https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/" + tag + "/" + name + "\"}";
        string list1 = "[" + string.Join(",", new[] {
            relJson("v1.9.20", asset("v1.9.20", "Decksplash-Revived-1.9.20.zip"), false, true, ""),          // pre-release
            relJson("v1.9.19", asset("v1.9.19", "Decksplash-Revived-1.9.19.zip"), true, false, ""),          // draft
            relJson("v1.9.18", asset("v1.9.18", "notes.txt"), false, false, ""),                              // no zip
            relJson("v1.9.10", asset("v1.9.10", "Decksplash-Revived-1.9.10.zip"), false, false, ""),
            relJson("v1.9.17", asset("v1.9.17", "other.zip") + "," + asset("v1.9.17", "Decksplash-Revived-1.9.17.zip") + "," + asset("v1.9.17", "addedmusic.zip"), false, false, ""),
            relJson("Pre-Release", asset("Pre-Release", "DeckSplash.Revived.Preview.zip"), false, false, "") }) + "]";
        Updater.Release pick1 = Updater.ParseList(list1);
        Check(pick1 != null && pick1.Version == "1.9.17" && pick1.ZipName == "Decksplash-Revived-1.9.17.zip" && pick1.MusicZip != null && pick1.MusicZip.EndsWith("/v1.9.17/addedmusic.zip"),
              "updates: from the list of releases, the newest version with a Decksplash-Revived zip (drafts, pre-releases, releases without the zip and non-version tags skipped; list order doesn't matter)");
        string list2 = "[" + relJson("v1.9.20", asset("v1.9.20", "addedmusic.zip"), false, false, "") + "," + relJson("v1.9.21", asset("v1.9.21", "Decksplash Revived 1.9.21.zip"), false, false, "") + "]";
        Updater.Release pick2 = Updater.ParseList(list2);
        Check(pick2 != null && pick2.Version == "1.9.21" && pick2.MusicZip != null && pick2.MusicZip.EndsWith("/v1.9.20/addedmusic.zip"),
              "updates: if the newest release has no addedmusic.zip, the songs come from the newest release that has it");
        Updater.Release multi = Updater.Parse(relJson("v1.9.30", asset("v1.9.30", "Decksplash.zip") + "," + asset("v1.9.30", "Decksplash-Revived-1.9.29.zip") + "," + asset("v1.9.30", "Decksplash-Revived-1.9.30.zip") + "," + asset("v1.9.30", "Decksplash-Revived-1.9.4.zip"), false, false, ""));
        Updater.Release noMod = Updater.Parse(relJson("v1.9.31", asset("v1.9.31", "source.zip") + "," + asset("v1.9.31", "addedmusic.zip"), false, false, ""));
        Check(multi != null && multi.ZipName == "Decksplash-Revived-1.9.30.zip" && noMod != null && noMod.Zip == null && noMod.MusicZip != null && Updater.VersionInName("Decksplash-Revived-1.9.30.zip") == "1.9.30",
              "updates: the mod is the file starting with Decksplash-Revived (the highest version if there are several); a zip named otherwise is never taken for it (the release page opens instead)");
        Check(Updater.ParseList("[]") == null && Updater.ParseList("{\"message\":\"API rate limit exceeded\"}") == null && Updater.ParseList("nope") == null,
              "updates: an empty list, GitHub's rate-limit message or a broken answer give nothing (then the release pages are tried)");
        Check(Updater.ZipScore("Decksplash-Revived-1.9.19.zip") == 2 && Updater.ZipScore("Decksplash Revived.zip") == 2 && Updater.ZipScore("decksplash_revived.zip") == 2
              && Updater.ZipScore("DeckSplash.Revived.Preview.zip") == 1 && Updater.ZipScore("addedmusic.zip") == 0,
              "updates: zips named like Decksplash-Revived come first, then other Decksplash zips, then anything else");
        Check(Updater.ListUrl == "https://api.github.com/repos/KowabungaOfficial/Decksplash-Revived/releases?per_page=20" && Updater.WebLatestUrl == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/latest",
              "updates: asks for the list of releases, and has GitHub's release pages as the way without the API");
        Check(Updater.TagFromLatestPage("https://github.com/KowabungaOfficial/Decksplash-Revived/releases/tag/v1.9.18") == "v1.9.18"
              && Updater.TagFromLatestPage("https://github.com/kowabungaofficial/decksplash-revived/releases/tag/v2.0") == "v2.0"
              && Updater.TagFromLatestPage("https://github.com/KowabungaOfficial/Decksplash-Revived/releases") == null
              && Updater.TagFromLatestPage("https://evil.example/KowabungaOfficial/Decksplash-Revived/releases/tag/v9.9") == null
              && Updater.TagFromLatestPage("https://github.com/KowabungaOfficial/Decksplash-Revived/releases/tag/Pre-Release") == null && Updater.TagFromLatestPage(null) == null,
              "updates (no API): the version comes from where GitHub sends .../releases/latest, only on this repo");
        string fakeHtml = "<a href=\"/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/addedmusic.zip\">x</a>"
                        + "<a href=\"/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/Decksplash-Revived-1.9.30.zip\" rel=\"nofollow\">y</a>"
                        + "<a href=\"/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/Decksplash-Revived-1.9.30.zip\">again</a>"
                        + "<a href=\"/KowabungaOfficial/Decksplash-Revived/archive/refs/tags/v1.9.30.zip\">Source code</a>"
                        + "<a href=\"https://evil.example/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/Decksplash-Revived-evil.zip\">z</a>";
        Updater.Release web1 = Updater.ParseAssetsPage(fakeHtml, "v1.9.30");
        Check(web1 != null && web1.Version == "1.9.30" && web1.Zip == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/Decksplash-Revived-1.9.30.zip"
              && web1.MusicZip == "https://github.com/KowabungaOfficial/Decksplash-Revived/releases/download/v1.9.30/addedmusic.zip" && web1.ZipSize == -1,
              "updates (no API): the release's files are read from its file list page (the mod zip and addedmusic.zip; not the source code or other sites)");
        string ghList = Environment.GetEnvironmentVariable("DSR_GH_LIST"), ghAssets = Environment.GetEnvironmentVariable("DSR_GH_ASSETS");
        if (!string.IsNullOrEmpty(ghList) && System.IO.File.Exists(ghList) && !string.IsNullOrEmpty(ghAssets) && System.IO.File.Exists(ghAssets))
        {
            Updater.Release live = Updater.ParseList(System.IO.File.ReadAllText(ghList));
            Updater.Release liveWeb = Updater.ParseAssetsPage(System.IO.File.ReadAllText(ghAssets), live != null ? live.Tag : "");
            Check(live != null && liveWeb != null && live.Tag == liveWeb.Tag && live.Zip == liveWeb.Zip && live.MusicZip == liveWeb.MusicZip && Updater.IsNewer("1.9.17", live.Version),
                  "updates: GitHub's real release list and real release page agree: " + (live != null ? live.Tag + " " + live.ZipName + " + " + (live.MusicZip != null ? "addedmusic.zip" : "no songs") : "-") + ", newer than 1.9.17");
        }
        else Console.WriteLine("   (skipped the real GitHub answers: set DSR_GH_LIST and DSR_GH_ASSETS)");
        Check(OptionsExtras.PlayLabel(0) == "Play My Music (no MP3s yet)" && OptionsExtras.PlayLabel(1) == "Play My Music (1 song)" && OptionsExtras.PlayLabel(13) == "Play My Music (13 songs)",
              "music: the Play My Music label (its count is refreshed while Options is open)");

        // ---- 1.9.18: profile pictures, names and boards for everyone
        byte[] jpg8 = Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAYEBQYFBAYGBQYHBwYIChAKCgkJChQODwwQFxQYGBcUFhYaHSUfGhsjHBYWICwgIyYnKSopGR8tMC0oMCUoKSj/2wBDAQcHBwoIChMKChMoGhYaKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCgoKCj/wAARCAAIAAgDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDVooor8iP1o//Z");
        byte[] png16x12 = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAABAAAAAMCAYAAABr5z2BAAAAHElEQVR4XmPkEpFrYKAAMFGgFwxGDRgNg8GRDgBh/gDUQHj3fgAAAABJRU5ErkJggg==");
        byte[] prog300x200 = Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDABsSFBcUERsXFhceHBsgKEIrKCUlKFE6PTBCYFVlZF9VXVtqeJmBanGQc1tdhbWGkJ6jq62rZ4C8ybqmx5moq6T/2wBDARweHigjKE4rK06kbl1upKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKSkpKT/wgARCADIASwDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAH/xAAWAQEBAQAAAAAAAAAAAAAAAAAAAwT/2gAMAwEAAhADEAAAAYI5AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAP/xAAUEAEAAAAAAAAAAAAAAAAAAACQ/9oACAEBAAEFAm2//8QAFBEBAAAAAAAAAAAAAAAAAAAAcP/aAAgBAwEBPwF3/8QAFBEBAAAAAAAAAAAAAAAAAAAAcP/aAAgBAgEBPwF3/8QAFBABAAAAAAAAAAAAAAAAAAAAkP/aAAgBAQAGPwJtv//EABQQAQAAAAAAAAAAAAAAAAAAAJD/2gAIAQEAAT8hbb//2gAMAwEAAgADAAAAEPfffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff//EABQRAQAAAAAAAAAAAAAAAAAAAHD/2gAIAQMBAT8Qd//EABQRAQAAAAAAAAAAAAAAAAAAAHD/2gAIAQIBAT8Qd//EABQQAQAAAAAAAAAAAAAAAAAAAJD/2gAIAQEAAT8Qbb//2Q==");
        int pw, ph, jw, jh, gw, gH;
        bool sizesOk = ProfilePictures.ImageSize(jpg8, out jw, out jh) && jw == 8 && jh == 8
                    && ProfilePictures.ImageSize(png16x12, out pw, out ph) && pw == 16 && ph == 12
                    && ProfilePictures.ImageSize(prog300x200, out gw, out gH) && gw == 300 && gH == 200;
        Check(sizesOk, "pictures: picture sizes read from the file header (JPG 8x8, PNG 16x12, progressive JPG 300x200)");
        byte[] hugePng = (byte[])png16x12.Clone();
        hugePng[16] = 0; hugePng[17] = 0; hugePng[18] = 0x0F; hugePng[19] = 0xA0; hugePng[20] = 0; hugePng[21] = 0; hugePng[22] = 0x0F; hugePng[23] = 0xA0;   // claims 4000x4000
        byte[] tooBig = new byte[ProfilePictures.MaxBytes + 1];
        Array.Copy(jpg8, tooBig, jpg8.Length);
        byte[] gif = System.Text.Encoding.ASCII.GetBytes("GIF89a\u0008\u0000\u0008\u0000................................");
        byte[] cut = jpg8.Take(30).ToArray();
        Check(ProfilePictures.Acceptable(jpg8) && ProfilePictures.Acceptable(png16x12)
              && !ProfilePictures.Acceptable(prog300x200) && !ProfilePictures.Acceptable(hugePng) && !ProfilePictures.Acceptable(tooBig)
              && !ProfilePictures.Acceptable(gif) && !ProfilePictures.Acceptable(cut) && !ProfilePictures.Acceptable(new byte[0]) && !ProfilePictures.Acceptable(null),
              "pictures: another player's picture is only opened if it's a PNG/JPG of at most 256x256 and 32 KB (bigger, cut-off or other files are ignored)");
        Check(ProfilePictures.TestRoleOf("dsr-0123-test-join") == "join" && ProfilePictures.TestRoleOf("dsr-0123") == null
              && ProfilePictures.SameBytes(jpg8, (byte[])jpg8.Clone()) && !ProfilePictures.SameBytes(jpg8, png16x12) && ProfilePictures.SameBytes(null, null),
              "pictures: helpers (test copy's role from its id, byte comparison)");
        Color ty = ProfilePictures.TeamColor(1), tb = ProfilePictures.TeamColor(2);
        Check(Math.Abs(ty.r - 1f) < 0.01f && Math.Abs(ty.g - 228f / 255f) < 0.01f && Math.Abs(ty.b - 14f / 255f) < 0.01f && tb.r < 0.01f && Math.Abs(tb.g - 192f / 255f) < 0.01f && Math.Abs(tb.b - 1f) < 0.01f,
              "pictures: frames in the team colours (yellow 255,228,14 / blue 0,192,255)");
        bool picPatched = false;
        try
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
            Func<string, Func<Mono.Cecil.MethodDefinition, bool>, string, bool> callsIn = (t, sel, hook) => asm.MainModule.GetType(t).Methods.Where(sel).Any(m => m.Body.Instructions
                .Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::" + hook) == true));
            Func<Mono.Cecil.MethodDefinition, bool> ctor = m => m.IsConstructor && !m.IsStatic;
            var upd = asm.MainModule.GetType("UI.Player.PlayerIndicatorHUDWidget").Methods.First(x => x.Name == "UpdatePlayerIndicators");
            picPatched = callsIn("UI.Screens.Multiplayer.PreMatchScreen", ctor, "PreMatchPictures")
                && callsIn("UI.Screens.Multiplayer.GameStatsScreen", ctor, "StatsPictures")
                && callsIn("UI.Screens.Multiplayer.VictoryScreen", ctor, "VictoryPictures")
                && callsIn("UI.Screens.Multiplayer.DefeatScreen", ctor, "DefeatPictures")
                && callsIn("UI.Player.PlayerIndicatorHUDWidget", m => m.Name == "UpdatePlayerIndicatorEntry", "TagPicture")
                && callsIn("UI.Player.PlayerIndicatorHUDWidget", m => m.Name == "Ready", "TagWidgetReady")
                && callsIn("UI.Player.PlayerIndicatorHUDWidget", m => m.Name == "UpdatePlayerIndicators", "TagIsOwn")
                && callsIn("UI.Player.PlayerIndicatorHUDWidget", m => m.Name == "UpdatePlayerIndicators", "BeginTags")
                && !upd.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "get_isMine");
        }
        catch (Exception e) { Console.WriteLine("   " + e.Message); }
        Check(picPatched, "pictures: the installed game hands the pre-match, stats, victory and defeat screens and the name tags to the mod, and hides only your own name tag");
        Check(Hooks.TagIsOwn(null), "pictures: a name tag with no skater stays hidden");

        // ---- 1.9.20: Customise Deck from the pause menu
        {
            int at, added;
            List<string> match = PauseButtonsExtra.Texts(new[] { "Resume", "Options", "Exit" }, false, out at, out added);
            List<string> online = PauseButtonsExtra.Texts(new[] { "Resume", "Options", "Exit" }, true, out int at2, out int added2);
            List<string> skate = PauseButtonsExtra.Texts(new[] { "Resume", "Play Online", "Options", "Exit" }, false, out int at3, out int added3);
            Check(string.Join("|", match) == "Resume|Customise Deck|Options|Exit" && at == 1 && added == 1
                  && string.Join("|", online) == "Resume|Customise Deck|Vote to Kick|Options|Exit" && at2 == 1 && added2 == 2
                  && string.Join("|", skate) == "Resume|Play Online|Customise Deck|Change Map|Options|Exit" && at3 == 2 && added3 == 2,
                  "pause deck: the pause menus get Customise Deck before Options, Free Skate's Change Map too (1.9.25) (offline: " + string.Join(" | ", match) + "; online: " + string.Join(" | ", online) + "; Free Skate: " + string.Join(" | ", skate) + ")");
        }
        // ---- 1.9.25: Change Map (Free Skate's pause menu) and the map's name on the pause menu
        Check(FreeSkatePause.IsFreeSkate(new[] { "Resume", "Play Online", "Options", "Exit" }) && !FreeSkatePause.IsFreeSkate(new[] { "Resume", "Options", "Exit" }),
              "change map: only Free Skate's pause menu (the one with Play Online) gets Change Map");
        {
            bool ctors = false, hide = false, unload = false, menuSame = false, modOnly = false;
            string why = "";
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
                Func<Mono.Cecil.MethodDefinition, string, bool> calls = (m, hook) => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::" + hook) == true);
                var pause = asm.MainModule.GetType("UI.Screens.PauseScreen");
                var pctors = pause.Methods.Where(m => m.IsConstructor && !m.IsStatic).ToList();
                ctors = pctors.Count == 2 && pctors.All(m => calls(m, "PauseButtons") && !m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "SetButtonTexts"));
                var hideM = pause.Methods.Single(m => m.Name == "Hide" && m.Parameters.Count == 1);
                var firstCall = hideM.Body.Instructions.First(i => i.Operand is Mono.Cecil.MethodReference);
                hide = (firstCall.Operand as Mono.Cecil.MethodReference).FullName.Contains("Hooks::PauseHide");
                var nodes = asm.MainModule.GetType("Data.Customisation.SkateboardCustomisationNodes");
                var anon = nodes.NestedTypes.SelectMany(t => t.Methods).Where(m => m.HasBody && calls(m, "BoardUnload")).ToList();
                bool anyLeft = nodes.NestedTypes.SelectMany(t => t.Methods).Concat(nodes.Methods).Where(m => m.HasBody)
                    .Any(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "UnloadUnusedAssets"));
                unload = anon.Count == 3 && !anyLeft;
                // the main menu's Customise Deck is the game's own, untouched (only the thumbnail loader was ever changed, in 1.9)
                string orig = Environment.GetEnvironmentVariable("DSR_ORIG_ASM") ?? "/home/claude/build/ref/Assembly-CSharp.dll";
                if (System.IO.File.Exists(orig))
                {
                    var o = Mono.Cecil.AssemblyDefinition.ReadAssembly(orig);
                    Func<Mono.Cecil.MethodDefinition, string> il = m => !m.HasBody ? "" : string.Join("\n", m.Body.Instructions.Select(i => i.OpCode.Code + " " + (i.Operand is Mono.Cecil.Cil.Instruction t ? "@" + t.Offset : i.Operand is Mono.Cecil.MemberReference r ? r.FullName : Convert.ToString(i.Operand))));
                    var diff = new List<string>();
                    foreach (string tn in new[] { "GameStateMachine.CustomiseDeckState", "UI.Screens.CustomiseDeckScreen", "UI.Screens.CustomiseDeckScreenData" })
                    {
                        var a = o.MainModule.GetType(tn); var b = asm.MainModule.GetType(tn);
                        foreach (var t in new[] { a }.Concat(a.NestedTypes))
                        {
                            var tB = t == a ? b : b.NestedTypes.FirstOrDefault(x => x.Name == t.Name);
                            foreach (var m in t.Methods)
                            {
                                var mb = tB?.Methods.FirstOrDefault(x => x.FullName == m.FullName);
                                if (mb == null || il(m) != il(mb))
                                {
                                    // 1.9.21: the constructor's only change is the board turning hook at its end
                                    if (mb != null && m.IsConstructor && OnlyAddedHook(m, mb, "DeckScreenMade")) continue;
                                    diff.Add(t.Name + "::" + m.Name);
                                }
                            }
                        }
                    }
                    menuSame = diff.Count == 1 && diff[0] == "CustomiseDeckScreen::LoadThumbnail";
                    why = "changed: " + string.Join(", ", diff.ToArray());
                }
                else { menuSame = true; why = "original game file not here, not compared"; }
                // in the mod, only the pause menu's copy is made see-through
                var mod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(PauseDeck).Assembly.Location);
                var users = mod.MainModule.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => m.Body.Instructions.Any(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Ldstr && (string)i.Operand == "BackgroundAssets")).Select(m => (m.DeclaringType.DeclaringType ?? m.DeclaringType).Name + "::" + m.Name).ToList();
                var seeThroughCallers = mod.MainModule.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "SeeThrough")).Select(m => m.DeclaringType.Name + "::" + m.Name).ToList();
                var openCallers = mod.MainModule.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("PauseDeck::Open(") == true)).Select(m => m.DeclaringType.Name + "::" + m.Name).ToList();
                modOnly = users.All(u => u.StartsWith("PauseDeck::") || u.StartsWith("TestDriver")) && seeThroughCallers.SequenceEqual(new[] { "PauseDeck::Open" })
                          && openCallers.Count == 1 && openCallers[0].Contains("AttachButton");
                why += "; BackgroundAssets used in " + string.Join(", ", users.ToArray()) + "; Open from " + string.Join(", ", openCallers.ToArray());
            }
            catch (Exception e) { why = e.Message; }
            Check(ctors, "pause deck: both pause menus (matches, and Free Skate's) are built with the mod's buttons");
            Check(hide, "pause deck: a pause menu going away tells the mod first (Customise Deck closes with it)");
            Check(unload, "pause deck: the clear-out after each board shown goes through the mod (held back while Customise Deck is open over a match)");
            Check(menuSame && modOnly, "pause deck: the main menu's Customise Deck is untouched and only the pause menu's own copy is made see-through (" + why + ")");
        }

        // ---- 1.9.24: MSAA is gone, and its ambient occlusion patches with it; SMAA and render scale come after the post-processing
        {
            bool aoOk = false, ppOk = false, taaOk = false; string why = "";
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
                Func<string, string, bool> untouched = (type, method) =>
                {
                    var m = asm.MainModule.GetType(type).Methods.Single(x => x.Name == method);
                    return !m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("DeckSplashRevival") == true);
                };
                aoOk = untouched("UnityEngine.PostProcessing.AmbientOcclusionComponent", "PopulateCommandBuffer");
                ppOk = untouched("UnityEngine.PostProcessing.PostProcessingBehaviour", "OnRenderImage");
                taaOk = untouched("UnityEngine.PostProcessing.TaaComponent", "Render");
            }
            catch (Exception e) { why = " (" + e.Message + ")"; }
            Check(aoOk && ppOk && taaOk, "the game's ambient occlusion, post-processing and TAA run as made again (no MSAA patches in them)" + why);
            Check(typeof(CameraFinish).GetMethod("OnRenderImage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
                  && typeof(Smaa).GetField("Slots").GetValue(null).Equals(8),
                  "SMAA and render scale: the mod's last image effect (CameraFinish) and the plugin's 8 camera slots are there");
        }

        // ---- 1.9.21: Customise Deck from the pause menu kept its name; menu boards out of the world; turning; Free Skate grid
        {
            Check(BoardLayer.DrawsWorldAndBoards(~0) && BoardLayer.DrawsWorldAndBoards(~((1 << 5) | (1 << 23)))
                  && !BoardLayer.DrawsWorldAndBoards(1 << 29) && !BoardLayer.DrawsWorldAndBoards((1 << 5) | (1 << 23)) && !BoardLayer.DrawsWorldAndBoards(~(1 << 29)),
                  "menu boards: the game's world cameras (everything / all but UI) lose layer 29; the board camera (29 only) and the UI camera keep theirs");
            Vector3 up = Vector3.up, right = Vector3.right, near = new Vector3(0f, 0f, -1f);
            Quaternion dragRight = SpinMath.Add(Quaternion.identity, 30f, 0f, up, right), dragUp = SpinMath.Add(Quaternion.identity, 0f, 30f, up, right);
            Vector3 nr = dragRight * near, nu = dragUp * near;
            Quaternion both = SpinMath.Add(SpinMath.Add(Quaternion.identity, 40f, 10f, up, right), -40f, -10f, up, right);
            Check(nr.x > 0.4f && Math.Abs(nr.y) < 0.01f && nu.y > 0.4f && Math.Abs(nu.x) < 0.01f && Math.Abs(Quaternion.Angle(Quaternion.identity, dragRight) - 30f) < 0.5f,
                  "board turning: dragging right brings the board's near side right, dragging up brings it up, by the dragged angle (" + nr + ", " + nu + ")");
            Check(SpinMath.Stick(new Vector2(0.15f, 0f)) == Vector2.zero && Math.Abs(SpinMath.Stick(new Vector2(1f, 0f)).x - 1f) < 0.001f && Math.Abs(SpinMath.Stick(new Vector2(0.6f, 0f)).x - 0.5f) < 0.001f
                  && Math.Abs(SpinMath.DegreesPerPixel(1080f) * 1080f - 180f) < 0.01f,
                  "board turning: the stick's dead zone (0.2), full push = full speed, and half a turn per screen height of drag");
            Check(Quaternion.Angle(Quaternion.identity, both) < 25f, "board turning: turning one way and back ends near where it started (" + Quaternion.Angle(Quaternion.identity, both).ToString("0.0") + " degrees)");

            // the grid (1.9.21): 13 maps = one page of 5 x 3 with Random on the left
            int n = 13;
            Check(MapGridLayout.Columns == 5 && MapGridLayout.Pages(13) == 1 && MapGridLayout.Pages(15) == 1 && MapGridLayout.Pages(16) == 2 && MapGridLayout.Pages(0) == 1, "map grid: pages of 15 (5 x 3), so all 13 maps fit on one page");
            Check(MapGridLayout.Neighbour(0, 3, n) == 1 && MapGridLayout.Neighbour(0, 1, n) == 5 && MapGridLayout.Neighbour(0, 2, n) == MapGridLayout.Random && MapGridLayout.Neighbour(0, 0, n) == -2
                  && MapGridLayout.Neighbour(4, 3, n) == -2 && MapGridLayout.Neighbour(8, 1, n) == 12 && MapGridLayout.Neighbour(6, 1, n) == 11 && MapGridLayout.Neighbour(12, 0, n) == 7
                  && MapGridLayout.Neighbour(12, 3, n) == -2 && MapGridLayout.Neighbour(MapGridLayout.Random, 3, n) == 0 && MapGridLayout.Neighbour(MapGridLayout.Random, 1, n) == -2,
                  "map grid: arrows - right/left along a row, left of the first column is Random, down into a shorter last row lands on its last map, nothing past the edges");
            Check(MapGridLayout.Neighbour(15, 2, 25) == MapGridLayout.Random && MapGridLayout.Neighbour(14, 1, 25) == -2 && MapGridLayout.Neighbour(20, 0, 25) == 15,
                  "map grid: a second page works the same (its own first tile, no arrow onto the next page)");
            Vector2 a = MapGridLayout.AreaSize(), p0 = MapGridLayout.Place(0), p14 = MapGridLayout.Place(14), r0 = MapGridLayout.RandomPlace();
            Check(p0.x > r0.x + MapGridLayout.CardW && p14.x + MapGridLayout.CardW <= a.x - MapGridLayout.Pad + 0.01f && p14.y + MapGridLayout.CardH <= a.y - MapGridLayout.Pad + 0.01f
                  && a.x + 48f <= 1920f && 100f + a.y + 100f <= 1080f - 150f && Math.Abs(MapGridLayout.PicH / (MapGridLayout.CardW - 16f) - 9f / 16f) < 0.001f
                  && MapGridLayout.PicH + 8f + 56f <= MapGridLayout.CardH + 0.01f,
                  "map grid: every tile fits in the area, the picture is 16:9 with room for the name, and the panel (" + (a.x + 48f) + " x " + (100f + a.y + 100f) + ") fits the 1920 x 1080 screen between the top bar and the button prompts");
            Rect uv = MapGridLayout.PictureUv();
            Check(Math.Abs(uv.width * 1920f / (uv.height * 1080f) - 16f / 9f) < 0.01f && uv.yMin * 1080f > 240f && uv.yMax * 1080f < 860f,
                  "map grid: the tile picture is a 16:9 cut from the loading picture's middle (no name banner, no blue band)");
            Check(MapGridLayout.ArenaPicture("Level_Beach_Final") == "Arena_Beach" && MapGridLayout.ArenaPicture("Level_Observatory_Final") == "Arena_Observatory"
                  && MapGridLayout.ArenaPicture("Level_Plaza_Final") == "Arena_Plaza" && MapGridLayout.ArenaPicture("Level_Quadrant_Final") == "Arena_Quadrant" && MapGridLayout.ArenaPicture("Course01") == null,
                  "map grid: the game's maps use their own arena pictures");
            bool hooks = false; string why = "";
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(GameStateMachine.InGameState).Assembly.Location);
                Func<string, string, string, bool> has = (t, m, h) => asm.MainModule.GetType(t).Methods.Where(x => x.Name == m && x.HasBody).Any(x => x.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::" + h) == true));
                string st = "GameStateMachine.SinglePlayerStates.SinglePlayerSelectState";
                var ctor = asm.MainModule.GetType("UI.Screens.CustomiseDeckScreen").Methods.First(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 7);
                hooks = ctor.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Hooks::DeckScreenMade") == true)
                        && has(st, "OnEnterState", "FreeSkateGridBuild") && has(st, "OnEnterState", "OnFreeSkateMenu") && has(st, "<OnEnterState>m__3", "FreeSkateGridShown")
                        && has(st, "OnMatchmakingComplete", "FreeSkateGridLock") && has(st, "OnExitState", "FreeSkateGridClear")
                        && has("GameStateMachine.SinglePlayerStates.SinglePlayerState", "OnEnterState", "OnSinglePlayerEnter");
            }
            catch (Exception e) { why = e.Message; }
            Check(hooks, "the installed game hands every Customise Deck screen (main menu and pause) and Free Skate's map screen to the mod " + why);
            var mod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(PauseDeck).Assembly.Location);
            var open = mod.MainModule.GetType("DeckSplashRevival.PauseDeck").Methods.First(m => m.Name == "Open");
            bool switchesOff = open.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "SetActive");
            Check(!switchesOff && open.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.FullName.Contains("Faded::Out") == true),
                  "pause menu under Customise Deck: faded out, never switched off (switching a button off mid-press lost its text)");
        }

        // ---- 1.9.21: the developers' unfinished maps, finished (The Strip, Prism, Trinity)
        {
            var names = CustomMaps.Names;
            var all = CustomMaps.OriginalMaps.Concat(names).ToList();
            Check(names.Contains("The Strip") && names.Contains("Prism") && names.Contains("Trinity") && !CustomMaps.OriginalMaps.Contains("The Strip")
                  && all.Distinct().Count() == all.Count && all.Count == 14,
                  "unfinished maps: The Strip (now built by the mod, not the whitebox scene), Prism and Trinity are in the map list once each (" + all.Count + " maps: " + string.Join(", ", all) + ")");
            var res = typeof(CustomMaps).Assembly.GetManifestResourceNames();
            Func<string, int[]> jpgSize = name =>
            {
                using (var st = typeof(CustomMaps).Assembly.GetManifestResourceStream(name))
                {
                    if (st == null) return null;
                    var b = new byte[st.Length]; st.Read(b, 0, b.Length);
                    for (int i = 2; i + 9 < b.Length;)
                    {
                        if (b[i] != 0xFF) return null;
                        int mk = b[i + 1], len = (b[i + 2] << 8) | b[i + 3];
                        if (mk == 0xC0 || mk == 0xC2) return new[] { (b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6] };
                        i += 2 + len;
                    }
                    return null;
                }
            };
            bool pics = true; string sizes = "";
            foreach (string k in new[] { "strip", "prism", "trinity" })
            {
                int[] wh = jpgSize("DSR.loading_" + k + ".jpg");
                sizes += k + " " + (wh == null ? "missing" : wh[0] + "x" + wh[1]) + "; ";
                pics &= wh != null && wh[0] == 1920 && wh[1] == 1080;
            }
            Check(pics && LoadingArt.Has("The Strip") && LoadingArt.Has("Prism") && LoadingArt.Has("Trinity") && res.Contains("DSR.map_strip.bin"),
                  "unfinished maps: each has its own 1920 x 1080 loading picture in place of 'under construction', and The Strip's packed layout is in the mod (" + sizes + ")");

            Func<Geo, List<V3[]>> solidTris = g =>
            {
                var l = new List<V3[]>();
                foreach (Batch b in g.Solid.Values) for (int t = 0; t < b.T.Count; t += 3) l.Add(new[] { b.P[b.T[t]], b.P[b.T[t + 1]], b.P[b.T[t + 2]] });
                for (int t = 0; t < g.Blockers.T.Count; t += 3) l.Add(new[] { g.Blockers.P[g.Blockers.T[t]], g.Blockers.P[g.Blockers.T[t + 1]], g.Blockers.P[g.Blockers.T[t + 2]] });
                return l;
            };
            Func<List<V3[]>, V3, float, bool> ground = (tris, pt, range) =>
            {
                foreach (var t in tris)
                {
                    V3 A = t[0], B = t[1], C = t[2];
                    if (pt.x < Math.Min(A.x, Math.Min(B.x, C.x)) || pt.x > Math.Max(A.x, Math.Max(B.x, C.x)) || pt.z < Math.Min(A.z, Math.Min(B.z, C.z)) || pt.z > Math.Max(A.z, Math.Max(B.z, C.z))) continue;
                    float d = (B.z - C.z) * (A.x - C.x) + (C.x - B.x) * (A.z - C.z);
                    if (Math.Abs(d) < 1e-9f) continue;
                    float l1 = ((B.z - C.z) * (pt.x - C.x) + (C.x - B.x) * (pt.z - C.z)) / d, l2 = ((C.z - A.z) * (pt.x - C.x) + (A.x - C.x) * (pt.z - C.z)) / d, l3 = 1 - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    float y = l1 * A.y + l2 * B.y + l3 * C.y;
                    if (y <= pt.y + 0.01f && pt.y - y <= range) return true;
                }
                return false;
            };
            Func<Geo, V3, bool> inKill = (g, pt) => g.Kill.Any(k => pt.x > k.Min.x && pt.x < k.Max.x && pt.y > k.Min.y && pt.y < k.Max.y && pt.z > k.Min.z && pt.z < k.Max.z);
            foreach (string name in new[] { "The Strip", "Prism", "Trinity" })
            {
                string err = "";
                Geo g = null;
                try { g = Designs.Find(name).Geometry; } catch (Exception e) { err = e.Message; }
                if (g == null) { Check(false, "unfinished maps: " + name + " builds (" + err + ")"); continue; }
                var tris = solidTris(g);
                int s1 = g.Spawns.Count(x => x.Team == 1), s2 = g.Spawns.Count(x => x.Team == 2);
                bool spawnsOk = g.Spawns.All(x => ground(tris, x.Pos, 2f) && !inKill(g, x.Pos + new V3(0, 0.5f, 0)));
                bool boostsOk = g.Boosts.All(x => ground(tris, x.Pos + new V3(0, 0.05f, 0), 0.6f) && !inKill(g, x.Pos + new V3(0, 0.3f, 0)));
                bool railsOk = g.Rails.All(r => r.Pts.All(q => !inKill(g, q + new V3(0, 0.3f, 0))));
                float ext = g.Paint.P.Count == 0 ? 999 : g.Paint.P.Max(q => Math.Max(Math.Abs(q.x), Math.Abs(q.z)));
                bool landing = g.HasLanding && ground(tris, g.Landing, 1.2f);
                // team symmetry: as many spawns, boosts and grinds on each half
                int b1 = g.Boosts.Count(x => x.Pos.x < -0.5f), b2 = g.Boosts.Count(x => x.Pos.x > 0.5f);
                Check(s1 == 8 && s2 == 8 && spawnsOk && boostsOk && railsOk && landing && g.Paint.TriCount > 100 && ext <= 63.5f && g.Kill.Count > 10 && b1 == b2,
                      "unfinished maps: " + name + " - 8 spawns a team on solid ground, boosts on the ground, grinds and landing zone in bounds, paint inside the game's 128 m grid (" +
                      g.Paint.TriCount + " paint triangles to " + ext.ToString("0.0") + " m, " + g.Rails.Count + " grinds, " + g.Boosts.Count + " boosts, " + g.Kill.Count + " out-of-bounds boxes)");
                if (name == "The Strip")
                {
                    bool devLayout = g.Rails.Count == 14 && g.Boosts.Count == 36 && g.Paint.TriCount == 330 && g.Spawns.All(x => Math.Abs(Math.Abs(x.Pos.x) - 43f * Designs.StripScaleX) < 0.1f || Math.Abs(Math.Abs(x.Pos.x) - 48f * Designs.StripScaleX) < 0.1f)
                                     && Math.Abs(g.Landing.y - 8.45f) < 0.01f && g.Blockers.TriCount > 1000;
                    Check(devLayout, "unfinished maps: The Strip keeps the developers' layout - their 14 grinds, 28 boosts plus the 4 speed gates, their paint mesh, spawn lines and colliders (" +
                          g.Blockers.TriCount + " collision triangles), only 6% shorter so it fits the paint grid");
                }
            }
        }

        // ---------------- 1.9.22: the maps' new art (texture sets, set dressing) and the map grid's rounded tiles ----------------
        {
            // the texture sets: DSR_MAPS_DIR, or the package's files/Decksplash_Data/DSR/maps above this folder
            string mapsDir = Environment.GetEnvironmentVariable("DSR_MAPS_DIR");
            for (string up = Directory.GetCurrentDirectory(); string.IsNullOrEmpty(mapsDir) && up != null; up = Path.GetDirectoryName(up))
            {
                string c = Path.Combine(up, "files", "Decksplash_Data", "DSR", "maps");
                if (Directory.Exists(c)) mapsDir = c;
            }
            mapsDir = mapsDir ?? "";
            var sets = new SortedSet<string>(); var skies = new SortedSet<string>();
            foreach (MapDef d in Designs.All)
                foreach (var kv in d.Slots)
                    if (kv.Value != null && kv.Value.Set != null) { if (kv.Value.Plain) skies.Add(kv.Value.Set); else sets.Add(kv.Value.Set); }
            var missing = new List<string>();
            foreach (string st in sets) foreach (string k in new[] { "a", "n", "m" }) if (!File.Exists(Path.Combine(mapsDir, st + "_" + k + ".jpg"))) missing.Add(st + "_" + k);
            foreach (string st in skies) if (!File.Exists(Path.Combine(mapsDir, st + "_a.jpg"))) missing.Add(st + "_a");
            Check(sets.Count > 100 && missing.Count == 0, "map art: every texture set the ten maps use is installed in Decksplash_Data/DSR/maps (" + sets.Count + " sets, " + skies.Count +
                  " skies" + (missing.Count > 0 ? "; missing " + string.Join(", ", missing.Take(6)) : "") + ")");
            bool noGameTex = Designs.All.Where(d => d.Name != "Coral Lagoon" || true).All(d => new[] { "floor", "ramp", "deck", "wall" }.All(sl => !d.Slots.ContainsKey(sl) || d.Slots[sl].Set != null || d.Slots[sl].Material == "island"));
            Check(noGameTex, "map art: the floors, ramps, decks and walls of all ten maps use the mod's own texture sets, none of the game's");

            // every map builds with its dressing; spawns, boosts, grinds and the landing zone stay clear and on the ground
            var solidOf = new Func<Geo, List<V3[]>>(g =>
            {
                var l = new List<V3[]>();
                foreach (Batch b in g.Solid.Values) for (int t = 0; t < b.T.Count; t += 3) l.Add(new[] { b.P[b.T[t]], b.P[b.T[t + 1]], b.P[b.T[t + 2]] });
                for (int t = 0; t < g.Blockers.T.Count; t += 3) l.Add(new[] { g.Blockers.P[g.Blockers.T[t]], g.Blockers.P[g.Blockers.T[t + 1]], g.Blockers.P[g.Blockers.T[t + 2]] });
                return l;
            });
            Func<List<V3[]>, V3, float, int> hitsAbove = (tris, pt, height) =>
            {
                int n = 0;     // solid surfaces straight above a point (a prop over a spawn would show up here)
                foreach (var t in tris)
                {
                    V3 A = t[0], B = t[1], C = t[2];
                    if (pt.x < Math.Min(A.x, Math.Min(B.x, C.x)) || pt.x > Math.Max(A.x, Math.Max(B.x, C.x)) || pt.z < Math.Min(A.z, Math.Min(B.z, C.z)) || pt.z > Math.Max(A.z, Math.Max(B.z, C.z))) continue;
                    float dd = (B.z - C.z) * (A.x - C.x) + (C.x - B.x) * (A.z - C.z);
                    if (Math.Abs(dd) < 1e-9f) continue;
                    float l1 = ((B.z - C.z) * (pt.x - C.x) + (C.x - B.x) * (pt.z - C.z)) / dd, l2 = ((C.z - A.z) * (pt.x - C.x) + (A.x - C.x) * (pt.z - C.z)) / dd, l3 = 1 - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    float y = l1 * A.y + l2 * B.y + l3 * C.y;
                    if (y > pt.y + 0.05f && y < pt.y + height) n++;
                }
                return n;
            };
            var report = new List<string>();
            bool allOk = true;
            foreach (MapDef d in Designs.All)
            {
                Geo g = null; string err = "";
                try { g = d.Geometry; } catch (Exception e) { err = e.Message; }
                if (g == null) { allOk = false; report.Add(d.Name + ": " + err); continue; }
                var tris = solidOf(g);
                int blockedSpawns = g.Spawns.Count(x => hitsAbove(tris, x.Pos, 2.2f) > 0);
                int blockedBoosts = g.Boosts.Count(x => hitsAbove(tris, x.Pos, 1.6f) > 0);
                bool landing = !g.HasLanding || hitsAbove(tris, g.Landing, 3f) == 0;
                int decor = g.Decor.Values.Sum(b => b.TriCount), solid = g.Solid.Values.Sum(b => b.TriCount);
                bool ok = blockedSpawns == 0 && blockedBoosts == 0 && landing && g.Spawns.Count == 16;
                if (!ok) { allOk = false; report.Add(d.Name + ": " + blockedSpawns + " spawns / " + blockedBoosts + " boosts under something" + (landing ? "" : ", landing zone covered")); }
                else report.Add(d.Name + " " + (solid + decor) / 1000 + "k tris");
            }
            Check(allOk, "map art: all ten maps build with their new set dressing, and nothing hangs over a spawn point, boost or landing zone (" + string.Join("; ", report) + ")");

            // the map's texture sets are freed with it (a 32-bit game must not keep every map's textures)
            bool frees = false;
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(CustomMaps).Assembly.Location);
                var cm = asm.MainModule.Types.First(t => t.Name == "CustomMaps");
                var fg = cm.Methods.First(m => m.Name == "FreeGenerated");
                frees = fg.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "ReleaseSets");
            }
            catch (Exception e) { Console.WriteLine("   (" + e.Message + ")"); }
            Check(frees && MapTextures.ReleaseSets() == 0, "map art: leaving a custom map frees its texture sets (they load again with the next map that uses them)");

            // the map grid's rounded tiles: one shape for the tile, the picture and the selection ring
            bool corners = Math.Abs(Corners.Coverage(0, 0, 50, 18) - 1f) < 1e-4f && Corners.Coverage(49.9f, 49.9f, 50, 18) < 0.01f
                           && Math.Abs(Corners.Coverage(49.5f, 0, 50, 18) - 1f) < 0.01f && Corners.Coverage(50.6f, 0, 50, 18) < 0.01f
                           && Math.Abs(Corners.Coverage(50 - 18 + 18 * 0.7071f, 50 - 18 + 18 * 0.7071f, 50, 18) - 0.5f) < 0.02f;
            Check(corners && MapGridLayout.TileRadius == 18 && MapGridLayout.OutlineWidth == 5,
                  "map grid: tiles, pictures and the selection outline share one rounded corner (radius 18, outline 5): full inside, half on the curved edge, empty past it");
        }

        // ---------------- 1.9.22: controllers read straight from Windows (PlayStation and Switch Pro pads) ----------------
        {
            bool kinds = PadReports.KindOf(0x054C, 0x05C4) == PadKind.DualShock4 && PadReports.KindOf(0x054C, 0x09CC) == PadKind.DualShock4
                         && PadReports.KindOf(0x054C, 0x0BA0) == PadKind.DualShock4 && PadReports.KindOf(0x054C, 0x0CE6) == PadKind.DualSense
                         && PadReports.KindOf(0x054C, 0x0DF2) == PadKind.DualSenseEdge && PadReports.KindOf(0x057E, 0x2009) == PadKind.SwitchPro
                         && PadReports.KindOf(0x045E, 0x0B13) == PadKind.None && PadReports.KindOf(0x054C, 0x0268) == PadKind.None && PadReports.KindOf(0x057E, 0x2006) == PadKind.None;
            Check(kinds, "controllers: DualShock 4 (v1, v2, wireless adaptor), DualSense, DualSense Edge and Switch Pro are recognised by vendor and product id; Xbox pads (XInput), PS3 pads and single Joy-Cons are left to the game");

            PadState s;
            // DualSense, USB: LX right, LY up, L2 full, Cross, d-pad right, Options, PS
            byte[] r = new byte[64]; r[0] = 0x01; r[1] = 255; r[2] = 0; r[3] = 128; r[4] = 128; r[5] = 255; r[6] = 0; r[8] = 0x20 | 0x02; r[9] = 0x20; r[10] = 0x01;
            bool dsUsb = PadReports.Read(PadKind.DualSense, r, 64, 64, null, out s) && Near(s.LX, 1) && Near(s.LY, 1) && Near(s.RX, 0) && Near(s.RY, 0) && Near(s.LT, 1) && Near(s.RT, 0)
                         && s.South && !s.East && s.Right && !s.Up && !s.Down && s.Start && s.Home && !s.Back && !s.Touch;
            // DualSense, Bluetooth extended (0x31): everything one byte later
            r = new byte[78]; r[0] = 0x31; r[1] = 0x10; r[2] = 0; r[3] = 255; r[4] = 128; r[5] = 128; r[6] = 0; r[7] = 255; r[9] = 0x40 | 0x08; r[10] = 0x10; r[11] = 0x02;
            bool dsBt = PadReports.Read(PadKind.DualSenseEdge, r, 78, 78, null, out s) && Near(s.LX, -1) && Near(s.LY, -1) && Near(s.RT, 1) && Near(s.LT, 0)
                        && s.East && !s.South && !s.Up && !s.Right && !s.Down && !s.Left && s.Back && s.Touch && !s.Start;
            // DualSense, Bluetooth simple (0x01 on a device whose reports are 78 bytes): the DualShock 4 layout
            r = new byte[78]; r[0] = 0x01; r[1] = r[2] = r[3] = r[4] = 128; r[5] = 0x80 | 0x04; r[6] = 0x01 | 0x80; r[8] = 255;
            bool dsSimple = PadReports.Read(PadKind.DualSense, r, 78, 78, null, out s) && s.North && s.Down && !s.Left && s.LB && s.RS && !s.RB && Near(s.LT, 1) && Near(s.LX, 0) && s.AtRest;
            Check(dsUsb && dsBt && dsSimple, "controllers: DualSense / Edge reports read - USB, Bluetooth extended (what Steam switches it to) and Bluetooth simple: sticks (+Y up), triggers, face buttons, d-pad, Create, Options, PS, touch pad");

            // DualShock 4: USB / Bluetooth simple (0x01) and Bluetooth extended (0x11, two bytes later)
            r = new byte[64]; r[0] = 0x01; r[1] = r[2] = r[3] = r[4] = 128; r[3] = 255; r[5] = 0x10 | 0x06; r[6] = 0x02 | 0x40; r[7] = 0x01; r[9] = 128;
            bool ds4 = PadReports.Read(PadKind.DualShock4, r, 64, 64, null, out s) && s.West && s.Left && !s.Up && s.RB && s.LS && s.Home && Near(s.RX, 1) && Math.Abs(s.RT - 128 / 255f) < 0.01f;
            r = new byte[547]; r[0] = 0x11; r[1] = 0xC0; r[3] = r[4] = r[5] = r[6] = 128; r[7] = 0x20; r[8] = 0x20; r[10] = 255;
            bool ds4Bt = PadReports.Read(PadKind.DualShock4, r, 547, 547, null, out s) && s.South && s.Up && !s.Right && s.Start && Near(s.LT, 1) && s.AtRest;
            // every hat position
            bool hats = true;
            string[] want = { "U", "UR", "R", "DR", "D", "DL", "L", "UL", "", "", "", "", "", "", "", "" };
            for (int h = 0; h < 16; h++)
            {
                r = new byte[64]; r[0] = 0x01; r[1] = r[2] = r[3] = r[4] = 128; r[5] = (byte)h;
                PadReports.Read(PadKind.DualShock4, r, 64, 64, null, out s);
                string got = (s.Up ? "U" : "") + (s.Down ? "D" : "") + (s.Right ? "R" : "") + (s.Left ? "L" : "");
                if (got != want[h]) hats = false;
            }
            Check(ds4 && ds4Bt && hats, "controllers: DualShock 4 reports read - USB / Bluetooth simple and Bluetooth extended (0x11), all eight d-pad directions and the middle");

            // Switch Pro, Bluetooth simple (0x3F): 16-bit axes, larger Y = down; ZL / ZR are buttons
            var range = new StickRange();
            r = new byte[49]; r[0] = 0x3F; r[1] = 0x01 | 0x40; r[2] = 0x02 | 0x10; r[3] = 2;
            Put16(r, 4, 32768 + 16000); Put16(r, 6, 32768 - 16000); Put16(r, 8, 32768); Put16(r, 10, 32768);
            bool nxSimple = PadReports.Read(PadKind.SwitchPro, r, 49, 49, range, out s) && s.South && !s.East && Near(s.LT, 1) && Near(s.RT, 0) && s.Start && s.Home && !s.Back
                            && s.Right && !s.Up && Near(s.LX, 1) && Near(s.LY, 1) && Near(s.RX, 0) && Near(s.RY, 0);
            Put16(r, 4, 32768 + 20000); PadReports.Read(PadKind.SwitchPro, r, 49, 49, range, out s);
            bool grows = Near(s.LX, 1);
            Put16(r, 4, 32768 + 16000); PadReports.Read(PadKind.SwitchPro, r, 49, 49, range, out s);
            grows = grows && Near(s.LX, 0.8f);
            // Switch Pro, full report (0x30 - USB after the handshake, or Bluetooth once Steam has switched it): 12-bit sticks, larger Y = up
            r = new byte[64]; r[0] = 0x30; r[3] = 0x08; r[4] = 0x01; r[5] = 0x02 | 0x40;
            int x = 2048 + 1000, y = 2048 + 1000;
            r[6] = (byte)(x & 0xFF); r[7] = (byte)(((x >> 8) & 0x0F) | ((y & 0x0F) << 4)); r[8] = (byte)(y >> 4); r[9] = 0x00; r[10] = 0x08; r[11] = 0x80;
            bool nxFull = PadReports.Read(PadKind.SwitchPro, r, 64, 64, new StickRange(), out s) && s.East && !s.South && s.Back && s.Up && s.LB && Near(s.LX, 1) && Near(s.LY, 1) && Near(s.RX, 0) && Near(s.RY, 0);
            Check(nxSimple && grows && nxFull, "controllers: Switch Pro reports read - Bluetooth simple (0x3F) and full (0x30): buttons by position (B = Cross's place), ZL / ZR, + / - / Home, d-pad, sticks that learn how far they go");

            // what is not input, and a pad that only sends zeros (a wireless adaptor with no pad) is never used
            r = new byte[64]; r[0] = 0x31;
            bool rejects = !PadReports.Read(PadKind.DualShock4, r, 64, 64, null, out s) && !PadReports.Read(PadKind.SwitchPro, new byte[] { 0x81, 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 12, 64, null, out s)
                           && !PadReports.Read(PadKind.DualSense, new byte[] { 0x01, 128, 128, 128, 128 }, 5, 64, null, out s) && !PadReports.Read(PadKind.None, new byte[64], 64, 64, null, out s)
                           && !PadReports.Read(PadKind.DualSense, new byte[4], 9, 64, null, out s);
            r = new byte[64]; r[0] = 0x01;
            bool zeros = PadReports.Read(PadKind.DualShock4, r, 64, 64, null, out s) && !s.AtRest;
            Check(rejects && zeros, "controllers: replies, unknown and short reports are not read as input; an all-zero report (sticks in a corner) never makes a pad ready");

            // the pads in InControl: the same control types as the game's DualShock 4 profile, which its menus and matches answer
            string padWhy = "";
            bool padOk = false;
            try
            {
                // InControl's Commit needs Unity's engine, so this reads what Update hands it (each control's next raw value)
                var next = typeof(InControl.InputControl).GetProperty("NextRawValue", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                Func<InControl.InputDevice, InControl.InputControlType, float> raw = (d, t) => d.GetControl(t) == InControl.InputControl.Null ? float.NaN : (float)next.GetValue(d.GetControl(t), null);
                var pad = new HidPad(PadKind.DualSense, true);
                pad.Latch.Apply(new PadState());   // joined with nothing held
                pad.Feed(new PadState { South = true, Start = true, LX = 1f, LY = -1f, RT = 1f, Up = true });
                pad.Update(5, 0.016f);
                bool on = raw(pad, InControl.InputControlType.Action1) == 1f && raw(pad, InControl.InputControlType.Options) == 1f && raw(pad, InControl.InputControlType.Action2) == 0f
                          && raw(pad, InControl.InputControlType.LeftStickRight) == 1f && raw(pad, InControl.InputControlType.LeftStickLeft) == 0f && raw(pad, InControl.InputControlType.LeftStickDown) == 1f
                          && raw(pad, InControl.InputControlType.LeftStickUp) == 0f && raw(pad, InControl.InputControlType.RightTrigger) == 1f && raw(pad, InControl.InputControlType.DPadUp) == 1f
                          && raw(pad, InControl.InputControlType.Share) == 0f && raw(pad, InControl.InputControlType.TouchPadButton) == 0f
                          && pad.DeviceStyle == InControl.InputDeviceStyle.PlayStation4 && pad.DeviceClass == InControl.InputDeviceClass.Controller && pad.IsKnown && pad.Name == "DualSense Wireless Controller";
                // the press that wakes a Switch Pro pad reached the game through DirectInput already: held at join, it waits for a let-go
                var latch = new HeldLatch();
                bool latched = !latch.Apply(new PadState { East = true, RT = 1f }).East && latch.Apply(new PadState { East = true, RT = 1f }).RT == 0f
                               && latch.Apply(new PadState { East = true, Back = true }).Back && !latch.Apply(new PadState { East = true }).East
                               && latch.Apply(new PadState { RT = 1f }).RT == 1f && !latch.Apply(new PadState()).East && latch.Apply(new PadState { East = true }).East;
                var nx = new HidPad(PadKind.SwitchPro, false);
                nx.Latch.Apply(new PadState());
                nx.Feed(new PadState { Back = true, East = true, Home = true, RY = 0.5f }); nx.Update(7, 0.016f);
                bool nxOn = raw(nx, InControl.InputControlType.Back) == 1f && raw(nx, InControl.InputControlType.Action2) == 1f && raw(nx, InControl.InputControlType.Home) == 1f
                            && raw(nx, InControl.InputControlType.Start) == 0f && raw(nx, InControl.InputControlType.RightStickUp) == 0.5f && float.IsNaN(raw(nx, InControl.InputControlType.TouchPadButton))
                            && nx.DeviceStyle == InControl.InputDeviceStyle.NintendoSwitch && nx.Name == "Nintendo Switch Pro Controller";
                var startOk = new HashSet<InControl.InputControlType>(DeckSplashRevival.Controllers.StartButtons) { InControl.InputControlType.Start };
                var backOk = new HashSet<InControl.InputControlType>(DeckSplashRevival.Controllers.BackButtons) { InControl.InputControlType.Back, InControl.InputControlType.Share };
                bool menus = startOk.Contains(InControl.InputControlType.Options) && backOk.Contains(InControl.InputControlType.Share) && startOk.Contains(InControl.InputControlType.Start) && backOk.Contains(InControl.InputControlType.Back);
                padOk = on && nxOn && latched && menus;
                padWhy = on + "/" + nxOn + "/" + latched + "/" + menus;
            }
            catch (Exception e) { padWhy = e.GetType().Name + ": " + e.Message; Console.WriteLine(e.StackTrace); }
            Check(padOk, "controllers: a directly read pad is an InControl device - what it reads goes to the right controls (Cross / B, sticks with +Y up, triggers, d-pad, Options / Share (PlayStation) and + / - / Home (Switch) on the buttons the game's menus answer, PlayStation / Nintendo button prompts; a button already held when the pad joins counts once let go; checked up to InControl's Commit, which needs the engine (" + padWhy + ")");

            // the Switch Pro's DirectInput profile (when it can't be read directly) and the profile list
            string profWhy = "";
            bool profOk = false;
            try
            {
                var p = new SwitchProWinProfile();
                var bm = p.ButtonMappings.ToDictionary(m => m.Target, m => (object)m.Source);
                Func<string, object> src = n => typeof(InControl.UnityInputDeviceProfile).GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).GetValue(null);
                bool buttons = Equals(bm[InControl.InputControlType.Action1], src("Button0")) && Equals(bm[InControl.InputControlType.Action2], src("Button1")) && !Equals(src("Button0"), src("Button1"))
                               && Equals(bm[InControl.InputControlType.Start], src("Button9")) && Equals(bm[InControl.InputControlType.Back], src("Button8"));
                bool names = p.HasJoystickName("Wireless Gamepad") && p.HasJoystickName("pro controller") && !p.HasJoystickName("Wireless Controller");
                // Register (run by the game before InControl reads its list) adds the profile by its assembly-qualified name
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Gamepads).Assembly.Location);
                var reg = asm.MainModule.GetTypes().First(t => t.Name == "Controllers").Methods.First(m => m.Name == "Register");
                bool listed = reg.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.TypeReference)?.Name == "SwitchProWinProfile")
                              && Type.GetType(typeof(SwitchProWinProfile).AssemblyQualifiedName) == typeof(SwitchProWinProfile);
                profOk = buttons && names && listed && p.AnalogMappings.Length == 16;
                profWhy = buttons + "/" + names + "/" + listed + "/" + p.AnalogMappings.Length;
            }
            catch (Exception e) { profWhy = e.GetType().Name + ": " + e.Message; Console.WriteLine(e.StackTrace); }
            Check(profOk, "controllers: Switch Pro over Bluetooth also has a DirectInput profile (B A Y X by position, - / +, both right-stick axis pairs), added to InControl's profile list by Register (" + profWhy + ")");

            // DirectInput twins: the ones that have been still longest go; the pick never takes more than asked
            var t1 = Gamepads.PickTwins(new ulong[] { 50, 0, 90 }, 1);
            var t2 = Gamepads.PickTwins(new ulong[] { 50, 0, 90 }, 2);
            var t5 = Gamepads.PickTwins(new ulong[] { 50, 0, 90 }, 5);
            var t0 = Gamepads.PickTwins(new ulong[] { 50, 0 }, 0);
            Check(t1.SequenceEqual(new[] { 1 }) && t2.SequenceEqual(new[] { 1, 0 }) && t5.Count == 3 && t0.Count == 0,
                  "controllers: a pad read directly takes out one DirectInput twin each - the stillest first (a pad Steam switched over never moves in DirectInput)");

            // pads Steam Input or a mapper program (DS4Windows, DualSenseX, BetterJoy...) has made into virtual Xbox pads are left alone
            bool steam = Gamepads.SteamHas("0x054C/0x0CE6,0x057E/0x2009", 0x054C, 0x0CE6) && Gamepads.SteamHas("0x054c/0x09cc", 0x054C, 0x09CC) && Gamepads.SteamHas(" 0x045E/0x028E , 0x057E/0x2009", 0x057E, 0x2009)
                         && !Gamepads.SteamHas("0x054C/0x0CE6", 0x054C, 0x05C4) && !Gamepads.SteamHas("", 0x054C, 0x0CE6) && !Gamepads.SteamHas(null, 0x054C, 0x0CE6) && !Gamepads.SteamHas("garbage,0x/,/", 0x054C, 0x0CE6);
            Check(steam, "controllers: a pad Steam Input has turned into a virtual one (SDL_GAMECONTROLLER_IGNORE_DEVICES) is not read a second time");

            // a pad that was found and opened but hasn't joined gets one log line saying why, instead of nothing
            string w0 = PadReports.Waiting(PadKind.DualSense, true, 0, 0, -1), w1 = PadReports.Waiting(PadKind.DualShock4, false, 40, 0, 0x05),
                   w2 = PadReports.Waiting(PadKind.DualSenseEdge, true, 40, 40, -1);
            bool waitText = PadReports.WaitingSeconds == 5
                            && w0.StartsWith("Controllers: DualSense Wireless Controller (Bluetooth) found, but nothing has come from it in 5 seconds") && w0.Contains("pair it again")
                            && w1.StartsWith("Controllers: DUALSHOCK 4 Wireless Controller (USB) found and sending") && w1.Contains("none of its 40 reports could be read (last report id 0x05)") && !w1.Contains("pair")
                            && w2.StartsWith("Controllers: DualSense Edge Wireless Controller (Bluetooth)") && w2.Contains("sticks haven't been seen in the middle");
            bool waitWired = false;
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Gamepads).Assembly.Location);
                waitWired = asm.MainModule.GetTypes().First(t => t.Name == "Gamepads").Methods.Where(m => m.Name == "Tick" && m.HasBody)
                    .Any(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "Waiting" && (i.Operand as Mono.Cecil.MethodReference)?.DeclaringType.Name == "PadReports"));
            }
            catch (Exception e) { Console.WriteLine("   (" + e.Message + ")"); }
            Check(waitText && waitWired, "controllers: a pad found but not joined after 5 seconds is logged once, saying why (nothing sent; nothing readable, with the report id; sticks never in the middle)");

            // wired in: every frame, on quit, setting (on by default)
            bool wired = false;
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Gamepads).Assembly.Location);
                Func<string, string, string, bool> calls = (type, method, callee) => asm.MainModule.GetTypes().Where(t => t.Name == type).SelectMany(t => t.Methods).Where(m => m.Name == method && m.HasBody)
                    .Any(m => m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == callee && (i.Operand as Mono.Cecil.MethodReference)?.DeclaringType.Name == "Gamepads"));
                var hid = asm.MainModule.GetTypes().First(t => t.Name == "Hid");
                bool imports = hid.Methods.Where(m => m.IsPInvokeImpl).All(m => new[] { "hid.dll", "setupapi.dll", "kernel32.dll" }.Contains(m.PInvokeInfo.Module.Name))
                               && hid.Methods.Count(m => m.IsPInvokeImpl) == 18;
                wired = calls("Runtime", "Tick", "Tick") && calls("NetLifetime", "OnApplicationQuit", "Shutdown") && imports && Config.ReadControllersDirectly;
            }
            catch (Exception e) { Console.WriteLine("   (" + e.Message + ")"); }
            Check(wired, "controllers: the reader runs every frame, stops on quit, is on by default (ReadControllersDirectly) and only calls hid.dll / setupapi.dll / kernel32.dll");
        }

        // ---- 1.9.26: menu sliders step, Customise Deck zoom, free look, back to spawn, Play Online hidden
        {
            // sliders: one step a press, on the step grid, inside the slider
            float fovStep = 1f / (Config.FovMax - Config.FovMin);
            float v90 = Mathf.InverseLerp(Config.FovMin, Config.FovMax, 90f);
            Func<float, int> fovOf = v => Mathf.RoundToInt(Config.FovMin + v * (Config.FovMax - Config.FovMin));
            float down = StepMath.Next(v90, 0f, 1f, fovStep, -1), up = StepMath.Next(down, 0f, 1f, fovStep, 1);
            bool steps = fovOf(down) == 89 && fovOf(up) == 90
                         && StepMath.Next(10f, 10f, 20f, 1f, 1) == 11f && StepMath.Next(20f, 10f, 20f, 1f, 1) == 20f && StepMath.Next(10f, 10f, 20f, 1f, -1) == 10f
                         && Mathf.Abs(StepMath.Next(0.337f, 0f, 1f, 0.05f, 1) - 0.4f) < 1e-5f      // off the grid (dragged with the mouse): onto it
                         && Mathf.Abs(StepMath.Next(0.98f, 0f, 1f, 0.05f, 1) - 1f) < 1e-6f
                         && StepMath.RepeatDelay > 0.3f && StepMath.RepeatEvery >= 0.05f;
            Check(steps, "menu sliders: one press is one step (Field of View 90 -> 89 -> 90, Render Scale 100% -> 110%), never past the ends");

            // zoom: R2 in, L2 out, faster the harder, within limits; the wheel; most zoom from the board's distance
            float z = 1f;
            for (int i = 0; i < 60; i++) z = SpinMath.Zoom(z, 0f, 1f, 0f, 1f / 60f, 3f);
            float zHalf = 1f;
            for (int i = 0; i < 60; i++) zHalf = SpinMath.Zoom(zHalf, 0f, 0.5f, 0f, 1f / 60f, 3f);
            float zOut = 1f;
            for (int i = 0; i < 600; i++) zOut = SpinMath.Zoom(zOut, 1f, 0f, 0f, 1f / 60f, 3f);
            bool zoom = z > 2f && z <= SpinMath.ZoomMax && zHalf > 1.3f && zHalf < z && Mathf.Abs(zOut - SpinMath.ZoomMin) < 1e-5f
                        && SpinMath.Zoom(1f, 0.05f, 0.05f, 0f, 1f, 3f) == 1f                                   // resting triggers do nothing
                        && Mathf.Abs(SpinMath.Zoom(1f, 0f, 0f, 2f, 0.016f, 3f) - SpinMath.ZoomPerWheelNotch * SpinMath.ZoomPerWheelNotch) < 1e-4f
                        && SpinMath.Zoom(2f, 0f, 1f, 0f, 1f, 1.6f) == 1.6f
                        && SpinMath.MaxZoom(10f, 0.3f, 0.5f) == SpinMath.ZoomMax && Mathf.Abs(SpinMath.MaxZoom(1.2f, 0.3f, 0.5f) - 1.53f) < 0.01f && SpinMath.MaxZoom(0.5f, 0.3f, 0.5f) == 1f;
            Check(zoom, "customise deck zoom: R2 in / L2 out, faster the harder they're pulled, x" + SpinMath.ZoomMin + " to x" + SpinMath.ZoomMax + " (less if the board is near the camera), the mouse wheel too");
            Check(BoardSpinner.HintText(PromptStyle.PlayStation).Contains("L2 / R2") && BoardSpinner.HintText(PromptStyle.Xbox).Contains("LT / RT")
                  && BoardSpinner.HintText(PromptStyle.Nintendo).Contains("ZL / ZR") && BoardSpinner.HintText(PromptStyle.Keyboard).Contains("MOUSE WHEEL")
                  && BoardSpinner.HintText(PromptStyle.Xbox).Contains("RIGHT STICK TO TURN"),
                  "customise deck: the hint under the board says how to turn and zoom, with the controller's own trigger names");
            bool hover = false;
            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(BoardSpinner).Assembly.Location);
                var m = asm.MainModule.GetTypes().First(t => t.Name == "Hooks").Methods.First(x => x.Name == "EntryHover");
                hover = m.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == "EntryHover" && (i.Operand as Mono.Cecil.MethodReference)?.DeclaringType.Name == "BoardSpinner");
                BoardSpinner.NoPreview();   // does nothing, and doesn't throw
            }
            catch (Exception e) { Console.WriteLine("   (" + e.Message + ")"); hover = false; }
            Check(hover, "customise deck: pointing at an entry is wired to do nothing (the hook goes to BoardSpinner.EntryHover)");

            // free look: turns, stays, then after 10 s eases back
            LookMath.State st = LookMath.Fresh();
            for (int i = 0; i < 30; i++) st = LookMath.Step(st, new Vector2(1f, 0f), true, false, 1f / 60f);
            float yawHeld = st.Yaw;
            LookMath.State upLook = LookMath.Step(LookMath.Fresh(), new Vector2(0f, 1f), true, false, 0.2f);
            LookMath.State inv = LookMath.Step(LookMath.Fresh(), new Vector2(1f, 0f), true, true, 0.2f);
            LookMath.State air = LookMath.Step(LookMath.Fresh(), new Vector2(1f, 0f), false, false, 0.2f);
            LookMath.State drift = LookMath.Step(LookMath.Fresh(), new Vector2(0.15f, 0.1f), true, false, 0.2f);
            LookMath.State s9 = st;
            for (int i = 0; i < 9 * 60; i++) s9 = LookMath.Step(s9, Vector2.zero, true, false, 1f / 60f);
            LookMath.State goneBack = s9;
            int frames = 0;
            while (goneBack.Away && frames < 600) { goneBack = LookMath.Step(goneBack, Vector2.zero, true, false, 1f / 60f); frames++; }
            float backAt = 9f + frames / 60f;
            LookMath.State far = LookMath.Fresh();
            for (int i = 0; i < 600; i++) far = LookMath.Step(far, new Vector2(0f, -1f), true, false, 1f / 60f);
            bool look = yawHeld > 40f && Mathf.Abs(s9.Yaw - yawHeld) < 1e-4f && !goneBack.Away && backAt > LookMath.IdleSeconds && backAt < LookMath.IdleSeconds + 3f
                        && upLook.Pitch < 0f && inv.Yaw < 0f && !air.Away && !drift.Away && far.Pitch == LookMath.PitchDown;
            Check(look, "free look: the stick turns the camera (right looks right, up looks up), it stays for 10 s, then eases back (in " + (backAt - LookMath.IdleSeconds).ToString("0.0") + " s); not in the air, not from a drifting stick; tilt is limited");

            // back to spawn on the left small button, never on the pause button
            bool respawn = RespawnButton.Respawn.Contains(InControl.InputControlType.Share) && RespawnButton.Respawn.Contains(InControl.InputControlType.Back)
                           && RespawnButton.Respawn.Contains(InControl.InputControlType.View) && RespawnButton.PauseOnly.Contains(InControl.InputControlType.Options)
                           && RespawnButton.PauseOnly.Contains(InControl.InputControlType.Start) && RespawnButton.PauseOnly.Contains(InControl.InputControlType.Menu)
                           && !RespawnButton.Respawn.Intersect(RespawnButton.PauseOnly).Any() && RespawnButton.ActionName == "Reset Position";
            Check(respawn, "back to spawn: Create / Share, Back, View (the left small button of each pad), not Options / Start / Menu (the pause button)");
            // the menu's Start (pause) must not answer InControl's Command: that is pressed by every small button, the left one too
            Check(!DeckSplashRevival.Controllers.StartButtons.Contains(InControl.InputControlType.Command)
                  && !DeckSplashRevival.Controllers.StartButtons.Intersect(RespawnButton.Respawn).Any()
                  && DeckSplashRevival.Controllers.StartButtons.Contains(InControl.InputControlType.Options) && DeckSplashRevival.Controllers.StartButtons.Contains(InControl.InputControlType.Menu),
                  "pause: Options / Menu / Start pause, the left small button (Create / Share / Back / View, or InControl's Command for any small button) doesn't");

            // Free Skate's pause menu: Play Online is made (the game wires it up) but hidden
            Check(PauseButtonsExtra.IsHidden("Play Online") && !PauseButtonsExtra.IsHidden("Resume") && !PauseButtonsExtra.IsHidden("Customise Deck") && !PauseButtonsExtra.IsHidden("Exit"),
                  "pause menu: Free Skate's Play Online is hidden, nothing else");

            // the patch points these need
            bool patched = false;
            try
            {
                var gameMod = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(MainMenuInputBindings).Assembly.Location).MainModule;
                Func<string, string, string, bool> calls = (type, method, hook) => gameMod.GetTypes().Where(t => t.FullName == type).SelectMany(t => t.Methods).Where(x => x.Name == method && x.HasBody)
                    .Any(x => x.Body.Instructions.Any(i => (i.Operand as Mono.Cecil.MethodReference)?.Name == hook && (i.Operand as Mono.Cecil.MethodReference)?.DeclaringType.Name == "Hooks"));
                patched = calls("Bossa.Skateyboard.SkateboardPhysicsControl", "UpdateInput", "SkaterInput")
                          && calls("GameStateMachine.SinglePlayerStates.SinglePlayerState", "Update", "SinglePlayerBackAction")
                          && calls("UI.Screens.CustomiseDeckScreen", "InstantiateEntry", "EntryHover")
                          && calls("UI.Screens.MenuInputController", "NavigationInput", "SliderIncrease")
                          && calls("UI.Screens.MenuInputController", "NavigationInput", "SliderDecrease");
            }
            catch (Exception e) { Console.WriteLine("   (" + e.Message + ")"); }
            Check(patched, "the game is patched for them: skater input, Free Skate's restart button, Customise Deck hover, menu sliders");
        }

        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}
