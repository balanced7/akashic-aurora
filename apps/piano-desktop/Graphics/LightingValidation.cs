using System.Drawing.Imaging;
using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano.Graphics;

public sealed partial class CollectionRenderer
{
    public string LightingPass {get=>scene.LightingPass;set=>scene.LightingPass=value;}
    // A hue-preserving SDR reference of the actual HDR composite. This cannot
    // reproduce an OLED's luminance or gamut; the raw scRGB file retains both.
    public object CaptureHdrReference(string path,bool hdr=true,float? sdrReference=null)
    {
        using var target=new RenderTarget(Width,Height);Composite(true,target,hdr,sdrReference);
        var values=new float[Width*Height*4];GL.ReadPixels(0,0,Width,Height,OpenTK.Graphics.OpenGL4.PixelFormat.Rgba,PixelType.Float,values);
        if(values.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Nonfinite HDR reference");
        var bytes=new byte[values.Length*4];System.Buffer.BlockCopy(values,0,bytes,0,bytes.Length);File.WriteAllBytes(path+".scrgb",bytes);
        var grading=HdrGrading.Resolve(currentSettings!,null);
        float peak=hdr?grading.PeakNits:sdrReference??presenter?.SdrWhiteNits??80,maxY=0;long colored=0;
        byte Encode(float v)=>(byte)Math.Clamp((int)MathF.Round((v<=.0031308f?v*12.92f:1.055f*MathF.Pow(v,1/2.4f)-.055f)*255),0,255);
        using var image=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var pixels=new byte[Width*Height*4];
        for(int i=0;i<values.Length;i+=4){
            float r=values[i],g=values[i+1],b=values[i+2],y=r*.2126f+g*.7152f+b*.0722f;maxY=Math.Max(maxY,y*80);
            if(Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))>.2f)colored++;
            r*=80/peak;g*=80/peak;b*=80/peak;y=Math.Clamp(y*80/peak,0,1);
            float t=1;foreach(float d in new[]{r-y,g-y,b-y}){if(d>0)t=Math.Min(t,(1-y)/d);else if(d<0)t=Math.Min(t,-y/d);}
            pixels[i]=Encode(y+t*(b-y));pixels[i+1]=Encode(y+t*(g-y));pixels[i+2]=Encode(y+t*(r-y));pixels[i+3]=255;
        }
        var bits=image.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,image.PixelFormat);
        try{System.Runtime.InteropServices.Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}finally{image.UnlockBits(bits);}
        // Windows output is already top-down.
        image.Save(path+"-hdr-reference.png",ImageFormat.Png);GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);
        return new{hdr,peak,paperWhite=hdr?grading.PaperWhite:peak,maxLuminanceNits=maxY,coloredPixels=colored,width=Width,height=Height,encoding="little-endian float32 top-down RGBA scRGB; reference PNG maps output reference white to SDR white"};
    }
}
