from pathlib import Path
import xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
v=p/'source/engine/Borealis.Vulkan'
compat=(v/'Device.KeplerShaderCompat.cs').read_text()
dev=(v/'Device.KeplerGame.cs').read_text()
res=(v/'Device.Resources.cs').read_text()
ps=(p/'Test-Sbox.ps1').read_text()
api=(p/'tools/ApiCheck/Program.cs').read_text()
def check(label, yes):
    assert yes,label
    print('PASS:',label)
check('scalar half conversion pattern checks include integer widths', all(x in compat for x in ['u16.Contains(cv[1])','half.Contains(bit[1])','u32.Contains(i[1])','half.Contains(fc[1])']))
check('standard GLSL extended pack/unpack opcodes used', 'glsl, 58, pair' in compat and 'glsl, 62, cv[3]' in compat)
check('validator and remaining Float16 gate before accepting rewritten SPIR-V', compat.index('if (!Run(val') < compat.index('if (HasCapability(result, 9))') < compat.index('return result;'))
check('distinct module hash and Lazy cache', 'SHA256.HashData(spirv)' in dev and 'LazyThreadSafetyMode.ExecutionAndPublication' in dev)
check('unsupported modules still rejected; no fake feature', 'if (replacement is null)' in dev and 'throw new NotSupportedException' in dev)
check('driver gets replacement instead of original if successful', 'spirv = legacySpirv;' in res and 'immutable = legacySpirv;' in res)
check('CPU path flags wired', all(x in ps for x in ['-no-gpudriven','-no-meshlets','-no-hiz-occlusion']))
check('real fixture goes through compiled legalizer before copy', 'HalfPackSmoke.spvasm' in ps and 'TestShaderLegalizer(args[1], args[2])' in api and ps.index('FP16 legalization check failed') < ps.index('Copy-Item -LiteralPath $patched -Destination $patchTarget'))
check('cache compatibility guard kept', 'TestCacheOverloads(args[1])' in api and 'if (missing.Length != 0) return 1;' in api)
check('fixture contains both native conversions', all(x in (p/'validation/HalfPackSmoke.spvasm').read_text() for x in ['OpFConvert %f16','OpUConvert %u32','OpUConvert %u16','OpFConvert %f32']))
check('previous hardware log evidence summary included', 'Blocked invocations: 39906; variants: 22' in (p/'validation/Alpha6b_Hardware_Summary.txt').read_text())
for f in p.rglob('*.csproj'):
    ET.parse(f)
print('PASS: project XML parsed')
print('LIMIT: static checks only; Windows compilation, fixture and in-game validation not executed here.')
