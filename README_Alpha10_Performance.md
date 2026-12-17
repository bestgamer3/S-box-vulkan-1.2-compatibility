# s&box Kepler Legacy Renderer — Alpha 10 Performance Edition

Experimental source build targeting the original supported s&box build and NVIDIA GT 750M (Kepler, Vulkan 1.2.175, 475.14). Alpha 8's geometry and shader compatibility, classic graphics path and Alpha 9's opt-in local Sandbox host code remain. Optimizations are not hardware-tested yet.

## Start here

1. Close s&box and any overlays such as Mirillis Action!. Extract the entire ZIP to its own writable folder.
2. Start Steam normally; use **START_SBOX_KEPLER.cmd**. Enter the same installed game root and separate test copy as in Alpha 8/9. The launcher builds the renderer using your existing .NET 11/Vulkan SDK setup, verifies exact original game hashes and API, runs cache and shader regression checks, and tests the video-cookie backup behavior before applying changes.
3. The Performance preset targets 1280x720 windowed at 60% internal render scale (approximately 768x432) with simple scaling. Test the same map for 60 seconds after shader warmup. Switch to Balanced if too blurry.
4. Close the game normally. The temporary renderer, optional engine patch, and original test-copy video settings are restored automatically. Never replace stock files manually.
5. Send Kepler_Alpha10.txt, Kepler_Alpha10_Performance.txt, Kepler_Alpha10_Renderer.txt, and recent GameLogs_.../sbox.log. Offline test: also send Kepler_Alpha10_LocalHost.txt.

## Launchers

| Launcher | Purpose |
|---|---|
| START_SBOX_KEPLER.cmd | Performance, GPU-driven, no requested validation |
| START_SBOX_KEPLER_BALANCED.cmd | 720p/80% internal resolution, medium texture quality |
| START_SBOX_KEPLER_QUALITY.cmd | 1080p/100%, high textures, medium shadows (slowest) |
| START_SBOX_KEPLER_CPU.cmd | Performance, CPU geometry fallback |
| START_SBOX_KEPLER_FSR1.cmd | Performance + experimental FSR1 spatial upsizing |
| START_SBOX_KEPLER_CACHE.cmd | Performance + isolated experimental persistent pipeline cache |
| START_SBOX_KEPLER_OFFLINE.cmd | Performance + experimental Alpha 9 local Sandbox host |
| START_SBOX_KEPLER_OFFLINE_CPU.cmd | Same local host, CPU geometry fallback |
| START_SBOX_KEPLER_DIAGNOSTIC.cmd | Keep current video settings, full Vulkan validation, no persistent cache |
| RESTORE_TEST_COPY.cmd | Recover engine, renderer and video cookies after interruption |
| REGRESSION_ALPHA5.cmd | Prior standalone hardware regression |

All performance modes keep the conservative -no-meshlets and -no-hiz-occlusion flags; GPU-driven retains -no-resident and -no-gpudriven-visibility. No unsupported features are enabled. Diagnostic mode is not an optimized run. To compare on matching settings, run from a Command Prompt in this folder:
```
START_SBOX_KEPLER.cmd -Diagnostic
START_SBOX_KEPLER_OFFLINE.cmd -Diagnostic
```
Use -WarmCache with offline/CPU launchers if desired. FSR1 is opt-in rather than forced, because its shaders may need more compatibility work on Kepler. The stock scaling path is the safer default. If FSR1 shows artifacts, return to the basic performance launcher.

## Presets

| Mode | Output | Internal scale | Texture | Shadows | Fog | Water |
|---|---|---|---|---|---|---|
| Performance | 1280x720 | 60% | Low | Low | Off | Low |
| Balanced | 1280x720 | 80% | Medium | Low | Off | Low |
| Quality | 1920x1080 | 100% | High | Medium | Low | Medium |

All three turn off MSAA/CMAA2, AO, SSR, depth of field, motion blur, bloom and vsync (tearing possible); windowed 720p/1080p is requested via verified engine flags. Low textures use the game's quality profile; a previous game log indicated one texture streaming convar was unknown, so an exact texture-memory cap is not guaranteed. The scale/fog/etc. are set through the game's video-cookie schema (config/video.json and its backup) in the separate test copy, not a global driver tweak. If the actual game ignores a preset, use its in-game video options and report the behavior. Settings changed within a preset session are intentionally temporary; use the diagnostic/Keep mode to retain your settings after the session.

## Pipeline cache experiment

This is opt-in, not required for fast mode. The launcher still asks the stock engine not to use its own cache; the modified Vulkan device instead uses the isolated directory inside this package, separated by renderer build SHA-256 and geometry mode, and filenames keyed by GPU, driver and pipeline-cache UUID. Generation 10001, checksum, atomic write and existing driver rejection fallback are retained; a 64 MiB per-file cap avoids oversized cache blobs on laptops. Old Alpha 8 and stock caches are not reused. Repeat the same map twice and check PERF CACHE LOAD/SAVED messages. Cache speedup is not guaranteed, especially if the driver does not grow the cache. A cache issue can be avoided by running the ordinary launcher.

## Measurements and limits

The renderer records intervals between accepted Vulkan presents, averaging every 120 intervals. FPS, average and worst interval (ms), actual output dimensions, driver budget/usage if supported, allocator usage/reservations, and cumulative pipeline creation time are written to the report. Intervals include CPU, GPU, present, loading and pauses and are not GPU-only timing. If driver_budget=False, VRAM usage may be unavailable; allocator statistics are not the total VRAM usage. For meaningful A/B comparisons, use the same map, camera path, window, temperature and warmup and disable recording overlays. No target FPS guaranteed.

Validation is not requested in performance mode to avoid overhead; this does NOT resolve the previous 56 validation errors. Do not assume a clean run without validation. Prefer diagnostic mode if you encounter corruption, missing geometry or crashes. No framebuffer lifetime, push-constant, render-pass synchronization or physics rewrite was attempted in this version: changing those without hardware verification risks regression. Alpha 9 local player-spawn behavior is still experimental and does not alter authentication/content access.

Original Steam installation is not intentionally modified; the launcher refuses mismatched builds. The video backup marker is in the separate copy's config/.kepler-alpha10-video; manual rollback restores both original cookies, including original absence. If interrupted during backup creation before any write, recovery refuses the incomplete marker; inspect it manually. Close the game before recovery.

Source code for renderer, optional engine patch, Windows launchers and regression fixtures included. Windows build/run and actual FPS improvements require user testing. No proprietary game binaries or assets are distributed. See README_Alpha9_Local.md and README_Alpha8_Release.md for earlier features and limitations.
