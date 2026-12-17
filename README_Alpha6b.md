# s&box Kepler Legacy Renderer — Alpha 6b (game integration compatibility fix)

Target: original supplied Windows x64 s&box build, NVIDIA GeForce GT 750M (PCI 10DE:0FE4), Vulkan 1.2.175. This is a native-game managed RHI integration, **not** a second sample executable. It builds the modified Borealis.Vulkan assembly used by s&box. It is not yet a playable or verified game release.

## Alpha 6b changes

The Alpha 6 hardware log shows that the renderer built without warnings or errors, matched the supplied game hashes and assembly identity, and missed two of the 4,286 baseline API entries. The game was not launched. Alpha 6b restores the exact original two-argument static Save and Load signatures in PipelineCacheFile. They delegate to the current, generation-zero cache implementation: checksum validation, corruption reporting, cache misses, and atomic replacement are preserved. Older cache file versions are treated as misses, not read as the new format.

The mandatory API guard now also tests both overloads directly against the built DLL using strongly typed reflection delegates and isolated temporary cache files. It refuses to install if either metadata or behavior checks fail. The hardware renderer path, opt-in flags, backup names, and test-copy marker are unchanged. See validation/Alpha6_Hardware_Log.txt and CHANGES_ALPHA6B.diff.

## Test on Windows 11

1. Extract this ZIP into a new writable folder. Use the .NET 11 SDK already used for Alpha 5.
2. Start Steam normally, close all s&box instances. Launch **TEST_SBOX_ALPHA6B.cmd**.
3. Paste the folder containing your installed **sbox.exe**, not its bin folder.
4. Accept the default separate test-copy path or enter a new folder on another drive with sufficient free space for the full game. The script copies the install (not only bin), checks the exact executable and renderer/engine DLL hashes, and verifies metadata API compatibility against the original DLL.
5. It temporarily replaces the IL renderer in the test copy, removes the matching stock ReadyToRun renderer from its load path, disables ReadyToRun for this process, then starts the copied sbox.exe with `-kepler -novr` and Vulkan validation. Allow the game to start; note any error or menu and then close it. If Steam redirects to its registered install, the renderer trace will not show entry. Stop the test if that happens.
6. Send **Kepler_Alpha6b.txt** and **Kepler_Alpha6b_Renderer.txt** (if created), a screenshot of the result, and any useful recent game log from the GameLogs_... folder. Review logs for private information before sharing.
7. The original installation is not patched. After the game exits the test-copy renderer is restored; if the launcher was interrupted, use RESTORE_TEST_COPY.cmd and enter the test copy folder.

If the game was updated since the supplied bin(1).zip/sbox.exe, the launcher refuses to patch it. Send the version mismatch log and updated executable and managed renderer/engine assemblies instead of bypassing the guard.

Optional switches:
- `TEST_SBOX_ALPHA6B.cmd -BuildOnly`: build only; no game copy or run.
- `TEST_SBOX_ALPHA6B.cmd -GameRoot "D:\SteamLibrary\steamapps\common\sbox" -TestRoot "D:\sbox-kepler-alpha6"`: specify paths explicitly.
- `TEST_SBOX_ALPHA6B.cmd -NoSyncValidation`: diagnostic comparison if synchronization validation is too slow; basic validation remains requested.
- `REGRESSION_ALPHA5.cmd`: repeat the prior standalone compute, offscreen graphics and 720p/1080p window smoke tests using the new renderer source. Requires Vulkan SDK and DXC as before. BUILD_AND_TEST.cmd and RUN_WINDOW_ONLY.cmd remain standalone regression launchers.

## What is changed

- Device picks the Vulkan 1.2 GT 750M path when the process receives `-kepler` or its opt-in environment flag. No global Vulkan loader or driver changes.
- Existing KHR synchronization2 and EXT dynamic-state aliases are retained. No fake Vulkan 1.3 feature reports.
- Multiple color attachments (including sRGB and swapchain formats), depth-only/stencil and attachment-less scopes, compatible monolithic vertex/fragment graphics pipelines, and frame-retired classic framebuffers/render passes. Same-layout barriers order split render scopes. Inline resolve and read-only depth are explicitly rejected for now; the ordinary engine backend uses separate resolve commands and writable depth.
- Suspended/resumed dynamic scopes map to independent classic passes, preserving attachment contents; game BackendContext already requests LOAD on continuation.
- Mesh shaders, graphics pipeline libraries, background pipeline construction, device diagnostics/counters, optional DLSS device extensions and disk renderer pipeline cache are disabled for this mode. MSAA is advertised as single sample for the first test. Other normal renderer capabilities remain actual device-derived values.
- Shader module preflight identifies unsupported Float16 or SPIR-V newer than 1.5. It DOES NOT rewrite shaders or fake support. Shader source and ABI-aware FP32 recompilation are a next step if required.

## What the trace tells us

| Marker | Meaning |
|---|---|
| DEVICE ENTRY | Patched code was actually entered in the launched process. |
| ADAPTER | Exact GPU and Vulkan driver selected. |
| LOGICAL DEVICE CREATED | Vulkan device creation successful. |
| DEVICE SETUP COMPLETE | Internal RHI setup, descriptors and memory initialized. |
| SHADER / SHADER BLOCKED | Shader ingestion progress or explicit compatibility blocker. |
| GRAPHICS PIPELINE / CLASSIC PASS | Real engine graphics pipeline built / classic pass recorded. |
| PRESENT ACCEPTED | Vulkan presentation accepted; not proof that the menu is visible or correct. |
| VALIDATION Error | Actual Vulkan validation complaint, inspect before continuing. |

## Validation status

Alpha 5's real GT 750M run is included in validation/Alpha5_Hardware_Log.txt: 120 accepted presents and zero validation errors, both resolutions and prior exact pixel tests passed. Alpha 6 compiled successfully on your machine, but the API check stopped it before launch. Alpha 6b has undergone static review only. This Linux packaging environment has no .NET 11 SDK, Windows game runtime or GT 750M, so the new DLL build, complete metadata and cache behavior checks, patched launch, and render-pass paths must be verified on your machine. No Alpha 6b hardware success log is fabricated. The game may stop before the menu (e.g., FP16 shader use, missing descriptor features, Steam redirection or ABI incompatibility).

The copy workflow is deliberately conservative but it is not an OS sandbox: s&box/Steam may still access normal user caches, accounts, settings or services. The launcher attempts to restore the prior FACEPUNCH_ENGINE user variable if the game changes it to the copy. Use a local test, not multiplayer, until verified.

Source derived from the supplied public s&box source and the Alpha 5 modifications. The package contains no proprietary game binaries or assets. LICENSE.md is retained. See CHANGES_ALPHA6.diff for the delta from Alpha 5 and README_Alpha5_Regression.md for the standalone regression controls.
