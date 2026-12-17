from pathlib import Path
import re
import xml.etree.ElementTree as ET

p = Path(__file__).resolve().parents[1]
cache = (p/'source/engine/Borealis.Vulkan/PipelineCacheFile.cs').read_text()
api = (p/'tools/ApiCheck/Program.cs').read_text()
launcher = (p/'Test-Sbox.ps1').read_text()
log = (p/'validation/Alpha6_Hardware_Log.txt').read_text(encoding='utf-8-sig')
def check(label, ok):
    assert ok, label
    print('PASS:', label)
check('recorded Alpha 6 build succeeded, baseline 4286 entries, two missing', 'Build succeeded.' in log and 'Original API entries: 4286; missing: 2' in log)
check('original Save signature restored, forwards generation zero', 'public static bool Save( string path, ReadOnlySpan<byte> data ) => Save( path, data, generation: 0 );' in cache)
check('original Load signature restored, forwards out problem and generation zero', 'public static byte[] Load( string path, out string problem )' in cache and 'Load( path, payload => data = payload.ToArray(), out problem, generation: 0 );' in cache)
check('one-argument Load and generation-aware methods retained', 'public static byte[] Load( string path )' in cache and 'int generation = 0 )' in cache)
check('metadata guard remains mandatory and tests built DLL', 'if (missing.Length != 0) return 1;' in api and 'TestCacheOverloads(args[1]);' in api)
check('exact overload tests use typed delegates', 'CreateDelegate<LegacySave>()' in api and 'CreateDelegate<LegacyLoad>()' in api)
check('cache behavior tests include checksum error, generation mismatch and failed-save preservation', all(s in api for s in ['checksum mismatch','generation mismatch is cache miss','failed save preserves cache']))
check('API check executes before any game copy or patch', launcher.index('Assembly API or pipeline-cache check failed') < launcher.index('$rc=Invoke-Tool \'robocopy.exe\'') < launcher.index('Copy-Item -LiteralPath $patched -Destination $patchTarget'))
check('original clone and restore paths retained', all(s in launcher for s in ['.kepler-alpha6-test-copy','.alpha6-original','Move-Item -LiteralPath $r2rBackup -Destination $r2r']))
check('Alpha 6b output log names', all(s in launcher for s in ['Kepler_Alpha6b.txt','Kepler_Alpha6b_Renderer.txt']))
for f in p.rglob('*.csproj'):
    ET.parse(f)
print('PASS: project XML parsed')
print('LIMIT: static checks only. DLL compilation, reflection verification and cache behavior tests must run on Windows .NET 11.')
