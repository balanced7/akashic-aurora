using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Arsenal.Piano.Core;
namespace Arsenal.Piano.Graphics;
public sealed class PianoRenderer : IDisposable
{
    readonly Shader mesh=new("mesh.vert","mesh.frag"),strings=new("strings.vert","strings.frag"),post=new("fullscreen.vert","post.frag");
    readonly List<GpuMesh> meshes=[];
    readonly float[] motion=new float[352],colors=new float[352],stringData=new float[352];
    readonly int emptyVao=GL.GenVertexArray();
    RenderTarget? msaa,opaque,complete,blur1,blur2;
    public int Width {get;private set;}
    public int Height {get;private set;}
    public int Samples {get;}
    public long Frames {get;private set;}
    public string Gpu {get;}=GL.GetString(StringName.Renderer);
    public string Driver {get;}=GL.GetString(StringName.Version);
    public string SourceHash {get;}
    public PianoRenderer()
    {
        var asset=SceneAsset.Load();SourceHash=asset.Sha256;
        foreach(var data in asset.Meshes)meshes.Add(new(data));
        meshes.Add(new(new MeshData{Name="Floor",Kind="floor",Vertices=[-4000,-30.33f,-4000,0,1,0,0,0,0,4000,-30.33f,-4000,0,1,0,0,0,0,4000,-30.33f,4000,0,1,0,0,0,0,-4000,-30.33f,4000,0,1,0,0,0,0],
            Indices=[0,2,1,0,3,2],Matrices=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1],Notes=[0],Color=[.01f,.02f,.03f],Roughness=.8f}));
        GL.GetInteger(GetPName.MaxSamples,out int max);Samples=Math.Min(4,max);
        if(Samples<1)throw new NotSupportedException("This GPU does not support multisampled HDR rendering.");
        GL.Enable(EnableCap.Multisample);
    }
    public void Resize(int w,int h)
    {
        if(w<1||h<1||Width==w&&Height==h)return;
        ClearTargets();Width=w;Height=h;
        msaa=new(w,h,Samples);opaque=new(w,h);complete=new(w,h);blur1=new(Math.Max(1,w/4),Math.Max(1,h/4));blur2=new(Math.Max(1,w/4),Math.Max(1,h/4));
    }
    public static Vector3 NoteColor(int midi,string palette)
    {
        float hue=palette switch{"Aurora"=>.48f+(midi%12)/12f*.3f,"Ember"=>.015f+(midi%12)/12f*.15f,_=>((midi%12)*7%12)/12f};
        hue-=MathF.Floor(hue);float h=hue*6;int i=(int)h;float f=h-i;
        Vector3 c=i switch{0=>new(1,f,0),1=>new(1-f,1,0),2=>new(0,1,f),3=>new(0,1-f,1),4=>new(f,0,1),_=>new(1,0,1-f)};
        return c*.82f+new Vector3(.08f);
    }
    public void Render(NoteEngine engine,Camera camera,Settings settings,double time)
    {
        if(msaa==null)return;
        for(int i=0;i<88;i++){
            var n=engine.Notes[i];var c=NoteColor(i+21,settings.Palette);int o=i*4;
            motion[o]=n.Level;motion[o+1]=n.Dip;motion[o+2]=n.Hammer;motion[o+3]=n.Damper;
            colors[o]=c.X;colors[o+1]=c.Y;colors[o+2]=c.Z;colors[o+3]=5*n.Velocity*n.Velocity*MathF.Exp(-(float)Math.Max(0,time-n.Strike)/.28f)+(n.Held?.3f*n.Velocity:0);
            float level=n.Level*1.1f+n.Flash*.45f;
            stringData[o]=c.X*level;stringData[o+1]=c.Y*level;stringData[o+2]=c.Z*level;stringData[o+3]=n.Amplitude;
        }
        GL.Disable(EnableCap.FramebufferSrgb);msaa.Bind();GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);
        GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.Blend);GL.Disable(EnableCap.CullFace);
        post.Use();post.Set("mode",0);Quad();
        GL.Enable(EnableCap.DepthTest);GL.DepthMask(true);
        mesh.Use();mesh.Set("view",camera.View);mesh.Set("projection",camera.Projection);mesh.Set("eye",camera.Eye);
        mesh.Set4("motion",motion);mesh.Set4("colors",colors);mesh.Set("pedal",engine.Pedal?1f:0f);mesh.Set("glass",0);
        foreach(var m in meshes)if(!m.Data.Glass&&m.Data.Kind!="strings")DrawMesh(m);
        // Lit ribbons are part of the opaque transmission image, as in the original Crystal.
        strings.Use();strings.Set("view",camera.View);strings.Set("projection",camera.Projection);strings.Set("resolution",new Vector2(Width,Height));strings.Set("time",(float)time);strings.Set4("strings",stringData);
        GL.Enable(EnableCap.Blend);GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);GL.DepthMask(false);
        foreach(var m in meshes)if(m.Data.Kind=="strings")m.Draw();
        GL.Disable(EnableCap.Blend);GL.DepthMask(true);msaa.ResolveTo(opaque!);
        // Frozen opaque snapshot avoids reading a texture currently being written.
        msaa.Bind();mesh.Use();mesh.Set("glass",1);mesh.Set("resolution",new Vector2(Width,Height));mesh.Set("opaqueScene",0);Bind(opaque!.Texture,0);
        GL.Enable(EnableCap.CullFace);GL.CullFace(TriangleFace.Back);
        foreach(var m in meshes)if(m.Data.Glass&&(!m.Data.Lid||settings.Lid))DrawMesh(m);
        GL.Disable(EnableCap.CullFace);msaa.ResolveTo(complete!);GL.Disable(EnableCap.DepthTest);
        post.Use();post.Set("scene",0);post.Set("bloom",1);post.Set("mode",1);blur1!.Bind();Bind(complete!.Texture,0);Quad();
        post.Set("mode",2);post.Set("direction",new Vector2(1f/blur1.Width,0));blur2!.Bind();Bind(blur1.Texture,0);Quad();
        post.Set("direction",new Vector2(0,1f/blur1.Height));blur1.Bind();Bind(blur2.Texture,0);Quad();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.Viewport(0,0,Width,Height);
        post.Set("mode",3);post.Set("exposure",settings.Exposure);post.Set("glow",settings.Glow);Bind(complete.Texture,0);Bind(blur1.Texture,1);Quad();
        GL.ActiveTexture(TextureUnit.Texture0);GL.BindVertexArray(0);Frames++;
    }
    void DrawMesh(GpuMesh m)
    {
        var d=m.Data;mesh.Set("kind",d.Kind switch{"key"=>1,"hammer"=>2,"hammerHead"=>3,"damper"=>4,"pedal"=>5,"floor"=>6,_=>0});
        mesh.Set("baseColor",new Vector3(d.Color[0],d.Color[1],d.Color[2]));mesh.Set("roughness",d.Roughness);mesh.Set("metalness",d.Metalness);mesh.Set("wood",m.Texture!=0?1:0);mesh.Set("albedo",2);Bind(m.Texture,2);m.Draw();
    }
    void Quad(){GL.BindVertexArray(emptyVao);GL.DrawArrays(PrimitiveType.Triangles,0,3);}
    static void Bind(int id,int unit){GL.ActiveTexture(TextureUnit.Texture0+unit);GL.BindTexture(TextureTarget.Texture2D,id);}
    public Bitmap Capture()
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.ReadBuffer(ReadBufferMode.Back);
        var bitmap=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var d=bitmap.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try{GL.ReadPixels(0,0,Width,Height,OpenTK.Graphics.OpenGL4.PixelFormat.Bgra,PixelType.UnsignedByte,d.Scan0);}finally{bitmap.UnlockBits(d);}
        bitmap.RotateFlip(RotateFlipType.RotateNoneFlipY);return bitmap;
    }
    public void CheckError(){var e=GL.GetError();if(e!=ErrorCode.NoError)throw new InvalidOperationException($"OpenGL error: {e}");}
    void ClearTargets(){msaa?.Dispose();opaque?.Dispose();complete?.Dispose();blur1?.Dispose();blur2?.Dispose();msaa=opaque=complete=blur1=blur2=null;}
    public void Dispose(){ClearTargets();foreach(var m in meshes)m.Dispose();mesh.Dispose();strings.Dispose();post.Dispose();GL.DeleteVertexArray(emptyVao);}
}
