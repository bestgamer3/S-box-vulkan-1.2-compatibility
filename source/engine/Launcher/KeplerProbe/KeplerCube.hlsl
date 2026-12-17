// Native Borealis bindless shader, Vulkan 1.2 / full precision.
[[vk::binding(62,4)]] Texture2D<float4> Images[];
[[vk::binding(29,4)]] SamplerState Samplers[];
struct Params {
    float4x4 ObjectToClip;
    float4 NormalRows[3];
    uint TextureIndex;
    uint SamplerIndex;
    float2 Pad;
};
[[vk::push_constant]] Params P;
struct Input {
    [[vk::location(0)]] float3 Position : POSITION;
    [[vk::location(1)]] float3 Normal : NORMAL;
    [[vk::location(2)]] float2 UV : TEXCOORD0;
};
struct Varyings {
    float4 Position : SV_Position;
    [[vk::location(0)]] float3 Normal : NORMAL;
    [[vk::location(1)]] float2 UV : TEXCOORD0;
};
Varyings CubeVs(Input v) {
    Varyings o;
    // Same row-vector C# matrix convention as upstream Borealis sample.
    o.Position=mul(P.ObjectToClip,float4(v.Position,1));
    o.Normal=v.Normal.x*P.NormalRows[0].xyz+v.Normal.y*P.NormalRows[1].xyz+v.Normal.z*P.NormalRows[2].xyz;
    o.UV=v.UV;
    return o;
}
float4 CubePs(Varyings v) : SV_Target0 {
    float3 c=Images[P.TextureIndex].SampleLevel(Samplers[P.SamplerIndex],v.UV,0).rgb;
    float light=0.28+0.72*saturate(dot(normalize(v.Normal),normalize(float3(.4,.8,1))));
    return float4(c*light,1);
}
