using System.Reflection;
using System.Runtime.Loader;

if (args.Length is < 2 or > 4) return 2;
try
{
    var old = Read(args[0]);
    var patch = Read(args[1]);
    Console.WriteLine($"Original: {old.Identity}\nPatch:    {patch.Identity}");
    if (old.Identity != patch.Identity) { Console.WriteLine("ASSEMBLY IDENTITY MISMATCH"); return 1; }
    var missing = old.Surface.Except(patch.Surface, StringComparer.Ordinal).Order().ToArray();
    Console.WriteLine($"Original API entries: {old.Surface.Count}; missing: {missing.Length}");
    foreach (var m in missing) Console.WriteLine("MISSING: " + m);
    Console.WriteLine(missing.Length == 0 ? "API COMPATIBILITY CHECK: PASS (metadata signatures only)" : "API COMPATIBILITY CHECK: FAIL");
    if (missing.Length != 0) return 1;
    TestCacheOverloads(args[1]);
    for (int i = 2; i < args.Length; i++) TestShaderLegalizer(args[1], args[i]);
    return 0;
}
catch (Exception e) { Console.WriteLine(e); return 1; }

static (string Identity, HashSet<string> Surface) Read(string path)
{
    var context = new AssemblyLoadContext(Guid.NewGuid().ToString(), isCollectible: true);
    try
    {
        var a = context.LoadFromAssemblyPath(Path.GetFullPath(path));
        HashSet<string> result = new(StringComparer.Ordinal);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var t in a.GetTypes())
        {
            // Include internal named types and members (Borealis.Drawing is a friend);
            // ignore compiler-generated implementation artifacts.
            if (t.Name.Contains('<') || t.IsNestedPrivate) continue;
            var id = t.FullName!;
            result.Add($"T {id} {t.IsValueType} {t.IsEnum} {t.BaseType} {t.Attributes & TypeAttributes.VisibilityMask}");
            foreach (var m in t.GetMethods(flags).Cast<MethodBase>().Concat(t.GetConstructors(flags)))
                if (!m.IsPrivate && !m.Name.Contains('<'))
                    result.Add($"M {id} {m} {m.IsStatic} {m.Attributes & MethodAttributes.MemberAccessMask}");
            foreach (var f in t.GetFields(flags))
                if (!f.IsPrivate && !f.Name.Contains('<'))
                    result.Add($"F {id} {f} {f.IsStatic} {f.Attributes & FieldAttributes.FieldAccessMask}" + (f.IsLiteral ? $" ={f.GetRawConstantValue()}" : ""));
        }
        return (a.FullName!, result);
    }
    finally { context.Unload(); }
}


// Exercise the exact overloads in the built DLL, not a duplicate implementation.
static void TestCacheOverloads(string path)
{
    var context = new AssemblyLoadContext(Guid.NewGuid().ToString(), isCollectible: true);
    var folder = Path.Combine(Path.GetTempPath(), "SboxKeplerAlpha6b-" + Guid.NewGuid().ToString("N"));
    try
    {
        var assembly = context.LoadFromAssemblyPath(Path.GetFullPath(path));
        var type = assembly.GetType("Borealis.Vulkan.PipelineCacheFile", throwOnError: true)!;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        var save = type.GetMethod("Save", flags, null, new[] { typeof(string), typeof(ReadOnlySpan<byte>) }, null)!
            .CreateDelegate<LegacySave>();
        var load = type.GetMethod("Load", flags, null, new[] { typeof(string), typeof(string).MakeByRefType() }, null)!
            .CreateDelegate<LegacyLoad>();
        var generatedSave = type.GetMethod("Save", flags, null, new[] { typeof(string), typeof(ReadOnlySpan<byte>), typeof(int) }, null)!
            .CreateDelegate<GeneratedSave>();
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "cache.bin");
        byte[] payload = [0x10, 0xDE, 0x0F, 0xE4, 1, 2, 3, 4, 5, 6, 7];
        Require(load(file, out var missing) is null && missing is null, "missing file is cache miss");
        Require(save(file, payload), "two-argument Save");
        Require(load(file, out var problem) is { } read && read.AsSpan().SequenceEqual(payload) && problem is null, "two-argument Load roundtrip");
        Require(!save(file, ReadOnlySpan<byte>.Empty), "empty payload rejected");
        Require(load(file, out _) is { } kept && kept.AsSpan().SequenceEqual(payload), "failed save preserves cache");
        Require(generatedSave(file, payload, 42), "generation-aware Save");
        Require(load(file, out var generation) is null && generation is null, "generation mismatch is cache miss");
        Require(save(file, payload), "legacy Save overwrites with generation zero");
        var bytes = File.ReadAllBytes(file);
        bytes[^1] ^= 0xff;
        File.WriteAllBytes(file, bytes);
        Require(load(file, out var damaged) is null && damaged == "checksum mismatch", "checksum corruption reported");
        Console.WriteLine("PIPELINE CACHE LEGACY OVERLOAD BEHAVIOR: PASS");
    }
    finally
    {
        context.Unload();
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
static void Require(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("CACHE TEST FAILED: " + label);
    Console.WriteLine("CACHE TEST PASS: " + label);
}
static void TestShaderLegalizer(string dll, string fixture)
{
    var context = new AssemblyLoadContext(Guid.NewGuid().ToString(), isCollectible: true);
    var folder = Path.Combine(Path.GetTempPath(), "SboxKeplerAlpha7-" + Guid.NewGuid().ToString("N"));
    try
    {
        var a = context.LoadFromAssemblyPath(Path.GetFullPath(dll));
        var t = a.GetType("Borealis.Vulkan.KeplerShaderCompat", throwOnError:true)!;
        var method = t.GetMethod("Legalize", BindingFlags.NonPublic | BindingFlags.Static)!;
        var result = (byte[])method.Invoke(null, [File.ReadAllBytes(fixture), folder, "smoke", (Action<string>)(s => Console.WriteLine("LEGALIZER SMOKE: " + s)), true]);
        if (result is null) throw new InvalidOperationException("FP16 shader legalization self-test failed; no game patch applied.");
        Console.WriteLine($"FP16 LEGALIZER SELF-TEST: PASS ({Path.GetFileName(fixture)})");
    }
    finally
    {
        context.Unload();
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive:true);
    }
}
delegate bool LegacySave(string path, ReadOnlySpan<byte> data);
delegate byte[] LegacyLoad(string path, out string problem);
delegate bool GeneratedSave(string path, ReadOnlySpan<byte> data, int generation);
