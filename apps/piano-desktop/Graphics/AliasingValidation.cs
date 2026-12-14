using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
namespace Arsenal.Piano.Graphics;

public sealed partial class CollectionRenderer
{
    public sealed record EdgeResult(bool Passed,List<object> Cases);
    // Independent coverage oracles through the actual GPU composite. No copy of
    // the tone curve: full-coverage GPU colors define each reference endpoint.
    public EdgeResult ValidateEdgeResolve()
    {
        var rows=new List<object>();bool passed=true;
        var s=new Settings{Exposure=1,Glow=0,ColorRichness=1,AutomaticPeak=false,PeakNits=400};
        using var solid=new Shader("fullscreen.vert","solid",name=>name=="solid"?"#version 330 core\nuniform vec3 color;out vec4 frag;void main(){frag=vec4(color,1);}":SceneAsset.Text(name));
        float[] Read(RenderTarget target){var v=new float[target.Width*target.Height*4];GL.ReadPixels(0,0,target.Width,target.Height,PixelFormat.Rgba,PixelType.Float,v);if(v.Any(x=>!float.IsFinite(x)))throw new InvalidDataException("Nonfinite edge stimulus");return v;}
        void Upload(float[] data){Bind(complete!.Texture,0);GL.TexSubImage2D(TextureTarget.Texture2D,0,0,0,SceneWidth,SceneHeight,PixelFormat.Rgba,PixelType.Float,data);}
        void ClearBloom(){blur1!.Bind();GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit);}
        foreach(string quality in new[]{"High","Ultra","Reference"})foreach(int width in new[]{32,33}){
            s.Quality=quality;Resize(width,19,s);currentSettings=s;ClearBloom();using var target=new RenderTarget(width,19);
            foreach(bool hdr in new[]{false,true}){
                // Low-energy endpoints stay below either shoulder; a source texel
                // intersects each output pixel in exactly the area computed here.
                float[] Endpoint(float value){Upload(Enumerable.Range(0,SceneWidth*SceneHeight*4).Select(i=>i%4==3?1:value).ToArray());Composite(true,target,hdr,80,true);return Read(target);}
                var a=Endpoint(.1f);var b=Endpoint(.6f);float maxError=0;
                for(int edge=1;edge<SceneWidth;edge++){
                    var source=new float[SceneWidth*SceneHeight*4];
                    for(int y=0;y<SceneHeight;y++)for(int x=0;x<SceneWidth;x++){int j=(y*SceneWidth+x)*4;for(int c=0;c<3;c++)source[j+c]=x<edge?.1f:.6f;source[j+3]=1;}
                    Upload(source);Composite(true,target,hdr,80,true);var actual=Read(target);
                    for(int x=0;x<width;x++){float left=x*(float)SceneWidth/width,right=(x+1f)*SceneWidth/width,coverage=Math.Clamp((right-edge)/(right-left),0,1);int j=x*4;
                        for(int c=0;c<3;c++)maxError=Math.Max(maxError,Math.Abs(actual[j+c]-(a[j+c]+coverage*(b[j+c]-a[j+c]))));}
                }
                bool ok=maxError<.003f;passed&=ok;rows.Add(new{test="pixel footprint",quality,width,hdr,maxError,passed=ok});
                // Diagonals and thin strips exercise both axes, odd ratios, and
                // the top-down Windows flip. CPU weights come from intersecting
                // source and destination pixel rectangles, independent of GLSL.
                foreach(float slope in new[]{.13f,.7f,2.3f})foreach(float phase in new[]{.1f,.45f,.8f}){
                    var source=new float[SceneWidth*SceneHeight*4];var mask=new bool[SceneWidth*SceneHeight];
                    for(int y=0;y<SceneHeight;y++)for(int x=0;x<SceneWidth;x++){
                        int j=y*SceneWidth+x;mask[j]=Math.Abs(y-slope*x-2-phase)<.85f;
                        for(int c=0;c<3;c++)source[j*4+c]=mask[j]?.6f:.1f;source[j*4+3]=1;
                    }
                    Upload(source);Composite(true,target,hdr,80,true);var actual=Read(target);float error=0;
                    for(int y=0;y<19;y++)for(int x=0;x<width;x++){
                        double x0=x*(double)SceneWidth/width,x1=(x+1.0)*SceneWidth/width;
                        double y0=(18-y)*(double)SceneHeight/19,y1=(19.0-y)*SceneHeight/19,covered=0;
                        for(int sy=(int)Math.Floor(y0);sy<Math.Ceiling(y1);sy++)for(int sx=(int)Math.Floor(x0);sx<Math.Ceiling(x1);sx++)
                            if(sx<SceneWidth&&sy<SceneHeight&&mask[sy*SceneWidth+sx])covered+=(Math.Min(x1,sx+1)-Math.Max(x0,sx))*(Math.Min(y1,sy+1)-Math.Max(y0,sy));
                        float fraction=(float)(covered/((x1-x0)*(y1-y0)));int j=(y*width+x)*4;
                        for(int c=0;c<3;c++)error=Math.Max(error,Math.Abs(actual[j+c]-(a[j+c]+fraction*(b[j+c]-a[j+c]))));
                    }
                    ok=error<.003f;passed&=ok;rows.Add(new{test="thin diagonal footprint",quality,width,hdr,slope,phase,maxError=error,passed=ok});
                }
            }
        }
        s.Quality="High";Resize(16,16,s);currentSettings=s;ClearBloom();using(var target=new RenderTarget(16,16)){
            foreach(bool hdr in new[]{false,true})foreach(float peak in new[]{240f,400,1000,3234})foreach(var color in new[]{new Vector3(1),new Vector3(1,.45f,.015f),new Vector3(.03f,.1f,1)})foreach(float energy in new[]{1f,4,16,64}){
                s.PeakNits=peak;
                float[] Coverage(int count){msaa!.Bind();GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.Blend);GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit);GL.Enable(EnableCap.SampleMask);GL.SampleMask(0,(1<<count)-1);solid.Use();solid.Set("color",color*energy);Quad();GL.Disable(EnableCap.SampleMask);msaa.ResolveTo(complete!);Composite(true,target,hdr,80);return Read(target);}
                var full=Coverage(Samples);float maxError=0;
                for(int n=0;n<Samples;n++){var actual=Coverage(n);for(int c=0;c<3;c++)maxError=Math.Max(maxError,Math.Abs(actual[c]-full[c]*n/Samples));}
                bool ok=maxError<.002f*Math.Max(1,full.Take(3).Max());passed&=ok;
                rows.Add(new{test="bright sample coverage",hdr,peak,color=new[]{color.X,color.Y,color.Z},energy,maxError,passed=ok});
            }
        }
        CheckError();ResetGpuState();return new(passed,rows);
    }
}
