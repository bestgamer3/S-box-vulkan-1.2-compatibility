using Borealis.Vulkan;
using System.Numerics;
using System.Runtime.InteropServices;

internal sealed class CubeScene : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Vertex
    {
        public Vector3 Position,Normal;
        public Vector2 UV;
        public Vertex(Vector3 p,Vector3 n,Vector2 uv) { Position=p; Normal=n; UV=uv; }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Constants
    {
        public Matrix4x4 Mvp;
        public Vector4 Row0,Row1,Row2;
        public uint Texture,Sampler;
        public Vector2 Pad;
    }
    readonly Device device;
    readonly ShaderHandle vs,ps;
    readonly PipelineHandle pipeline;
    readonly BufferHandle vb,ib;
    readonly TextureHandle texture;
    readonly SamplerHandle sampler;
    bool disposed;

    internal CubeScene(Device device,string vsPath,string psPath)
    {
        this.device=device;
        if(Marshal.SizeOf<Vertex>()!=32 || Marshal.SizeOf<Constants>()!=128) throw new Exception("Cube vertex/push ABI mismatch");
        vs=device.CreateShader(File.ReadAllBytes(vsPath),"Cube vertex");
        ps=device.CreateShader(File.ReadAllBytes(psPath),"Cube fragment");
        pipeline=device.CreateGraphicsPipeline(new GraphicsPipelineInfo {
            VertexShader=vs,VertexEntry="CubeVs",FragmentShader=ps,FragmentEntry="CubePs",
            VertexBuffers=[new VertexBufferLayout(32)],
            Attributes=[new VertexAttribute(0,0,VertexFormat.Float3,0),new VertexAttribute(1,0,VertexFormat.Float3,12),new VertexAttribute(2,0,VertexFormat.Float2,24)],
            Topology=PrimitiveTopology.TriangleList,CullMode=CullMode.None,
            ColorFormats=[Format.RGBA8Unorm],DepthFormat=Format.D32Float,Samples=1,
            DepthTest=true,DepthWrite=true,DepthCompare=CompareFunction.Less,Name="Alpha5 cube"
        });
        var vertices=new List<Vertex>(); var indices=new List<ushort>();
        Vector3[] normals=[Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ];
        foreach(var n in normals)
        {
            var u=MathF.Abs(n.Y)>.5f?Vector3.UnitX:Vector3.Cross(Vector3.UnitY,n);
            var v=Vector3.Cross(n,u);
            ushort i=(ushort)vertices.Count;
            vertices.Add(new((n-u-v)*.5f,n,new(0,1)));
            vertices.Add(new((n+u-v)*.5f,n,new(1,1)));
            vertices.Add(new((n+u+v)*.5f,n,new(1,0)));
            vertices.Add(new((n-u+v)*.5f,n,new(0,0)));
            indices.AddRange([i,(ushort)(i+1),(ushort)(i+2),i,(ushort)(i+2),(ushort)(i+3)]);
        }
        vb=device.CreateBuffer(new BufferInfo {Size=vertices.Count*32,Usage=BufferUsage.Vertex,Name="Cube vertices"});
        ib=device.CreateBuffer(new BufferInfo {Size=indices.Count*2,Usage=BufferUsage.Index,Name="Cube indices"});
        device.WriteBuffer<Vertex>(vb,vertices.ToArray()); device.WriteBuffer<ushort>(ib,indices.ToArray());
        texture=device.CreateTexture(TextureInfo.Texture2D(128,128,Format.RGBA8Unorm,name:"Blue-orange checker"));
        byte[] pixels=new byte[128*128*4];
        for(int y=0;y<128;y++) for(int x=0;x<128;x++)
        {
            int i=(y*128+x)*4; bool light=((x/16+y/16)&1)==0;
            pixels[i]=(byte)(light?40:240); pixels[i+1]=(byte)(light?185:125); pixels[i+2]=(byte)(light?245:30); pixels[i+3]=255;
        }
        device.WriteTexture(texture,pixels);
        sampler=device.CreateSampler(SamplerInfo.Point());
        Console.WriteLine($"CUBE GRAPHICS PIPELINE: PASS; vertices={vertices.Count}; indices={indices.Count}; texture={device.BindlessIndex(texture)}");
    }

    internal void Draw(CommandList list,TextureHandle color,TextureHandle depth,int width,int height,float angle,float yaw,float pitch,float distance)
    {
        var world=Matrix4x4.CreateRotationX(angle*.55f)*Matrix4x4.CreateRotationY(angle);
        var eye=new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Cos(yaw)*MathF.Cos(pitch))*distance;
        var view=Matrix4x4.CreateLookAt(eye,Vector3.Zero,Vector3.UnitY);
        var projection=Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI/3,width/(float)height,.1f,100f);
        list.BeginRendering([ColorTarget.Of(color,new Vector4(0,0,0,1))],DepthTarget.Of(depth,1));
        list.SetPipeline(pipeline); list.SetVertexBuffer(0,vb); list.SetIndexBuffer(ib,IndexFormat.UInt16);
        list.PushConstants(new Constants {
            Mvp=world*view*projection,
            Row0=new(world.M11,world.M12,world.M13,0),Row1=new(world.M21,world.M22,world.M23,0),Row2=new(world.M31,world.M32,world.M33,0),
            Texture=(uint)device.BindlessIndex(texture),Sampler=(uint)device.SamplerIndex(sampler),Pad=default
        });
        list.DrawIndexed(36); list.EndRendering();
    }
    public void Dispose()
    {
        if(disposed) return; disposed=true;
        device.Destroy(pipeline); device.Destroy(vs); device.Destroy(ps);
        device.Destroy(vb); device.Destroy(ib); device.Destroy(texture); device.Destroy(sampler);
    }
}
