using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
namespace Arsenal.Piano.Graphics;
public sealed class Shader : IDisposable
{
    public int Id {get;}
    readonly Dictionary<string,int> locations=[];
    public Shader(string vertex,string fragment,Func<string,string>? source=null)
    {
        int Compile(ShaderType type,string text)
        {int s=GL.CreateShader(type);text=text.Replace("PI*aParam","3.14159265*aParam");GL.ShaderSource(s,1,[text],[System.Text.Encoding.UTF8.GetByteCount(text)]);GL.CompileShader(s);GL.GetShader(s,ShaderParameter.CompileStatus,out int ok);
         if(ok==0){string e=GL.GetShaderInfoLog(s);GL.DeleteShader(s);throw new InvalidOperationException(e);}return s;}
        source??=SceneAsset.Text;int v=0,f=0;
        try{v=Compile(ShaderType.VertexShader,source(vertex));f=Compile(ShaderType.FragmentShader,source(fragment));
            Id=GL.CreateProgram();GL.AttachShader(Id,v);GL.AttachShader(Id,f);GL.LinkProgram(Id);GL.GetProgram(Id,GetProgramParameterName.LinkStatus,out int linked);
            if(linked==0)throw new InvalidOperationException(GL.GetProgramInfoLog(Id));
        }catch{if(Id!=0)GL.DeleteProgram(Id);throw;}finally{if(v!=0)GL.DeleteShader(v);if(f!=0)GL.DeleteShader(f);}
    }
    int Location(string n){if(!locations.TryGetValue(n,out int p)){p=GL.GetUniformLocation(Id,n);locations[n]=p;}return p;}
    public void Use()=>GL.UseProgram(Id);
    public void Set(string n,int v)=>GL.Uniform1(Location(n),v);
    public void Set(string n,float v)=>GL.Uniform1(Location(n),v);
    public void Set(string n,Vector2 v)=>GL.Uniform2(Location(n),v);
    public void Set(string n,Vector3 v)=>GL.Uniform3(Location(n),v);
    public void Set(string n,Matrix4 v)=>GL.UniformMatrix4(Location(n),false,ref v);
    public void Set4(string n,float[] data)=>GL.Uniform4(Location(n),data.Length/4,data);
    public void Dispose()=>GL.DeleteProgram(Id);
}
public sealed class GpuMesh : IDisposable
{
    public MeshData Data {get;}
    readonly int vao,vbo,ebo,instances;
    public int Texture {get;}
    public GpuMesh(MeshData data)
    {
        Data=data;vao=GL.GenVertexArray();vbo=GL.GenBuffer();ebo=GL.GenBuffer();instances=GL.GenBuffer();
        GL.BindVertexArray(vao);GL.BindBuffer(BufferTarget.ArrayBuffer,vbo);
        GL.BufferData(BufferTarget.ArrayBuffer,data.Vertices.Length*4,data.Vertices,BufferUsageHint.StaticDraw);
        bool strings=data.Kind=="strings";int[] widths=strings?[3,3,3,4,2]:[3,3,1,2];int stride=widths.Sum()*4,offset=0;
        for(int i=0;i<widths.Length;i++){int location=!strings&&i==3?8:i;GL.EnableVertexAttribArray(location);GL.VertexAttribPointer(location,widths[i],VertexAttribPointerType.Float,false,stride,offset);offset+=widths[i]*4;}
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);GL.BufferData(BufferTarget.ElementArrayBuffer,data.Indices.Length*4,data.Indices,BufferUsageHint.StaticDraw);
        if(!strings){
            var b=new float[data.Notes.Length*17];for(int i=0;i<data.Notes.Length;i++){Array.Copy(data.Matrices,i*16,b,i*17,16);b[i*17+16]=data.Notes[i];}
            GL.BindBuffer(BufferTarget.ArrayBuffer,instances);GL.BufferData(BufferTarget.ArrayBuffer,b.Length*4,b,BufferUsageHint.StaticDraw);
            for(int j=0;j<5;j++){int a=3+j;GL.EnableVertexAttribArray(a);GL.VertexAttribPointer(a,j==4?1:4,VertexAttribPointerType.Float,false,68,j*16);GL.VertexAttribDivisor(a,1);}
        }
        GL.BindVertexArray(0);
        if(data.TexturePng!=null){
            using var stream=new MemoryStream(Convert.FromBase64String(data.TexturePng));using var bitmap=new Bitmap(stream);
            var pixels=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            Texture=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,Texture);
            try{GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Srgb8Alpha8,bitmap.Width,bitmap.Height,0,PixelFormat.Bgra,PixelType.UnsignedByte,pixels.Scan0);}finally{bitmap.UnlockBits(pixels);}
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.LinearMipmapLinear);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)TextureWrapMode.Repeat);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)TextureWrapMode.Repeat);GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        }
    }
    public void Draw(){GL.BindVertexArray(vao);GL.DrawElementsInstanced(PrimitiveType.Triangles,Data.Indices.Length,DrawElementsType.UnsignedInt,IntPtr.Zero,Data.Kind=="strings"?1:Data.Notes.Length);}
    public void Dispose(){GL.DeleteVertexArray(vao);GL.DeleteBuffer(vbo);GL.DeleteBuffer(ebo);GL.DeleteBuffer(instances);if(Texture!=0)GL.DeleteTexture(Texture);}
}
public sealed class RenderTarget : IDisposable
{
    public int Fbo {get;}
    public int Texture {get;}
    public int Depth {get;}
    public int Color {get;}
    public int Samples {get;}
    public int Width {get;}
    public int Height {get;}
    public RenderTarget(int w,int h,int samples=0,bool sampleable=false)
    {
        Width=w;Height=h;Fbo=GL.GenFramebuffer();GL.BindFramebuffer(FramebufferTarget.Framebuffer,Fbo);
        if(samples>0){
            if(sampleable){
                Texture=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2DMultisample,Texture);GL.TexImage2DMultisample(TextureTargetMultisample.Texture2DMultisample,samples,PixelInternalFormat.Rgba16f,w,h,true);
                GL.GetTexLevelParameter(TextureTarget.Texture2DMultisample,0,GetTextureParameter.TextureSamples,out int allocated);Samples=allocated;
                GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,TextureTarget.Texture2DMultisample,Texture,0);
            }else{
                Color=GL.GenRenderbuffer();GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,Color);GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer,samples,RenderbufferStorage.Rgba16f,w,h);
                GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,RenderbufferTarget.Renderbuffer,Color);
                GL.GetRenderbufferParameter(RenderbufferTarget.Renderbuffer,RenderbufferParameterName.RenderbufferSamples,out int allocated);Samples=allocated;
            }
            Depth=GL.GenRenderbuffer();GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,Depth);GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer,Samples,RenderbufferStorage.DepthComponent24,w,h);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.DepthAttachment,RenderbufferTarget.Renderbuffer,Depth);
        }else{
            Texture=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,Texture);GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba16f,w,h,0,PixelFormat.Rgba,PixelType.Float,IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)TextureWrapMode.ClampToEdge);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)TextureWrapMode.ClampToEdge);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,TextureTarget.Texture2D,Texture,0);
        }
        var status=GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);if(status!=FramebufferErrorCode.FramebufferComplete)throw new InvalidOperationException($"Framebuffer: {status}");
    }
    public void Bind(){GL.BindFramebuffer(FramebufferTarget.Framebuffer,Fbo);GL.Viewport(0,0,Width,Height);}
    public void ResolveTo(RenderTarget other)
    {GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,Fbo);GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer,other.Fbo);GL.BlitFramebuffer(0,0,Width,Height,0,0,other.Width,other.Height,ClearBufferMask.ColorBufferBit,BlitFramebufferFilter.Nearest);}
    public void GenerateMipmaps(){GL.ActiveTexture(TextureUnit.Texture0);GL.BindTexture(TextureTarget.Texture2D,Texture);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.LinearMipmapLinear);GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);}
    public void Dispose(){GL.DeleteFramebuffer(Fbo);if(Texture!=0)GL.DeleteTexture(Texture);if(Color!=0)GL.DeleteRenderbuffer(Color);if(Depth!=0)GL.DeleteRenderbuffer(Depth);}
}
