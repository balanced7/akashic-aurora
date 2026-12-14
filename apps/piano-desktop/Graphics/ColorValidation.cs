using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano.Graphics;

public sealed partial class CollectionRenderer
{
    public object ValidateBloomOutput()
    {
        var s=new Settings{Quality="High"};Resize(32,32,s);currentSettings=s;
        using var target=new RenderTarget(8,8);var receipts=new List<object>();
        float[][] colors=[[1,1,1],[1,.82f,.59f],[1,.01f,.01f],[.01f,1,.01f],[.01f,.01f,1]];
        foreach(var color in colors){float previous=0;
            foreach(float energy in new[]{0f,.4f,.674f,.675f,.676f,.8f,1,1.124f,1.125f,1.126f,1.2f,1.349f,1.35f,1.351f,1.5f,2,2.249f,2.25f,2.251f,3,6,12}){
                var data=new float[32*32*4];for(int i=0;i<data.Length;i+=4){for(int c=0;c<3;c++)data[i+c]=color[c]*energy;data[i+3]=1;}
                Bind(complete!.Texture,0);GL.TexSubImage2D(TextureTarget.Texture2D,0,0,0,32,32,PixelFormat.Rgba,PixelType.Float,data);
                target.Bind();UsePost();post.Set("mode",1);post.Set("scene",0);Quad();
                var values=new float[8*8*4];GL.ReadPixels(0,0,8,8,PixelFormat.Rgba,PixelType.Float,values);CheckError();
                if(values.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Nonfinite bloom stimulus");
                float output=Math.Max(values[0],Math.Max(values[1],values[2]));bool pale=color.Min()>.5f;
                if(energy<=1.2f&&pale&&output>.0001f)throw new InvalidDataException($"Ordinary white surfaces bloom: input {energy}, output {output}");
                if(energy>=2&&output<.01f)throw new InvalidDataException("Bright source lost bloom");
                if(output+.001f<previous)throw new InvalidDataException("Nonmonotonic bloom extraction");
                for(int c=0;c<3;c++)if(Math.Abs(values[c]-color[c]*output)>.01f)throw new InvalidDataException("Bloom changed source hue");
                previous=output;receipts.Add(new{color,energy,output});
            }
        }
        ResetGpuState();return receipts;
    }
    // Real shader/FP16 tests. Upload ramps into the same scene texture used by
    // the renderer and read the actual composite, rather than duplicating GLSL.
    public object ValidateColorOutput()
    {
        var s=new Settings{Quality="High",Exposure=1,Glow=0,AutomaticPeak=false};
        const int width=512,rows=8;Resize(width,rows,s);currentSettings=s;
        float[][] colors=[[1,1,1],[1,0,0],[0,1,0],[0,0,1],[1,.5f,.01f],[.02f,1,1],[1,.01f,.5f],[.2f,.4f,1]];
        var data=new float[width*rows*4];
        for(int y=0;y<rows;y++)for(int x=0;x<width;x++){float value=x==0?0:MathF.Pow(2,-12+18*(x-1f)/(width-2));int i=(y*width+x)*4;for(int c=0;c<3;c++)data[i+c]=value*colors[y][c];data[i+3]=1;}
        Bind(complete!.Texture,0);GL.TexSubImage2D(TextureTarget.Texture2D,0,0,0,width,rows,PixelFormat.Rgba,PixelType.Float,data);
        blur1!.Bind();GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit);
        using var target=new RenderTarget(width,rows);var receipts=new List<object>();
        foreach(float peak in new[]{240f,400,1000})foreach(float richness in new[]{0f,.5f,1})foreach(bool hdr in new[]{false,true}){
            s.PeakNits=peak;s.ColorRichness=richness;Composite(hdr,target,hdr,resolvedInput:true);
            var values=new float[data.Length];GL.ReadPixels(0,0,width,rows,PixelFormat.Rgba,PixelType.Float,values);CheckError();
            int negatives=0,black=0;float maxY=0,maxQuantizationDip=0;
            for(int y=0;y<rows;y++){float previousY=0;for(int x=0;x<width;x++){
                // Windows presentation flips vertically; compare each row to itself.
                int i=(y*width+x)*4;float r=values[i],g=values[i+1],b=values[i+2];
                if(!float.IsFinite(r+g+b))throw new InvalidDataException("Nonfinite color ramp");
                if(x==0){if(r!=0||g!=0||b!=0)throw new InvalidDataException("Black is not exact zero");black++;}
                float luminance=r*.2126f+g*.7152f+b*.0722f;
                // At a flat shoulder, FP16 rounding can move one representable
                // value either way. Bound that error to one relative half ULP.
                maxQuantizationDip=Math.Max(maxQuantizationDip,previousY-luminance);
                if(luminance+.001f*(hdr?peak/80:1)<previousY)throw new InvalidDataException($"Nonmonotonic ramp {peak}/{richness}/{hdr}/{y}/{x}: previous={previousY}, now={luminance}, rgb={r},{g},{b}");previousY=luminance;maxY=Math.Max(maxY,luminance);
                if(hdr){
                    if(r<0||g<0||b<0)negatives++;
                    // Independent inverse transform: the HDR color must fit a
                    // P3 RGB cube bounded by the chosen display peak.
                    float pr=.82246197f*r+.17753803f*g,pg=.0331942f*r+.9668058f*g,pb=.01708263f*r+.07239744f*g+.91051993f*b;
                    if(Math.Min(pr,Math.Min(pg,pb))<-.004f||Math.Max(pr,Math.Max(pg,pb))>peak/80+.02f)throw new InvalidDataException("HDR exceeds target color volume");
                }else if(Math.Min(r,Math.Min(g,b))<0||Math.Max(r,Math.Max(g,b))>1)throw new InvalidDataException("SDR gamut escaped");
                if(y==(hdr?rows-1:0)&&Math.Max(Math.Abs(r-g),Math.Abs(g-b))>.004f)throw new InvalidDataException("Neutral ramp changed hue");
            }}
            if(hdr&&richness>0&&negatives==0)throw new InvalidDataException("Wide gamut was clipped");
            receipts.Add(new{peak,richness,hdr,blackSamples=black,negativeWideGamutPixels=negatives,maxLuminance=hdr?maxY*80:maxY,maxQuantizationDip});
        }
        ResetGpuState();return receipts;
    }
}
