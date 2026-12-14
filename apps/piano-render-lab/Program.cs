using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;
using static Vortice.DXGI.DXGI;

namespace Arsenal.Piano.RenderLab;

internal static unsafe class Program
{
    static int Main(string[] args)
    {
        string? Option(string key) { int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if(Option("--piano-animation") is {} assets)
            return PianoAnimationStudy.Run(assets,Option("--capture-dir")??"captures/piano-animation");
        if (Option("--piano-study") is { } scene) {
            if(!int.TryParse(Option("--study-samples")??"8",out int samples) || samples is not (4 or 8)) {
                Console.Error.WriteLine("--study-samples must be 4 or 8");return 2;
            }
            return PianoMaterialStudy.Run(scene, Option("--capture-dir") ?? "captures/material-study", args.Contains("--study-quick"),samples);
        }
        string? sdk = Option("--fsr-sdk");
        if (sdk == null) { Console.Error.WriteLine("Usage: Piano.RenderLab --fsr-sdk <SDK signedbin directory> [--output <receipt.json>] OR --piano-study <collection.json.gz> [--study-samples 4|8] [--study-quick] [--capture-dir <directory>]"); return 2; }
        var results = new List<object>();
        try
        {
            foreach (var size in new[] { (1280, 720, 1280, 720), (1919, 1079, 1919, 1079), (2560, 1440, 3840, 2160), (3840, 2160, 3840, 2160) })
                results.Add(Validate(sdk, size.Item1, size.Item2, size.Item3, size.Item4));
            foreach (var size in new[] { (1280, 720, 1280, 720), (1919, 1079, 1919, 1079), (2560, 1440, 3840, 2160), (3840, 2160, 3840, 2160) })
                results.Add(Validate(sdk, size.Item1, size.Item2, size.Item3, size.Item4, true, Option("--capture-dir")));
            string Hash(string name) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(sdk, name))));
            var receipt = new
            {
                utc = DateTimeOffset.UtcNow,
                backend = "Direct3D 12",
                sdkRelease = "2.4.0",
                loaderSha256 = Hash("amd_fidelityfx_loader_dx12.dll"),
                upscalerSha256 = Hash("amd_fidelityfx_upscaler_dx12.dll"),
                scope = "Synthetic HDR round trip and moving-pattern dispatch with jitter, motion, reactivity and camera cut. Does not validate piano motion or presentation.",
                results
            };
            string json = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });
            if (Option("--output") is { } path) { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!); File.WriteAllText(path, json); }
            Console.WriteLine(json); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    static object Validate(string sdk, int width, int height, int outputWidth, int outputHeight, bool moving = false, string? captureDirectory = null)
    {
        using var factory = CreateDXGIFactory2<IDXGIFactory4>(false);
        factory.EnumAdapters1(0, out var selectedAdapter).CheckError();
        using var adapter = selectedAdapter;
        using var device = D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0);
        using var queue = device.CreateCommandQueue(CommandListType.Direct);
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var commands = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator);
        commands.Close();
        using var fence = device.CreateFence(0);
        using var completed = new AutoResetEvent(false);
        using var timestampHeap = device.CreateQueryHeap<ID3D12QueryHeap>(new QueryHeapDescription(QueryHeapType.Timestamp, 2));
        using var timestampReadback = device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(16), ResourceStates.CopyDest);
        queue.GetTimestampFrequency(out ulong timestampFrequency).CheckError();
        var gpuTimes = new List<double>();
        using var heap = device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, 4));
        uint stride = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        ID3D12Resource Texture(int w, int h, Format format, bool output = false) => device.CreateCommittedResource(
            HeapType.Default, HeapFlags.None,
            ResourceDescription.Texture2D(format, (uint)w, (uint)h, 1, 1, 1, 0, output ? ResourceFlags.AllowUnorderedAccess : ResourceFlags.AllowRenderTarget),
            output ? ResourceStates.UnorderedAccess : ResourceStates.RenderTarget);
        using var color = Texture(width, height, Format.R16G16B16A16_Float);
        using var depth = Texture(width, height, Format.R32_Float);
        using var motion = Texture(width, height, Format.R16G16_Float);
        using var reactive = Texture(width, height, Format.R8_UNorm);
        using var output = Texture(outputWidth, outputHeight, Format.R16G16B16A16_Float, true);
        ID3D12Resource[] inputs = [color, depth, motion, reactive];
        var handles = new CpuDescriptorHandle[4];
        for (int i = 0; i < 4; i++)
        {
            handles[i] = new CpuDescriptorHandle(heap.GetCPUDescriptorHandleForHeapStart(), i, stride);
            device.CreateRenderTargetView(inputs[i], null, handles[i]);
        }
        using var upscaler = new FsrUpscaler(device, width, height, outputWidth, outputHeight, sdk);
        using var pattern = moving ? new MotionPattern(device) : null;
        Console.WriteLine($"Testing {adapter.Description1.Description}, FSR {upscaler.Provider}: {width}x{height} -> {outputWidth}x{outputHeight}, moving={moving}");
        ulong serial = 0;
        void Submit()
        {
            commands.Close(); queue.ExecuteCommandList(commands); queue.Signal(fence, ++serial).CheckError();
            fence.SetEventOnCompletion(serial, completed).CheckError();
            if (!completed.WaitOne(10000)) throw new TimeoutException("Direct3D 12 validation dispatch did not complete.");
        }
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(output.Description, 0, 1, 0, footprints, new uint[1], new ulong[1], out ulong size);
        var footprint = footprints[0];
        using var readback = device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(size), ResourceStates.CopyDest);
        var snapshots = new List<object>();
        object Snapshot(int frame)
        {
            allocator.Reset(); commands.Reset(allocator);
            commands.ResourceBarrierTransition(output, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
            commands.CopyTextureRegion(new TextureCopyLocation(readback, footprint), 0, 0, 0, new TextureCopyLocation(output, 0), null);
            commands.ResourceBarrierTransition(output, ResourceStates.CopySource, ResourceStates.UnorderedAccess);
            Submit();
            Half* data = readback.Map<Half>(0);
            ulong offset = footprint.Offset; uint rowPitch = footprint.Footprint.RowPitch;
            float[] Pixel(int x, int y) { var p = (Half*)((byte*)data + offset + y * rowPitch) + x * 4; return [(float)p[0], (float)p[1], (float)p[2]]; }
            float[] bright, baseColor, trailing, flash; int nonFinite = 0;
            object? spatialQuality = null;
            try
            {
                int cardX = (int)((MotionPattern.Offset(frame, width) + width * .08f) * outputWidth / width);
                bright = moving ? Pixel(cardX, (int)(outputHeight * .6f)) : Pixel(outputWidth / 4, outputHeight / 4);
                // Remain outside the moving card at every size and frame. At 4K,
                // x=width/8 touches its antialiased edge on frame 16.
                baseColor = moving ? Pixel(outputWidth / 20, outputHeight / 2) : Pixel(outputWidth * 3 / 4, outputHeight * 3 / 4);
                trailing = moving ? Pixel((int)((MotionPattern.Offset(frame, width) - 8) * outputWidth / width), (int)(outputHeight * .6f)) : [0, 0, 0];
                flash = Pixel((int)(outputWidth * .78f), (int)(outputHeight * .6f));
                for (int y = 0; y < outputHeight; y++)
                {
                    var row = (Half*)((byte*)data + footprint.Offset + y * footprint.Footprint.RowPitch);
                    for (int x = 0; x < outputWidth * 4; x++) if (!Half.IsFinite(row[x])) nonFinite++;
                }
                if (moving && frame == 63) spatialQuality = PatternReference.Measure(data, offset, rowPitch, width, height, outputWidth, outputHeight, frame);
                if (moving && captureDirectory != null)
                {
                    Directory.CreateDirectory(captureDirectory);
                    PreviewPng.Save(Path.Combine(captureDirectory, $"fsr-{width}x{height}-to-{outputWidth}x{outputHeight}-frame{frame:D2}.png"), data, offset, rowPitch, outputWidth, outputHeight);
                }
            }
            finally { readback.Unmap(0); }
            float expectedBright = moving ? 4 : 4.2f, expectedBlue = moving ? .024f : .5f;
            float expectedFlash = frame % 32 is >= 16 and < 24 ? 3.015f : .015f;
            // Learned reconstruction is not an identity transform. Require HDR patch
            // energy within 2%, independently of finite-data and trail checks.
            float relativeBrightError = Math.Abs(bright[0] - expectedBright) / expectedBright;
            if (nonFinite != 0 || relativeBrightError > .02f || Math.Abs(baseColor[2] - expectedBlue) > .02f || moving && (trailing[0] > .05f || Math.Abs(flash[1] - expectedFlash) > Math.Max(.035f, expectedFlash * .02f)))
                throw new InvalidOperationException($"FSR output mismatch: {JsonSerializer.Serialize(new { bright, baseColor, trailing, flash, nonFinite })}");
            return new { frame, bright, baseColor, trailing, flash, nonFinite, relativeBrightError, spatialQuality };
        }
        var watch = Stopwatch.StartNew();
        int frames = moving ? 64 : 24;
        for (int frame = 0; frame < frames; frame++)
        {
            allocator.Reset(); commands.Reset(allocator);
            if (frame > 0) foreach (var texture in inputs) commands.ResourceBarrierTransition(texture, ResourceStates.NonPixelShaderResource, ResourceStates.RenderTarget);
            commands.ClearRenderTargetView(handles[0], new Color4(.125f, .25f, .5f, 1));
            commands.ClearRenderTargetView(handles[0], new Color4(4.2f, .05f, .02f, 1), [new RawRect(0, 0, width / 2, height / 2)]);
            commands.ClearRenderTargetView(handles[1], new Color4(.5f, 0, 0, 0));
            commands.ClearRenderTargetView(handles[2], new Color4(0, 0, 0, 0));
            commands.ClearRenderTargetView(handles[3], new Color4(0, 0, 0, 0));
            pattern?.Record(commands, handles, width, height, outputWidth, frame);
            foreach (var texture in inputs) commands.ResourceBarrierTransition(texture, ResourceStates.RenderTarget, ResourceStates.NonPixelShaderResource);
            var jitter = moving ? MotionPattern.Jitter(frame, width, outputWidth) : (X: 0f, Y: 0f);
            commands.EndQuery(timestampHeap, QueryType.Timestamp, 0);
            upscaler.Record(commands,
                FsrUpscaler.Describe(color, 4, 1, 4), FsrUpscaler.Describe(depth, 28, 1, 4),
                FsrUpscaler.Describe(motion, 18, 1, 4), FsrUpscaler.Describe(reactive, 25, 1, 4),
                FsrUpscaler.Describe(reactive, 25, 1, 4), FsrUpscaler.Describe(output, 4, 2, 2), frame == 0 || moving && frame == 32, jitter.X, jitter.Y);
            commands.EndQuery(timestampHeap, QueryType.Timestamp, 1);
            commands.ResolveQueryData(timestampHeap, QueryType.Timestamp, 0, 2, timestampReadback, 0);
            Submit();
            ulong* stamps = timestampReadback.Map<ulong>(0);
            try { if (frame >= 8 && frame != 32) gpuTimes.Add((stamps[1] - stamps[0]) * 1000.0 / timestampFrequency); }
            finally { timestampReadback.Unmap(0); }
            if (frame == frames - 1 || moving && frame is 16 or 24 or 32) { watch.Stop(); snapshots.Add(Snapshot(frame)); watch.Start(); }
        }
        watch.Stop();
        return new
        {
            adapter = adapter.Description1.Description,
            upscaler.Provider,
            width,
            height,
            outputWidth,
            outputHeight,
            moving,
            dispatches = frames,
            snapshots,
            cpuWallMs = watch.Elapsed.TotalMilliseconds,
            gpuMs = new { median = gpuTimes.Order().ElementAt(gpuTimes.Count / 2), p95 = gpuTimes.Order().ElementAt((int)((gpuTimes.Count - 1) * .95)), samples = gpuTimes.Count, scope = "FSR dispatch only; excludes scene rendering, presentation, first eight warmup frames and camera-cut reset" },
            timingNote = "Includes CPU fence wait after every dispatch; not a production GPU performance measurement.",
            messages = upscaler.Messages
        };
    }
}
