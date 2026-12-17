# s&box Kepler Legacy Renderer Alpha 8 — geometry and sprite compatibility

The supplied Alpha 7 run passed the .NET build, all 4,286 existing API entries, cache behavior and the synthetic half-pack test. The user confirmed that settings/UI work and that sky, grass terrain and HUD are visible in Flatgrass, but geometry is still missing. Alpha 7 genuinely converted four downsample/frame-copy variants and stopped generating the old image-layout validation error. It still rejected nine GPU-driven surface variants and two sprite vertex variants; 20 storage-image validation errors remained.

## Test

1. Extract into a new folder. Close s&box.
2. Run **TEST_SBOX_ALPHA8.cmd**, choose the original installed game folder, and press Enter for the previous separate test copy. This is the GPU geometry experiment.
3. Open the same map (Flatgrass), wait for shaders to initialize, look around, try a prop and settings. Exit normally.
4. Send Kepler_Alpha8.txt, Kepler_Alpha8_Renderer.txt, the recent GameLogs_.../sbox.log and screenshot.
5. If it crashes, stays black or has severe geometry corruption, save the logs before running **TEST_SBOX_ALPHA8_CPU.cmd**. That retains the Alpha 7 CPU geometry configuration with the new sprite and vector compatibility changes. If shader failures remain, upload the relevant .original.spv/.original.spvasm files from ShaderDumps_Alpha8 as well.

Original Steam installation stays untouched; the launcher restores the copied renderer after exit. Existing original hash, API, cache and backup guards remain. Use RESTORE_TEST_COPY.cmd only if the previous run was interrupted and left backups. .NET 11 and Vulkan SDK tools are required for the legalizer.

## Implementation

- **Sprite fix:** Alpha 7 matched two scalar half-unpack conversions in each sprite variant. Its offline optimizer rejected the otherwise permitted SpriteData buffer layout at byte offset 12. The GT 750M diagnostic says scalarBlockLayout=YES and the device initialization copies and enables that feature. Alpha 8 passes --scalar-block-layout to both spirv-opt and spirv-val only when the actual logical device enabled scalarBlockLayout. The smoke test explicitly opts in to exercise the same validator behavior. No buffer layout is changed or validation bypassed.
- **Vector half conversion:** extend the Alpha 7 exact OpUConvert / OpBitcast / OpFConvert pattern to two-, three-, and four-component vectors. GPU-driven vertex fetch reads packed uint4 attributes and calls f16tof32(values) in game/core/shaders/sbox/gpu_driven.slangh. Where the compiled SPIR-V matches, unpack each lane using GLSL.std.450 UnpackHalf2x16, extract its low value and reconstruct the original float vector. Equivalent reverse pack pattern uses PackHalf2x16 per lane. Scalar behavior is retained. Actual compiler lowering may differ, so unmatched modules remain blocked, not blindly rewritten. Optimizer removes dead half code; validator must pass and Float16 capability must disappear before driver submission.
- New synthetic SPIR-V vector fixture uses a deliberately scalar-layout storage buffer (two vec3 fields at offsets 0 and 12) and round-trips uint4/half4 conversions. Both this and Alpha 7's scalar fixture must pass on Windows before installing the patched DLL.
- Re-enable regular GPU-driven geometry in the primary launcher to test whether static map meshes now draw. Disable resident lists, visibility-ID optimization, meshlets and Hi-Z occlusion while testing. An explicit CPU launcher keeps the known Alpha 7 configuration.
- Increased bounded diagnostics for depth render passes and graphics pipeline creation, including map pipelines. Disassemble original SPIR-V for zero-match variants (if spirv-dis.exe is available).

## Limitations

Geometry restoration is not yet confirmed. Alpha 8 is a candidate based on the exact shader errors, source shader code and actual hardware configuration, not a validated visual fix. Storage-image read-without-format errors remain independent; do not fake support or arbitrarily change image formats. In-game validation remains enabled. No unsupported Float16 module is deliberately submitted. The Linux packaging environment has no .NET 11 runtime, Vulkan SDK Windows tools, or GT 750M, so compilation, synthetic tests and actual visual correctness must be checked on the user's machine. The prior recorded Alpha 7 evidence is included in validation/Alpha7_Hardware_Summary.txt.

Khronos SPIR-V Tools documentation: https://github.com/KhronosGroup/SPIRV-Tools (scalar-block-layout is supported by both optimizer and validator).
