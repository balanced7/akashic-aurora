using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
namespace Arsenal.Piano.Graphics;

internal sealed record ShaderDials(float Speed=1,float Detail=3,float Gap=.12f,float Spin=.25f,float Pulse=.5f,
    float Saturation=1,float Brightness=1,float Wire=.8f,float Round=.3f,float Star=.25f,float See=.5f,float Hue=.56f);

internal sealed class ScratchRenderer : IDisposable
{
    const string Vertex="#version 330 core\nvoid main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}";
    Shader? program;RenderTarget? target;readonly int vao=GL.GenVertexArray();string attempted="";
    public string Status {get;private set;}="Choose a shader";
    public long Revision {get;private set;}
    public bool Held {get;private set;}
    Bitmap? last;
    public static string Desktop(string source)=>Regex.Replace(Regex.Replace(source,@"^\s*#version[^\r\n]*","#version 330 core"),@"(?m)^\s*precision\s+\w+\s+\w+\s*;","");
    public Bitmap Render(string source,int width,int height,double time,ShaderDials d)
    {
        width=Math.Clamp(width,64,960);height=Math.Clamp(height,36,540);
        bool candidate=source!=attempted;
        if(candidate){
            attempted=source;
            try{
                if(source.Length>262144)throw new InvalidDataException("Shader exceeds 256 KiB");
                using var trial=new Candidate(new Shader(Vertex,Desktop(source),s=>s));
                trial.Validate();
                // Link first; the previous program remains live on a compiler error.
                var old=program;program=trial.Take();old?.Dispose();Revision++;Held=false;Status="LIVE · compiled";
            }catch(Exception ex){Status="Compile error · previous shader retained\n"+ex.Message;}
        }
        if(Held&&last!=null)return (Bitmap)last.Clone();
        if(target==null||target.Width!=width||target.Height!=height){target?.Dispose();target=new(width,height);}
        target.Bind();GL.Disable(EnableCap.FramebufferSrgb);GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.Blend);GL.Disable(EnableCap.CullFace);
        GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        if(program!=null){program.Use();program.Set("u_res",new Vector2(width,height));program.Set("u_time",(float)time*d.Speed);
            program.Set("u_sub",d.Detail);program.Set("u_gap",d.Gap);program.Set("u_spin",d.Spin);program.Set("u_pulse",d.Pulse);
            program.Set("u_sat",d.Saturation);program.Set("u_dim",d.Brightness);program.Set("u_wire",d.Wire);program.Set("u_round",d.Round);program.Set("u_star",d.Star);program.Set("u_see",d.See);program.Set("u_thick",.035f);
            var a=Color(d.Hue);var b=Color(d.Hue+.32f);program.Set("u_tint",a);program.Set("u_id0",a);program.Set("u_id1",b);
            GL.BindVertexArray(vao);GL.DrawArrays(PrimitiveType.Triangles,0,3);
        }
        GL.ReadBuffer(ReadBufferMode.ColorAttachment0);
        var bitmap=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var bits=bitmap.LockBits(new(0,0,width,height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try{GL.ReadPixels(0,0,width,height,OpenTK.Graphics.OpenGL4.PixelFormat.Bgra,PixelType.UnsignedByte,bits.Scan0);}finally{bitmap.UnlockBits(bits);}
        bitmap.RotateFlip(RotateFlipType.RotateNoneFlipY);
        if(watch.Elapsed.TotalMilliseconds>150){Held=true;Status="Held · frame exceeded 150 ms. Compile or choose another shader to resume.";}
        if(candidate&&program!=null){var values=new float[width*height*4];GL.ReadPixels(0,0,width,height,OpenTK.Graphics.OpenGL4.PixelFormat.Rgba,PixelType.Float,values);if(values.Any(v=>!float.IsFinite(v))){Held=true;Status="Held · non-finite shader output";}}
        GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.BindVertexArray(0);GL.UseProgram(0);
        var error=GL.GetError();if(error!=ErrorCode.NoError){bitmap.Dispose();throw new InvalidOperationException("Shader preview: "+error);}
        last?.Dispose();last=(Bitmap)bitmap.Clone();return bitmap;
    }
    static Vector3 Color(float hue){float H(float n)=>Math.Clamp(Math.Abs((hue*6+n)%6-3)-1,0,1);return new(H(0),H(4),H(2));}
    sealed class Candidate(Shader shader):IDisposable{
        Shader? value=shader;
        public void Validate(){
            GL.GetProgram(value!.Id,GetProgramParameterName.ActiveUniforms,out int count);
            for(int i=0;i<count;i++){
                string name=GL.GetActiveUniform(value.Id,i,out int size,out ActiveUniformType type);
                string baseName=name.Split('[')[0];
                if(type.ToString().Contains("Sampler",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException($"Texture input {name} is not supported in Shader Studio");
                ActiveUniformType? expected=baseName switch{
                    "u_res"=>ActiveUniformType.FloatVec2,"u_id0" or "u_id1" or "u_tint"=>ActiveUniformType.FloatVec3,
                    "u_time" or "u_sub" or "u_gap" or "u_spin" or "u_pulse" or "u_sat" or "u_dim" or "u_wire" or "u_round" or "u_star" or "u_see" or "u_thick"=>ActiveUniformType.Float,_=>null};
                if(expected!=null&&(type!=expected||size!=1||name.Contains('[')))throw new InvalidDataException($"Uniform {name} must be scalar {expected}; received {type}[{size}]");
            }
        }
        public Shader Take(){var result=value!;value=null;return result;}public void Dispose()=>value?.Dispose();
    }
    public void Dispose(){program?.Dispose();target?.Dispose();last?.Dispose();GL.DeleteVertexArray(vao);}
}
