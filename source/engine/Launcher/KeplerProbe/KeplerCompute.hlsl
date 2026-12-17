// Alpha 3: exercise Borealis's own bindless storage table (set 4, binding 190).
[[vk::binding(190,4)]] [[vk::image_format("rgba8")]] RWTexture2D<float4> Images[];
struct Params { uint Index; uint Width; uint Height; uint Pad; };
[[vk::push_constant]] Params P;
[numthreads(8,8,1)]
void MainCs(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= P.Width || id.y >= P.Height) return;
    bool odd = ((id.x / 8 + id.y / 8) & 1) != 0;
    Images[P.Index][id.xy] = odd ? float4(1,0,0,1) : float4(0,1,1,1);
}
