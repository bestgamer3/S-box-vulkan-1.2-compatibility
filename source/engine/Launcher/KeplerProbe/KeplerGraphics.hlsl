// Vulkan 1.2 / SPIR-V 1.5, full precision only.
[[vk::binding(62,4)]] Texture2D<float4> Images[];
[[vk::binding(29,4)]] SamplerState Samplers[];
struct Params { uint TextureIndex; uint SamplerIndex; uint Mode; float Depth; };
[[vk::push_constant]] Params P;
struct Input {
    [[vk::location(0)]] float2 Position : POSITION;
    [[vk::location(1)]] float2 UV : TEXCOORD0;
};
struct Varyings {
    float4 Position : SV_Position;
    [[vk::location(0)]] float2 UV : TEXCOORD0;
};
Varyings MainVs(Input v) {
    Varyings o;
    o.Position = float4(v.Position, P.Depth, 1);
    o.UV = v.UV;
    return o;
}
float4 MainPs(Varyings v) : SV_Target0 {
    if (P.Mode == 1) return float4(1,0,0,1);
    if (P.Mode == 2) return float4(0,0,1,0.5);
    return Images[P.TextureIndex].SampleLevel(Samplers[P.SamplerIndex], v.UV, 0);
}
