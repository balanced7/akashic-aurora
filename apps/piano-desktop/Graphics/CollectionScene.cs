using System.Text.Json;
using Arsenal.Piano.Scripting;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Arsenal.Piano.Core;
namespace Arsenal.Piano.Graphics;

public sealed class CollectionScene : IDisposable
{
    readonly V8SceneRuntime runtime;
    readonly Dictionary<string,NativeProgram> programs=[];
    readonly Dictionary<int,NativeTexture> textures=[];
    readonly Dictionary<int,NativeMesh> meshes=[];
    public SceneFrame Frame => runtime.State.Frame;
    public string Id => runtime.Id;
    public double ScriptMs => runtime.ScriptMs;
    // Source isolation used by the offscreen lighting review; never persisted.
    public string LightingPass {get;set;}="all";
    public int ProgramCount=>programs.Count;
    public int KeyDepthTexture {get;set;}
    public int KeyLightTexture {get;set;}
    public int KeyCausticsTexture {get;set;}
    public bool HasKeyLight=>meshes.Values.Any(m=>m.Data.Visible&&m.Data.Name.StartsWith("Native key emission atlas"));
    public bool HasKeyCaustics=>meshes.Values.Any(m=>m.Data.Visible&&m.Data.Name=="Native key caustics atlas");
    public int MeshCount=>meshes.Count;public int TextureCount=>textures.Count;
    public CollectionScene(VisualPackage? assets=null)
    {
        runtime=new(suffix=>assets?.Resource(suffix)??SceneAsset.Resource(suffix), watchdog:assets!=null);
    }
    public void Load(string id,Settings settings)
    {
        runtime.Load(id,settings);
        Clear();
        try {
            foreach(var t in runtime.State.Asset.Textures)textures[t.Id]=new(t);
            foreach(var data in runtime.State.Asset.Meshes){string key=data.VertexShader+'\n'+data.FragmentShader;if(!programs.TryGetValue(key,out var p)){p=new(data.VertexShader,data.FragmentShader,data.Name);programs[key]=p;}meshes.Add(data.Id,new(data,p));}
        } catch {Clear();throw;}
    }
    public void Update(NoteEngine notes,Camera camera,Settings settings,double time,float dt,int width,int height,HarmonySnapshot? harmony=null)
    {
        var view=new SceneCamera(Numerics(camera.View),Numerics(camera.Projection),ClipDepth.NegativeOneToOne,width,height);
        var next=runtime.Update(notes,view,settings,time,dt,harmony);
        foreach(var t in next.Textures){if(textures.TryGetValue(t.Id,out var texture))texture.Update(t);else textures[t.Id]=new(t);}
        foreach(var d in next.Meshes)meshes[d.Id].Update(d);
    }
    static System.Numerics.Matrix4x4 Numerics(Matrix4 m)=>new(m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44);
    public void Draw(Camera camera,Settings settings,int opaqueTexture,int width,int height,int pass,float renderScale=1)
    {
        foreach(var m in meshes.Values.OrderBy(m=>m.Data.Order)){
            var d=m.Data;if(!d.Visible||d.Count==0||d.DrawCount==0)continue;
            if(Program.Option("--debug-mesh") is string filter&&!d.Name.Contains(filter,StringComparison.OrdinalIgnoreCase))continue;
            int layer=d.Name=="Native key caustics atlas"?-2:d.Name.StartsWith("Native key emission atlas")?-1:d.Transmission?1:d.Transparent?2:0;if(layer!=pass)continue;
            var p=m.Program;p.Use();p.Set("viewMatrix",camera.View);p.Set("projectionMatrix",camera.Projection);p.Set("cameraPosition",camera.Eye);p.Set("isOrthographic",0);
            p.Set("nativeRenderScale",renderScale);
            Matrix4 model=Matrix(d.Matrix),mv=model*camera.View;var normal=new Matrix3(mv).Inverted().Transposed();
            p.Set("modelMatrix",model);p.Set("modelViewMatrix",mv);p.Set("normalMatrix",normal);
            p.Set("nativeNoteGain",settings.Lighting=="OLED stage"?2.4f:1f);p.Set("nativeViewport",new Vector2(width,height));p.Set("ambientLightColor",new Vector3(.015f));p.Set("receiveShadow",0);p.Set("studioStrength",d.Name=="Native floor"?0:settings.Reflection);
            p.Set("studioWarm",settings.Lighting=="Nocturne"?new Vector3(.67f,.48f,1):settings.Lighting=="OLED stage"?new Vector3(1,.67f,.32f):settings.Lighting=="Ember"?new Vector3(1,.40f,.12f):new Vector3(1,.76f,.56f));
            p.Set("studioCool",settings.Lighting=="OLED stage"?new Vector3(.3f,.63f,1):settings.Lighting=="Ember"?new Vector3(.65f,.38f,.25f):settings.Lighting=="Aurora"?new Vector3(.2f,1,.8f):new Vector3(.55f,.68f,1));
            ApplyLights(p,camera.View);int unit=0;
            foreach(var (name,v)in d.Uniforms){if(name is "kmKeyLightMap" or "kmCaustics" or "nativeSceneDepth")continue;if(v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("texture",out var id)){if(p.Location(name)<0)continue;if(unit>=12)throw new InvalidOperationException("Instrument exceeds 12 material textures; units 12-15 are reserved for optical and transmission passes.");if(textures.TryGetValue(id.GetInt32(),out var t)){GL.ActiveTexture(TextureUnit.Texture0+unit);GL.BindTexture(TextureTarget.Texture2D,t.Id);p.Set(name,unit++);}}else p.Set(name,v);}
            GL.ActiveTexture(TextureUnit.Texture12);GL.BindTexture(TextureTarget.Texture2D,pass<0?0:KeyDepthTexture);p.Set("nativeSceneDepth",12);
            p.Set("nativeInverseViewProjection",(camera.View*camera.Projection).Inverted());
            GL.ActiveTexture(TextureUnit.Texture13);GL.BindTexture(TextureTarget.Texture2D,pass==-2?0:KeyCausticsTexture);p.Set("kmCaustics",13);
            GL.ActiveTexture(TextureUnit.Texture14);GL.BindTexture(TextureTarget.Texture2D,pass<0?0:KeyLightTexture);p.Set("kmKeyLightMap",14);
            if(LightingPass=="direct")p.Set("studioStrength",0f);
            if(LightingPass=="environment"){
                p.Set("ambientLightColor",Vector3.Zero);
                for(int i=0;i<Frame.Lights.Count;i++){
                    p.Set($"directionalLights[{i}].color",Vector3.Zero);p.Set($"pointLights[{i}].color",Vector3.Zero);
                    p.Set($"hemisphereLights[{i}].skyColor",Vector3.Zero);p.Set($"hemisphereLights[{i}].groundColor",Vector3.Zero);
                    p.Set($"spotLights[{i}].color",Vector3.Zero);
                }
            }
            if(LightingPass=="no-coat")p.Set("clearcoat",0f);
            p.Set("nativeIblDiffuse",LightingPass is "specular" or "direct"?0f:1f);p.Set("nativeIblSpecular",LightingPass is "diffuse" or "direct"?0f:1f);
            if(LightingPass is "key" or "fill" or "rim"){
                if(LightingPass!="key")p.Set("nativeStudioKey",Vector3.Zero);
                if(LightingPass!="fill")p.Set("nativeStudioFill",Vector3.Zero);
                if(LightingPass!="rim")p.Set("nativeStudioRim",Vector3.Zero);
            }
            GL.ActiveTexture(TextureUnit.Texture15);GL.BindTexture(TextureTarget.Texture2D,opaqueTexture);p.Set("transmissionSamplerMap",15);p.Set("transmissionSamplerSize",new Vector2(width,height));
            if(Program.Arguments.Contains("--debug-hdr")&&d.Name=="Native floor"&&!File.Exists(Path.Combine(Program.DataRoot,"floor-uniforms.json")))p.Dump(Path.Combine(Program.DataRoot,"floor-uniforms.json"));
            if(d.DepthTest)GL.Enable(EnableCap.DepthTest);else GL.Disable(EnableCap.DepthTest);GL.DepthMask(d.DepthWrite);
            ApplyBlending(d);
            if(d.Side==2)GL.Disable(EnableCap.CullFace);else{GL.Enable(EnableCap.CullFace);GL.CullFace(d.Side==1?TriangleFace.Front:TriangleFace.Back);}
            m.Draw();
        }
        GL.DepthMask(true);GL.Disable(EnableCap.CullFace);GL.Disable(EnableCap.Blend);GL.BlendEquation(BlendEquationMode.FuncAdd);
    }
    static void ApplyBlending(NativeMeshData d)
    {
        if(d.Blending==0||d.Blending==1&&!d.Transparent){GL.Disable(EnableCap.Blend);return;}
        GL.Enable(EnableCap.Blend);
        BlendEquationMode Equation(int v)=>v switch{101=>BlendEquationMode.FuncSubtract,102=>BlendEquationMode.FuncReverseSubtract,103=>BlendEquationMode.Min,104=>BlendEquationMode.Max,_=>BlendEquationMode.FuncAdd};
        BlendingFactor Factor(int v)=>v switch{200=>BlendingFactor.Zero,201=>BlendingFactor.One,202=>BlendingFactor.SrcColor,203=>BlendingFactor.OneMinusSrcColor,204=>BlendingFactor.SrcAlpha,205=>BlendingFactor.OneMinusSrcAlpha,206=>BlendingFactor.DstAlpha,207=>BlendingFactor.OneMinusDstAlpha,208=>BlendingFactor.DstColor,209=>BlendingFactor.OneMinusDstColor,210=>BlendingFactor.SrcAlphaSaturate,_=>BlendingFactor.One};
        if(d.Blending==5){GL.BlendEquationSeparate(Equation(d.BlendEquation),Equation(d.BlendEquationAlpha??d.BlendEquation));GL.BlendFuncSeparate((BlendingFactorSrc)Factor(d.BlendSrc),(BlendingFactorDest)Factor(d.BlendDst),(BlendingFactorSrc)Factor(d.BlendSrcAlpha??d.BlendSrc),(BlendingFactorDest)Factor(d.BlendDstAlpha??d.BlendDst));}
        else{GL.BlendEquation(BlendEquationMode.FuncAdd);GL.BlendFuncSeparate(d.Premultiplied?BlendingFactorSrc.One:BlendingFactorSrc.SrcAlpha,d.Blending==2?BlendingFactorDest.One:BlendingFactorDest.OneMinusSrcAlpha,BlendingFactorSrc.One,d.Blending==2?BlendingFactorDest.One:BlendingFactorDest.OneMinusSrcAlpha);}
    }
    void ApplyLights(NativeProgram p,Matrix4 view)
    {
        int di=0,pi=0,hi=0,si=0;
        foreach(var l in Frame.Lights){Vector3 position=Vec(l.Position),target=Vec(l.Target),color=Vec(l.Color);
            if(l.Type=="DirectionalLight"){string n=$"directionalLights[{di++}]";p.Set(n+".direction",Vector3.TransformVector((position-target).Normalized(),view).Normalized());p.Set(n+".color",color);}
            if(l.Type=="PointLight"){string n=$"pointLights[{pi++}]";p.Set(n+".position",Vector3.TransformPosition(position,view));p.Set(n+".color",color);p.Set(n+".distance",l.Distance);p.Set(n+".decay",l.Decay);}
            if(l.Type=="HemisphereLight"){string n=$"hemisphereLights[{hi++}]";p.Set(n+".direction",Vector3.TransformVector(position.Normalized(),view));p.Set(n+".skyColor",color);p.Set(n+".groundColor",Vec(l.Ground));}
            if(l.Type=="SpotLight"){string n=$"spotLights[{si++}]";p.Set(n+".position",Vector3.TransformPosition(position,view));p.Set(n+".direction",Vector3.TransformVector((position-target).Normalized(),view));p.Set(n+".color",color);p.Set(n+".distance",l.Distance);p.Set(n+".decay",l.Decay);p.Set(n+".coneCos",MathF.Cos(l.Angle));p.Set(n+".penumbraCos",MathF.Cos(l.Angle*(1-l.Penumbra)));}
        }
    }
    public static Vector3 Vec(float[]? a)=>a is {Length:>=3}?new(a[0],a[1],a[2]):Vector3.Zero;
    public static float[] Values(Matrix4 m)=>[m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44];
    public static Matrix4 Matrix(float[] a)=>a.Length==16?new(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8],a[9],a[10],a[11],a[12],a[13],a[14],a[15]):Matrix4.Identity;
    void Clear(){foreach(var m in meshes.Values)m.Dispose();meshes.Clear();foreach(var p in programs.Values)p.Dispose();programs.Clear();foreach(var t in textures.Values)t.Dispose();textures.Clear();}
    public void Dispose(){Clear();runtime.Dispose();}
}
public sealed class NativeProgram : IDisposable
{
    public int Id {get;}readonly Dictionary<string,int> locations=[];readonly Dictionary<string,ActiveUniformType> types=[];
    public NativeProgram(string vertex,string fragment,string name)
    {
        // OpenTK's string convenience overload counts UTF-16 characters. GL needs
        // UTF-8 bytes, otherwise authored comments can truncate the closing braces.
        int Compile(string source,ShaderType type){int s=GL.CreateShader(type);GL.ShaderSource(s,1,[source],[System.Text.Encoding.UTF8.GetByteCount(source)]);GL.CompileShader(s);GL.GetShader(s,ShaderParameter.CompileStatus,out int ok);if(ok==0){string log=GL.GetShaderInfoLog(s);GL.DeleteShader(s);Directory.CreateDirectory(Program.DataRoot);File.WriteAllText(Path.Combine(Program.DataRoot,"failed-"+type+".glsl"),source);throw new InvalidOperationException(name+" "+type+": "+log);}return s;}
        int v=0,f=0;
        try{v=Compile(vertex,ShaderType.VertexShader);f=Compile(fragment,ShaderType.FragmentShader);Id=GL.CreateProgram();GL.AttachShader(Id,v);GL.AttachShader(Id,f);GL.LinkProgram(Id);GL.GetProgram(Id,GetProgramParameterName.LinkStatus,out int linked);if(linked==0)throw new InvalidOperationException(name+": "+GL.GetProgramInfoLog(Id));}
        catch{if(Id!=0)GL.DeleteProgram(Id);throw;}finally{if(v!=0)GL.DeleteShader(v);if(f!=0)GL.DeleteShader(f);}
        GL.GetProgram(Id,GetProgramParameterName.ActiveUniforms,out int count);for(int i=0;i<count;i++){string n=GL.GetActiveUniform(Id,i,out _,out var type);types[n]=type;if(n.EndsWith("[0]"))types[n[..^3]]=type;}
    }
    public void Use()=>GL.UseProgram(Id);
    public int Location(string n){if(!locations.TryGetValue(n,out int l))locations[n]=l=GL.GetUniformLocation(Id,n);return l;}
    public void Set(string n,int v)=>GL.Uniform1(Location(n),v);public void Set(string n,float v)=>GL.Uniform1(Location(n),v);
    public void Set(string n,Vector2 v)=>GL.Uniform2(Location(n),v);public void Set(string n,Vector3 v)=>GL.Uniform3(Location(n),v);
    public void Set(string n,Matrix4 v)=>GL.UniformMatrix4(Location(n),false,ref v);public void Set(string n,Matrix3 v)=>GL.UniformMatrix3(Location(n),false,ref v);
    public void Set(string n,JsonElement v){int l=Location(n);if(l<0)return;types.TryGetValue(n,out var type);
        if(v.ValueKind==JsonValueKind.True||v.ValueKind==JsonValueKind.False){GL.Uniform1(l,v.GetBoolean()?1:0);return;}
        if(v.ValueKind==JsonValueKind.Number){if(type is ActiveUniformType.Int or ActiveUniformType.Bool)GL.Uniform1(l,v.GetInt32());else GL.Uniform1(l,v.GetSingle());return;}
        if(v.ValueKind!=JsonValueKind.Array)return;float[] a=v.EnumerateArray().Select(x=>x.GetSingle()).ToArray();if(a.Length==0)return;
        switch(type){case ActiveUniformType.FloatVec2:GL.Uniform2(l,a.Length/2,a);break;case ActiveUniformType.FloatVec3:GL.Uniform3(l,a.Length/3,a);break;case ActiveUniformType.FloatVec4:GL.Uniform4(l,a.Length/4,a);break;case ActiveUniformType.FloatMat3:GL.UniformMatrix3(l,a.Length/9,false,a);break;case ActiveUniformType.FloatMat4:GL.UniformMatrix4(l,a.Length/16,false,a);break;default:GL.Uniform1(l,a.Length,a);break;}
    }
    public void Dispose()=>GL.DeleteProgram(Id);
    public void Dump(string path){var output=new Dictionary<string,object>();foreach(var (name,type)in types){int count=type switch{ActiveUniformType.FloatMat4=>16,ActiveUniformType.FloatMat3=>9,ActiveUniformType.FloatVec4=>4,ActiveUniformType.FloatVec3=>3,ActiveUniformType.FloatVec2=>2,_=>1};var a=new float[count];GL.GetUniform(Id,Location(name),a);output[name]=a.Select(x=>x.ToString("R")).ToArray();}File.WriteAllText(path,JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));}
}
public sealed class NativeMesh : IDisposable
{
    public NativeMeshData Data {get;private set;}public NativeProgram Program {get;}
    readonly int vao,ebo;readonly Dictionary<string,(int Buffer,int Length)> buffers=[];readonly PrimitiveType mode;readonly int indexCount;
    public NativeMesh(NativeMeshData d,NativeProgram program){Data=d;Program=program;try{vao=GL.GenVertexArray();GL.BindVertexArray(vao);mode=d.Mode switch{"points"=>PrimitiveType.Points,"lines"=>PrimitiveType.Lines,"lineStrip"=>PrimitiveType.LineStrip,_=>PrimitiveType.Triangles};if(d.Indices!=null){ebo=GL.GenBuffer();GL.BindBuffer(BufferTarget.ElementArrayBuffer,ebo);GL.BufferData(BufferTarget.ElementArrayBuffer,d.Indices.Length*4,d.Indices,BufferUsageHint.StaticDraw);indexCount=d.Indices.Length;}Update(d);}catch{Dispose();throw;}}
    public void Update(NativeMeshData d){Data=d;GL.BindVertexArray(vao);foreach(var a in d.Attributes){int location=GL.GetAttribLocation(Program.Id,a.Name);if(location<0)continue;if(!buffers.TryGetValue(a.Name,out var b)){b=(GL.GenBuffer(),a.Data.Length);buffers[a.Name]=b;GL.BindBuffer(BufferTarget.ArrayBuffer,b.Buffer);GL.BufferData(BufferTarget.ArrayBuffer,a.Data.Length*4,a.Data,BufferUsageHint.DynamicDraw);int columns=a.Size==16?4:1,width=a.Size==16?4:a.Size;for(int i=0;i<columns;i++){GL.EnableVertexAttribArray(location+i);GL.VertexAttribPointer(location+i,width,VertexAttribPointerType.Float,false,a.Size*4,i*16);GL.VertexAttribDivisor(location+i,a.Divisor);}}else{GL.BindBuffer(BufferTarget.ArrayBuffer,b.Buffer);if(b.Length!=a.Data.Length)throw new InvalidDataException("Dynamic buffer resized without rebuild: "+a.Name);GL.BufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,a.Data.Length*4,a.Data);}}}
    public void Draw(){GL.BindVertexArray(vao);if(ebo!=0)GL.DrawElementsInstanced(mode,Math.Min(Data.DrawCount,indexCount-Data.Start),DrawElementsType.UnsignedInt,(IntPtr)(Data.Start*4),Data.Count);else GL.DrawArraysInstanced(mode,Data.Start,Data.DrawCount,Data.Count);}
    public void Dispose(){GL.DeleteVertexArray(vao);if(ebo!=0)GL.DeleteBuffer(ebo);foreach(var b in buffers.Values)GL.DeleteBuffer(b.Buffer);}
}
public sealed class NativeTexture : IDisposable
{
    public int Id {get;}=GL.GenTexture();Bitmap? canvas;int width,height;
    public NativeTexture(TextureData data){try{Update(data);}catch{Dispose();throw;}}
    public void Update(TextureData d){GL.BindTexture(TextureTarget.Texture2D,Id);GL.PixelStore(PixelStoreParameter.UnpackAlignment,1);
        if(d.Png!=null){using var ms=new MemoryStream(Convert.FromBase64String(d.Png));using var source=new Bitmap(ms);canvas?.Dispose();canvas=new Bitmap(source);UploadBitmap(d);}
        else if(d.Data!=null){if(d.Data.Length!=checked(d.Width*d.Height*d.Channels))throw new InvalidDataException($"Texture {d.Id} has {d.Data.Length} values for {d.Width}x{d.Height}x{d.Channels}");var format=d.Channels switch{1=>PixelFormat.Red,2=>PixelFormat.Rg,3=>PixelFormat.Rgb,_=>PixelFormat.Rgba};var internalFormat=d.Float?(d.Channels==1?PixelInternalFormat.R32f:d.Channels==2?PixelInternalFormat.Rg32f:d.Channels==3?PixelInternalFormat.Rgb32f:PixelInternalFormat.Rgba32f):d.Srgb?PixelInternalFormat.Srgb8Alpha8:PixelInternalFormat.Rgba8;
            if(d.Float)GL.TexImage2D(TextureTarget.Texture2D,0,internalFormat,d.Width,d.Height,0,format,PixelType.Float,d.Data);else{byte[] bytes=d.Data.Select(x=>(byte)x).ToArray();GL.TexImage2D(TextureTarget.Texture2D,0,internalFormat,d.Width,d.Height,0,format,PixelType.UnsignedByte,bytes);}}
        else if(d.Commands.ValueKind==JsonValueKind.Array&&canvas!=null){NativeCanvas.Paint(canvas,d.Commands);UploadBitmap(d);}
        else if(width==0){byte[] pixel=[255,255,255,255];GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba8,1,1,0,PixelFormat.Rgba,PixelType.UnsignedByte,pixel);}
        width=d.Width;height=d.Height;
        var min=d.MinFilter switch{1003=>TextureMinFilter.Nearest,1004=>TextureMinFilter.NearestMipmapNearest,1005=>TextureMinFilter.NearestMipmapLinear,1007=>TextureMinFilter.LinearMipmapNearest,1008=>TextureMinFilter.LinearMipmapLinear,_=>TextureMinFilter.Linear};
        bool mipFilter=min is not TextureMinFilter.Nearest and not TextureMinFilter.Linear;
        if(mipFilter&&d.Mipmaps)GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        else if(mipFilter)min=d.Nearest?TextureMinFilter.Nearest:TextureMinFilter.Linear;
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)min);GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)(d.Nearest?TextureMagFilter.Nearest:TextureMagFilter.Linear));GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)(d.Repeat?TextureWrapMode.Repeat:TextureWrapMode.ClampToEdge));GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)(d.Repeat?TextureWrapMode.Repeat:TextureWrapMode.ClampToEdge));
        if(d.Anisotropy>1&&HasAnisotropy()){GL.GetFloat((GetPName)0x84FF,out float max);GL.TexParameter(TextureTarget.Texture2D,(TextureParameterName)0x84FE,Math.Clamp(d.Anisotropy,1,max));}
    }
    static bool HasAnisotropy(){GL.GetInteger(GetPName.NumExtensions,out int count);for(int i=0;i<count;i++)if(GL.GetString(StringNameIndexed.Extensions,i) is "GL_EXT_texture_filter_anisotropic" or "GL_ARB_texture_filter_anisotropic")return true;return false;}
    void UploadBitmap(TextureData d){using var b=new Bitmap(canvas!);if(d.Flip)b.RotateFlip(RotateFlipType.RotateNoneFlipY);var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);try{GL.TexImage2D(TextureTarget.Texture2D,0,d.Srgb?PixelInternalFormat.Srgb8Alpha8:PixelInternalFormat.Rgba8,b.Width,b.Height,0,PixelFormat.Bgra,PixelType.UnsignedByte,bits.Scan0);}finally{b.UnlockBits(bits);}}
    public void Dispose(){GL.DeleteTexture(Id);canvas?.Dispose();}
}
