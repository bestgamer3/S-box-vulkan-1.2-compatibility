using Borealis.Vulkan;
using System.Diagnostics;
using System.Numerics;
using System.Threading;

internal static class WindowProbe
{
    static int errors;
    static double MiB(long b)=>b/1048576.0;
    // The explicit offscreen RGBA8 target remains the Alpha 4 render-pass format.
    // Swapchain formats are handled by a checked transfer blit rather than assuming RGBA.
    internal static int Run(string[] args)
    {
        errors=0;
        if(args.Length<4) { Console.WriteLine("Usage: --window cube.vs.spv cube.ps.spv output-directory [--smoke]"); return 3; }
        bool smoke=args.Contains("--smoke");
        bool immediate=args.Contains("--immediate");
        bool noSyncValidation=args.Contains("--no-sync-validation");
        Console.WriteLine($"s&box Kepler Alpha 5 window test; smoke={smoke}; validation enabled (sync={!noSyncValidation})");
        try
        {
            using var window=new Win32Window(1280,720);
            using var device=Device.Create(new DeviceOptions {
                ApplicationName="s&box Kepler Alpha 5",
                KeplerComputeProbe=true,Presentation=true,MeshShaders=false,PipelineLibraries=false,
                PreferredAdapter="GT 750M",FramesInFlight=1,GpuCounters=null,
                Validation=true,SynchronizationValidation=!noSyncValidation,
                InstanceExtensions=["VK_KHR_surface","VK_KHR_win32_surface"],
                Message=m=> {
                    Console.WriteLine($"[{m.Severity}] {m.Id}: {m.Text}");
                    if(m.Severity==MessageSeverity.Error) Interlocked.Increment(ref errors);
                }
            });
            Console.WriteLine($"Adapter: {device.Adapter}; PCI {device.Adapter.VendorId:X4}:{device.Adapter.DeviceId:X4}; validation={device.ValidationEnabled}");
            if(!device.SupportsBlitFrom(Format.RGBA8Unorm)) throw new Exception("RGBA8 blit-source format not supported");
            if(!device.Supports(Format.D32Float,TextureUsage.DepthTarget)) throw new Exception("D32 depth target not supported");
            var client=window.ClientSize;
            using var chain=device.CreateSwapChain(new SwapChainInfo {
                Surface=SurfaceSource.Win32(window.Instance,window.Handle), Width=client.Width,Height=client.Height,
                PresentMode=immediate?PresentMode.Immediate:PresentMode.Fifo,Linear=true,ImageCount=2
            });
            Console.WriteLine($"WIN32 SWAPCHAIN CREATED: {chain.Width}x{chain.Height}; {chain.Format}; {chain.PresentMode}; {chain.ImageCount} images");
            using var cube=new CubeScene(device,args[1],args[2]);
            var output=Path.GetFullPath(args[3]); Directory.CreateDirectory(output);
            TextureHandle color=default,depth=default;
            int width=0,height=0,wantedHeight=720;
            bool rendered=false,paused=false;
            float yaw=.55f,pitch=.35f,distance=3.2f,angle=.45f;
            int frames720=0,frames1080=0,frames=0,resizeCount=0;
            var verified=new Dictionary<int,bool>();
            var timer=Stopwatch.StartNew(); double last=0,reportStart=0;
            int reportFrames=0;
            double sumMs=0,maxMs=0;
            int lastClientWidth=client.Width,lastClientHeight=client.Height;
            var depthStages=PipelineStage.EarlyFragmentTests|PipelineStage.LateFragmentTests;
            var depthAccess=MemoryAccess.DepthTargetRead|MemoryAccess.DepthTargetWrite;
            try
            {
                while(!window.Closed)
                {
                    if(smoke && timer.Elapsed.TotalSeconds>180) { Console.WriteLine("SMOKE TIMEOUT"); break; }
                    window.Pump();
                    while(window.TryKey(out int key))
                    {
                        if(key==27) window.RequestClose();
                        else if(key==0x70 || key=='1') wantedHeight=720;
                        else if(key==0x71 || key=='2') wantedHeight=1080;
                        else if(key==0x7A) window.ToggleFullscreen();
                        else if(key==' ') paused=!paused;
                        else if(key=='R') {yaw=.55f;pitch=.35f;distance=3.2f;angle=.45f;}
                        else if(key=='V') chain.SetPresentMode(chain.PresentMode==PresentMode.Fifo?PresentMode.Immediate:PresentMode.Fifo);
                    }
                    if(window.Closed) break;
                    if(device.IsLost) throw new Exception("Vulkan device lost");
                    client=window.ClientSize;
                    if(client.Width==0 || client.Height==0) { Thread.Sleep(30); last=timer.Elapsed.TotalSeconds; continue; }
                    if(client.Width!=lastClientWidth || client.Height!=lastClientHeight)
                    {
                        chain.Resize(client.Width,client.Height);
                        lastClientWidth=client.Width; lastClientHeight=client.Height; resizeCount++;
                        Console.WriteLine($"WINDOW RESIZE: {chain.Width}x{chain.Height}, format {chain.Format}");
                    }
                    if(height!=wantedHeight)
                    {
                        device.WaitIdle();
                        if(color.IsValid) device.Destroy(color);
                        if(depth.IsValid) device.Destroy(depth);
                        height=wantedHeight; width=height==720?1280:1920;
                        color=device.CreateTexture(TextureInfo.RenderTarget(width,height,Format.RGBA8Unorm,name:"Alpha5 color"));
                        depth=device.CreateTexture(TextureInfo.RenderTarget(width,height,Format.D32Float,name:"Alpha5 depth"));
                        rendered=false;
                        Console.WriteLine($"RENDER RESOLUTION: {width}x{height}");
                    }
                    double now=timer.Elapsed.TotalSeconds;
                    float dt=(float)Math.Clamp(now-last,0,.1); last=now;
                    if(window.Down('A') || window.Down(0x25)) yaw-=dt*1.3f;
                    if(window.Down('D') || window.Down(0x27)) yaw+=dt*1.3f;
                    if(window.Down(0x26)) pitch+=dt;
                    if(window.Down(0x28)) pitch-=dt;
                    if(window.Down('W')) distance-=dt*1.7f;
                    if(window.Down('S')) distance+=dt*1.7f;
                    pitch=Math.Clamp(pitch,-1.3f,1.3f); distance=Math.Clamp(distance,1.6f,8f);
                    if(!paused) angle+=dt*.75f;

                    var frameStart=timer.Elapsed.TotalSeconds;
                    device.BeginFrame();
                    if(!chain.Acquire(out var image)) { Thread.Sleep(10); continue; }
                    // One capture per resolution, for geometry sanity checking (not a pixel-perfect oracle).
                    bool capture=!verified.ContainsKey(height);
                    BufferHandle readback=default;
                    if(capture) readback=device.CreateBuffer(new BufferInfo {
                        Size=(long)width*height*4, Memory=MemoryLocation.Readback,Name="Alpha5 capture"
                    });
                    var list=device.BeginCommandList(QueueType.Graphics,"Alpha5 frame");
                    try
                    {
                        list.Barrier(TextureBarrier.Transition(color,rendered?ImageLayout.CopySource:ImageLayout.Undefined,ImageLayout.ColorTarget,
                            rendered?PipelineStage.Transfer:PipelineStage.AllCommands,rendered?MemoryAccess.TransferRead:MemoryAccess.None,
                            PipelineStage.ColorTargetOutput,MemoryAccess.ColorTargetWrite));
                        list.Barrier(TextureBarrier.Transition(depth,rendered?ImageLayout.DepthTarget:ImageLayout.Undefined,ImageLayout.DepthTarget,
                            rendered?depthStages:PipelineStage.AllCommands,rendered?depthAccess:MemoryAccess.None,depthStages,depthAccess));
                        cube.Draw(list,color,depth,width,height,angle,yaw,pitch,distance);
                        list.Barrier(TextureBarrier.Transition(color,ImageLayout.ColorTarget,ImageLayout.CopySource,
                            PipelineStage.ColorTargetOutput,MemoryAccess.ColorTargetWrite,PipelineStage.Transfer,MemoryAccess.TransferRead));
                        if(capture) list.CopyTextureToBuffer(color,0,0,readback);
                        list.Barrier(TextureBarrier.Transition(image,ImageLayout.Undefined,ImageLayout.CopyDestination,
                            PipelineStage.AllCommands,MemoryAccess.None,PipelineStage.Transfer,MemoryAccess.TransferWrite));
                        // Fit the viewport preserving aspect ratio; clear letterbox bars if needed.
                        int dstW=chain.Width,dstH=chain.Height;
                        int fitW=Math.Min(dstW,(int)((long)dstH*width/height));
                        int fitH=Math.Min(dstH,(int)((long)dstW*height/width));
                        fitW=Math.Max(1,fitW); fitH=Math.Max(1,fitH);
                        if(fitW!=dstW || fitH!=dstH)
                        {
                            list.ClearTexture(image,new Vector4(0,0,0,1));
                            list.Barrier(TextureBarrier.Transition(image,ImageLayout.CopyDestination,ImageLayout.CopyDestination,
                                PipelineStage.Transfer,MemoryAccess.TransferWrite,PipelineStage.Transfer,MemoryAccess.TransferWrite));
                        }
                        list.Blit(color,(0,0,width,height),image,((dstW-fitW)/2,(dstH-fitH)/2,fitW,fitH),Filter.Nearest);
                        list.Barrier(TextureBarrier.Transition(image,ImageLayout.CopyDestination,ImageLayout.Present,
                            PipelineStage.Transfer,MemoryAccess.TransferWrite,PipelineStage.BottomOfPipe,MemoryAccess.None));
                        if(capture) list.Barrier(new BufferBarrier {Buffer=readback,SourceStage=PipelineStage.Transfer,
                            SourceAccess=MemoryAccess.TransferWrite,DestinationStage=PipelineStage.Host,DestinationAccess=MemoryAccess.HostRead});
                    }
                    catch { list.Discard(); throw; }
                    long before=chain.AcceptedPresents;
                    var point=device.Submit(list,swapChain:chain);
                    chain.Present();
                    // Conservative Alpha 5 mode: retire the classic framebuffer before reusing its targets.
                    device.Wait(point);
                    if(!device.TryRecycle(list,point)) throw new Exception("Graphics list did not retire after GPU wait");
                    rendered=true;
                    if(capture)
                    {
                        var pixels=device.Map(readback);
                        bool ok=SaveCapture(pixels,width,height,Path.Combine(output,$"Alpha5_{height}p.bmp"));
                        verified[height]=ok;
                        device.Destroy(readback);
                        Console.WriteLine($"CUBE CAPTURE {height}p: {(ok?"PASS":"FAIL")}");
                    }
                    double ms=(timer.Elapsed.TotalSeconds-frameStart)*1000;
                    if(chain.AcceptedPresents>before)
                    {
                        frames++; reportFrames++; sumMs+=ms; maxMs=Math.Max(maxMs,ms);
                        if(height==720) frames720++; else frames1080++;
                    }
                    if(smoke && frames720>=60) wantedHeight=1080;
                    if(smoke && frames1080>=60) break;
                    double interval=timer.Elapsed.TotalSeconds-reportStart;
                    if(interval>=1)
                    {
                        double fps=reportFrames/interval;
                        var (used,budget)=device.DeviceLocalMemory();
                        var (reserved,allocated)=device.MemoryUsage;
                        string src=device.HasDriverMemoryBudget?"driver":"allocator estimate";
                        window.Title($"s&box Kepler Alpha 5 | {height}p | {fps:F1} FPS | VRAM {MiB(used):F0}/{MiB(budget):F0} MiB ({src})");
                        Console.WriteLine($"FPS {fps:F1} | mean frame work {(reportFrames>0?sumMs/reportFrames:0):F2} ms | max {maxMs:F2} ms | {width}x{height} -> {chain.Width}x{chain.Height} | VRAM {MiB(used):F1}/{MiB(budget):F1} MiB ({src}) | allocator {MiB(allocated):F1}/{MiB(reserved):F1} MiB | accepted {chain.AcceptedPresents} | validation errors {Volatile.Read(ref errors)}");
                        reportFrames=0; sumMs=0; maxMs=0; reportStart=timer.Elapsed.TotalSeconds;
                    }
                }
                device.WaitIdle();
                Console.WriteLine($"PRESENTATION SUMMARY: accepted={chain.AcceptedPresents}; out-of-date={chain.OutOfDatePresents}; empty={chain.PresentsWithoutSubmit}; 720p={frames720}; 1080p={frames1080}; resize={resizeCount}; total={frames}");
                bool tested=frames>0 && verified.Count>0 && verified.Values.All(v=>v);
                if(smoke) tested &= frames720>=60 && frames1080>=60 && verified.ContainsKey(720) && verified.ContainsKey(1080);
                bool valid=device.ValidationEnabled;
                var fallback=chain.PresentsWithoutSubmit;
                cube.Dispose(); chain.Dispose();
                if(color.IsValid) {device.Destroy(color);color=default;}
                if(depth.IsValid) {device.Destroy(depth);depth=default;}
                device.Dispose();
                int errorCount=Volatile.Read(ref errors);
                Console.WriteLine($"Validation active: {valid}; errors: {errorCount}");
                if(!valid) Console.WriteLine("WARNING: hardware result is not validation-layer verified");
                bool pass=tested && errorCount==0 && fallback==0;
                Console.WriteLine($"ALPHA 5 WINDOW RESULT: {(pass?"PASS":"FAIL")}");
                return pass?0:2;
            }
            finally
            {
                if(color.IsValid) device.Destroy(color);
                if(depth.IsValid) device.Destroy(depth);
            }
        }
        catch(Exception ex)
        {
            Console.WriteLine(ex); Console.WriteLine("ALPHA 5 WINDOW RESULT: FAIL");
            return 1;
        }
    }

    static bool SaveCapture(ReadOnlySpan<byte> bytes,int width,int height,string file)
    {
        int nonblack=0,opaque=0; var shades=new HashSet<int>();
        int count=width*height;
        for(int i=0;i<bytes.Length;i+=4)
        {
            if(bytes[i+3]==255) opaque++;
            int rgb=(bytes[i]<<16)|(bytes[i+1]<<8)|bytes[i+2];
            if(rgb!=0) {nonblack++; shades.Add(rgb);}
        }
        int center=4*((height/2)*width+width/2);
        bool centerLit=(bytes[center]|bytes[center+1]|bytes[center+2])!=0;
        bool cornerBlack=(bytes[0]|bytes[1]|bytes[2])==0;
        Console.WriteLine($"CAPTURE {width}x{height}: nonblack={nonblack}/{count}; shades={shades.Count}; opaque={opaque}; centerLit={centerLit}; cornerBlack={cornerBlack}");
        // Top-down 24-bit BMP; rows in both supported widths are four-byte aligned.
        using var writer=new BinaryWriter(File.Create(file));
        writer.Write((ushort)0x4D42); writer.Write(54+count*3); writer.Write(0); writer.Write(54);
        writer.Write(40);writer.Write(width);writer.Write(-height);writer.Write((ushort)1);writer.Write((ushort)24);
        writer.Write(0);writer.Write(count*3);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
        var row=new byte[width*3];
        for(int y=0;y<height;y++)
        {
            for(int x=0;x<width;x++) {int i=4*(y*width+x);int j=3*x;row[j]=bytes[i+2];row[j+1]=bytes[i+1];row[j+2]=bytes[i];}
            writer.Write(row);
        }
        return nonblack>count/100 && nonblack<count*9/10 && opaque==count && shades.Count>=2 && centerLit && cornerBlack;
    }
}
