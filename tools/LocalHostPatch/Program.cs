using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Security.Cryptography;

const string expected = "746AA5D3406232FC0BDF4D2A01F7CD12167582078B0C1230BA186F93787E1F3A";
static void Require(bool ok, string error) { if (!ok) throw new InvalidOperationException(error); }
static bool Call(Instruction i, string type, string name) =>
    i.OpCode.Code is Code.Call or Code.Callvirt && i.Operand is MethodReference m && m.DeclaringType.FullName == type && m.Name == name;
static Instruction Next(Instruction i) { do { i = i.Next ?? throw new InvalidOperationException("Unexpected end of IL"); } while (i.OpCode == OpCodes.Nop); return i; }
static bool StoreLocal(Instruction i) => i.OpCode.Code is Code.Stloc or Code.Stloc_S or Code.Stloc_0 or Code.Stloc_1 or Code.Stloc_2 or Code.Stloc_3;
static void ExpandBranches(MethodBody body)
{
    foreach (var i in body.Instructions)
        i.OpCode = i.OpCode.Code switch {
            Code.Br_S => OpCodes.Br, Code.Brfalse_S => OpCodes.Brfalse, Code.Brtrue_S => OpCodes.Brtrue,
            Code.Beq_S => OpCodes.Beq, Code.Bne_Un_S => OpCodes.Bne_Un, Code.Bge_S => OpCodes.Bge,
            Code.Bge_Un_S => OpCodes.Bge_Un, Code.Bgt_S => OpCodes.Bgt, Code.Bgt_Un_S => OpCodes.Bgt_Un,
            Code.Ble_S => OpCodes.Ble, Code.Ble_Un_S => OpCodes.Ble_Un, Code.Blt_S => OpCodes.Blt,
            Code.Blt_Un_S => OpCodes.Blt_Un, Code.Leave_S => OpCodes.Leave, _ => i.OpCode };
}
try
{
    Require(args.Length == 2, "Usage: LocalHostPatch original-engine.dll output-engine.dll");
    var input = Path.GetFullPath(args[0]); var output = Path.GetFullPath(args[1]);
    Require(!string.Equals(input, output, StringComparison.OrdinalIgnoreCase), "Refusing in-place patch");
    Require(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input))) == expected, "Engine hash mismatch");
    using var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(Path.GetDirectoryName(input)!);
    resolver.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
    using var assembly = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { ReadingMode = ReadingMode.Deferred, InMemory = true, AssemblyResolver = resolver });
    Require(!assembly.Name.HasPublicKey, "Strong-named engine cannot be rewritten safely");
    var module = assembly.MainModule;
    var networking = module.GetType("Sandbox.Networking") ?? throw new Exception("Networking missing");
    var application = module.GetType("Sandbox.Application") ?? throw new Exception("Application missing");
    var asyncMethod = networking.Methods.Single(m => m.Name == "CreateLobbyAsync" && m.Parameters.Count == 2);
    var stateAttr = asyncMethod.CustomAttributes.Single(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.AsyncStateMachineAttribute");
    var stateRef = (TypeReference)stateAttr.ConstructorArguments[0].Value;
    var state = networking.NestedTypes.Single(t => t.FullName == stateRef.FullName);
    var moveNext = state.Methods.Single(m => m.Name == "MoveNext" && m.HasBody);
    var body = moveNext.Body;
    var instructions = body.Instructions;
    var steam = instructions.Single(i => Call(i, "Sandbox.Network.SteamLobbySocket", "Create"));
    var steamRef = (MethodReference)steam.Operand;
    Require(!steamRef.HasThis && steamRef.Parameters.Count == 1 && steamRef.Parameters[0].ParameterType.FullName == "Sandbox.Network.LobbyConfig", "Unexpected lobby signature");
    Require(instructions.Any(i => Call(i, "Sandbox.Network.NetworkSystem", "InitializeHost")), "Host init missing");
    var addLocal = instructions.Single(i => Call(i, networking.FullName, "AddLocalListenSocket"));
    var success = Next(addLocal);
    Require(success.OpCode == OpCodes.Ldc_I4_1 && StoreLocal(Next(success)) &&
        Next(Next(success)).OpCode.Code is Code.Leave or Code.Leave_S, "Unexpected success return IL");
    // A branch within the same protected region is legal; do not branch across try/handler boundaries.
    int ix(Instruction i) => instructions.IndexOf(i);
    bool Within(Instruction i, Instruction? start, Instruction? end) => start != null && ix(i) >= ix(start) && (end == null || ix(i) < ix(end));
    foreach (var e in body.ExceptionHandlers)
    {
        Require(Within(steam,e.TryStart,e.TryEnd) == Within(success,e.TryStart,e.TryEnd), "Try region mismatch");
        Require(Within(steam,e.HandlerStart,e.HandlerEnd) == Within(success,e.HandlerStart,e.HandlerEnd), "Handler region mismatch");
        Require(e.FilterStart == null, "Unexpected filter");
        Require(e.TryStart != steam && e.TryEnd != steam && e.HandlerStart != steam && e.HandlerEnd != steam, "Unexpected boundary at lobby call");
    }
    Require(ix(steam) < ix(addLocal), "Unexpected flow order");
    Require(!instructions.Any(i => ReferenceEquals(i.Operand, steam) || i.Operand is Instruction[] targets && targets.Contains(steam)), "Unexpected direct jump to lobby call");
    var gameIdent = application.Methods.Single(m => m.Name == "get_GameIdent" && m.IsStatic && m.ReturnType.FullName == "System.String");
    var maxPlayers = networking.Methods.Single(m => m.Name == "set_MaxPlayers" && m.IsStatic && m.Parameters.Count == 1);
    var dedicated = networking.Methods.Single(m => m.Name == "set_IsDedicatedServer" && m.IsStatic && m.Parameters.Count == 1);
    var editor = application.Methods.Single(m => m.Name == "get_IsEditor" && m.IsStatic);
    var env = module.ImportReference(typeof(Environment).GetMethod(nameof(Environment.GetEnvironmentVariable), new[] {typeof(string)})!);
    var equals = module.ImportReference(typeof(string).GetMethod("op_Equality", new[] {typeof(string),typeof(string)})!);
    var write = module.ImportReference(typeof(File).GetMethod(nameof(File.AppendAllText), new[] {typeof(string),typeof(string)})!);
    var il = body.GetILProcessor();
    ExpandBranches(body);
    // The existing LobbyConfig argument is already on the evaluation stack.
    // False leaves it there for the original Steam call. True consumes it and returns
    // via the compiler-generated success epilogue, without creating ANY lobby/socket.
    Instruction[] patch = {
        il.Create(OpCodes.Ldstr, "SBOX_KEPLER_LOCAL_SANDBOX"),
        il.Create(OpCodes.Call, env), il.Create(OpCodes.Ldstr, "1"),
        il.Create(OpCodes.Call, equals), il.Create(OpCodes.Brfalse, steam),
        il.Create(OpCodes.Call, editor), il.Create(OpCodes.Brtrue, steam),
        il.Create(OpCodes.Call, gameIdent), il.Create(OpCodes.Ldstr, "facepunch.sandbox"),
        il.Create(OpCodes.Call, equals), il.Create(OpCodes.Brfalse, steam),
        il.Create(OpCodes.Pop),
        il.Create(OpCodes.Ldc_I4_1), il.Create(OpCodes.Call, maxPlayers),
        il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Call, dedicated),
        il.Create(OpCodes.Ldstr, "SBOX_KEPLER_LOCAL_LOG"), il.Create(OpCodes.Call, env),
        il.Create(OpCodes.Ldstr, "LOCAL HOST RETAINED: facepunch.sandbox; maxplayers=1; no Steam lobby or listen socket created. Player spawn not yet verified.\r\n"),
        il.Create(OpCodes.Call, write), il.Create(OpCodes.Br, success)
    };
    foreach (var i in patch) il.InsertBefore(steam, i);
    body.MaxStackSize = Math.Max(body.MaxStackSize, 4);
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    assembly.Write(output);
    using var verified = AssemblyDefinition.ReadAssembly(output);
    Require(verified.Name.FullName == assembly.Name.FullName, "Engine assembly identity changed");
    var verifyMethod = verified.MainModule.GetType(networking.FullName).NestedTypes.Single(t => t.FullName == state.FullName).Methods.Single(m => m.Name == "MoveNext");
    Require(verifyMethod.Body.Instructions.Count == instructions.Count, "Patched instruction count changed on readback");
    Require(verifyMethod.Body.Instructions.Count(i => Call(i,"Sandbox.Network.SteamLobbySocket","Create")) == 1, "Original lobby call missing");
    Require(verifyMethod.Body.Instructions.Any(i => i.Operand is string s && s == "SBOX_KEPLER_LOCAL_SANDBOX"), "Local branch missing");
    Console.WriteLine($"LOCAL HOST PATCH PASS: {assembly.Name.FullName}; SHA256 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(output)))}");
    return 0;
}
catch (Exception e) { Console.Error.WriteLine("LOCAL HOST PATCH REFUSED: " + e); return 1; }
