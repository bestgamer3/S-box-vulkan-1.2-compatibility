# s&box Kepler Legacy Renderer — Alpha 8 Community Release

Unofficial Windows x64 compatibility mod for NVIDIA GeForce GT 750M (GK107/Kepler, PCI 10DE:0FE4), using Vulkan 1.2.175 and the tested 475.14 driver. Based on the Alpha 8 source revision that the project tester reports now renders correctly in-game. No renderer code was changed for this release packaging.

## Quick start

1. Install the matching original Steam version of s&box, .NET 11 SDK (11.0.101 was used during development), and the Vulkan SDK with spirv-as, spirv-opt and spirv-val. Vulkan SDK 1.4.370.0 was used during development; the GPU driver itself only needs Vulkan 1.2 with the required extensions. These dependencies are not included.
2. Extract this entire ZIP into a writable folder. Open Steam normally and close any s&box instance.
3. Double-click **START_SBOX_KEPLER.cmd**.
4. Enter the original game folder containing sbox.exe (not bin). Press Enter for the separate test-copy folder, or choose a new destination with enough disk space for a full copy of the game.
5. The launcher compiles the modified Borealis renderer, checks the original game hashes and all original assembly API entries, runs cache and SPIR-V compatibility tests, temporarily installs the renderer in the copy, and launches the game. Let the initial shader warmup finish.
6. Close the game normally. The launcher restores the copied stock renderer automatically. Run START_SBOX_KEPLER.cmd again for subsequent sessions.

### Alternative launchers

| File | Purpose |
|---|---|
| START_SBOX_KEPLER.cmd | Main Alpha 8 GPU-driven geometry mode |
| START_SBOX_KEPLER_CPU.cmd | CPU-driven geometry fallback if GPU mode fails |
| BUILD_RENDERER_ONLY.cmd | Compile the modified DLL to build-alpha8/Borealis.Vulkan.dll without game installation or launch |
| RESTORE_TEST_COPY.cmd | Restore stock renderer if an interrupted run left backups |
| REGRESSION_ALPHA5.cmd | Standalone compute, textured geometry and 720p/1080p swapchain regression smoke |
| TEST_SBOX_ALPHA8.cmd / TEST_SBOX_ALPHA8_CPU.cmd | Original development launchers (same implementation) |

The original Steam game installation is never intentionally patched. The separate game copy may be reused. As with the development build, s&box and Steam can still use ordinary account/settings/cache locations; this is not a sandbox. Do not delete the original game to save disk space. If the launcher reports leftover backups, use the restore script before restarting. Close the game before restoring.

### Troubleshooting

- **Version mismatch:** The package deliberately supports only the original game build represented by expected-game-sha256.json. Do not bypass the hash/API checks after a Steam update; a new compatible build must be prepared.
- **Build missing:** Check that the .NET 11 SDK is installed and that dotnet is available on PATH.
- **Shader failures:** Confirm that VULKAN_SDK points to the Vulkan SDK and its Bin folder contains the SPIR-V tools. The first shader warmup may take time; an unsupported shader is never silently marked as FP16-capable.
- **Black screen or missing geometry:** Close the game, then try START_SBOX_KEPLER_CPU.cmd.
- **Report issues:** Keep Kepler_Alpha8.txt, Kepler_Alpha8_Renderer.txt and, if available, recent GameLogs_.../sbox.log. Review the logs and shader dumps for personal or game-specific information before sharing. These files are generated locally, not included from the latest tester session.
- **Restore:** Run RESTORE_TEST_COPY.cmd and enter the path of the separate test copy. Original Steam files normally need no restoration.

## Features

- Core Vulkan 1.2 classic render passes, framebuffer lifetime management and monolithic graphics pipelines.
- Win32 swapchain presentation, compute and textured graphics.
- Alpha 6b binary-compatible cache overloads and API validation.
- Packed scalar/vector half-float shader conversion with actual scalar-block-layout feature detection and external Vulkan 1.2 SPIR-V validation.
- GPU-driven geometry option with resident lists, meshlets, Hi-Z occlusion and visibility-ID optimization reduced for compatibility.
- CPU fallback, validation diagnostics, shader failure dumps and guarded rollback.

## Release status and compatibility limits

This is a **source release**, not a precompiled DLL or standalone copy of s&box. The launcher compiles the exact Alpha 8 source locally. Alpha 5's hardware regression and Alpha 7's actual game logs are represented in validation/. The tester reported that Alpha 8 fixed the remaining visual issues; a fresh full Alpha 8 runtime trace was not supplied, so no claim of zero validation errors, all-map compatibility, or specific FPS is made. Storage-image read-without-format issues were not resolved in the Alpha 7 trace and remain a known potential limitation. The target is the GT 750M on the stated driver and game build; other Kepler GPUs or future builds are not verified. Use at your own risk.

## Package layout and credits

- source/engine/Borealis.Vulkan: complete modified renderer project.
- source/engine/Launcher/KeplerProbe: standalone hardware regression sources.
- tools/ApiCheck: binary metadata, cache behavior and shader legalizer checks.
- validation/: synthetic SPIR-V fixtures, static check scripts and historical hardware evidence with local paths removed.
- CHANGES_ALPHA*.diff and README_Alpha*_Development/Regression files: development history and technical reference.

Unofficial community modification, based on public s&box/Borealis code from Facepunch Studios Ltd. Retains the original MIT license and third-party notices. No proprietary game executable, game assets, driver, or external SDK binaries are included. Not endorsed by Facepunch or NVIDIA.
