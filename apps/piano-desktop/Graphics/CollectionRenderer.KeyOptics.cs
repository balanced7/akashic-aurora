using OpenTK.Graphics.OpenGL4;
using Arsenal.Piano.Core;
namespace Arsenal.Piano.Graphics;

public sealed partial class CollectionRenderer
{
    RenderTarget? keyLight,keyCaustics;
    int mistDepthFbo,mistDepthTexture;
    void CaptureKeyMistDepth(){
        scene.KeyDepthTexture=0;if(!scene.HasKeyLight)return;
        if(mistDepthFbo==0){
            mistDepthFbo=GL.GenFramebuffer();mistDepthTexture=GL.GenTexture();
            GL.ActiveTexture(TextureUnit.Texture12);GL.BindTexture(TextureTarget.Texture2D,mistDepthTexture);
            GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.DepthComponent24,SceneWidth,SceneHeight,0,PixelFormat.DepthComponent,PixelType.UnsignedInt,IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Nearest);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,mistDepthFbo);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,FramebufferAttachment.DepthAttachment,TextureTarget.Texture2D,mistDepthTexture,0);
            GL.DrawBuffer(DrawBufferMode.None);GL.ReadBuffer(ReadBufferMode.None);
            if(GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer)!=FramebufferErrorCode.FramebufferComplete)throw new InvalidOperationException("Mist depth target incomplete");
            GL.BindTexture(TextureTarget.Texture2D,0);
        }
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,msaa!.Fbo);GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer,mistDepthFbo);
        GL.BlitFramebuffer(0,0,SceneWidth,SceneHeight,0,0,SceneWidth,SceneHeight,ClearBufferMask.DepthBufferBit,BlitFramebufferFilter.Nearest);
        scene.KeyDepthTexture=mistDepthTexture;
    }
    void RenderKeyOptics(Camera camera,Settings settings)
    {
        // Regenerated from this frame's scene; no cached image can survive a
        // package rollback, camera move, MIDI event or instrument replacement.
        GL.Disable(EnableCap.FramebufferSrgb);
        GL.ActiveTexture(TextureUnit.Texture13);GL.BindTexture(TextureTarget.Texture2D,0);
        GL.ActiveTexture(TextureUnit.Texture14);GL.BindTexture(TextureTarget.Texture2D,0);
        GL.ActiveTexture(TextureUnit.Texture0);GL.BindTexture(TextureTarget.Texture2D,0);
        scene.KeyCausticsTexture=scene.KeyLightTexture=0;
        GL.GetFloat(GetPName.ColorClearValue,out OpenTK.Mathematics.Vector4 clear);
        try{
            GL.ClearColor(0,0,0,0);
            if(scene.HasKeyCaustics){
                keyCaustics??=new(1024,256);keyCaustics.Bind();GL.Clear(ClearBufferMask.ColorBufferBit);
                scene.Draw(camera,settings,0,1024,256,-2);scene.KeyCausticsTexture=keyCaustics.Texture;
            }
            if(scene.HasKeyLight){
                keyLight??=new(1024,256);keyLight.Bind();GL.Clear(ClearBufferMask.ColorBufferBit);
                // Opaque white top surfaces first, black tops overwrite them:
                // emission under a black key must never leak into this map.
                scene.Draw(camera,settings,0,1024,256,-1);keyLight.GenerateMipmaps();
                scene.KeyLightTexture=keyLight.Texture;
            }
        }finally{
            GL.ClearColor(clear.X,clear.Y,clear.Z,clear.W);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.Viewport(0,0,SceneWidth,SceneHeight);
            GL.ActiveTexture(TextureUnit.Texture0);
        }
    }
    public object KeyOpticsDiagnostics=>new{lightAllocated=keyLight!=null,causticsAllocated=keyCaustics!=null,lightActive=scene.HasKeyLight,causticsActive=scene.HasKeyCaustics};
    public void ValidateKeyOptics(string directory){
        foreach(var (name,target) in new[]{("emission",keyLight),("caustics",keyCaustics)}){
            if(target==null)continue;CheckFinite(target);target.Bind();
            var values=new float[target.Width*target.Height*4];
            GL.ReadPixels(0,0,target.Width,target.Height,PixelFormat.Rgba,PixelType.Float,values);
            File.WriteAllText(Path.Combine(directory,name+"-atlas.json"),System.Text.Json.JsonSerializer.Serialize(new{target.Width,target.Height,max=values.Max(),mean=values.Average()}));
            using var picture=new System.Drawing.Bitmap(target.Width,target.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var data=picture.LockBits(new System.Drawing.Rectangle(0,0,target.Width,target.Height),System.Drawing.Imaging.ImageLockMode.WriteOnly,picture.PixelFormat);
            try{GL.ReadPixels(0,0,target.Width,target.Height,PixelFormat.Bgra,PixelType.UnsignedByte,data.Scan0);}finally{picture.UnlockBits(data);}
            picture.RotateFlip(System.Drawing.RotateFlipType.RotateNoneFlipY);picture.Save(Path.Combine(directory,name+"-atlas.png"));
        }
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);
    }
    void ClearKeyOptics(){keyLight?.Dispose();keyCaustics?.Dispose();keyLight=keyCaustics=null;scene.KeyCausticsTexture=scene.KeyLightTexture=scene.KeyDepthTexture=0;
        if(mistDepthFbo!=0)GL.DeleteFramebuffer(mistDepthFbo);if(mistDepthTexture!=0)GL.DeleteTexture(mistDepthTexture);mistDepthFbo=mistDepthTexture=0;}
}
