"""Static package invariants only; requires Windows launcher for actual build/runtime tests."""
from pathlib import Path
import sys, hashlib
root=Path(__file__).resolve().parents[1]
base=Path(sys.argv[1]) if len(sys.argv)>1 else None
def check(ok, msg):
    if not ok: raise AssertionError(msg)
    print("PASS:",msg)
p=(root/'Test-Sbox.ps1').read_text(encoding='utf-8-sig')
v=(root/'Video-Preset.ps1').read_text()
d=root/'source/engine/Borealis.Vulkan'
check('if ($Diagnostic)' in p and p.count("'-borealisvulkan-validation'")==1 and p.count("'-borealisvulkan-syncvalidation'")==1,'validation flags only in diagnostic branch')
check('if ($WarmCache)' in p and 'PipelineCache_Alpha10_' in p and "'-borealisvulkan-nopipelinecache'" in p,'isolated opt-in cache and stock cache blocked')
check('64u * 1024 * 1024' in (d/'Device.Resources.cs').read_text() and '64L * 1024 * 1024' in (d/'Device.Resources.cs').read_text(),'cache size limits for save/load')
check('pipelineCacheGeneration = 10001' in (d/'Device.cs').read_text(),'separate cache generation')
check('PERF SAMPLE:' in (d/'SwapChain.cs').read_text() and 'keplerSampleCount < 120' in (d/'SwapChain.cs').read_text(),'present intervals and memory telemetry')
check('Kepler_Alpha10_Performance.txt' in p and 'Select-String' in p,'performance report extracted')
for mode in ('Performance','Balanced','Quality'):
    check(mode in v, f'{mode} preset defined')
check("video.json.backup" in v and "'.absent'" in v and "Restore-KeplerVideo" in p,'both video files backed up and restored')
check('Test-VideoPreset.ps1' in p,'Windows video fixture required before preset writes')
check('-LocalSandbox' in (root/'START_SBOX_KEPLER_OFFLINE.cmd').read_text(),'offline launch retained')
if base:
    changed=[]
    for f in (root/'source').rglob('*'):
        if not f.is_file(): continue
        rel=f.relative_to(root)
        if not (base/rel).is_file() or (base/rel).read_bytes()!=f.read_bytes(): changed.append(str(rel))
    expected={f'source/engine/Borealis.Vulkan/{n}' for n in ('Device.cs','Device.Resources.cs','SwapChain.cs')}
    check(set(changed)==expected,'only three renderer source files changed; shader and geometry code untouched')
    check((root/'tools/LocalHostPatch/Program.cs').read_bytes()==(base/'tools/LocalHostPatch/Program.cs').read_bytes(),'Alpha 9 host patch unchanged')
    check((root/'expected-game-sha256.json').read_bytes()==(base/'expected-game-sha256.json').read_bytes(),'version guard unchanged')
print('NOT TESTED HERE: Windows PowerShell, .NET compilation, runtime, device cache acceptance, FSR1 support, FPS.')
