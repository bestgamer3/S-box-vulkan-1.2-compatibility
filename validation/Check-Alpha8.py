from pathlib import Path
import xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
v=p/'source/engine/Borealis.Vulkan'
c=(v/'Device.KeplerShaderCompat.cs').read_text()
d=(v/'Device.cs').read_text()
g=(v/'Device.KeplerGame.cs').read_text()
ps=(p/'Test-Sbox.ps1').read_text()
api=(p/'tools/ApiCheck/Program.cs').read_text()
def check(name,ok):
    assert ok,name
    print('PASS:',name)
check('actual logical-device feature governs scalar validator layout', 'KeplerScalarBlockLayout = e12.values[VkPhysicalDeviceVulkan12Features.ScalarBlockLayout] != 0' in d and 'KeplerScalarBlockLayout);' in g)
check('both native SPIRV tools get feature-dependent flag', '--scalar-block-layout' in c and '["--target-env=vulkan1.2", .. layout,' in c and '["--target-env", "vulkan1.2", .. layout,' in c)
check('scalar/vector shape matches require same lane counts', all(x in c for x in ['v.Count is >= 2 and <= 4','halfLanes == lanes','intLanes == lanes','bitLanes == packLanes','floatLanes == packLanes']))
check('each vector lane is unpacked and original result reconstructed', 'Inst(81, uint32, input, cv[3], lane)' in c and 'glsl, 62, input' in c and 'operands[1] = i[2]' in c and 'Inst(80, operands)' in c)
check('vector pack and scalar behavior preserved', 'glsl, 58, pair' in c and 'lanes == 1 ? i[2]' in c)
check('Vulkan 1.2 validation and Float16 capability guard remain', c.index('if (!Run(val') < c.index('if (HasCapability(result, 9))') < c.index('return result;'))
check('both smoke fixtures run before patch', "foreach ($test in @('HalfPackSmoke','HalfVectorScalarLayout'))" in ps and 'for (int i = 2; i < args.Length; i++) TestShaderLegalizer' in api and ps.index('FP16 legalization check failed') < ps.index('Copy-Item -LiteralPath $patched -Destination $patchTarget'))
check('GPU and CPU modes distinct', "if ($CpuGeometry)" in ps and "$argsList += '-no-gpudriven'" in ps and "'-no-resident','-no-gpudriven-visibility'" in ps)
check('CPU shortcut passes correct switch', '-CpuGeometry' in (p/'TEST_SBOX_ALPHA8_CPU.cmd').read_text())
check('previous mandatory API and cache tests preserved', 'if (missing.Length != 0) return 1;' in api and 'TestCacheOverloads(args[1]);' in api)
check('new fixture exercises scalar-only layout and vector conversion', all(x in (p/'validation/HalfVectorScalarLayout.spvasm').read_text() for x in ['Offset 12','OpUConvert %sv4','OpFConvert %fv4','OpUConvert %uv4']))
for f in p.rglob('*.csproj'):
    ET.parse(f)
print('PASS: project XML parsed')
print('LIMIT: static checks only; no Alpha 8 Windows build or hardware run.')
