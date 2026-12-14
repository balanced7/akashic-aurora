using System.Numerics;
using System.Diagnostics;
using Arsenal.Engine.Lifetime;
using Arsenal.Engine.Direct3D12;
using System.Runtime.InteropServices;
using Arsenal.Piano.Core;
using Vortice;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;
using static Vortice.DXGI.DXGI;

namespace Arsenal.Piano.RenderLab;

internal sealed record StudyCamera(Vector3 Eye, Vector3 Target, float Fov = 34);
internal sealed record StudyImage(int Width, int Height, float[] Pixels, double GpuMs, float[]? Depth = null);

internal sealed unsafe class PianoStudyRenderer : IDisposable
{
    readonly List<IDisposable> owned = [];
    readonly List<ID3D12Resource> staging = [];
    readonly ID3D12Device device;
    readonly ID3D12CommandQueue queue;
    readonly ID3D12CommandAllocator allocator;
    ID3D12GraphicsCommandList commands;
    readonly ID3D12GraphicsCommandList initializationCommands;
    readonly GraphicsDevice? graphics;
    readonly List<GpuMesh> pendingUploads = [];
    readonly ID3D12Fence fence;
    readonly AutoResetEvent completed = new(false);
    readonly RetirementScope retirement;
    readonly ID3D12DescriptorHeap srv, rtv, dsv;
    readonly ID3D12RootSignature root;
    readonly ID3D12QueryHeap timestamps;
    readonly ID3D12Resource timestampReadback;
    readonly Dictionary<(int Samples, int Layer, bool SampleShading), ID3D12PipelineState> pipelines = [];
    readonly List<GpuMesh> meshes = [];
    readonly ReadOnlyMemory<byte> vs, ps, vsSample, psSample;
    readonly ulong frequency;
    ID3D12Resource? color, depth, resolved, readback;
    PlacedSubresourceFootPrint footprint;
    int width, height, samples;
    bool blackBackground;
    bool disposed;
    Color4 clearColor;
    ulong serial;
    public string Adapter { get; }
    public bool DebugLayer { get; }
    public List<string> ValidationMessages { get; } = [];
    readonly PianoAsset asset;
    sealed record GpuMesh(StudyMesh Source, VertexBufferView Vertices, VertexBufferView Instances, IndexBufferView Indices,
        VertexBufferView Glow, ID3D12Resource InstanceBuffer, ID3D12Resource InstanceUpload, ID3D12Resource GlowBuffer, ID3D12Resource GlowUpload)
    { public long UploadedRevision { get; set; } }
    T Own<T>(T value) where T : IDisposable { owned.Add(value); return value; }

    public PianoStudyRenderer(PianoAsset asset, GraphicsDevice? graphics = null)
    {
        this.asset=asset; this.graphics=graphics;
        retirement=new(WaitForRetirement,CheckValidation);
        try {
        if(graphics != null) { device=graphics.Device; queue=graphics.Queue; Adapter=graphics.Adapter; DebugLayer=graphics.DebugLayer; }
        else {
        if (D3D12GetDebugInterface<ID3D12Debug>(out var debug).Success && debug is not null) { debug.EnableDebugLayer(); debug.Dispose(); DebugLayer = true; }
        using var factory = CreateDXGIFactory2<IDXGIFactory4>(false);
        factory.EnumAdapters1(0, out var adapter).CheckError(); using (adapter)
        {
            Adapter = adapter.Description1.Description; device = Own(D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0));
        }
        queue = Own(device.CreateCommandQueue(CommandListType.Direct));
        }
        allocator = Own(device.CreateCommandAllocator(CommandListType.Direct));
        commands = Own(device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator));
        initializationCommands=commands;
        fence = Own(device.CreateFence(0)); queue.GetTimestampFrequency(out frequency).CheckError();
        timestamps = Own(device.CreateQueryHeap<ID3D12QueryHeap>(new QueryHeapDescription(QueryHeapType.Timestamp, 2)));
        timestampReadback = Own(device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(16), ResourceStates.CopyDest));
        srv = Own(device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 2, DescriptorHeapFlags.ShaderVisible)));
        rtv = Own(device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, 1)));
        dsv = Own(device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.DepthStencilView, 1)));
        root = Own(device.CreateRootSignature(new RootSignatureDescription(RootSignatureFlags.AllowInputAssemblerInputLayout,
            [new RootParameter(new RootConstants(0,0,28),ShaderVisibility.All),new RootParameter(new RootConstants(1,0,16),ShaderVisibility.All),
             new RootParameter(new RootDescriptorTable(new DescriptorRange(DescriptorRangeType.ShaderResourceView,2,0)),ShaderVisibility.Pixel)],
            [new StaticSamplerDescription(ShaderVisibility.Pixel,0,0){Filter=Filter.MinMagMipLinear,AddressU=TextureAddressMode.Clamp,AddressV=TextureAddressMode.Clamp,AddressW=TextureAddressMode.Clamp,MaxLOD=float.MaxValue},
             new StaticSamplerDescription(ShaderVisibility.Pixel,1,0){Filter=Filter.Anisotropic,MaxAnisotropy=8,AddressU=TextureAddressMode.Wrap,AddressV=TextureAddressMode.Wrap,AddressW=TextureAddressMode.Wrap,MaxLOD=float.MaxValue}]), RootSignatureVersion.Version1));
        string source = ShaderSource("piano-study.hlsl");
        vs = Compiler.Compile(source, "VS", "piano-study.hlsl", "vs_5_1");
        ps = Compiler.Compile(source, "PS", "piano-study.hlsl", "ps_5_1");
        // Evaluate actual covered MSAA samples. A pixel-center reflection widened
        // outside a thin triangle's coverage is not an integral over that surface.
        string sampleSource = "#define SAMPLE_SHADING 1\n" + source;
        vsSample = Compiler.Compile(sampleSource, "VS", "piano-study-samples.hlsl", "vs_5_1");
        psSample = Compiler.Compile(sampleSource, "PS", "piano-study-samples.hlsl", "ps_5_1");
        UploadTexture(asset.Studio.Width, asset.Studio.Height, [asset.Studio.Data], 0);
        var wood = ReadWood(asset.WoodPng); UploadTexture(wood.Width, wood.Height, wood.Levels, 1);
        foreach (var mesh in asset.Meshes)
        {
            var vertices = UploadBuffer<float>(mesh.Vertices, ResourceStates.VertexAndConstantBuffer);
            var instances = UploadBuffer<float>(mesh.Instances, ResourceStates.VertexAndConstantBuffer);
            var indices = UploadBuffer<uint>(mesh.Indices, ResourceStates.IndexBuffer);
            var glow = UploadBuffer<float>(mesh.Glow, ResourceStates.VertexAndConstantBuffer);
            ID3D12Resource DynamicUpload(int floats)=>Own(device.CreateCommittedResource(HeapType.Upload, HeapFlags.None,
                ResourceDescription.Buffer((ulong)floats*4),ResourceStates.GenericRead));
            meshes.Add(new(mesh, new VertexBufferView(vertices.GPUVirtualAddress, (uint)(mesh.Vertices.Length * 4), 64),
                new VertexBufferView(instances.GPUVirtualAddress, (uint)(mesh.Instances.Length * 4), 112),
                new IndexBufferView(indices.GPUVirtualAddress, (uint)(mesh.Indices.Length * 4), Format.R32_UInt),
                new VertexBufferView(glow.GPUVirtualAddress,(uint)(mesh.Glow.Length*4),16),
                instances,DynamicUpload(mesh.Instances.Length),glow,DynamicUpload(mesh.Glow.Length)));
        }
        Submit(); foreach (var resource in staging) resource.Dispose(); staging.Clear();
        } catch (Exception error) { Cleanup.Preserve(error,Dispose); throw; }
    }
    internal static string ShaderSource(string suffix) { var assembly=typeof(PianoStudyRenderer).Assembly; using var stream=assembly.GetManifestResourceStream(assembly.GetManifestResourceNames().Single(n=>n.EndsWith(suffix)))!;using var reader=new StreamReader(stream);return reader.ReadToEnd(); }
    public void UpdateScene(SceneState state)=>asset.ApplyFrame(state);

    void UploadAnimation(FrameSlot? slot = null)
    {
        // This diagnostic renderer fences every frame. Persistent upload buffers
        // are safe to reuse here; a production renderer needs per-flight storage.
        foreach(var mesh in meshes) if(mesh.UploadedRevision!=mesh.Source.DynamicRevision){
            Copy(mesh.Source.Instances,mesh.InstanceUpload,mesh.InstanceBuffer);
            Copy(mesh.Source.Glow,mesh.GlowUpload,mesh.GlowBuffer);
            if(slot==null)mesh.UploadedRevision=mesh.Source.DynamicRevision;else pendingUploads.Add(mesh);
        }
        void Copy(float[] values,ID3D12Resource upload,ID3D12Resource target){
            ulong offset=0;
            if(slot==null){values.AsSpan().CopyTo(new Span<float>(upload.Map<float>(0),values.Length));upload.Unmap(0);}
            else {offset=slot.Upload(values);upload=slot.UploadBuffer;}
            commands.ResourceBarrierTransition(target,ResourceStates.VertexAndConstantBuffer,ResourceStates.CopyDest);
            commands.CopyBufferRegion(target,0,upload,offset,(ulong)values.Length*4);
            commands.ResourceBarrierTransition(target,ResourceStates.CopyDest,ResourceStates.VertexAndConstantBuffer);
        }
    }
    ID3D12Resource UploadBuffer<T>(ReadOnlySpan<T> data, ResourceStates final) where T : unmanaged
    {
        ulong bytes = (ulong)(data.Length * sizeof(T)); var upload = device.CreateCommittedResource(HeapType.Upload, HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.GenericRead); staging.Add(upload);
        data.CopyTo(new Span<T>(upload.Map<T>(0), data.Length)); upload.Unmap(0);
        var target = Own(device.CreateCommittedResource(HeapType.Default, HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.Common));
        commands.CopyBufferRegion(target, 0, upload, 0, bytes); commands.ResourceBarrierTransition(target, ResourceStates.CopyDest, final); return target;
    }
    void UploadTexture(int w, int h, List<float[]> levels, int slot)
    {
        var target = Own(device.CreateCommittedResource(HeapType.Default, HeapFlags.None, ResourceDescription.Texture2D(Format.R32G32B32A32_Float, (uint)w, (uint)h, 1, (ushort)levels.Count), ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[levels.Count]; device.GetCopyableFootprints(target.Description, 0, (uint)levels.Count, 0, footprints, new uint[levels.Count], new ulong[levels.Count], out ulong bytes);
        var upload = device.CreateCommittedResource(HeapType.Upload, HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.GenericRead); staging.Add(upload);
        byte* dest = upload.Map<byte>(0);
        for (int level = 0; level < levels.Count; level++)
        {
            var fp = footprints[level]; int lw = Math.Max(1, w >> level), lh = Math.Max(1, h >> level);
            for (int y = 0; y < lh; y++) levels[level].AsSpan(y * lw * 4, lw * 4).CopyTo(new Span<float>((float*)(dest + fp.Offset + y * fp.Footprint.RowPitch), lw * 4));
        }
        upload.Unmap(0);
        for (int level = 0; level < levels.Count; level++) commands.CopyTextureRegion(new TextureCopyLocation(target, (uint)level), 0, 0, 0, new TextureCopyLocation(upload, footprints[level]), null);
        commands.ResourceBarrierTransition(target, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
        device.CreateShaderResourceView(target, null, new CpuDescriptorHandle(srv.GetCPUDescriptorHandleForHeapStart(), slot, device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView)));
    }
    static (int Width, int Height, List<float[]> Levels) ReadWood(byte[] png)
    {
        using var stream = new MemoryStream(png); using var source = new System.Drawing.Bitmap(stream); source.RotateFlip(System.Drawing.RotateFlipType.RotateNoneFlipY);
        int w = source.Width, h = source.Height; var data = new float[w * h * 4];
        float Linear(byte b) { float x = b / 255f; return x <= .04045f ? x / 12.92f : MathF.Pow((x + .055f) / 1.055f, 2.4f); }
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = source.GetPixel(x, y); int p = (y * w + x) * 4; data[p] = Linear(c.R); data[p + 1] = Linear(c.G); data[p + 2] = Linear(c.B); data[p + 3] = 1; }
        var levels = new List<float[]> { data }; int lw = w, lh = h;
        while (lw > 1 || lh > 1) { int nw = Math.Max(1, lw / 2), nh = Math.Max(1, lh / 2); var next = new float[nw * nh * 4]; for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) for (int c = 0; c < 4; c++) for (int yy = 0; yy < 2; yy++) for (int xx = 0; xx < 2; xx++) next[(y * nw + x) * 4 + c] += data[(Math.Min(lh - 1, y * 2 + yy) * lw + Math.Min(lw - 1, x * 2 + xx)) * 4 + c] * .25f; levels.Add(next); data = next; lw = nw; lh = nh; }
        return (w, h, levels);
    }
    ID3D12PipelineState Pipeline(int count, int layer, bool sampleShading)
    {
        if (pipelines.TryGetValue((count, layer, sampleShading), out var existing)) return existing;
        var elements = new List<InputElementDescription> {
            new("POSITION",0,Format.R32G32B32_Float,0,0),new("NORMAL",0,Format.R32G32B32_Float,12,0),
            new("TEXCOORD",0,Format.R32G32_Float,24,0),new("TEXCOORD",1,Format.R32G32B32A32_Float,32,0),new("COLOR",0,Format.R32G32B32_Float,48,0)};
        for (int i = 0; i < 4; i++) elements.Add(new("WORLD", (uint)i, Format.R32G32B32A32_Float, (uint)(i * 16), 1, InputClassification.PerInstanceData, 1));
        for (int i = 0; i < 3; i++) elements.Add(new("INORMAL", (uint)i, Format.R32G32B32A32_Float, (uint)(64 + i * 16), 1, InputClassification.PerInstanceData, 1));
        elements.Add(new("EMISSION",0,Format.R32G32B32A32_Float,0,2,InputClassification.PerInstanceData,1));
        var raster = RasterizerDescription.CullNone; raster.FrontCounterClockwise = true;
        var ds = DepthStencilDescription.Default; ds.DepthWriteMask = layer == 0 ? DepthWriteMask.All : DepthWriteMask.Zero;
        var blend = layer == 1 ? new BlendDescription(Blend.One, Blend.InverseSourceAlpha) : layer == 2 ? BlendDescription.NonPremultiplied : BlendDescription.Opaque;
        ID3D12PipelineState pipeline;
        try
        {
            pipeline = Own(device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
            {
                RootSignature = root,
                VertexShader = sampleShading ? vsSample : vs,
                PixelShader = sampleShading ? psSample : ps,
                InputLayout = new InputLayoutDescription(elements.ToArray()),
                RasterizerState = raster,
                BlendState = blend,
                DepthStencilState = ds,
                DepthStencilFormat = Format.D32_Float,
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [Format.R16G16B16A16_Float],
                SampleDescription = new SampleDescription((uint)count, 0),
                SampleMask = uint.MaxValue
            }));
        }
        catch { CheckValidation(); throw; }
        pipelines[(count, layer, sampleShading)] = pipeline; return pipeline;
    }
    void Targets(int w, int h, int count, bool black, bool capture = true)
    {
        if (w == width && h == height && count == samples && black == blackBackground) return;
        foreach (var format in new[] { Format.R16G16B16A16_Float, Format.D32_Float })
        {
            if (device.CheckMultisampleQualityLevels(format, (uint)count) == 0)
                throw new NotSupportedException($"{Adapter} does not support {count}x MSAA for {format}");
        }
        graphics?.WaitIdle();
        color?.Dispose(); depth?.Dispose(); resolved?.Dispose(); readback?.Dispose();
        width = w; height = h; samples = count; blackBackground = black;
        clearColor = black ? new Color4(0, 0, 0, 1) : new Color4(.001f, .002f, .004f, 1);
        color = device.CreateCommittedResource(HeapType.Default, HeapFlags.None, ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)w, (uint)h, 1, 1, (uint)count, 0, ResourceFlags.AllowRenderTarget), ResourceStates.RenderTarget, new ClearValue(Format.R16G16B16A16_Float, clearColor));
        depth = device.CreateCommittedResource(HeapType.Default, HeapFlags.None, ResourceDescription.Texture2D(Format.D32_Float, (uint)w, (uint)h, 1, 1, (uint)count, 0, ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1, 0));
        resolved = device.CreateCommittedResource(HeapType.Default, HeapFlags.None, ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)w, (uint)h, 1, 1), ResourceStates.CopySource);
        device.CreateRenderTargetView(color, null, rtv.GetCPUDescriptorHandleForHeapStart()); device.CreateDepthStencilView(depth, null, dsv.GetCPUDescriptorHandleForHeapStart());
        var fp = new PlacedSubresourceFootPrint[1]; device.GetCopyableFootprints(resolved.Description, 0, 1, 0, fp, new uint[1], new ulong[1], out ulong bytes); footprint = fp[0];
        readback = capture ? device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest) : null;
    }
    public StudyImage Render(int w, int h, int count, StudyCamera camera, float filtering = 1, int diagnostic = 0, bool reverse = false, bool opaqueOnly = false, float referenceScale = 1)
    {
        Targets(w, h, count, diagnostic is 4 or 5);
        // Compile PSOs before starting timing or command recording.
        bool sampleShading = filtering > 0;
        foreach (int layer in new[] { 0, 1, 2 }) Pipeline(count, layer, sampleShading && layer != 2);
        allocator.Reset(); commands.Reset(allocator);
        UploadAnimation();
        commands.EndQuery(timestamps, QueryType.Timestamp, 0);
        var view = Matrix4x4.CreateLookAt(camera.Eye, camera.Target, Vector3.UnitY); var projection = Matrix4x4.CreatePerspectiveFieldOfView(camera.Fov * MathF.PI / 180, w / (float)h, .1f, 1000);
        var vp = view * projection;
        float[] frame = [vp.M11,vp.M12,vp.M13,vp.M14,vp.M21,vp.M22,vp.M23,vp.M24,vp.M31,vp.M32,vp.M33,vp.M34,vp.M41,vp.M42,vp.M43,vp.M44,
            camera.Eye.X,camera.Eye.Y,camera.Eye.Z,1,w,h,referenceScale,projection.M22,0,diagnostic,1,0];
        DrawGeometry(w,h,count,frame,sampleShading,diagnostic,reverse,opaqueOnly);
        if (count > 1)
        {
            commands.ResourceBarrierTransition(color!, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
            commands.ResourceBarrierTransition(resolved!, ResourceStates.CopySource, ResourceStates.ResolveDest);
            commands.ResolveSubresource(resolved!, 0, color!, 0, Format.R16G16B16A16_Float);
            commands.ResourceBarrierTransition(color!, ResourceStates.ResolveSource, ResourceStates.RenderTarget);
            commands.ResourceBarrierTransition(resolved!, ResourceStates.ResolveDest, ResourceStates.CopySource);
        }
        else
        {
            commands.ResourceBarrierTransition(color!, ResourceStates.RenderTarget, ResourceStates.CopySource);
            commands.ResourceBarrierTransition(resolved!, ResourceStates.CopySource, ResourceStates.CopyDest);
            commands.CopyResource(resolved!, color!);
            commands.ResourceBarrierTransition(color!, ResourceStates.CopySource, ResourceStates.RenderTarget);
            commands.ResourceBarrierTransition(resolved!, ResourceStates.CopyDest, ResourceStates.CopySource);
        }
        commands.EndQuery(timestamps, QueryType.Timestamp, 1); commands.ResolveQueryData(timestamps, QueryType.Timestamp, 0, 2, timestampReadback, 0);
        commands.CopyTextureRegion(new TextureCopyLocation(readback!, footprint), 0, 0, 0, new TextureCopyLocation(resolved!, 0), null);
        ID3D12Resource? depthReadback = null; PlacedSubresourceFootPrint depthFootprint = default;
        if (diagnostic == 3 && count == 1)
        {
            var fp = new PlacedSubresourceFootPrint[1]; device.GetCopyableFootprints(depth!.Description, 0, 1, 0, fp, new uint[1], new ulong[1], out ulong bytes); depthFootprint = fp[0];
            depthReadback = device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest);
            commands.ResourceBarrierTransition(depth, ResourceStates.DepthWrite, ResourceStates.CopySource);
            commands.CopyTextureRegion(new TextureCopyLocation(depthReadback, depthFootprint), 0, 0, 0, new TextureCopyLocation(depth, 0), null);
            commands.ResourceBarrierTransition(depth, ResourceStates.CopySource, ResourceStates.DepthWrite);
        }
        Submit();
        ulong* stamps = timestampReadback.Map<ulong>(0); double ms = (stamps[1] - stamps[0]) * 1000.0 / frequency; timestampReadback.Unmap(0);
        Half* data = readback!.Map<Half>(0); var pixels = new float[w * h * 4];
        for (int y = 0; y < h; y++) { var row = (Half*)((byte*)data + footprint.Offset + y * footprint.Footprint.RowPitch); for (int x = 0; x < w * 4; x++) pixels[y * w * 4 + x] = (float)row[x]; }
        readback.Unmap(0);
        float[]? depths = null;
        if (depthReadback != null)
        {
            depths = new float[w * h]; byte* dp = depthReadback.Map<byte>(0);
            for (int y = 0; y < h; y++) new ReadOnlySpan<float>((float*)(dp + depthFootprint.Offset + y * depthFootprint.Footprint.RowPitch), w).CopyTo(depths.AsSpan(y * w, w));
            depthReadback.Unmap(0); depthReadback.Dispose();
        }
        if (pixels.Any(x => !float.IsFinite(x))) throw new InvalidDataException("Nonfinite HDR output");
        return new(w, h, pixels, ms, depths);
    }
    void DrawGeometry(int w,int h,int count,float[] frame,bool sampleShading,int diagnostic=0,bool reverse=false,bool opaqueOnly=false)
    {
        commands.SetGraphicsRootSignature(root); commands.SetGraphicsRoot32BitConstants(0, frame); commands.SetDescriptorHeaps(srv);
        commands.SetGraphicsRootDescriptorTable(2, srv.GetGPUDescriptorHandleForHeapStart());
        commands.OMSetRenderTargets(rtv.GetCPUDescriptorHandleForHeapStart(), dsv.GetCPUDescriptorHandleForHeapStart());
        commands.ClearRenderTargetView(rtv.GetCPUDescriptorHandleForHeapStart(), clearColor);
        commands.ClearDepthStencilView(dsv.GetCPUDescriptorHandleForHeapStart(), ClearFlags.Depth, 1, 0);
        commands.RSSetViewport(0, 0, w, h); commands.RSSetScissorRect(w, h); commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        foreach (int layer in new[] { 0, 2, 1 })
        {
            if (opaqueOnly && layer != 0) continue;
            commands.SetPipelineState(Pipeline(count, layer, sampleShading && layer != 2));
            var list = meshes.Where(m => (m.Source.Glass ? 1 : m.Source.Strings ? 2 : 0) == layer); if (reverse) list = list.Reverse();
            foreach (var mesh in list)
            {
                if(!mesh.Source.Visible||mesh.Source.DrawInstances==0)continue;
                var material = (float[])mesh.Source.Material.Clone(); int index = meshes.IndexOf(mesh) + 1;
                material[12] = (index % 3 + 1) / 3f; material[13] = (index % 5 + 1) / 5f; material[14] = (index % 7 + 1) / 7f;
                if (diagnostic == 5)
                {
                    material[12] = mesh.Source.Material[4] > .9f ? 1 : 0;
                    material[13] = mesh.Source.Name.Contains("keys") ? 1 : 0;
                    material[14] = material[12] == 0 && material[13] == 0 ? 1 : 0;
                }
                commands.SetGraphicsRoot32BitConstants(1, material); commands.IASetVertexBuffers(0, [mesh.Vertices, mesh.Instances,mesh.Glow]); commands.IASetIndexBuffer(mesh.Indices);
                commands.DrawIndexedInstanced((uint)mesh.Source.Indices.Length, (uint)mesh.Source.DrawInstances, 0, 0, 0);
            }
        }
    }
    public ID3D12Resource LiveColor => color!;
    public void PrepareLive(int w,int h,int count)
    {
        if(graphics==null)throw new InvalidOperationException("A live renderer needs an external graphics device.");
        Targets(w,h,count,false,capture:false);
        foreach(int layer in new[]{0,1,2})Pipeline(count,layer,layer!=2);
    }
    public void RecordLive(FrameSlot slot,SceneCamera camera,Vector3 eye,int count)
    {
        if(graphics==null || width!=camera.Width || height!=camera.Height || samples!=count)throw new InvalidOperationException("Prepare targets before beginning the frame.");
        commands=slot.Commands;pendingUploads.Clear();UploadAnimation(slot);
        var projection=camera.ProjectionFor(ClipDepth.ZeroToOne);var vp=camera.View*projection;
        float[] frame=[vp.M11,vp.M12,vp.M13,vp.M14,vp.M21,vp.M22,vp.M23,vp.M24,vp.M31,vp.M32,vp.M33,vp.M34,vp.M41,vp.M42,vp.M43,vp.M44,
            eye.X,eye.Y,eye.Z,1,width,height,1,projection.M22,0,0,1,0];
        DrawGeometry(width,height,count,frame,true);
    }
    // Call only after successful enqueue. Failed recording must rebuild the renderer.
    public void CommitLiveUploads(){foreach(var mesh in pendingUploads)mesh.UploadedRevision=mesh.Source.DynamicRevision;pendingUploads.Clear();}
    void Submit()
    {
        if(retirement.Quiescing)throw new InvalidOperationException("Scene retirement failed; rendering cannot resume.");
        commands.Close(); queue.ExecuteCommandList(commands); queue.Signal(fence, ++serial).CheckError(); fence.SetEventOnCompletion(serial, completed).CheckError();
        WaitForFence(serial);
        CheckValidation();
    }
    void WaitForFence(ulong target)
    {
        var wait=Stopwatch.StartNew();
        while(fence.CompletedValue<target){
            int remaining=5000-(int)wait.ElapsedMilliseconds;
            if(remaining<=0||!completed.WaitOne(remaining))throw new TimeoutException("D3D12 material scene timed out");
        }
        if(fence.CompletedValue==ulong.MaxValue||device.DeviceRemovedReason.Failure)
            throw new GraphicsDeviceLostException($"Direct3D study device removed: {device.DeviceRemovedReason}");
    }
    void WaitForRetirement()
    {
        if(queue==null||fence==null||device.DeviceRemovedReason.Failure||fence.CompletedValue==ulong.MaxValue)return;
        try {
            queue.Signal(fence,++serial).CheckError();fence.SetEventOnCompletion(serial,completed).CheckError();WaitForFence(serial);
        } catch(Exception) when(device.DeviceRemovedReason.Failure||fence.CompletedValue==ulong.MaxValue) { }
    }
    void CheckValidation()
    {
        if(graphics!=null){graphics.CheckValidation();return;}
        if (DebugLayer)
        {
            using var info = device.QueryInterface<ID3D12InfoQueue>();
            for (ulong i = 0; i < info.NumStoredMessages; i++)
            {
                var message = info.GetMessage(i); string description = $"{message.Severity}: {message.Description}";
                if (!ValidationMessages.Contains(description)) ValidationMessages.Add(description);
                if (message.Severity is MessageSeverity.Error or MessageSeverity.Corruption) throw new InvalidOperationException(description);
            }
            info.ClearStoredMessages();
        }
    }
    public void Dispose()
    {
        if(disposed)return;
        void Release(){
            if(disposed)return;disposed=true;
            var resources=owned.Concat(staging).Concat(new IDisposable?[]{color,depth,resolved,readback}.OfType<IDisposable>()).ToArray();
            owned.Clear();staging.Clear();
            Cleanup.Run(()=>Cleanup.DisposeReverse(resources),completed.Dispose);
        }
        if(graphics!=null)graphics.ReleaseResources(this,Release);else retirement.Release(this,Release);
    }
}
