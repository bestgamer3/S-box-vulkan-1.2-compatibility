# s&box Kepler Legacy Renderer Alpha 7 — map and UI shader compatibility preview

## Run on Windows 11

Extract into a new folder. Close s&box, then run TEST_SBOX_ALPHA7.cmd. Enter the original Steam installation path, then press Enter to reuse the existing Alpha 6 test copy. If leftover backup files are detected, use RESTORE_TEST_COPY.cmd first. Original game files stay unchanged. Use the same .NET 11 and Vulkan SDK (1.4.370.0 previously worked).

Alpha 7 keeps the previous assembly/API, cache behavior and game file hash gates. If the Vulkan SDK's spirv-as/spirv-opt/spirv-val tools are installed, it also assembles and legalizes a synthetic half-pack/unpack shader before touching game files. If the smoke test fails, no game patch is applied. No unsupported original Float16 shader is submitted.

Test settings, then load a simple map, then close the game. Return Kepler_Alpha7.txt, Kepler_Alpha7_Renderer.txt, the game log, and a screenshot. If the log shows unmatched shader patterns, ShaderDumps_Alpha7 contains the exact shader modules from your installation for private diagnostic use. If asked, send only relevant original SPIR-V modules (not the whole game).

## Changes from Alpha 6b

The user's Alpha 6b log shows successful startup and at least 12,720 accepted presents. 39,906 repeated shader rejections concern 22 named variants. The map render thread explicitly threw on depth_only.shader_c MainVs; the UI/command list threw on downsample_cs. Sprite shaders and GPU-driven surface variants also needed native Float16. The device reports shaderFloat16=False. Vulkan reported 30 validation errors (10 each of storage image format capability, storage image variable, and incorrect old image layout).

- Use existing s&box switches -no-gpudriven, -no-meshlets, -no-hiz-occlusion to prefer regular vertex/fragment and CPU scene geometry paths.
- For native half packing/unpacking implemented as unsigned 16-bit conversion + bitcast + floating point conversion, replace the final conversion with GLSL.std.450 PackHalf2x16 or UnpackHalf2x16 (float32 arithmetic and uint32 packed data). The upper 16 bits of packing are zero; unpack reads the lower half. The original shader memory representation stays packed. The optimizer removes now-dead half conversions and unused capabilities. The rewritten module must pass spirv-val for Vulkan 1.2 and no longer declare Float16 before submission.
- Only exact scalar idioms are recognized. Arbitrary half arithmetic, vector or interface/storage layouts, and alternative compiler lowering are NOT rewritten. This may leave some shaders unresolved; output is cached by module hash to avoid repeated rewrites and diagnostic writes. No false GPU feature reporting.
- Log each distinct blocked module and save its original SPIR-V for subsequent analysis. The driver receives the original shader for shaders which do not require Float16.
- Log shader names using StorageImageReadWithoutFormat. No unsafe global substitution of image formats or fabricated feature bit. Storage-image errors and texture-layout mismatch remain separate issues; failed command lists may contribute to the layout mismatch, but that is not proven.
- Existing Alpha 6b cache overloads, backup/restore path, Vulkan classic render passes and framebuffers preserved.

The Vulkan SDK optimizer/validator is an external tool dependency. See https://github.com/KhronosGroup/SPIRV-Tools for tool documentation. This package contains source and a synthetic SPIR-V fixture, not game binaries or compiled game shaders.

## Status

Alpha 6b actually ran on the GT 750M. Alpha 7 is a proposed fix, reviewed statically only here: Windows .NET 11 compilation, the synthetic legalizer test, validation on actual game shader variants, and visible map/settings improvements have not yet been tested. The validator is device-independent; successful validation is not proof of support for every device capability or of semantic equivalence of arbitrary shaders. If the compiler emitted a different FP16 pattern, do not bypass the guard—send the new logs.
