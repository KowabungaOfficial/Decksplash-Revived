using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Patcher
{
    static ModuleDefinition M, Mod;
    static TypeDefinition HooksT, BackendT, BotCamsT, GuardT;
    static readonly Dictionary<string, MethodDefinition> Guards = new Dictionary<string, MethodDefinition>();
    static int Count;

    static int Main(string[] args)
    {
        string inDir = args[0], modDll = args[1], outPath = args[2];
        var res = new DefaultAssemblyResolver();
        res.AddSearchDirectory(inDir);
        var rp = new ReaderParameters { AssemblyResolver = res, ReadingMode = ReadingMode.Immediate };
        var asm = AssemblyDefinition.ReadAssembly(Path.Combine(inDir, "Assembly-CSharp.dll"), rp);
        M = asm.MainModule;
        Mod = AssemblyDefinition.ReadAssembly(modDll, rp).MainModule;
        HooksT = Mod.GetType("DeckSplashRevival.Hooks");
        BackendT = Mod.GetType("DeckSplashRevival.LocalBackend");
        BotCamsT = Mod.GetType("DeckSplashRevival.BotCams");
        try { Apply(); }
        catch (Exception e) { Console.WriteLine("PATCH FAILED: " + e); return 1; }
        if (M.AssemblyReferences.Any(r => r.Name == "Assembly-CSharp")) { Console.WriteLine("PATCH FAILED: self reference"); return 1; }
        asm.Write(outPath);
        Console.WriteLine("Total patch points: " + Count);
        return 0;
    }

    static void Ok(string what) { Count++; Console.WriteLine("  ok  " + what); }

    // ---------------- lookups ----------------
    static TypeDefinition T(string name) { var t = M.GetType(name); if (t == null) throw new Exception("type not found: " + name); return t; }
    static MethodDefinition Meth(string type, string name, int pc)
    {
        var ms = T(type).Methods.Where(m => m.Name == name && m.Parameters.Count == pc).ToList();
        if (ms.Count != 1) throw new Exception($"{type}::{name}/{pc} matched {ms.Count}");
        return ms[0];
    }
    static MethodDefinition[] Meths(string type, string name, int pc) { var ms = T(type).Methods.Where(m => m.Name == name && m.Parameters.Count == pc).ToArray(); if (ms.Length == 0) throw new Exception("none: " + type + "::" + name); return ms; }
    static MethodDefinition MethWhere(string type, Func<MethodDefinition, bool> f)
    {
        var ms = T(type).Methods.Where(f).ToList();
        if (ms.Count != 1) throw new Exception($"{type} predicate matched {ms.Count}");
        return ms[0];
    }
    static MethodReference Imp(TypeDefinition t, string name)
    {
        var ms = t.Methods.Where(m => m.Name == name).ToList();
        if (ms.Count != 1) throw new Exception($"hook {t.Name}::{name} matched {ms.Count}");
        return M.ImportReference(ms[0]);
    }
    static MethodReference H(string n) => Imp(HooksT, n);
    static MethodReference B(string n) => Imp(BackendT, n);
    static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t) { yield return t; foreach (var n in t.NestedTypes) foreach (var x in AllTypes(n)) yield return x; }
    static bool IsObj(TypeReference t) => t.FullName == "System.Object";
    static bool NeedsBox(TypeReference t) => t.IsValueType || t.IsGenericParameter;

    // ---------------- IL helpers ----------------
    static void LoadArgs(ILProcessor il, List<Instruction> list, MethodDefinition target, MethodReference hook, int hookOffset)
    {
        int hp = hookOffset;
        if (target.HasThis) { list.Add(il.Create(OpCodes.Ldarg_0)); hp++; }
        foreach (var p in target.Parameters)
        {
            if (hp >= hook.Parameters.Count) throw new Exception("hook " + hook.Name + " has too few parameters for " + target.FullName);
            list.Add(il.Create(OpCodes.Ldarg, p));
            if (IsObj(hook.Parameters[hp].ParameterType) && NeedsBox(p.ParameterType)) list.Add(il.Create(OpCodes.Box, p.ParameterType));
            hp++;
        }
        if (hp != hook.Parameters.Count) throw new Exception("hook " + hook.Name + " parameter count mismatch for " + target.FullName);
    }

    static void Convert(ILProcessor il, List<Instruction> list, TypeReference from, TypeReference to)
    {
        bool fromVoid = from.FullName == "System.Void", toVoid = to.FullName == "System.Void";
        if (toVoid) { if (!fromVoid) list.Add(il.Create(OpCodes.Pop)); return; }
        if (fromVoid) throw new Exception("hook returns void but target needs " + to.FullName);
        if (from.FullName == to.FullName) return;
        if (IsObj(from))
        {
            if (NeedsBox(to)) list.Add(il.Create(OpCodes.Unbox_Any, to));
            else if (!IsObj(to)) list.Add(il.Create(OpCodes.Castclass, to));
            return;
        }
        throw new Exception("cannot convert " + from.FullName + " -> " + to.FullName);
    }

    static void Retarget(MethodBody body, Instruction oldI, Instruction newI, HashSet<Instruction> skip)
    {
        foreach (var ins in body.Instructions)
        {
            if (skip.Contains(ins)) continue;
            if (ins.Operand == oldI) ins.Operand = newI;
            else if (ins.Operand is Instruction[] arr) for (int k = 0; k < arr.Length; k++) if (arr[k] == oldI) arr[k] = newI;
        }
        foreach (var eh in body.ExceptionHandlers)
        {
            if (eh.TryEnd == oldI) eh.TryEnd = newI;
            if (eh.HandlerEnd == oldI) eh.HandlerEnd = newI;
        }
    }

    static void Replace(MethodDefinition target, MethodReference hook)
    {
        var body = target.Body;
        body.Instructions.Clear(); body.ExceptionHandlers.Clear(); body.Variables.Clear(); body.InitLocals = false;
        var il = body.GetILProcessor();
        var list = new List<Instruction>();
        LoadArgs(il, list, target, hook, 0);
        list.Add(il.Create(OpCodes.Call, hook));
        Convert(il, list, hook.ReturnType, target.ReturnType);
        list.Add(il.Create(OpCodes.Ret));
        foreach (var i in list) il.Append(i);
        body.OptimizeMacros();
        Ok("replace  " + target.FullName);
    }

    static void Empty(IEnumerable<MethodDefinition> targets)
    {
        foreach (var target in targets)
        {
            if (target.ReturnType.FullName != "System.Void") throw new Exception("Empty() needs void: " + target.FullName);
            var body = target.Body;
            body.Instructions.Clear(); body.ExceptionHandlers.Clear(); body.Variables.Clear();
            body.GetILProcessor().Append(Instruction.Create(OpCodes.Ret));
            Ok("disable  " + target.FullName);
        }
    }

    static void Prefix(MethodDefinition target, MethodReference hook)
    {
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        var first = body.Instructions[0];
        var list = new List<Instruction>();
        LoadArgs(il, list, target, hook, 0);
        list.Add(il.Create(OpCodes.Call, hook));
        if (hook.ReturnType.FullName != "System.Void") list.Add(il.Create(OpCodes.Pop));
        foreach (var i in list) il.InsertBefore(first, i);
        body.OptimizeMacros();
        Ok("prefix   " + target.FullName);
    }

    /// <summary>Calls the hook first; if it returns true the original method is skipped (void methods only).</summary>
    static void PrefixSkip(MethodDefinition target, MethodReference hook)
    {
        if (target.ReturnType.FullName != "System.Void") throw new Exception("PrefixSkip needs void: " + target.FullName);
        if (hook.ReturnType.FullName != "System.Boolean") throw new Exception("PrefixSkip hook must return bool: " + hook.Name);
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        var first = body.Instructions[0];
        var list = new List<Instruction>();
        LoadArgs(il, list, target, hook, 0);
        list.Add(il.Create(OpCodes.Call, hook));
        list.Add(il.Create(OpCodes.Brfalse, first));
        list.Add(il.Create(OpCodes.Ret));
        foreach (var i in list) il.InsertBefore(first, i);
        body.OptimizeMacros();
        Ok("prefix?  " + target.FullName);
    }

    static void Postfix(MethodDefinition target, MethodReference hook)
    {
        if (target.ReturnType.FullName != "System.Void") throw new Exception("Postfix needs void: " + target.FullName);
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        foreach (var ret in body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            var list = new List<Instruction>();
            LoadArgs(il, list, target, hook, 0);
            list.Add(il.Create(OpCodes.Call, hook));
            if (hook.ReturnType.FullName != "System.Void") list.Add(il.Create(OpCodes.Pop));
            foreach (var i in list) il.InsertBefore(ret, i);
            Retarget(body, ret, list[0], new HashSet<Instruction>(list));
        }
        body.OptimizeMacros();
        Ok("postfix  " + target.FullName);
    }

    static void WrapReturn(MethodDefinition target, MethodReference hook)
    {
        var rt = target.ReturnType;
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        foreach (var ret in body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            var list = new List<Instruction>();
            if (NeedsBox(rt)) list.Add(il.Create(OpCodes.Box, rt));
            LoadArgs(il, list, target, hook, 1);
            list.Add(il.Create(OpCodes.Call, hook));
            Convert(il, list, hook.ReturnType, rt);
            foreach (var i in list) il.InsertBefore(ret, i);
            Retarget(body, ret, list[0], new HashSet<Instruction>(list));
        }
        body.OptimizeMacros();
        Ok("wrap     " + target.FullName);
    }

    static void RedirectCalls(MethodDefinition target, Func<MethodReference, bool> pred, MethodReference hook)
    {
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        int n = 0;
        foreach (var ins in body.Instructions.ToList())
        {
            if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) && ins.Operand is MethodReference mr && pred(mr))
            {
                var originalReturn = ResolveGeneric(mr.ReturnType, mr);
                ins.OpCode = OpCodes.Call; ins.Operand = hook;
                if (originalReturn.FullName != hook.ReturnType.FullName)
                {
                    var tmp = new List<Instruction>();
                    Convert(il, tmp, hook.ReturnType, originalReturn);
                    var after = ins;
                    foreach (var t in tmp) { il.InsertAfter(after, t); after = t; }
                }
                n++;
            }
        }
        if (n == 0) throw new Exception("no call sites in " + target.FullName);
        body.OptimizeMacros();
        Ok($"redirect {target.FullName} ({n} call)");
    }

    /// <summary>The return type of a call site with the generic method arguments filled in (Load&lt;T&gt; returning IPromise&lt;T&gt;).</summary>
    static TypeReference ResolveGeneric(TypeReference t, MethodReference site)
    {
        var gim = site as GenericInstanceMethod;
        if (gim == null) return t;
        if (t is GenericParameter gp && gp.Type == GenericParameterType.Method) return gim.GenericArguments[gp.Position];
        if (t is GenericInstanceType git)
        {
            var n = new GenericInstanceType(git.ElementType);
            foreach (var a in git.GenericArguments) n.GenericArguments.Add(ResolveGeneric(a, site));
            return n;
        }
        return t;
    }

    static void ReplaceString(MethodDefinition target, string literal, MethodReference hook)
    {
        var body = target.Body;
        int n = 0;
        foreach (var ins in body.Instructions)
            if (ins.OpCode == OpCodes.Ldstr && (string)ins.Operand == literal) { ins.OpCode = OpCodes.Call; ins.Operand = hook; n++; }
        if (n == 0) throw new Exception("literal '" + literal + "' not found in " + target.FullName);
        Ok($"string   {target.FullName} \"{literal}\" ({n})");
    }

    // ---------------- specific patches ----------------
    static void PatchCloudScript()
    {
        var hook = B("CloudScript");
        foreach (var m in T("Setup.PlayfabCloudScript").Methods.Where(x => x.Name == "Execute"))
        {
            var body = m.Body;
            body.Instructions.Clear(); body.Variables.Clear(); body.ExceptionHandlers.Clear();
            var il = body.GetILProcessor();
            il.Append(il.Create(OpCodes.Ldarg_0));
            il.Append(m.Parameters.Count >= 2 ? il.Create(OpCodes.Ldarg_1) : il.Create(OpCodes.Ldnull));
            il.Append(il.Create(OpCodes.Ldtoken, m.GenericParameters[0]));
            il.Append(il.Create(OpCodes.Call, hook));
            il.Append(il.Create(OpCodes.Castclass, m.ReturnType));
            il.Append(il.Create(OpCodes.Ret));
            Ok("replace  " + m.FullName);
        }
    }

    static void PatchMakeApiCall()
    {
        var m = MethWhere("PlayFab.Internal.PlayFabHttp", x => x.Name == "MakeApiCall" && x.HasGenericParameters);
        var errParam = m.Parameters.First(p => p.Name == "errorCallback");
        var body = m.Body;
        body.Instructions.Clear(); body.Variables.Clear(); body.ExceptionHandlers.Clear();
        var il = body.GetILProcessor();
        il.Append(il.Create(OpCodes.Ldarg, m.Parameters[0]));
        il.Append(il.Create(OpCodes.Ldarg, errParam));
        il.Append(il.Create(OpCodes.Call, H("PlayFabCallFailed")));
        il.Append(il.Create(OpCodes.Ret));
        body.OptimizeMacros();
        Ok("replace  " + m.FullName);
    }

    static void PatchExpectedPlayers()
    {
        var m = Meth("GameStateMachine.PrepareForGameState", "OnEnterState", 0);
        var body = m.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        var sel = body.Instructions.First(i => i.OpCode == OpCodes.Call && i.Operand is GenericInstanceMethod g && g.Name == "Select" && g.GenericArguments.Count == 2 && g.GenericArguments[1].Name == "ExpectedPlayer");
        var st = sel.Next;
        if (st.OpCode != OpCodes.Stloc) throw new Exception("expected stloc after Select, got " + st.OpCode);
        var v = (VariableDefinition)st.Operand;
        var list = new[] { il.Create(OpCodes.Ldloc, v), il.Create(OpCodes.Call, H("AugmentExpectedPlayers")), il.Create(OpCodes.Castclass, v.VariableType), il.Create(OpCodes.Stloc, v) };
        var after = st;
        foreach (var i in list) { il.InsertAfter(after, i); after = i; }
        body.OptimizeMacros();
        Ok("augment  " + m.FullName);
    }

    static void PatchScreenCtor(string typeName)
    {
        var t = T(typeName);
        var ctor = t.Methods.Single(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count >= 2 && m.Parameters[1].ParameterType.FullName.Contains("IGrouping"));
        var body = ctor.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        var baseCall = body.Instructions.First(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference mr && mr.Name == ".ctor");
        var groups = ctor.Parameters[1];
        var list = new[] { il.Create(OpCodes.Ldarg, groups), il.Create(OpCodes.Ldarg, ctor.Parameters[0]), il.Create(OpCodes.Call, H("LimitTeams")), il.Create(OpCodes.Castclass, groups.ParameterType), il.Create(OpCodes.Starg, groups) };
        var after = baseCall;
        foreach (var i in list) { il.InsertAfter(after, i); after = i; }
        body.OptimizeMacros();
        Ok("limit    " + ctor.FullName);
    }

    static void IsLocalRedirects()
    {
        var hook = H("IsLocalOrBot");
        Func<MethodReference, bool> isLocal = mr => mr.Name == "get_IsLocal" && mr.DeclaringType.FullName == "Bossa.Skateyboard.PlayerState";
        int n = 0;
        foreach (var t in AllTypes(T("Bossa.Skateyboard.Shockwave")))
            foreach (var m in t.Methods.Where(x => x.HasBody && x.Name.Contains("ShockwaveNearbyPlayers")))
                if (m.Body.Instructions.Any(i => i.Operand is MethodReference mr && isLocal(mr))) { RedirectCalls(m, isLocal, hook); n++; }
        foreach (var tn in new[] { "NetDisruptorWaveLogic", "NetBuffWaveLogic" })
            foreach (var t in AllTypes(T(tn)))
                foreach (var m in t.Methods.Where(x => x.HasBody))
                    if (m.Body.Instructions.Any(i => i.Operand is MethodReference mr && isLocal(mr))) { RedirectCalls(m, isLocal, hook); n++; }
        if (n == 0) throw new Exception("no IsLocal sites found");
    }

    // Every camera call made by skater code goes through a guard: bots get a stand-in camera and the calls do nothing.
    static void CameraGuards()
    {
        GuardT = new TypeDefinition("DeckSplashRevival", "CameraGuards", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, M.TypeSystem.Object);
        M.Types.Add(GuardT);
        var isDummy = Imp(BotCamsT, "Skip");
        var camFor = Imp(BotCamsT, "GameCameraFor");
        int sites = 0;
        foreach (var root in new[] { "Bossa.Skateyboard.SkateboardPhysicsControl", "Bossa.Skateyboard.BoardRotation", "Bossa.Skateyboard.GrindController", "Bossa.Skateyboard.PlayerScoreTracker" })
            foreach (var t in AllTypes(T(root)))
                foreach (var m in t.Methods.Where(x => x.HasBody))
                {
                    bool touched = false;
                    foreach (var ins in m.Body.Instructions)
                    {
                        if ((ins.OpCode != OpCodes.Call && ins.OpCode != OpCodes.Callvirt) || !(ins.Operand is MethodReference mr)) continue;
                        string dt = mr.DeclaringType.FullName;
                        if (!mr.HasThis || mr is GenericInstanceMethod || (dt != "Bossa.Skateyboard.PlayerCameraController" && dt != "Bossa.Skateyboard.CameraController")) continue;
                        ins.Operand = Guard(mr, ins.OpCode, isDummy, camFor);
                        ins.OpCode = OpCodes.Call;
                        sites++; touched = true;
                    }
                    if (touched) m.Body.OptimizeMacros();
                }
        Count++;
        Console.WriteLine($"  ok  camera guards: {sites} call sites, {Guards.Count} guard methods");
        if (sites == 0) throw new Exception("no camera call sites");
    }

    static MethodDefinition Guard(MethodReference target, OpCode opcode, MethodReference isDummy, MethodReference camFor)
    {
        string key = opcode.Name + " " + target.FullName;
        if (Guards.TryGetValue(key, out var g)) return g;
        var ret = target.ReturnType;
        g = new MethodDefinition("G" + Guards.Count + "_" + target.Name.Replace(".", "_"), MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ret);
        g.Parameters.Add(new ParameterDefinition("self", ParameterAttributes.None, target.DeclaringType));
        foreach (var p in target.Parameters) g.Parameters.Add(new ParameterDefinition(p.Name, ParameterAttributes.None, p.ParameterType));
        var il = g.Body.GetILProcessor();
        var real = il.Create(OpCodes.Ldarg_0);
        il.Append(il.Create(OpCodes.Ldarg_0));
        il.Append(il.Create(OpCodes.Call, isDummy));
        il.Append(il.Create(OpCodes.Brfalse, real));
        if (target.Name == "get_GameCamera")
        {
            il.Append(il.Create(OpCodes.Ldarg_0));
            il.Append(il.Create(OpCodes.Call, camFor));
            il.Append(il.Create(OpCodes.Castclass, ret));
        }
        else if (ret.FullName == "System.Void") { }
        else if (ret.IsValueType)
        {
            var v = new VariableDefinition(ret);
            g.Body.Variables.Add(v); g.Body.InitLocals = true;
            il.Append(il.Create(OpCodes.Ldloca, v));
            il.Append(il.Create(OpCodes.Initobj, ret));
            il.Append(il.Create(OpCodes.Ldloc, v));
        }
        else il.Append(il.Create(OpCodes.Ldnull));
        il.Append(il.Create(OpCodes.Ret));
        il.Append(real);
        for (int i = 1; i < g.Parameters.Count; i++) il.Append(il.Create(OpCodes.Ldarg, g.Parameters[i]));
        il.Append(il.Create(opcode, target));
        il.Append(il.Create(OpCodes.Ret));
        g.Body.OptimizeMacros();
        GuardT.Methods.Add(g);
        Guards[key] = g;
        return g;
    }

    static void StaticCallAtStart(MethodDefinition target, MethodReference hook)
    {
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        il.InsertBefore(body.Instructions[0], il.Create(OpCodes.Call, hook));
        body.OptimizeMacros();
        Ok("call-at-start " + target.FullName);
    }

    static void ArgRewrite(MethodDefinition target, int paramIndex, MethodReference hook)
    {
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        var first = body.Instructions[0];
        var p = target.Parameters[paramIndex];
        var list = new List<Instruction>();
        if (target.HasThis) list.Add(il.Create(OpCodes.Ldarg_0));
        list.Add(il.Create(OpCodes.Ldarg, p));
        if (NeedsBox(p.ParameterType)) list.Add(il.Create(OpCodes.Box, p.ParameterType));
        list.Add(il.Create(OpCodes.Call, hook));
        Convert(il, list, hook.ReturnType, p.ParameterType);
        list.Add(il.Create(OpCodes.Starg, p));
        foreach (var i in list) il.InsertBefore(first, i);
        body.OptimizeMacros();
        Ok("arg      " + target.FullName + " (" + p.Name + ")");
    }

    static bool IsSetResolution(MethodReference m) =>
        m.Name == "SetResolution" && m.DeclaringType.FullName == "UnityEngine.Screen" && m.Parameters.Count == 4;

    static void Apply()
    {
        Console.WriteLine("== startup / anti-cheat / services");
        Prefix(Meth("GameStateMachine.Bootstrap", "Update", 0), H("Tick"));
        Postfix(Meth("GameStateMachine.StartupState", "OnLoadBuildConfig", 1), H("AfterLoadBuildConfig"));
        WrapReturn(Meth("Utils.BuildConfigUtils", "GetBuildConfig", 0), H("FixBuildConfig"));
        Replace(Meth("GameStateMachine.ConnectToNeededServersState", "get_AssetsToLoad", 0), H("Boot_AssetsToLoad"));
        Replace(Meth("GameStateMachine.ConnectToNeededServersState", "OnEnterState", 0), H("Boot_OnEnterState"));
        Replace(Meth("Networking.ClientVersionExtensions", "ValidateClientVersion", 1), H("ResolvedObjectPromise"));
        Replace(Meth("Networking.ClientVersionExtensions", "ClientVersionCheck", 1), H("ResolvedObjectPromise"));
        string api = "Playfab.Api.PlayfabClientApiCall";
        Replace(Meth(api, "GetCatalogItems", 1), B("GetCatalogItems"));
        Replace(Meth(api, "GetInventory", 0), B("GetInventory"));
        Replace(Meth(api, "UnlockLootBox", 2), B("UnlockLootBox"));
        Replace(Meth(api, "Login", 0), B("Login"));
        Replace(Meth(api, "GetBreakdown", 4), B("GetBreakdown"));
        Replace(Meth(api, "GetExperienceTables", 0), B("GetExperienceTables"));
        Replace(Meth(api, "CheckMailingListSubscriptionStatus", 1), B("CheckMailingList"));
        Replace(Meth(api, "CheckIfEmailRewardClaimed", 0), B("CheckEmailReward"));
        foreach (var n in new[] { "GrantBreadBoard", "GrantSurgeonBoard", "GrantAlphaBoard" }) Replace(Meth(api, n, 0), B("GrantBoard"));
        PatchCloudScript();
        Replace(Meth("Data.Stats.PlayfabStatsPromises", "GetCareerStats", 0), B("GetCareerStats"));
        Replace(Meth("Data.Stats.PlayfabStatsPromises", "Save", 1), B("SaveCareerStats"));
        Replace(Meth("PlayFab.Internal.PlayFabHttp", "IsClientLoggedIn", 0), H("True"));
        PatchMakeApiCall();
        Empty(Meths("Analytics.AnalyticsExtensions", "SendAnalyticsEvent", 1));
        Empty(new[] { Meth("Analytics.AnalyticsExtensions", "SendError", 2) });
        string neh = "GameStateMachine.NetworkExceptionHelpers";
        WrapReturn(Meth(neh, "ExceptionMessageTitle", 1), H("ErrorTitle"));
        WrapReturn(Meth(neh, "ExceptionAsUserFacingError", 1), H("ErrorText"));
        WrapReturn(Meth(neh, "ExceptionAsError", 1), H("ErrorText"));
        ReplaceString(Meth("GameStateMachine.UnrecoverableErrorState", "OnEnterState", 0), "Retry", H("RetryLabel"));

        Console.WriteLine("== menus");
        Postfix(Meth("GameStateMachine.MainMenuContainerState", "OnEnterState", 0), H("OnMainMenuContainerEnter"));
        Postfix(Meth("GameStateMachine.MainMenuState", "OnEnterState", 0), H("OnMainMenuEnter"));
        Prefix(Meth("GameStateMachine.MainMenuState", "OnExitState", 0), H("OnMainMenuExit"));
        RedirectCalls(Meth("UI.Screens.MainMenuScreen", "Show", 1), mr => mr.Name == "SetButtonTexts", H("SetMainButtons"));

        Console.WriteLine("== matchmaking / offline / online");
        Replace(Meth("MatchMakingStateMachine.PartyHostWaitForStartState", "MatchMakingStarted", 0), H("MatchMakingStarted"));
        string gh = "MatchMakingStateMachine.GameHostWaitForPlayersReady";
        Replace(Meth(gh, "Update", 1), H("GameHostUpdate"));
        Postfix(Meth(gh, "OnEnterState", 0), H("GameHostEnter"));
        Postfix(Meth(gh, "OnExitState", 0), H("GameHostExit"));
        RedirectCalls(MethWhere("Networking.Setup.PunCreateRoom", m => m.Name == "CreateRoom" && m.IsStatic && m.Parameters.Count == 5),
            mr => mr.Name == "CreateRoom" && mr.DeclaringType.Name == "PhotonNetwork" && mr.Parameters.Count == 3, H("CreateRoom"));
        Replace(Meth("Bossa.Skateyboard.Networking.Playlist", "get_MaxPlayers", 0), H("MatchSize"));
        Prefix(Meth("NetworkingPeer", "OpRaiseEvent", 4), H("OnRaiseEvent"));

        Console.WriteLine("== bots / 12 players");
        WrapReturn(MethWhere("PhotonPlayer", m => m.Name == "Find" && m.IsStatic && m.Parameters.Count == 1), H("FindPlayerFallback"));
        Replace(Meth("Networking.Setup.PhotonRoomCustomPropertiesExtensions", "GetTeamIdFor", 1), H("GetTeamIdFor"));
        PatchExpectedPlayers();
        Console.WriteLine("== 1.9.17 split-screen");
        Replace(Meth("UI.Player.HUD", "<Ready>m__2", 1), H("HudIsMine"));                       // a HUD copy readied for a split-screen player
        Postfix(Meth("GameStateMachine.PrepareForGameState", "OnEnterState", 0), H("SplitAfterPrepare"));   // their camera rigs and HUDs
        Postfix(Meth("GameStateMachine.InGameState", "OnEnterState", 0), H("SplitInGameEnter"));
        Postfix(Meth("GameStateMachine.Multiplayer.CountdownState", "OnEnterState", 0), H("SplitCountdown"));
        Postfix(Meth("GameStateMachine.Multiplayer.PlayingState", "ShowPauseScreen", 0), H("SplitPaused"));
        Postfix(Meth("GameStateMachine.Multiplayer.PlayingState", "<HidePauseScreen>m__3", 0), H("SplitResumed"));
        Postfix(Meth("GameStateMachine.WaitForClientsToConnectToMasterState", "OnEnterState", 0), H("SpawnBotAvatars"));
        var setup = Meth("Game.Multiplayer.Player.PlayerDefinition", "SetupForPlay", 1);
        Prefix(setup, H("BeforeSetupForPlay"));
        Postfix(setup, H("AfterSetupForPlay"));
        Postfix(Meth("GameStateMachine.Multiplayer.PlayingState", "OnEnterState", 0), H("OnPlayingEnter"));
        PrefixSkip(Meth("GameStateMachine.InGameState", "OnExitState", 0), H("InGameExitSafe"));   // 1.9.5: calls OnInGameExit, then the game's steps safely
        Replace(Meth("Game.Multiplayer.Spawn.PlayerRespawner", "BuildRespawn", 0), H("BuildRespawn"));
        CameraGuards();
        IsLocalRedirects();
        foreach (var s in new[] { "PreMatchScreen", "GameStatsScreen", "VictoryScreen", "DefeatScreen" }) PatchScreenCtor("UI.Screens.Multiplayer." + s);
        Console.WriteLine("== 1.9.19 pause from any controller's Start / Menu / Options button");
        Postfix(MethWhere("MainMenuInputBindings", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0), H("MenuButtons"));
        Console.WriteLine("== 1.9.18 profile pictures and name tags");
        foreach (var s in new[] { "PreMatchScreen", "GameStatsScreen", "VictoryScreen", "DefeatScreen" })   // after the game filled the names
            Postfix(MethWhere("UI.Screens.Multiplayer." + s, m => m.IsConstructor && !m.IsStatic && m.Parameters.Count >= 2 && m.Parameters[1].ParameterType.FullName.Contains("IGrouping")),
                    H(s == "PreMatchScreen" ? "PreMatchPictures" : s == "GameStatsScreen" ? "StatsPictures" : s == "VictoryScreen" ? "VictoryPictures" : "DefeatPictures"));
        Postfix(Meth("UI.Player.PlayerIndicatorHUDWidget", "UpdatePlayerIndicatorEntry", 4), H("TagPicture"));      // a picture beside each name tag
        Postfix(Meth("UI.Player.PlayerIndicatorHUDWidget", "Ready", 6), H("TagWidgetReady"));                    // whose HUD the tags are on
        var tags = Meth("UI.Player.PlayerIndicatorHUDWidget", "UpdatePlayerIndicators", 0);
        RedirectCalls(tags, mr => mr.Name == "get_isMine" && mr.DeclaringType.FullName == "PhotonView", H("TagIsOwn"));   // hide only your own tag
        Prefix(tags, H("BeginTags"));
        Console.WriteLine("== 1.1 additions");
        Replace(Meth("GameStateMachine.EndState", "get_AssetsToLoad", 0), H("Boot_AssetsToLoad"));
        Replace(Meth("GameStateMachine.EndState", "OnEnterState", 0), H("QuitNow"));
        Replace(Meth("GameStateMachine.EndState", "Update", 1), H("NoUpdate"));
        Postfix(MethWhere("UI.Screens.OptionsScreen", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 2), H("OptionsCreated"));
        Replace(Meth("UI.Screens.OptionsScreenData", "PopulateResolutionDropdown", 1), H("PopulateResolutions"));
        Replace(Meth("UI.Screens.OptionsScreenData", "SetDropDownToCurrentlySelectedResolution", 2), H("SelectSavedResolution"));
        Replace(Meth("UI.Screens.OptionsScreen", "ApplyResolution", 0), H("ApplyResolution"));
        Postfix(Meth("Data.Settings.Video.VideoSettingsLoader", "ApplyPostProcessingSettings", 0), H("AfterPostProcessing"));
        Postfix(Meth("Data.Settings.Video.VideoSettingsLoader", "ApplySettings", 0), H("AfterApplyVideoSettings"));
        StaticCallAtStart(MethWhere("InControl.UnityInputDeviceManager", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0), H("RegisterControllerProfiles"));
        StaticCallAtStart(MethWhere("InControl.NativeInputDeviceManager", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0), H("RegisterControllerProfiles"));
        ArgRewrite(Meth("GameStateMachine.FreeLootBoxesScreen", "ShowPanel", 1), 0, H("MapFreeLootPanel"));
        Replace(Meth("GameStateMachine.OpenLootBoxState", "OnSubmitEmail", 1), H("FreeLootSubmitEmail"));
        Replace(Meth("GameStateMachine.FreeLootBoxesScreen", "Update", 1), H("NoUpdate"));
        Console.WriteLine("== 1.3 additions");
        const string lib = "Bossa.Skateyboard.MapLibrary";
        Prefix(Meth(lib, "GetMapInfo", 1), H("EnsureMapsName"));
        Prefix(Meth(lib, "GetMapsInfos", 0), H("EnsureMaps"));
        Prefix(Meth(lib, "MapNameFromSceneName", 1), H("EnsureMapsName"));
        StaticCallAtStart(Meth("GameStateMachine.PrepareForGameState", "<OnEntering>m__18", 1), H("AfterMapLoaded"));
        Postfix(Meth("GameStateMachine.Multiplayer.CountdownState", "OnEnterState", 0), H("OnCountdownEnter"));
        Console.WriteLine("== 1.3.1 additions");
        Prefix(Meth("GameStateMachine.SinglePlayerStates.SinglePlayerSelectState", "OnEnterState", 0), H("OnFreeSkateMenu"));
        WrapReturn(Meth("GameStateMachine.SinglePlayerStates.TransientData", "<get_OnEntering>m__3", 1), H("FreeSkateSceneLoaded"));
        Console.WriteLine("== 1.4 additions");
        // one Play button that asks Online or Offline
        Replace(Meth("GameStateMachine.MainMenuState", "OnPlayOnline", 0), H("PlayPressed"));
        ReplaceString(Meth("GameStateMachine.MainMenuState", "Update", 1), "Play Online", H("PlayLabel"));
        ReplaceString(Meth("GameStateMachine.MainMenuState", "Update", 1), "Cancel MatchMaking", H("BusyLabel"));
        // Skip Title Screen
        Prefix(Meth("GameStateMachine.TitleState", "Update", 1), H("TitleUpdate"));
        // loot boxes: wording, two items per box
        Postfix(Meth("GameStateMachine.OpenLootBoxState", "OnEnterState", 0), H("OnLootScreenEnter"));
        Postfix(Meth("GameStateMachine.OpenLootBoxState", "SetBoxContent", 2), H("AfterSetBoxContent"));
        ReplaceString(Meth("GameStateMachine.OpenLootBoxState", "<OnFreeLootBoxClicked>m__6", 1), "Email reward already claimed!", H("FreeLootAlreadyClaimedText"));
        // your music: starts with matches / Free Skate / challenges, stops for results and menus
        Postfix(Meth("GameStateMachine.SinglePlayerStates.SinglePlayerState", "OnEnterState", 0), H("OnSinglePlayerEnter"));
        Prefix(Meth("Audio.Music.Player", "PlayVictoryMusic", 0), H("OnMatchMusicEnd"));
        Prefix(Meth("Audio.Music.Player", "PlayDefeatMusic", 0), H("OnMatchMusicEnd"));
        Prefix(Meth("Audio.Music.Player", "PlayMenuMusic", 0), H("OnMenuMusic"));
        // keyboard keys for the menu actions that only had controller buttons (matching the keyboard button prompts)
        Postfix(MethWhere("MainMenuInputBindings", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0), H("MenuBindings"));
        Console.WriteLine("== 1.5 additions");
        // Window Mode (Fullscreen / Borderless Window / Windowed): every resolution change goes through Display
        RedirectCalls(Meth("Data.Settings.Video.VideoSettingsLoader", "ApplySettings", 0), IsSetResolution, H("DisplaySetResolution"));
        RedirectCalls(Meth("Data.Settings.Video.VideoSettingsLoader", "ApplyResolution", 2), IsSetResolution, H("DisplaySetResolution"));
        // options page: one APPLY button; leaving the page drops what was not applied; DEFAULTS covers this mod's settings too
        Prefix(Meth("UI.Screens.OptionsScreen", "Hide", 1), H("OptionsHidden"));
        Postfix(Meth("UI.Screens.OptionsScreen", "RestoreDefaults", 0), H("OptionsDefaults"));
        // 1.9.13: tabs in the order General, Video, Audio, Controls, Credits, Help (LB / RB follow it); Help is the mod's
        Replace(Meth("UI.Screens.OptionsScreen", "NextTab", 0), H("OptionsNextTab"));
        Replace(Meth("UI.Screens.OptionsScreen", "PreviousTab", 0), H("OptionsPreviousTab"));
        WrapReturn(Meth("UI.Screens.OptionsScreen", "SetTab", 0), H("OptionsSetTab"));
        // 1.9.14: new video settings (and DEFAULTS on the Video tab) start with TAA, as the game looked
        Postfix(Meth("Data.Settings.Video.VideoSettings", "MakeDefault", 0), H("VideoDefaults"));
        // smoother motion: the camera moves once per drawn frame instead of in the 50 Hz physics steps
        RedirectCalls(Meth("Bossa.Skateyboard.PlayerCameraController", "FixedUpdate", 0), m => m.Name == "UpdateTransformAndFov", H("CameraFixedStep"));
        RedirectCalls(Meth("Bossa.Skateyboard.PlayerCameraController", "LateUpdate", 0), m => m.Name == "UpdateTransformAndFov", H("CameraFrameStep"));
        // Field of View (Options > General)
        ArgRewrite(Meth("Game.Multiplayer.Camera.GameCamera", "SetFov", 1), 0, H("AdjustFov"));
        ArgRewrite(Meth("Game.Multiplayer.Camera.UICamera", "SetFov", 1), 0, H("AdjustFov"));
        // Skip Title Screen: no controller picture while the game starts
        WrapReturn(Meth("GameStateMachine.StartupState", "get_Screen", 0), H("StartupScreenType"));
        WrapReturn(Meth("GameStateMachine.ConnectToNeededServersState", "get_Screen", 0), H("StartupScreenType"));
        Console.WriteLine("== 1.6 additions");
        // music player on the right of the pause menu
        Prefix(Meth("UI.Screens.PauseScreen", "Show", 1), H("PauseShow"));

        Console.WriteLine("== 1.7: player-hosted online matches, vote to kick");
        // the host's server hands back its own local address for the "game server" step: keep the address we reached it on
        ArgRewrite(Meth("NetworkingPeer", "set_GameServerAddress", 1), 0, H("GameServerAddress"));
        PrefixSkip(Meth("NetworkingPeer", "OnOperationResponse", 1), H("OnOpResponse"));
        Prefix(Meth("NetworkingPeer", "OnEvent", 1), H("OnPhotonEvent"));
        RedirectCalls(MethWhere("UI.Screens.PauseScreen", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 5), mr => mr.Name == "SetButtonTexts", H("PauseButtons"));
        // 1.9.20: Free Skate's pause menu (Resume, Play Online, Options, Exit) gets Customise Deck too
        RedirectCalls(MethWhere("UI.Screens.PauseScreen", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 6), mr => mr.Name == "SetButtonTexts", H("PauseButtons"));
        // 1.9.20: the pause menu going away closes Customise Deck if it is open over it
        Prefix(Meth("UI.Screens.PauseScreen", "Hide", 1), H("PauseHide"));
        // 1.9.24: MSAA is gone, and with it its ambient occlusion patches (1.9.20 - 1.9.23): the game's ambient occlusion and
        // post-processing run as made again
        // 1.9.21: the board in Customise Deck can be turned (main menu and pause menu)
        Postfix(MethWhere("UI.Screens.CustomiseDeckScreen", m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 7), H("DeckScreenMade"));
        // 1.9.21: Free Skate's maps as a grid of pictures
        var fsSelect = "GameStateMachine.SinglePlayerStates.SinglePlayerSelectState";
        Postfix(Meth(fsSelect, "OnEnterState", 0), H("FreeSkateGridBuild"));
        Postfix(Meth(fsSelect, "<OnEnterState>m__3", 0), H("FreeSkateGridShown"));
        Postfix(Meth(fsSelect, "OnMatchmakingComplete", 0), H("FreeSkateGridLock"));
        Prefix(Meth(fsSelect, "OnExitState", 0), H("FreeSkateGridClear"));
        Postfix(Meth("GameStateMachine.InGameState", "OnEnterState", 0), H("OnInGameEnter"));

        Console.WriteLine("== 1.8: host migration");
        // losing the host mid-match: the mod moves the match to a new host instead of PUN tearing the room down
        PrefixSkip(Meth("NetworkingPeer", "OnStatusChanged", 1), H("OnPeerStatus"));
        PrefixSkip(Meth("NetworkingPeer", "DebugReturn", 2), H("OnPeerDebug"));

        Console.WriteLine("== 1.9: extra decks, trucks and wheels");
        // the board item list gets the mod's 25 decks/trucks/wheels; their pieces are built at run time from stock ones
        WrapReturn(Meth("Data.Customisation.BoardVisualisationDataLookup", "Create", 0), H("AugmentBoardLookup"));
        WrapReturn(Meth("Data.Customisation.BoardVisualisationDataLookup", "<Load>m__0", 1), H("AugmentBoardLookupFrom"));
        Func<MethodReference, bool> isPromiseLoad = mr => mr.Name == "Load" && mr is GenericInstanceMethod && mr.DeclaringType.FullName == "Framework.Extensions.ResourcesExtensions";
        foreach (var tn in new[] { "Data.Customisation.SkateboardCustomisationNodes", "Data.Customisation.SkateboardCustomisationPieceNode" })
        {
            RedirectCalls(Meth(tn, "LoadDeck", 1), isPromiseLoad, H("LoadBoardOption"));
            RedirectCalls(Meth(tn, "LoadWheel", 1), isPromiseLoad, H("LoadBoardOption"));
            RedirectCalls(Meth(tn, "LoadTruck", 1), isPromiseLoad, H("LoadBoardTrucks"));
        }
        // the board applies a piece and then unloads it as an asset; the mod's pieces are kept instead
        Func<MethodReference, bool> isUnload = mr => mr.Name == "UnloadAsset" && mr.DeclaringType.FullName == "UnityEngine.Resources";
        int unloads = 0;
        foreach (var t in AllTypes(T("Data.Customisation.SkateboardCustomisationNodes")))
            foreach (var m in t.Methods.Where(x => x.HasBody).ToList())
                if (m.Body.Instructions.Any(i => i.Operand is MethodReference mr && isUnload(mr))) { RedirectCalls(m, isUnload, H("UnloadBoardAsset")); unloads++; }
        if (unloads != 3) throw new Exception("expected 3 UnloadAsset sites, found " + unloads);
        // 1.9.20: while Customise Deck is open over a match, the clear-out after each board shown waits until you stop scrolling
        Func<MethodReference, bool> isUnloadUnused = mr => mr.Name == "UnloadUnusedAssets" && mr.DeclaringType.FullName == "UnityEngine.Resources";
        int unused = 0;
        foreach (var t in AllTypes(T("Data.Customisation.SkateboardCustomisationNodes")))
            foreach (var m in t.Methods.Where(x => x.HasBody).ToList())
                if (m.Body.Instructions.Any(i => i.Operand is MethodReference mr && isUnloadUnused(mr))) { RedirectCalls(m, isUnloadUnused, H("BoardUnload")); unused++; }
        if (unused != 3) throw new Exception("expected 3 UnloadUnusedAssets sites, found " + unused);
        RedirectCalls(Meth("UI.Screens.CustomiseDeckScreen", "LoadThumbnail", 3),
            mr => mr.Name == "Load" && mr is GenericInstanceMethod && mr.DeclaringType.FullName == "UnityEngine.Resources", H("LoadBoardThumbnail"));

        Console.WriteLine("== 1.9.2: quitting asks first, victory screen order, free loot box focus");
        PrefixSkip(Meth("UI.Screens.MainMenuScreenData", "Exit", 0), H("ConfirmExit"));
        PrefixSkip(Meth("UI.Screens.PauseScreenData", "Exit", 0), H("ConfirmLeave"));
        Prefix(Meth("GameStateMachine.Multiplayer.PostMatchState", "OnEnterState", 0), H("BeforePostMatch"));

        // == 1.9.5: game code that broke in online play (found by the in-game self-test)
        PrefixSkip(Meth("Bossa.Skateyboard.UI.MiniMapController", "Update", 0), H("MiniMapUpdate"));
        PrefixSkip(Meth("UI.Player.PlayerIndicatorHUDWidget", "UpdatePlayerIndicators", 0), H("PruneIndicators"));
        Postfix(Meth("UI.Screens.CommonScreenElements", "SetPartyButtons", 0), H("HidePartyButtons"));
        PrefixSkip(Meth("Framework.Core.FSM.StateMachine", "Dispose", 0), H("SkipEmptyDispose"));
        Replace(Meth("Networking.Setup.PhotonRoomCustomPropertiesExtensions", "GetMatchId", 0), H("MatchId"));
        Replace(Meth("Data.UserInfoLoader", "GetUserInfo", 0), H("GetUserInfo"));
        Replace(Meth("GameStateMachine.MainMenuContainerState", "<OnEnterState>m__B", 1), H("MenuStartFailed"));
        Replace(Meth("GameStateMachine.MainMenuContainerState", "<Update>m__C", 1), H("MenuStartFailed"));
        Postfix(Meth("GameStateMachine.FreeLootBoxesScreen", "ShowError", 3), H("FreeLootErrorShown"));
        Console.WriteLine("== 1.9: loading pictures for the custom maps");
        // the states that load a map note which map it is; the loading screen then swaps in that map's own picture
        WrapReturn(Meth("GameStateMachine.Multiplayer.PreMatchState", "get_Screen", 0), H("MatchLoadingScreen"));
        WrapReturn(Meth("GameStateMachine.PrepareForGameState", "get_Screen", 0), H("MatchLoadingScreen"));
        WrapReturn(Meth("GameStateMachine.SinglePlayerStates.PreSinglePlayerState", "get_Screen", 0), H("FreeSkateLoadingScreen"));
        WrapReturn(Meth("UI.LoadingScreen", "Show", 1), H("LoadingScreenShown"));
        ArgRewrite(Meth("UI.Screens.CommonScreenElements", "StartMatchMakingCountdown", 1), 0, H("MatchFoundPicture"));

        Console.WriteLine("== 1.9.26: respawn button, Customise Deck hover, menu sliders");
        // Reset Position (back to spawn) goes on the small left button of every pad, and off Options / Start
        Prefix(Meth("Bossa.Skateyboard.SkateboardPhysicsControl", "UpdateInput", 0), H("SkaterInput"));
        // Free Skate / tutorials: that button no longer restarts the level from a controller (it respawns instead)
        ReplaceFieldLoad(Meth("GameStateMachine.SinglePlayerStates.SinglePlayerState", "Update", 1), "Back", H("SinglePlayerBackAction"));
        // Customise Deck: pointing at a list entry no longer puts it on the board (clicking / selecting still does)
        RedirectCalls(Meth("UI.Screens.CustomiseDeckScreen", "InstantiateEntry", 4), mr => mr.Name == "set_OnPointerEnterAction", H("EntryHover"));
        // menu sliders: one step per press instead of 4% every frame
        RedirectCalls(Meth("UI.Screens.MenuInputController", "NavigationInput", 0), mr => mr.Name == "IncreaseSliderValue", H("SliderIncrease"));
        RedirectCalls(Meth("UI.Screens.MenuInputController", "NavigationInput", 0), mr => mr.Name == "DecreaseSliderValue", H("SliderDecrease"));
    }

    /// <summary>Every load of the named field in the method becomes a call to the hook, which gets the object the field
    /// was read from and returns the value to use.</summary>
    static void ReplaceFieldLoad(MethodDefinition target, string field, MethodReference hook)
    {
        var body = target.Body; body.SimplifyMacros();
        var il = body.GetILProcessor();
        int n = 0;
        foreach (var ins in body.Instructions.ToList())
            if (ins.OpCode == OpCodes.Ldfld && ins.Operand is FieldReference fr && fr.Name == field)
            {
                if (fr.FieldType.IsValueType) throw new Exception("ReplaceFieldLoad needs a reference-type field: " + field);
                ins.OpCode = OpCodes.Call; ins.Operand = hook; n++;
                if (fr.FieldType.FullName != hook.ReturnType.FullName) il.InsertAfter(ins, il.Create(OpCodes.Castclass, fr.FieldType));
            }
        if (n == 0) throw new Exception("field " + field + " not read in " + target.FullName);
        body.OptimizeMacros();
        Ok($"field    {target.FullName} .{field} ({n})");
    }
}
