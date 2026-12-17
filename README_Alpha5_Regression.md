# s&box Kepler Legacy Renderer Alpha 5 — Win32 Vulkan presentation
Experimental **standalone** source package for the NVIDIA GeForce GT 750M (PCI 10DE:0FE4, driver Vulkan 1.2.175). Based on the exact Alpha 4 source and its successful hardware log: zero compile warnings/errors, zero pixel mismatches on compute and classic graphics, zero validation errors.

## Run on Windows 11 x64
Use the same .NET 11 SDK and Vulkan SDK/DXC that built Alpha 4. Extract to a fresh writable folder. No Steam/game files, driver files, SDL or WinForms installation are needed.

- `BUILD_AND_TEST.cmd`: compile five SPIR-V shader modules targeting Vulkan 1.2, validate with spirv-val if installed, build source, run the Alpha 3/4 offscreen regression, then open the interactive Win32 window. Exit with Esc or the close button.
- `BUILD_AND_SMOKE_TEST.cmd`: same build and tests, then automatically attempt 60 accepted presentations at 720p and 60 at 1080p, capture each, and close. Timeout 180 seconds; do not interact during smoke testing.
- `RUN_WINDOW_ONLY.cmd`: launch the already-built demo without recompilation. Optional arguments: `-Smoke`, `-Immediate` (uncapped if supported), `-NoSyncValidation` (diagnostic/performance comparison; standard Vulkan validation remains requested). The build launcher accepts the same options and `-RegressionOnly`.

## Controls
| Key | Action |
|---|---|
| F1 or 1 | Render at 1280x720 |
| F2 or 2 | Render at 1920x1080 |
| A/D or left/right | Orbit camera |
| Up/down arrow | Tilt camera |
| W/S | Zoom camera toward/away from cube |
| Space | Pause/resume cube rotation |
| R | Reset camera and rotation |
| F11 | Toggle borderless fullscreen on current monitor |
| V | Switch FIFO vs immediate/mailbox (fallback if unavailable) |
| Esc | Close safely |

Render resolution is independent of actual swapchain size. Window is resizable; output is aspect-fit with black bars if needed. F11 uses monitor-native window dimensions (does not change system display mode). A 1080p offscreen render can be displayed on a smaller monitor/window.

## Evidence generated
- `Kepler_Alpha5.txt`: all build, shader compile, regression, presentation, performance and validation output.
- `Alpha5_Regression.bmp` and .rgba: preserved prior exact-pixel test.
- `Alpha5_720p.bmp`, `Alpha5_1080p.bmp`: first genuine GPU render readback at each selected resolution (not OS screenshots). Geometry sanity checks cover an opaque image, a lit center, black background corner, multiple shades and nonblack area between 1–90%.
- `Kepler_Alpha5_Window.txt`: when using window-only launcher.

FPS is accepted Vulkan presentations per elapsed second; the reported average/max frame-work interval is **wall time**, not GPU time. The title shows device-local usage and budget from VK_EXT_memory_budget when available; otherwise values are allocator estimates, not total system VRAM usage. The console also logs allocator used/reserved MiB and validation error count.

Suite exit 0 = prior regression passed, at least one frame accepted, captures pass sanity checks, no reported Vulkan validation errors or empty-frame fallback. Smoke additionally requires 60 accepted presents and valid captures at both resolutions. An unavailable validation layer is explicitly reported; it is not a validation-layer-verified pass. Exit 1 = build/runtime error; 2 = visual/validation failure; 3 = incomplete invocation.

## Implementation
- Strict GT 750M opt-in remains `KeplerComputeProbe` (historical name). Vulkan 1.2 instance, KHR synchronization2 and EXT extended dynamic state aliases retained.
- Native Win32 window class, HWND/HINSTANCE surface, message pump, close/resize and borderless fullscreen.
- Require VK_KHR_surface, VK_KHR_win32_surface and VK_KHR_swapchain. Adapter must present on its graphics queue. If the laptop's Optimus/driver cannot present through this GPU the test stops with the actual error.
- Retain RGBA8/D32 classic render pass, monolithic graphics pipeline, and bindless texture/sampler descriptors from Alpha 4. Render an indexed 24-vertex/36-index textured rotating cube with FP32 shaders and per-face lighting.
- Acquire a swapchain image, render to RGBA8 + D32, transition color to transfer source, blit into actual swapchain format (usually BGRA8), transition to present, submit with acquire/present semaphores, present. Check transfer-destination usage and optimal-tiling blit source/destination support explicitly. No unsupported direct swapchain render-pass format assumptions.
- One frame in flight, explicit GPU wait and command-list retirement per frame for safe classic framebuffer lifetime. This deliberately favors validation over throughput. Recreate offscreen attachments on resolution changes; native swapchain handles window resize/recreation. Monitor accepted, out-of-date and fallback presents separately.

## Limits
Alpha 5 is not a game patch or D3D11 backend. No engine-wide pass/format expansion, native material shader conversion, MSAA, or s&box content. No game performance prediction. Hardware presentation, compilation and shader build of the **new** source are not verified in the authoring environment (no .NET 11 SDK, DXC or Windows GPU here). Actual hardware validation is performed by the supplied launcher on your laptop. Prior Alpha 4 log excerpt and host-only static checks are included under validation/. Source diff is from Alpha 4 (full source included); Facepunch license included.
