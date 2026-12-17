# s&box Kepler Legacy Renderer — Alpha 9 Local Sandbox experiment

**Experimental source build, not yet Windows-runtime verified.** Uses the unchanged Alpha 8 Borealis Vulkan renderer for NVIDIA GT 750M, Vulkan 1.2.175, driver 475.14. Alpha 8 latest logs confirmed successful build, API/cache/shader checks, and frame presentation; lobby creation failed and 56 Vulkan validation errors were logged. This experiment addresses the local host lifecycle only; it does not fix those Vulkan errors or guarantee offline access to the Steam game or any content.

## Quick start

1. Extract the entire ZIP to a new writable directory. Close s&box and Mirillis Action!/other capture overlays. Keep your legitimate Steam installation and its already-installed game content.
2. Run **START_SBOX_KEPLER_OFFLINE.cmd**. Use the same .NET 11 SDK and Vulkan SDK as Alpha 8.
3. Enter the original Steam game folder containing sbox.exe. Enter the existing Alpha 6/8 separate test-copy path, or choose a new one with room for the full game. Press Enter for the same default as before.
4. Let the launcher compile, run the mandatory renderer and hash checks, and prepare the local-only managed engine modification. If any check fails, it refuses to launch the modified files.
5. In the game menu, load **Sandbox (facepunch.sandbox)** from your existing local content. Prefer the Solo option if shown. Start with the map that previously left you stuck. Do not join a remote lobby while testing.
6. Check mouse look, WASD, jump, HUD and respawn. Leave to menu, load the same map again, and test a second installed map. Close the game normally.

The local switch is limited to Sandbox lobby hosting, not a universal offline mode. Steam/game license, Steam initialization, account and package/content access checks are not changed. If the game or map is unavailable offline for independent reasons, this build cannot make it available. It does not emulate Steam or spoof an account. It does not create a networking socket for the patched local lobby branch; other game modes/online services retain their existing behavior. For strictly disconnected operation, use your normal offline connection settings; the launcher itself does not disable the network.

## Launchers

- START_SBOX_KEPLER_OFFLINE.cmd — local Sandbox with Alpha 8 GPU-driven geometry.
- START_SBOX_KEPLER_OFFLINE_CPU.cmd — same local test with CPU-driven geometry fallback.
- START_SBOX_KEPLER.cmd / START_SBOX_KEPLER_CPU.cmd — unchanged renderer functionality, stock engine, normal online behavior.
- RESTORE_TEST_COPY.cmd — recover stock engine and renderer after an interrupted test.
- BUILD_RENDERER_ONLY.cmd — renderer DLL compilation only.
- REGRESSION_ALPHA5.cmd — previous standalone graphics regression.

The original installation is not intentionally modified. The separate test copy temporarily receives the engine and renderer IL assemblies; corresponding stock ReadyToRun assemblies are removed from their load paths and restored on exit. Both stock engine DLL hashes are checked in local mode. Close s&box before any restore. Do not bypass mismatches after a Steam update.

## Diagnostics to return

- Kepler_Alpha9.txt — compilation, version checks, local patch tool result and rollback.
- Kepler_Alpha9_LocalHost.txt — a marker if the local host branch ran. This is **not proof of spawn**.
- Kepler_Alpha9_Renderer.txt — renderer logs.
- GameLogs_.../sbox.log — game log.
- Does WASD/mouse look work? Does a second map and respawn work?

Review logs for sensitive information before sharing. A local marker plus inability to move requires further scene/player diagnosis. A validation exit code 2 can still coexist with successful gameplay; it is not a clean Vulkan pass.

## Implementation

The public source's Networking.CreateLobbyAsync sets System to a NetworkSystem and calls InitializeHost, then attempts SteamLobbySocket.Create. Failure tears down the host. Scene completion normally uses OnLoadedScene -> OnSceneLoaded -> GameSystem.OnJoined -> GameManager.OnActive -> SpawnPlayer.

The source-equivalent Alpha 9 change is in CHANGES_ALPHA9_LOCAL.diff. Rather than rebuilding the entire engine/native dependency chain, the included LocalHostPatch tool (complete source, tools/LocalHostPatch) uses the installed stock Mono.Cecil to edit only the compiler state machine for CreateLobbyAsync. It verifies the exact original engine SHA-256 and expected method/async/branch structure, and rejects unexpected layouts. With an explicit process-local opt-in and exact Sandbox game identity, after normal host initialization, it skips the Steam socket call and the local TCP listener setup, sets the public max players value to 1, then uses the original success return. The stock path remains in the method. No account, package, or entitlement code is changed.

Source and static packaging checks only: this environment lacks the .NET 11 toolchain and Windows GT 750M runtime. Actual engine rewrite, compilation and local player spawn must be validated on the user's laptop. It may refuse the original state-machine shape rather than patch it if the assumed IL is different. The engine patch is intentionally narrow and reversible.

See README_Alpha8_Release.md for prior renderer details, source/, validation/ and CHANGES_ALPHA*.diff for all previous tests and development history. This is an unofficial community mod based on Facepunch's public MIT-licensed source; no game binaries or assets are distributed.
