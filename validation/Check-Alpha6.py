from pathlib import Path
import json
import xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
v=p/'source/engine/Borealis.Vulkan'
def check(label, yes):
    assert yes,label
    print('PASS:',label)
for f in p.rglob('*.csproj'):
    ET.parse(f)
check('project XML files parse', True)
d=(v/'Device.cs').read_text()
c=(v/'CommandList.cs').read_text()
g=(v/'Device.GraphicsPipelines.cs').read_text()
r=(v/'Device.KeplerRenderPass.cs').read_text()
sh=(v/'Device.KeplerGame.cs').read_text()
sw=(v/'SwapChain.cs').read_text()
ps=(p/'Test-Sbox.ps1').read_text()
check('explicit opt-in and exact target', '-kepler' in d and '0x0FE4' in d and 'KeplerGameMode ||' not in d)
check('legacy device excludes mesh/library flags', '!KeplerComputeProbe && options.MeshShaders' in d and '!KeplerComputeProbe && options.PipelineLibraries' in d)
check('classic scopes split dynamic flags', 'flags = RenderingFlags.None' in c and 'legacySuspend' in c and 'PrepareCarryLoad(color.Texture' in c)
check('variable attachment renderpass and framebuffer', 'colors.Length + (depth != null ? 1 : 0)' in r and 'attachmentCount = (uint)count' in c)
check('actual format and sample passed to compatibility pass', 'KeplerAttachment(vkColorFormats[i], samples' in g and 'record.Info.Format.Srgb().ToVk()' in c)
check('shader capability and version guards', 'words[i+1] == 9 && !KeplerFloat16' in sh and '0x00010500' in sh)
check('present trace', 'PRESENT ACCEPTED #' in sw)
check('two-argument original constructor retained', 'public VkDeviceApi( VkInstanceApi instance, nint device ) : this' in (v/'Bindings/VkApi.cs').read_text())
check('copy and hash/restore guard present', 'Verify-Game $TestRoot' in ps and 'Copy-Item -LiteralPath $patched -Destination $patchTarget' in ps and 'Move-Item -LiteralPath $r2rBackup -Destination $r2r' in ps)
check('original executable and assembly hashes present', all(len(x)==64 for x in json.loads((p/'expected-game-sha256.json').read_text()).values()))
log=(p/'validation/Alpha5_Hardware_Log.txt').read_text(encoding='utf-8-sig')
check('actual Alpha 5 log demonstrates 120 accepted presents and zero validation errors', 'accepted=120' in log and 'Validation active: True; errors: 0' in log and 'ALPHA 5 SUITE RESULT: PASS' in log)
print('LIMIT: These are textual/project-integrity checks, not a C# compilation or Windows/Vulkan validation run.')
