"""Host-only static checks; not a C# build or Vulkan execution."""
from pathlib import Path
import ctypes as c
import struct
from collections import Counter
p=Path(__file__).resolve().parent.parent
engine=p/'source/engine/Borealis.Vulkan'
# Mirror the declared Vulkan x64 ABI. Verify sizes and key offsets.
U=c.c_uint32; I=c.c_int32; P=c.c_void_p; H=c.c_uint64
def abi(name,fields,size,offsets):
    t=type(name,(c.Structure,),{'_fields_':fields})
    assert c.sizeof(t)==size,(name,c.sizeof(t))
    for f,v in offsets.items(): assert getattr(t,f).offset==v,(name,f)
    print(f'{name}: x64 C-ABI model size {size}, selected offsets PASS')
abi('VkAttachmentDescription',[(x,U) for x in 'flags format samples load store stencilLoad stencilStore initial final'.split()],36,{'initial':28,'final':32})
abi('VkAttachmentReference',[('attachment',U),('layout',I)],8,{'layout':4})
abi('VkSubpassDescription',[('flags',U),('bindPoint',I),('inputCount',U),('inputs',P),('colorCount',U),('colors',P),('resolves',P),('depth',P),('preserveCount',U),('preserve',P)],72,{'inputs':16,'colors':32,'depth':48,'preserve':64})
abi('VkRenderPassCreateInfo',[('sType',I),('pNext',P),('flags',U),('attCount',U),('atts',P),('subCount',U),('subs',P),('depCount',U),('deps',P)],64,{'atts':24,'subs':40,'deps':56})
abi('VkFramebufferCreateInfo',[('sType',I),('pNext',P),('flags',U),('pass',H),('attCount',U),('atts',P),('width',U),('height',U),('layers',U)],64,{'pass':24,'atts':40,'layers':56})
abi('VkRenderPassBeginInfo',[('sType',I),('pNext',P),('pass',H),('fb',H),('rect',I*4),('clearCount',U),('clears',P)],64,{'rect':32,'clears':56})
api=(engine/'Bindings/VkApi.cs').read_text()
for name in ('vkCreateRenderPass','vkDestroyRenderPass','vkCreateFramebuffer','vkDestroyFramebuffer','vkCmdBeginRenderPass','vkCmdEndRenderPass'):
    assert api.count(f'Need("{name}")')==1
print('Six legacy entry points registered: PASS')
pipe=(engine/'Device.GraphicsPipelines.cs').read_text()
assert 'if ( !KeplerComputeProbe && (parts != PipelineParts.None || linking) )' in pipe
assert 'create.renderPass = compatPass;' in pipe
assert 'finally\n\t\t{\n\t\t\tif (compatPass != 0)' in pipe
cmd=(engine/'CommandList.cs').read_text()
assert 'BeginKeplerPass(attachments[0]' in cmd
assert 'if (device.KeplerComputeProbe) vk.vkCmdEndRenderPass(Handle);' in cmd
assert cmd.index('ReleaseKeplerPasses();')<cmd.index('Volatile.Write( ref resetState, ResetPending );')
assert cmd.index('vk.vkDestroyFramebuffer(vk.Device, item.Framebuffer')<cmd.index('vk.vkDestroyRenderPass(vk.Device, item.Pass')
print('Pipeline and command-list branch/retirement source checks: PASS')
# Model pixel oracle and produce an explicitly non-GPU reference.
pixels=[]; counts=Counter()
for y in range(64):
    for x in range(64):
        if not (16<=x<48 and 16<=y<48): rgb=(0,0,0); counts['background']+=1
        elif x<32: rgb=(0,255,255); counts['texture']+=1
        else: rgb=(128,128,128); counts['blend']+=1
        pixels.extend(reversed(rgb))
assert counts=={'background':3072,'texture':512,'blend':512}
bmp=struct.pack('<HIHHI',0x4d42,54+len(pixels),0,0,54)+struct.pack('<IiiHHIIiiII',40,64,-64,1,24,0,len(pixels),0,0,0,0)+bytes(pixels)
(p/'validation/Expected_Render.bmp').write_bytes(bmp)
print('Expected pixel regions: PASS (3072/512/512, generated CPU reference)')
print('C# compilation: NOT RUN (no .NET SDK)')
print('DXC and SPIR-V validation: NOT RUN (tools unavailable)')
print('GT 750M GPU execution / Vulkan validation: NOT RUN (hardware unavailable)')
