# Contributing to Kepler Legacy Renderer

This repository is an unofficial source-only compatibility mod.

- Make a branch for one change at a time. Preserve public/binary-compatible API signatures, Vulkan 1.2 path and original license notices.
- Never bypass game-build hash, Steam account/content checks or mandatory API validation to support a new version. Update compatibility only after inspecting matching public source and regression testing.
- Test default native install/restoration, an intentionally interrupted session, unsupported game version refusal, and test-copy fallback. Test both 720p and diagnostic modes on actual hardware when possible.
- Use validation/Check-Alpha11.py for package invariants and validation/Test-NativeSession.ps1 for synthetic Windows transaction tests; the launcher runs the latter before touching game assemblies.
- For public reports, redact account identifiers, authentication details, usernames, drive paths and private content; attach only relevant logs. Do not upload commercial game executables, original Steam DLLs, downloaded assets, generated shader dumps, driver binaries or cache blobs.
- Publish only source, scripts, docs, synthetic fixtures and licenses. Verify SHA256SUMS.txt and ZIP contents. Never describe an untested native installation as verified.
