using System.Numerics;
using Arsenal.Engine.Lifetime;
using Arsenal.Engine.Direct3D12;
using Arsenal.Piano.Core;
using Arsenal.Piano.RenderLab;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Arsenal.Piano.Direct3D12;

/// <summary>Crystal's initial D3D material implementation. No simulation or input ownership.</summary>
public sealed class LivePianoRenderer : IDisposable
{
    readonly GraphicsDevice graphics;
    readonly PianoStudyRenderer scene;
    readonly ID3D12RootSignature root;
    readonly ID3D12DescriptorHeap textures;
    readonly ID3D12PipelineState output;
    ID3D12Resource? boundColor;
    bool disposed;
    public int Samples { get; }
    public int MaxUploadBytes { get; private set; }
    public int MeshCount { get; }
    public const int DescriptorCount = 5; // scene: two SRV + RTV + DSV; output: one SRV

    public LivePianoRenderer(GraphicsDevice graphics, SceneState state, Format outputFormat, int samples=4)
    {
        this.graphics=graphics;Samples=samples;
        var asset=PianoAsset.FromScene(state.Asset, "shared-live-scene");asset.ApplyFrame(state);
        MeshCount=asset.Meshes.Count;
        scene=new PianoStudyRenderer(asset,graphics);
        try {
            root=graphics.Device.CreateRootSignature(new RootSignatureDescription(RootSignatureFlags.AllowInputAssemblerInputLayout,
                [new RootParameter(new RootConstants(0,0,8),ShaderVisibility.Pixel),
                 new RootParameter(new RootDescriptorTable(new DescriptorRange(DescriptorRangeType.ShaderResourceView,1,0)),ShaderVisibility.Pixel)]),RootSignatureVersion.Version1);
            textures=graphics.Device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,1,DescriptorHeapFlags.ShaderVisible));
            string shader=PianoStudyRenderer.ShaderSource("display.hlsl");
            output=graphics.Device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription {
                RootSignature=root,VertexShader=Compiler.Compile(shader,"VS","display.hlsl","vs_5_1"),PixelShader=Compiler.Compile(shader,"PS","display.hlsl","ps_5_1"),
                RasterizerState=RasterizerDescription.CullNone,BlendState=BlendDescription.Opaque,DepthStencilState=DepthStencilDescription.None,
                PrimitiveTopologyType=PrimitiveTopologyType.Triangle,RenderTargetFormats=[outputFormat],SampleDescription=new SampleDescription(1,0),SampleMask=uint.MaxValue });
        } catch (Exception error) { Cleanup.Preserve(error,Dispose);throw; }
    }
    public void Prepare(int width,int height)
    {
        scene.PrepareLive(width,height,Samples);
        if(boundColor!=scene.LiveColor){
            // PrepareLive retires all previous users before replacing the target.
            boundColor=scene.LiveColor;graphics.Device.CreateShaderResourceView(boundColor,null,textures.GetCPUDescriptorHandleForHeapStart());
        }
    }
    public void Record(FrameSlot frame, SceneState state, SceneCamera camera, Vector3 eye, WindowPresenter presenter, Settings settings,float sdrWhite)
    {
        scene.UpdateScene(state);scene.RecordLive(frame,camera,eye,Samples);
        var commands=frame.Commands;
        commands.ResourceBarrierTransition(scene.LiveColor,ResourceStates.RenderTarget,ResourceStates.PixelShaderResource);
        presenter.Begin(commands);
        commands.OMSetRenderTargets(presenter.RenderTarget);
        commands.RSSetViewport(0,0,camera.Width,camera.Height);commands.RSSetScissorRect(camera.Width,camera.Height);
        commands.SetGraphicsRootSignature(root);commands.SetPipelineState(output);commands.SetDescriptorHeaps(textures);
        commands.SetGraphicsRootDescriptorTable(1,textures.GetGPUDescriptorHandleForHeapStart());
        var grading=HdrGrading.Resolve(settings,presenter.ReportedPeak);
        bool hdr=presenter.LinearOutput&&presenter.HdrDisplay&&settings.DisplayMode!="SDR";
        commands.SetGraphicsRoot32BitConstants(0,new float[]{settings.Exposure,grading.PaperWhite,grading.PeakNits,settings.ColorRichness,hdr?1:0,sdrWhite,Samples,presenter.LinearOutput?1:0});
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);commands.DrawInstanced(3,1,0,0);
        presenter.End(commands);
        commands.ResourceBarrierTransition(scene.LiveColor,ResourceStates.PixelShaderResource,ResourceStates.RenderTarget);
        MaxUploadBytes=Math.Max(MaxUploadBytes,frame.UploadedBytes);
    }
    public void Submitted()=>scene.CommitLiveUploads();
    public void Dispose()
    {
        if(disposed)return;
        graphics.ReleaseResources(this,()=>{
            if(disposed)return;disposed=true;
            Cleanup.Run(()=>output?.Dispose(),()=>textures?.Dispose(),()=>root?.Dispose(),()=>scene?.Dispose());
        });
    }
}
