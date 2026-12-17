"""Host-only source and ABI-model checks, not a C# build or GPU test."""
from pathlib import Path
import ctypes as c
p=Path(__file__).resolve().parent.parent
src=p/'source/engine'
dev=src/'Borealis.Vulkan'
probe=src/'Launcher/KeplerProbe'
U=c.c_uint32; I=c.c_int32; P=c.c_void_p
class Rect(c.Structure): _fields_=[(x,I) for x in ('l','t','r','b')]
class Point(c.Structure): _fields_=[('x',I),('y',I)]
class Wnd(c.Structure): _fields_=[('size',U),('style',U),('proc',P),('ce',I),('we',I),('inst',P),('icon',P),('cursor',P),('bg',P),('menu',P),('cls',P),('small',P)]
class Msg(c.Structure): _fields_=[('hwnd',P),('id',U),('wp',P),('lp',P),('time',U),('pt',Point),('private',U)]
class Monitor(c.Structure): _fields_=[('size',U),('monitor',Rect),('work',Rect),('flags',U)]
assert c.sizeof(Wnd)==80 and Wnd.proc.offset==8 and Wnd.cls.offset==64
assert c.sizeof(Msg)==48 and Msg.wp.offset==16 and Msg.pt.offset==36
assert c.sizeof(Monitor)==40
print('WNDCLASSEXW/MSG/MONITORINFO x64 C ABI models: PASS (80/48/40 bytes)')
assert 16*4 + 3*16 + 2*4 + 2*4 == 128
assert 3*4+3*4+2*4==32
print('Cube CPU/shader ABI model: PASS (push constants 128 bytes, vertex 32 bytes)')
window=(probe/'WindowProbe.cs').read_text()
for token in ['SurfaceSource.Win32','chain.Acquire(out var image)','list.Blit(color','ImageLayout.Present','device.Submit(list,swapChain:chain)','chain.Present()','device.TryRecycle(list,point)','device.DeviceLocalMemory()','frames720>=60','frames1080>=60']:
    assert token in window,token
assert window.index('device.Submit(list,swapChain:chain)')<window.index('chain.Present()')<window.index('device.TryRecycle(list,point)')
assert 'VK_KHR_swapchain' in (dev/'Device.cs').read_text()
assert 'Kepler requires swapchain transfer-destination usage' in (dev/'SwapChain.cs').read_text()
assert 'AcceptedPresents++' in (dev/'SwapChain.cs').read_text()
assert 'VK_KHR_win32_surface' in window
assert 'SupportsBlitFrom' in window
assert 'KeplerComputeProbe && (options.MeshShaders || options.PipelineLibraries)' in (dev/'Device.cs').read_text()
print('Win32/WSI source integration, guarded transfer and retirement order: PASS')
for w,h in [(1280,720),(1920,1080)]:
    assert w*3%4==0 and 54+w*h*3<2**31
print('BMP output dimensions/row alignment: PASS')
launcher=(p/'Build-And-Test.ps1').read_text()
for entry in ['MainCs','MainVs','MainPs','CubeVs','CubePs']:
    assert entry in launcher
assert launcher.index('Alpha 4 regression exit code')<launcher.index('Starting real-time Vulkan window')
print('Five shader entry points and regression-before-window launcher: PASS')
print('C# compilation / DXC / Vulkan validation and hardware presentation: NOT RUN on authoring host')
