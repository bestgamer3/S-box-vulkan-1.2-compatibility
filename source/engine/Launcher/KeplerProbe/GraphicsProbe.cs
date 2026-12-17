using Borealis.Vulkan;
using System.Numerics;
using System.Runtime.InteropServices;

internal static class GraphicsProbe
{
    [StructLayout(LayoutKind.Sequential)]
    struct Vertex
    {
        public Vector2 Position, UV;
        public Vertex(float x, float y, float u, float v) { Position = new(x,y); UV = new(u,v); }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Constants
    {
        public uint TextureIndex, SamplerIndex, Mode;
        public float Depth;
    }
    internal static bool Run(Device device, string vsPath, string psPath, string outputPath)
    {
        const int size = 64;
        var vs = device.CreateShader(File.ReadAllBytes(vsPath), "Kepler VS");
        var ps = device.CreateShader(File.ReadAllBytes(psPath), "Kepler PS");
        var pipelineInfo = new GraphicsPipelineInfo
        {
            VertexShader = vs, VertexEntry = "MainVs", FragmentShader = ps, FragmentEntry = "MainPs",
            VertexBuffers = [new VertexBufferLayout(16)],
            Attributes = [new VertexAttribute(0,0,VertexFormat.Float2,0), new VertexAttribute(1,0,VertexFormat.Float2,8)],
            Topology = PrimitiveTopology.TriangleList, CullMode = CullMode.None,
            Samples = 1, ColorFormats = [Format.RGBA8Unorm], DepthFormat = Format.D32Float,
            DepthTest = true, DepthWrite = true, DepthCompare = CompareFunction.Less,
            Name = "Alpha4 opaque"
        };
        var opaque = device.CreateGraphicsPipeline(pipelineInfo);
        pipelineInfo.Blend = [BlendState.AlphaBlend];
        pipelineInfo.DepthWrite = false;
        pipelineInfo.Name = "Alpha4 alpha blended";
        var blend = device.CreateGraphicsPipeline(pipelineInfo);
        Console.WriteLine("CLASSIC GRAPHICS PIPELINES: PASS");

        Vertex[] vertices = [new(-.5f,-.5f,0,0), new(.5f,-.5f,1,0),
            new(.5f,.5f,1,1), new(-.5f,.5f,0,1)];
        ushort[] indices = [0,1,2,0,2,3];
        var vb = device.CreateBuffer(new BufferInfo { Size = vertices.Length*16, Usage = BufferUsage.Vertex, Name = "Quad vertices" });
        var ib = device.CreateBuffer(new BufferInfo { Size = indices.Length*2, Usage = BufferUsage.Index, Name = "Quad indices" });
        device.WriteBuffer<Vertex>(vb,vertices);
        device.WriteBuffer<ushort>(ib,indices);
        var tex = device.CreateTexture(TextureInfo.Texture2D(2,2,Format.RGBA8Unorm,name:"Cyan/yellow texture"));
        device.WriteTexture(tex,[0,255,255,255, 255,255,0,255, 0,255,255,255, 255,255,0,255]);
        var sampler = device.CreateSampler(SamplerInfo.Point());
        var color = device.CreateTexture(TextureInfo.RenderTarget(size,size,Format.RGBA8Unorm,name:"Alpha4 color"));
        var depth = device.CreateTexture(TextureInfo.RenderTarget(size,size,Format.D32Float,name:"Alpha4 depth"));
        var readback = device.CreateBuffer(new BufferInfo { Size = size*size*4, Memory = MemoryLocation.Readback, Name = "Graphics readback" });
        var ti = device.BindlessIndex(tex); var si = device.SamplerIndex(sampler);
        if (ti < 0 || si < 0) throw new Exception("No texture or sampler slot");
        Console.WriteLine($"Texture slot {ti}; sampler slot {si}");

        device.BeginFrame();
        var list = device.BeginCommandList(QueueType.Graphics, "Classic render passes");
        try
        {
        var depthStages = PipelineStage.EarlyFragmentTests | PipelineStage.LateFragmentTests;
        var depthAccess = MemoryAccess.DepthTargetRead | MemoryAccess.DepthTargetWrite;
        list.Barrier(TextureBarrier.Transition(color,ImageLayout.Undefined,ImageLayout.ColorTarget,
            PipelineStage.AllCommands,MemoryAccess.None,PipelineStage.ColorTargetOutput,MemoryAccess.ColorTargetWrite));
        list.Barrier(TextureBarrier.Transition(depth,ImageLayout.Undefined,ImageLayout.DepthTarget,
            PipelineStage.AllCommands,MemoryAccess.None,depthStages,depthAccess));

        // Pass 1: clear and draw textured indexed geometry, with near depth 0.25.
        list.BeginRendering([ColorTarget.Of(color,new Vector4(0,0,0,1))],DepthTarget.Of(depth,1));
        list.SetPipeline(opaque);
        list.SetVertexBuffer(0,vb); list.SetIndexBuffer(ib,IndexFormat.UInt16);
        list.PushConstants(new Constants { TextureIndex=(uint)ti,SamplerIndex=(uint)si,Mode=0,Depth=.25f });
        list.DrawIndexed(6);
        list.EndRendering();

        // Pass 2: same layouts but explicit memory dependency. LOAD both attachments.
        list.Barrier(TextureBarrier.Transition(color,ImageLayout.ColorTarget,ImageLayout.ColorTarget,
            PipelineStage.ColorTargetOutput,MemoryAccess.ColorTargetWrite,PipelineStage.ColorTargetOutput,
            MemoryAccess.ColorTargetRead|MemoryAccess.ColorTargetWrite));
        list.Barrier(TextureBarrier.Transition(depth,ImageLayout.DepthTarget,ImageLayout.DepthTarget,
            depthStages,MemoryAccess.DepthTargetWrite,depthStages,depthAccess));
        list.BeginRendering([ColorTarget.Of(color)],DepthTarget.Of(depth));
        list.SetPipeline(opaque);
        // Far red geometry must be rejected by the preserved depth.
        list.PushConstants(new Constants { TextureIndex=(uint)ti,SamplerIndex=(uint)si,Mode=1,Depth=.75f });
        list.DrawIndexed(6);
        // Near blue, alpha 0.5, restricted to right half of the quad.
        list.SetPipeline(blend);
        list.SetScissor(32,16,16,32);
        list.PushConstants(new Constants { TextureIndex=(uint)ti,SamplerIndex=(uint)si,Mode=2,Depth=.1f });
        list.DrawIndexed(6);
        list.EndRendering();

        list.Barrier(TextureBarrier.Transition(color,ImageLayout.ColorTarget,ImageLayout.CopySource,
            PipelineStage.ColorTargetOutput,MemoryAccess.ColorTargetWrite,PipelineStage.Transfer,MemoryAccess.TransferRead));
        list.CopyTextureToBuffer(color,0,0,readback);
        list.Barrier(new BufferBarrier { Buffer=readback,SourceStage=PipelineStage.Transfer,
            SourceAccess=MemoryAccess.TransferWrite,DestinationStage=PipelineStage.Host,DestinationAccess=MemoryAccess.HostRead });
        }
        catch
        {
            list.Discard();
            throw;
        }
        var point = device.Submit(list);
        device.Wait(point);
        if (!device.TryRecycle(list,point)) throw new Exception("Completed graphics list was not recycled");
        Console.WriteLine("CLASSIC RENDER PASSES + FRAMEBUFFER RETIREMENT: PASS");
        byte[] bytes = device.Map(readback).ToArray();
        int backgroundErrors=0, textureErrors=0, blendErrors=0;
        for (int y=0; y<size; y++)
        for (int x=0; x<size; x++)
        {
            int i=4*(y*size+x);
            bool interior = x>=16 && x<48 && y>=16 && y<48;
            if (!interior) { if (bytes[i]!=0 || bytes[i+1]!=0 || bytes[i+2]!=0 || bytes[i+3]!=255) backgroundErrors++; }
            else if (x<32) { if (bytes[i]!=0 || bytes[i+1]!=255 || bytes[i+2]!=255 || bytes[i+3]!=255) textureErrors++; }
            else if (Math.Abs(bytes[i]-128)>1 || Math.Abs(bytes[i+1]-128)>1 || Math.Abs(bytes[i+2]-128)>1 || bytes[i+3]!=255) blendErrors++;
        }
        Console.WriteLine($"Background mismatches: {backgroundErrors}/3072");
        Console.WriteLine($"Textured + depth rejection mismatches: {textureErrors}/512");
        Console.WriteLine($"Blended + preserve mismatches: {blendErrors}/512");
        // Top-down 24-bit BMP; width 64 makes each row naturally 4-byte aligned.
        using (var image = new BinaryWriter(File.Create(outputPath)))
        {
            image.Write((ushort)0x4D42); image.Write(54+size*size*3);
            image.Write(0); image.Write(54);
            image.Write(40); image.Write(size); image.Write(-size);
            image.Write((ushort)1); image.Write((ushort)24);
            image.Write(0); image.Write(size*size*3);
            image.Write(0); image.Write(0); image.Write(0); image.Write(0);
            for(int i=0;i<bytes.Length;i+=4)
            {
                image.Write(bytes[i+2]); image.Write(bytes[i+1]); image.Write(bytes[i]);
            }
        }
        File.WriteAllBytes(Path.ChangeExtension(outputPath,"rgba"),bytes);
        device.Destroy(readback); device.Destroy(color); device.Destroy(depth);
        device.Destroy(tex); device.Destroy(sampler); device.Destroy(vb); device.Destroy(ib);
        device.Destroy(opaque); device.Destroy(blend); device.Destroy(vs); device.Destroy(ps);
        device.BeginFrame(); // retire deferred resources and exercise reuse
        return backgroundErrors+textureErrors+blendErrors==0;
    }
}
