using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.IO;

namespace Borealis.Vulkan;

public sealed unsafe partial class Device
{
    internal bool KeplerGameMode { get; }
    internal bool KeplerFloat16 { get; private set; }
    internal bool KeplerScalarBlockLayout { get; private set; }
    static readonly object keplerLogLock = new();
    int keplerPassCount, keplerDepthPassCount, keplerShaderCount, keplerPipelineCount;

    internal void KeplerLog(string text)
    {
        if (!KeplerGameMode) return;
        try
        {
            var path = Environment.GetEnvironmentVariable("SBOX_KEPLER_LOG");
            if (string.IsNullOrEmpty(path)) return;
            lock (keplerLogLock) System.IO.File.AppendAllText(path, $"[{DateTime.UtcNow:O} pid={Environment.ProcessId}] {text}\n");
        }
        catch { /* Logging must not interfere with GPU execution. */ }
    }

    internal void KeplerPassLogged(int count, bool depth, uint samples)
    {
        int n = Interlocked.Increment(ref keplerPassCount);
        if (n <= 12 || (depth && Interlocked.Increment(ref keplerDepthPassCount) <= 20)) KeplerLog($"CLASSIC PASS #{n}: color={count} depth={depth} samples={samples}");
    }

    internal void KeplerPipelineLogged(string name)
    {
        int n = Interlocked.Increment(ref keplerPipelineCount);
        if (n <= 250) KeplerLog($"GRAPHICS PIPELINE #{n}: {name}");
    }

    readonly ConcurrentDictionary<string, Lazy<byte[]>> keplerShaderResults = new();
    readonly ConcurrentDictionary<string, byte> keplerStorageWarnings = new();

    byte[] PrepareKeplerShader(ReadOnlySpan<byte> spirv, string name)
    {
        if (!KeplerGameMode) return null;
        var words = MemoryMarshal.Cast<byte, uint>(spirv);
        if (words[1] > 0x00010500)
            throw new NotSupportedException($"Kepler: shader {name} requires SPIR-V newer than 1.5");
        byte[] replacement = null;
        if (!KeplerFloat16 && KeplerShaderCompat.HasCapability(spirv, 9))
        {
            string key = Convert.ToHexString(SHA256.HashData(spirv));
            if (!keplerShaderResults.TryGetValue(key, out var lazy))
            {
                byte[] copy = spirv.ToArray();
                lazy = keplerShaderResults.GetOrAdd(key, new Lazy<byte[]>(() =>
                {
                    try
                    {
                        var directory = Environment.GetEnvironmentVariable("SBOX_KEPLER_SHADER_DUMPS");
                        if (string.IsNullOrEmpty(directory))
                        {
                            KeplerLog($"SHADER BLOCKED: {name}; no shader diagnostic directory configured");
                            return null;
                        }
                        KeplerLog($"FP16 LEGALIZE BEGIN: {name}; key={key}");
                        var result = KeplerShaderCompat.Legalize(copy, directory, key, line => KeplerLog($"{name}: {line}"), KeplerScalarBlockLayout);
                        KeplerLog(result is null ? $"SHADER BLOCKED: {name}; unmatched/unsupported Float16 remains; key={key}" : $"FP16 LEGALIZED: {name}; key={key}");
                        return result;
                    }
                    catch (Exception e)
                    {
                        KeplerLog($"FP16 LEGALIZATION FAILED: {name}; {e.Message}");
                        return null;
                    }
                }, LazyThreadSafetyMode.ExecutionAndPublication));
            }
            replacement = lazy.Value;
            if (replacement is null)
                throw new NotSupportedException($"Kepler: shader {name} needs unsupported Float16; see first diagnostic for {key}");
        }
        ReadOnlySpan<byte> actual = replacement is null ? spirv : replacement;
        if (KeplerShaderCompat.HasCapability(actual, 55) && keplerStorageWarnings.TryAdd(name ?? "(unnamed)", 0))
            KeplerLog($"STORAGE IMAGE READ WITHOUT FORMAT: {name}; separate device feature compatibility issue");
        int n = Interlocked.Increment(ref keplerShaderCount);
        if (n <= 20) KeplerLog($"SHADER #{n}: {name}, SPIR-V 0x{words[1]:X8}");
        return replacement;
    }
}
