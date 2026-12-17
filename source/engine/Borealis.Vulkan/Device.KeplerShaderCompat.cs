using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Borealis.Vulkan;

// Legalize only native half pack/unpack idioms, not arbitrary FP16 arithmetic or storage ABI.
// The resulting module must pass SPIRV-Tools optimization and validation before use.
internal static class KeplerShaderCompat
{
    internal static byte[] Rewrite(byte[] source, out int count)
    {
        var words = MemoryMarshal.Cast<byte, uint>(source.AsSpan()).ToArray();
        var instructions = new List<uint[]>();
        for (int at = 5; at < words.Length;)
        {
            int n = (int)(words[at] >> 16);
            if (n < 1 || n > words.Length - at) throw new InvalidDataException("Invalid SPIR-V instruction");
            instructions.Add(words.AsSpan(at, n).ToArray());
            at += n;
        }
        uint next = words[3];
        uint NewId() => checked(next++);
        static uint Op(uint[] i) => i[0] & 0xffff;
        static uint[] Inst(uint opcode, params uint[] operands)
        {
            var i = new uint[operands.Length + 1];
            i[0] = ((uint)i.Length << 16) | opcode;
            operands.CopyTo(i, 1);
            return i;
        }
        var defs = new Dictionary<uint, uint[]>();
        var half = new HashSet<uint>();
        var u16 = new HashSet<uint>();
        var u32 = new HashSet<uint>();
        var floats = new HashSet<uint>();
        var vectorTypes = new Dictionary<uint, (uint Scalar, uint Count)>();
        uint glsl = 0;
        foreach (var i in instructions)
        {
            switch (Op(i))
            {
                case 11:
                    if (i.Length == 6 && i[2] == 0x4c534c47 && i[3] == 0x6474732e && i[4] == 0x3035342e && i[5] == 0) glsl = i[1];
                    break;
                case 21:
                    if (i.Length == 4 && i[3] == 0)
                    {
                        if (i[2] == 16) u16.Add(i[1]);
                        if (i[2] == 32) u32.Add(i[1]);
                    }
                    break;
                case 22:
                    if (i.Length == 3)
                    {
                        if (i[2] == 16) half.Add(i[1]);
                        if (i[2] == 32) floats.Add(i[1]);
                    }
                    break;
                case 23:
                    if (i.Length == 4) vectorTypes[i[1]] = (i[2], i[3]);
                    break;
                case 113:
                case 115:
                case 124:
                    if (i.Length == 4) defs.Add(i[2], i);
                    break;
            }
        }
        count = 0;
        if (half.Count == 0 || floats.Count == 0 || u16.Count == 0 || u32.Count == 0) return source;
        var f32 = new List<uint>(floats)[0];
        var uint32 = new List<uint>(u32)[0];
        bool Shape(uint type, HashSet<uint> scalars, out uint scalar, out uint lanes)
        {
            if (scalars.Contains(type)) { scalar = type; lanes = 1; return true; }
            if (vectorTypes.TryGetValue(type, out var v) && scalars.Contains(v.Scalar) && v.Count is >= 2 and <= 4)
            { scalar = v.Scalar; lanes = v.Count; return true; }
            scalar = lanes = 0; return false;
        }
        var declarations = new List<uint[]>();
        var vectors = new Dictionary<uint,uint>();
        var zeros = new Dictionary<uint,uint>();
        foreach (var i in instructions)
        {
            if (Op(i) == 23 && i.Length == 4 && i[3] == 2 && floats.Contains(i[2])) vectors.TryAdd(i[2], i[1]);
            if (Op(i) == 43 && i.Length == 4 && floats.Contains(i[1]) && i[3] == 0) zeros.TryAdd(i[1], i[2]);
        }
        uint Vec2(uint floatType)
        {
            if (vectors.TryGetValue(floatType, out uint id)) return id;
            vectors.Add(floatType, id = NewId());
            declarations.Add(Inst(23, id, floatType, 2));
            return id;
        }
        uint Zero(uint floatType)
        {
            if (zeros.TryGetValue(floatType, out uint id)) return id;
            zeros.Add(floatType, id = NewId());
            declarations.Add(Inst(43, floatType, id, 0));
            return id;
        }
        bool addImport = glsl == 0;
        if (addImport) glsl = NewId();
        var rewritten = new List<uint[]>();
        foreach (var i in instructions)
        {
            if (i.Length == 4 && Op(i) == 115 && Shape(i[1], floats, out uint fs, out uint lanes) &&
                defs.TryGetValue(i[3], out var bit) && Op(bit) == 124 && Shape(bit[1], half, out _, out uint halfLanes) && halfLanes == lanes &&
                defs.TryGetValue(bit[3], out var cv) && Op(cv) == 113 && Shape(cv[1], u16, out _, out uint intLanes) && intLanes == lanes)
            {
                // float32[N] <- half[N] bits <- low 16 bits of uint32[N].
                var result = new uint[lanes];
                for (uint lane = 0; lane < lanes; lane++)
                {
                    uint input = cv[3];
                    if (lanes > 1)
                    {
                        input = NewId();
                        rewritten.Add(Inst(81, uint32, input, cv[3], lane));
                    }
                    uint pair = NewId();
                    rewritten.Add(Inst(12, Vec2(fs), pair, glsl, 62, input));
                    result[lane] = lanes == 1 ? i[2] : NewId();
                    rewritten.Add(Inst(81, fs, result[lane], pair, 0));
                }
                if (lanes > 1)
                {
                    var operands = new uint[lanes + 2];
                    operands[0] = i[1]; operands[1] = i[2];
                    result.CopyTo(operands, 2);
                    rewritten.Add(Inst(80, operands));
                }
                count++;
                continue;
            }
            if (i.Length == 4 && Op(i) == 113 && Shape(i[1], u32, out uint us, out uint packLanes) &&
                defs.TryGetValue(i[3], out var b) && Op(b) == 124 && Shape(b[1], u16, out _, out uint bitLanes) && bitLanes == packLanes &&
                defs.TryGetValue(b[3], out var fc) && Op(fc) == 115 && Shape(fc[1], half, out _, out uint floatLanes) && floatLanes == packLanes)
            {
                // uint32[N] <- uint16[N] bits <- rounded half of float32[N].
                var result = new uint[packLanes];
                for (uint lane = 0; lane < packLanes; lane++)
                {
                    uint input = fc[3];
                    if (packLanes > 1)
                    {
                        input = NewId();
                        rewritten.Add(Inst(81, f32, input, fc[3], lane));
                    }
                    uint pair = NewId();
                    rewritten.Add(Inst(80, Vec2(f32), pair, input, Zero(f32)));
                    result[lane] = packLanes == 1 ? i[2] : NewId();
                    rewritten.Add(Inst(12, us, result[lane], glsl, 58, pair));
                }
                if (packLanes > 1)
                {
                    var operands = new uint[packLanes + 2];
                    operands[0] = i[1]; operands[1] = i[2];
                    result.CopyTo(operands, 2);
                    rewritten.Add(Inst(80, operands));
                }
                count++;
                continue;
            }
            rewritten.Add(i);
        }
        if (count == 0) return source;
        var output = new List<uint>(words.Length + count * 10);
        output.AddRange(words.AsSpan(0, 5).ToArray());
        output[3] = next;
        bool importInserted = !addImport, declarationsInserted = false;
        foreach (var i in rewritten)
        {
            if (!importInserted && Op(i) == 14)
            {
                output.AddRange(Inst(11, glsl, 0x4c534c47, 0x6474732e, 0x3035342e, 0));
                importInserted = true;
            }
            if (!declarationsInserted && Op(i) == 54)
            {
                foreach (var decl in declarations) output.AddRange(decl);
                declarationsInserted = true;
            }
            output.AddRange(i);
        }
        if (!importInserted || !declarationsInserted) throw new InvalidDataException("Unexpected SPIR-V module structure");
        return MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(output)).ToArray();
    }

    internal static bool HasCapability(ReadOnlySpan<byte> code, uint capability)
    {
        var words = MemoryMarshal.Cast<byte, uint>(code);
        for (int i = 5; i < words.Length;)
        {
            int n = (int)(words[i] >> 16);
            if (n == 0 || n > words.Length - i) throw new InvalidDataException("Malformed SPIR-V");
            if ((words[i] & 0xffff) == 17 && n == 2 && words[i+1] == capability) return true;
            i += n;
        }
        return false;
    }

    internal static byte[] Legalize(byte[] source, string directory, string key, Action<string> log, bool scalarBlockLayout)
    {
        Directory.CreateDirectory(directory);
        string original = Path.Combine(directory, key + ".original.spv");
        string candidate = Path.Combine(directory, key + ".candidate.spv");
        string output = Path.Combine(directory, key + ".legacy.spv");
        File.WriteAllBytes(original, source);
        byte[] changed = Rewrite(source, out int count);
        log($"FP16 PATTERNS MATCHED: {count}");
        if (count == 0)
        {
            var sdkDir = Environment.GetEnvironmentVariable("VULKAN_SDK");
            if (!string.IsNullOrEmpty(sdkDir)) Run(Path.Combine(sdkDir, "Bin", "spirv-dis.exe"), [original, "-o", Path.Combine(directory, key + ".original.spvasm")], log);
            return null;
        }
        File.WriteAllBytes(candidate, changed);
        var sdk = Environment.GetEnvironmentVariable("VULKAN_SDK");
        if (string.IsNullOrEmpty(sdk)) { log("VULKAN_SDK missing; cannot validate rewritten shader"); return null; }
        string opt = Path.Combine(sdk, "Bin", "spirv-opt.exe");
        string val = Path.Combine(sdk, "Bin", "spirv-val.exe");
        var layout = scalarBlockLayout ? new[] { "--scalar-block-layout" } : Array.Empty<string>();
        log($"VALIDATOR FEATURES: scalarBlockLayout={scalarBlockLayout}");
        if (!Run(opt, ["--target-env=vulkan1.2", .. layout, "--eliminate-dead-code-aggressive", "--eliminate-dead-const", "--trim-capabilities", candidate, "-o", output], log)) return null;
        if (!Run(val, ["--target-env", "vulkan1.2", .. layout, output], log)) return null;
        var result = File.ReadAllBytes(output);
        if (HasCapability(result, 9)) { log("Float16 still present after optimization; will not submit"); return null; }
        // No changes to the descriptor bindings, interfaces or packed 16-bit memory representation.
        return result;
    }

    static bool Run(string exe, string[] args, Action<string> log)
    {
        if (!File.Exists(exe)) { log($"Missing tool {exe}"); return false; }
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var p = Process.Start(start);
        if (p is null) return false;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(30000)) { p.Kill(); log("SPIR-V tool timeout"); return false; }
        var info = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
        if (!string.IsNullOrWhiteSpace(info)) log(info.Length > 4000 ? info[..4000] : info);
        log($"{Path.GetFileName(exe)} exit={p.ExitCode}");
        return p.ExitCode == 0;
    }
}
