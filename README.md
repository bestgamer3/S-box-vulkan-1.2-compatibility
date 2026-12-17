# s&box Kepler Legacy Renderer — Alpha 11 Native Edition

Unofficial community compatibility mod for NVIDIA GeForce GT 750M (GK107/Kepler, PCI 10DE:0FE4, Vulkan 1.2.175, NVIDIA 475.14), based on Facepunch's public MIT-licensed Borealis Vulkan renderer. Uses the tested Alpha 10 renderer source unchanged; Alpha 11 changes the launch/install workflow, not the rendering algorithms.

**Experimental community release.** The project tester reports that Alpha 11 native installation checks passed and the game runs successfully on their GT 750M laptop. Independent hardware and update-conflict testing is still pending. This release is not a precompiled DLL or standalone copy of s&box. Requires a legitimate installed, compatible Steam version of s&box.

## Install and launch (no duplicated game)

1. Install the matching Steam game, .NET 11 SDK *https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/sdk-11.0.101-windows-x64-installer* and Vulkan SDK *https://sdk.lunarg.com/sdk/download/1.4.370.0/windows/vulkansdk-windows-X64-1.4.370.0.exe* (including spirv-as, spirv-opt and spirv-val). Open Steam and let all s&box updates finish. Close the game, editor and recording overlays.
2. Extract this entire repository/release ZIP to a writable folder **outside the game installation**. Do not extract into bin.
3. Double-click **CHECK_GAME_VERSION.cmd** and choose your actual Steam installation. A typical path is `D:\SteamLibrary\steamapps\common\sbox`. Steam > Manage > Browse local files shows your path. Native mode checks appmanifest_590830.acf and the exact stock binaries before applying anything.
4. Double-click **START_SBOX_KEPLER.cmd** to build, check, temporarily install and launch the renderer directly in that actual folder. Use the extra launchers below for other settings. **No test-copy folder is requested in native mode.**
5. Keep the launcher open while playing. Do not start a second game instance or run Steam Verify/update the game while it is patched. Close the game normally to restore the stock files.
6. Use the Kepler launcher every time you want to play with the mod. The normal Steam Play button will run the stock game after restoration.

This is deliberately a **session-based native installation**, not a permanent DLL overwrite. It supplies the required launch flags and shader tools path, supports safer recovery, and does not require a second copy of the game. The build and backups use much less space than a second game.

## Game updates and addons

Steam updates the real installation normally when the game is closed and the patch has been restored. The launcher detects a different executable/engine/renderer hash and refuses to patch it. Do not bypass the check; send a version report and wait for a compatible update. **Alpha 11 does not automatically port the renderer to new engine/API versions.**

Install or download authorized addons and maps inside the real game as usual. The launcher no longer maintains a duplicate game library. s&box/Steam manage downloads and caches normally; the mod does not sync, copy or delete downloaded content. Availability still depends on game mode, account, network and installed content.

## Native launchers

| Launcher | Use |
|---|---|
| START_SBOX_KEPLER.cmd | Performance, 720p, 60% internal render scale |
| START_SBOX_KEPLER_BALANCED.cmd | 720p, 80% scale |
| START_SBOX_KEPLER_QUALITY.cmd | 1080p, 100% scale |
| START_SBOX_KEPLER_KEEP_SETTINGS.cmd | Your existing video settings; no video-cookie replacement |
| START_SBOX_KEPLER_CPU.cmd | CPU-driven geometry fallback |
| START_SBOX_KEPLER_FSR1.cmd | Experimental FSR1 |
| START_SBOX_KEPLER_CACHE.cmd | Experimental isolated pipeline cache |
| START_SBOX_KEPLER_OFFLINE.cmd | Alpha 9 experimental local-only Sandbox host branch |
| START_SBOX_KEPLER_OFFLINE_CPU.cmd | Local Sandbox + CPU geometry |
| START_SBOX_KEPLER_DIAGNOSTIC.cmd | Full validation, existing video settings, no persistent cache |
| PREPARE_NATIVE.cmd | Build/check only, no game assembly writes |
| CHECK_GAME_VERSION.cmd | Compatibility report only |
| RESTORE_NATIVE.cmd / UNINSTALL_NATIVE.cmd | Restore a previous interrupted native session |
| ARCHIVE_NATIVE_BACKUP.cmd | Preserve historical backups after Steam repairs an updated game |

Performance/Balanced/Quality temporarily override the supported video-cookie keys and restore original video configuration on exit. Video changes made during those sessions are intentionally reverted; use KEEP_SETTINGS to retain your settings. Actual game download folders are untouched.

Separate-copy fallback remains available via START_SBOX_KEPLER_TEST_COPY.cmd, START_SBOX_KEPLER_TEST_COPY_CPU.cmd, START_SBOX_KEPLER_TEST_COPY_OFFLINE.cmd and RESTORE_TEST_COPY.cmd. Do not point a test-copy launcher at the actual Steam installation as the copy destination.

## Recovery and uninstall

Normally the launcher restores original managed and ReadyToRun assemblies automatically. In normal native mode it patches only Borealis.Vulkan.dll and temporarily removes its corresponding ReadyToRun DLL from the load path. Optional offline mode also modifies the two Sandbox.Engine DLL paths. Stock bytes are saved in a small on-disk transaction journal inside the actual game directory, `.kepler-alpha11-native`. The launcher holds an exclusive Kepler session lock while active. The backup journal is written and verified before the patch is inserted.

If the PC crashes, the launcher is closed early, or a recovery warning appears:

1. Close s&box and the launcher. Run **RESTORE_NATIVE.cmd**.
2. If it reports an update/conflict, **do not copy old DLLs into an updated game**. In Steam use Properties > Installed Files > Verify integrity of game files. Wait until Steam finishes.
3. Run **ARCHIVE_NATIVE_BACKUP.cmd**, type ARCHIVE when prompted. It preserves the old backup journal and refuses to archive a still-patched or missing tracked renderer file. This is not a compatibility override; the updated game may require a new Kepler release.
4. If restoring earlier video settings is unwanted after a Steam repair, invoke ARCHIVE_NATIVE_BACKUP.cmd -KeepVideo. It keeps current video settings and archives the prior video backup.
5. Use CHECK_GAME_VERSION.cmd again. If you only want stock s&box, run Steam normally. After successful restoration you can remove the extracted mod folder and its local build/cache files. Don't delete the game itself.

The journal guards reject changed/unknown hashes and preserve backups for recovery. They cannot make simultaneous Steam/game writes fully race-proof; don't start updates, verify files or launch other instances during a Kepler session. If a journal is corrupt or recovery refuses, use Steam Verify and retain the journal for diagnosis. If Steam repaired all files and an incomplete journal or backup cannot be archived, move it manually outside the game only after verifying the files. Restore tools require write access; they never elevate privileges automatically.

## Compatibility and performance

- Tested target: GT 750M, Vulkan 1.2.175, driver 475.14. Alpha 10 user benchmark reported 26.9 FPS across mixed intervals and 36.1 FPS over two warmer intervals at 720p Performance profile. Not a controlled comparison or guaranteed gameplay FPS.
- Alpha 8 shader legalization and classic render-pass paths, Alpha 9's optional experimental local-host branch, Alpha 10 performance presets and telemetry retained.
- Full validation remains available; last Alpha 8 diagnostic had 56 validation errors. Performance mode does not request validation. No claim that existing shader, push-constant or synchronization errors are fixed.
- FSR1, pipeline caching, CPU geometry and offline mode are optional. Offline host support is restricted to the Sandbox mode and already available content; no entitlement/authentication changes.
- Exact hashes for the tested game build are in expected-game-sha256.json; the R2R Sandbox.Engine.dll guard is in Native-Session.ps1 and the local-host tool retains the prior stock hash. New versions are intentionally rejected.

See README_Alpha10_Performance.md, README_Alpha9_Local.md and README_Alpha8_Release.md for prior technical details. The complete modified renderer can be built locally; no game executable, proprietary game assemblies, assets, GPU driver or SDK binaries are distributed.

## Testing and bug reports

After a run, share these user-generated logs (review/redact local paths/account and server details before public posting):

- Kepler_Alpha11.txt
- Kepler_Alpha11_Renderer.txt
- Kepler_Alpha11_Performance.txt
- Kepler_Alpha11_Version.txt (version/update failures)
- Kepler_Alpha11_LocalHost.txt (local mode)
- Relevant excerpt of GameLogs_.../sbox.log

The launcher enforces the original assembly API/cache/legalizer checks and executes Windows-only synthetic native transaction tests on temporary fixture files before touching the installed game. Static package checks were run in the authoring environment; the project tester subsequently reported that Alpha 11 checks passed and the native game launch works. Detailed Alpha 11 logs and independent recovery/update-race results have not been provided. See validation/Alpha11_Static_Checks.txt. Run the diagnostic mode for any visual corruption.

## License and attribution

Based on the public s&box/Borealis source by Facepunch Studios Ltd. Original MIT license and third-party legal notices retained (LICENSE.md, game/thirdpartylegalnotices/). Unofficial community modification; not endorsed by Facepunch, Valve or NVIDIA. Do not redistribute the game's stock binaries, accounts, downloaded assets or private logs. See CONTRIBUTING.md for repository and release guidelines.
