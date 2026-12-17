using Borealis.Vulkan;
using System.Runtime.InteropServices;
using System.Threading;

internal static class Program
{
    [StructLayout(LayoutKind.Sequential)]
    struct Constants { public uint Index, Width, Height, Pad; }
    static int Main(string[] args)
    {
        if(args.Length>0 && args[0]=="--window") return WindowProbe.Run(args);
        Console.WriteLine("s&box Kepler Alpha 4 - Borealis.Vulkan classic graphics and compute probe");
        Console.WriteLine(DateTime.UtcNow.ToString("O"));
        int errors = 0;
        try
        {
            using var device = Device.Create(new DeviceOptions
            {
                ApplicationName = "s&box Kepler Alpha 4",
                KeplerComputeProbe = true,
                Presentation = false, MeshShaders = false, PipelineLibraries = false,
                PreferredAdapter = "GT 750M", FramesInFlight = 1, GpuCounters = null,
                Validation = true, SynchronizationValidation = true,
                Message = m => {
                    Console.WriteLine($"[{m.Severity}] {m.Id}: {m.Text}");
                    if (m.Severity == MessageSeverity.Error) Interlocked.Increment(ref errors);
                }
            });
            Console.WriteLine($"Adapter: {device.Adapter}");
            Console.WriteLine($"PCI: {device.Adapter.VendorId:X4}:{device.Adapter.DeviceId:X4}, API {device.Adapter.ApiVersion}");
            Console.WriteLine($"Validation layer: {device.ValidationEnabled}; bindless storage: {device.Capabilities.BindlessStorageTextures}");
            Console.WriteLine("BOREALIS DEVICE INITIALIZATION: PASS");
            if (args.Length == 0 || !File.Exists(args[0]))
            {
                Console.WriteLine("COMPUTE: NOT RUN (compiled shader missing; device-only probe)");
                return 3;
            }
            const int size = 64;
            var shader = device.CreateShader(File.ReadAllBytes(args[0]), "Kepler checker");
            var pipeline = device.CreateComputePipeline(new ComputePipelineInfo { Shader = shader, Entry = "MainCs", Name = "Kepler checker" });
            Console.WriteLine("BOREALIS COMPUTE PIPELINE: PASS");
            var info = TextureInfo.Texture2D(size, size, Format.RGBA8Unorm, name: "Kepler checker");
            info.Usage |= TextureUsage.Storage;
            var texture = device.CreateTexture(info);
            var readback = device.CreateBuffer(new BufferInfo { Size = size * size * 4, Memory = MemoryLocation.Readback, Name = "Kepler readback" });
            var slot = device.StorageIndex(texture);
            if (slot < 0) throw new Exception("No bindless storage slot");
            Console.WriteLine($"Bindless storage slot: {slot}");
            device.BeginFrame();
            var list = device.BeginCommandList(QueueType.Graphics, "Alpha 3 dispatch");
            list.Barrier(TextureBarrier.Transition(texture, ImageLayout.Undefined, ImageLayout.General,
                PipelineStage.AllCommands, MemoryAccess.None, PipelineStage.ComputeShader, MemoryAccess.ShaderWrite));
            list.SetPipeline(pipeline);
            list.PushConstants(new Constants { Index = (uint)slot, Width = size, Height = size, Pad = 0 });
            list.Dispatch(size/8, size/8);
            list.Barrier(TextureBarrier.Transition(texture, ImageLayout.General, ImageLayout.CopySource,
                PipelineStage.ComputeShader, MemoryAccess.ShaderWrite, PipelineStage.Transfer, MemoryAccess.TransferRead));
            list.CopyTextureToBuffer(texture, 0, 0, readback);
            list.Barrier(new BufferBarrier { Buffer = readback, SourceStage = PipelineStage.Transfer,
                SourceAccess = MemoryAccess.TransferWrite, DestinationStage = PipelineStage.Host, DestinationAccess = MemoryAccess.HostRead });
            device.Wait(device.Submit(list));
            Console.WriteLine("BOREALIS DISPATCH AND WAIT: PASS");
            var data = device.Map(readback).ToArray();
            int mismatches = 0;
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                int i = (y*size+x)*4;
                bool odd = ((x/8+y/8)&1) != 0;
                if (data[i] != (odd ? 255 : 0) || data[i+1] != (odd ? 0 : 255) ||
                    data[i+2] != (odd ? 0 : 255) || data[i+3] != 255) mismatches++;
            }
            Console.WriteLine($"Pixel mismatches: {mismatches}/{size*size}");
            Console.WriteLine($"First pixel RGBA: {data[0]},{data[1]},{data[2]},{data[3]}");
            device.WaitIdle();
            device.Destroy(readback); device.Destroy(texture); device.Destroy(pipeline); device.Destroy(shader);
            Console.WriteLine($"COMPUTE REGRESSION: {(mismatches == 0 ? "PASS" : "FAIL")}");
            if (args.Length < 4 || !File.Exists(args[1]) || !File.Exists(args[2]))
            {
                Console.WriteLine("GRAPHICS: NOT RUN (missing shaders or output path)");
                return 3;
            }
            bool graphics = GraphicsProbe.Run(device,args[1],args[2],args[3]);
            Console.WriteLine($"GRAPHICS RESULT: {(graphics ? "PASS" : "FAIL")}");
            device.WaitIdle();
            bool validated = device.ValidationEnabled;
            device.Dispose(); // include teardown in validation error count; Dispose is idempotent.
            Console.WriteLine($"Validation active: {validated}; errors: {errors}");
            bool pass = mismatches == 0 && graphics && errors == 0;
            if (!validated) Console.WriteLine("WARNING: result is pixel-verified, but validation layer was unavailable.");
            Console.WriteLine($"ALPHA 4 OVERALL: {(pass ? "PASS" : "FAIL")}");
            return pass ? 0 : 2;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            Console.WriteLine("ALPHA 4 OVERALL: FAIL");
            return 1;
        }
    }
}
