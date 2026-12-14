using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Arsenal.Piano.RenderLab;

// A deterministic stress scene. Thin gold diagonals, alternating keys, a moving
// HDR card and a flashing emissive patch exercise different temporal inputs.
internal sealed class MotionPattern : IDisposable
{
    readonly ID3D12RootSignature root;
    readonly ID3D12PipelineState pipeline;
    const string Source = """
        cbuffer Frame : register(b0) {
            float2 size; float2 jitter;
            float offset; float previousOffset; float flash; float unused;
        };
        float4 VS(uint id : SV_VertexID) : SV_Position {
            float2 uv = float2((id << 1) & 2, id & 2);
            return float4(uv * float2(2,-2) + float2(-1,1), 0, 1);
        }
        struct Outputs {
            float4 color : SV_Target0;
            float depth : SV_Target1;
            float2 motion : SV_Target2;
            float reactive : SV_Target3;
        };
        Outputs PS(float4 position : SV_Position) {
            // Positive projection jitter moves the image right/down. Evaluate
            // the procedural scene at the inverse offset, as rasterized geometry
            // would be. See the SDK's jitter translation matrix convention.
            float2 p = position.xy - jitter;
            float2 uv = p / size;
            Outputs o; o.color=float4(.008,.014,.024,1);o.depth=.9;o.motion=0;o.reactive=0;
            if(uv.y<.40) {
                float d=abs(frac((p.y - p.x*.055)/19.0)-.5)*19.0;
                if(d<.40) {o.color=float4(4.0,1.45,.12,1);o.depth=.6;}
            }
            if(uv.y>.80) {
                float key=frac((p.x-offset)/19.0);
                o.color=float4(key<.70 ? float3(.8,.8,.8) : float3(.003,.005,.009),1);
                o.depth=.4;o.motion=float2((previousOffset-offset)/size.x,0);
            }
            if(p.x>offset && p.x<offset+size.x*.16 && uv.y>.48 && uv.y<.72) {
                o.color=float4(4.0,.08,1.2,1);o.depth=.3;
                o.motion=float2((previousOffset-offset)/size.x,0);
            }
            if(uv.x>.72 && uv.x<.84 && uv.y>.50 && uv.y<.70) {
                o.color=float4(float3(.02,.015,.025)+flash*float3(.0,3.0,1.0),1);
                o.depth=.35;o.reactive=1;
            }
            return o;
        }
        """;
    public MotionPattern(ID3D12Device device)
    {
        root = device.CreateRootSignature(new RootSignatureDescription(RootSignatureFlags.None,
            [new RootParameter(new RootConstants(0, 0, 8), ShaderVisibility.Pixel)]), RootSignatureVersion.Version1);
        try
        {
            pipeline = device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
            {
                RootSignature = root,
                VertexShader = Compiler.Compile(Source, "VS", "motion-pattern.hlsl", "vs_5_1"),
                PixelShader = Compiler.Compile(Source, "PS", "motion-pattern.hlsl", "ps_5_1"),
                RasterizerState = RasterizerDescription.CullNone,
                BlendState = BlendDescription.Opaque,
                DepthStencilState = DepthStencilDescription.None,
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = [Format.R16G16B16A16_Float, Format.R32_Float, Format.R16G16_Float, Format.R8_UNorm],
                SampleDescription = new SampleDescription(1, 0),
                SampleMask = uint.MaxValue
            });
        }
        catch { root.Dispose(); throw; }
    }
    public static float Offset(int frame, int width) => width * (frame >= 32 ? .37f : .12f) + frame % 32 * 1.25f;
    public static (float X, float Y) Jitter(int frame, int renderWidth, int outputWidth)
    {
        float Halton(int n, int b) { float value = 0, f = 1; while (n > 0) { f /= b; value += f * (n % b); n /= b; } return value; }
        double ratio = (double)outputWidth / renderWidth;
        int phases = (int)Math.Ceiling(8 * ratio * ratio);
        int i = frame % phases + 1; return (Halton(i, 2) - .5f, Halton(i, 3) - .5f);
    }
    public void Record(ID3D12GraphicsCommandList commands, CpuDescriptorHandle[] targets, int width, int height, int outputWidth, int frame)
    {
        var jitter = Jitter(frame, width, outputWidth);
        commands.SetPipelineState(pipeline); commands.SetGraphicsRootSignature(root);
        float[] constants = [width, height, jitter.X, jitter.Y, Offset(frame, width), Offset(Math.Max(0, frame - 1), width), frame % 32 is >= 16 and < 24 ? 1 : 0, 0];
        commands.SetGraphicsRoot32BitConstants(0, constants);
        commands.OMSetRenderTargets(targets); commands.RSSetViewport(0, 0, width, height); commands.RSSetScissorRect(width, height);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); commands.DrawInstanced(3, 1, 0, 0);
    }
    public void Dispose() { pipeline.Dispose(); root.Dispose(); }
}
