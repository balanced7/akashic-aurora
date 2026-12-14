using System.Numerics;
using System.Text.Json;
using Arsenal.Piano.Core;

static class SceneContractChecks
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Reject(Action action) { try { action(); } catch (InvalidDataException) { return; } throw new Exception("Invalid update accepted"); }
    static NativeMeshData Mesh(int id) => new() { Id=id, Name=$"mesh-{id}", Matrix=SceneCamera.Values(Matrix4x4.Identity),
        Vertices=3, Count=1, DrawCount=3, VertexShader="desktop GLSL", Attributes=[new(){Name="position",Size=3,Data=new float[9]}] };
    public static void Register(Action<string, Action> test)
    {
        test("portable core has no graphics, platform or scripting dependency", () => {
            var references=typeof(NoteEngine).Assembly.GetReferencedAssemblies().Select(x=>x.Name!).ToArray();
            Check(!references.Any(x=>x.Contains("OpenTK")||x.Contains("Vortice")||x.Contains("ClearScript")||x.Contains("Windows")||x.Contains("Drawing")),string.Join(",",references));
            Check(typeof(SceneState).Assembly==typeof(NoteEngine).Assembly,"Scene and music do not share the portable core");
        });
        test("scene deltas retain omitted attributes and use stable IDs in any order", () => {
            var a=Mesh(41);var b=Mesh(7);var state=new SceneState(new(){Meshes=[a,b]});
            var next=Mesh(41);next.Attributes=[];var changed=Mesh(7);changed.Attributes[0].Data[0]=3;
            state.Apply(new(){Meshes=[changed,next]});
            Check(ReferenceEquals(state.Meshes[41].Attributes["position"],a.Attributes[0]),"Static buffer was discarded/copied");
            Check(state.Meshes[7].Attributes["position"].Data[0]==3,"Changed buffer not published");
            Check(state.Frame.Meshes[1].Attributes.Count==0,"Unchanged buffer replayed");
            Check(state.Meshes[41].Definition.VertexShader=="desktop GLSL" && next.Name==a.Name,"Static metadata lost");
            var empty=Mesh(7);empty.Attributes=[];var command=JsonSerializer.SerializeToElement(new[]{new{op="draw"}});
            state.Apply(new(){Meshes=[empty,next],Textures=[new(){Id=2,Width=2,Height=2,Commands=command}]});
            state.Apply(new(){Meshes=[empty,next]});
            Check(state.Frame.Textures.Count==0 && state.Meshes[7].Attributes["position"].Data[0]==3,"Incremental command replayed or cached data lost");
        });
        test("invalid scene deltas cannot partially publish or change topology", () => {
            var state=new SceneState(new(){Meshes=[Mesh(41),Mesh(7)]});var old=state.Frame;
            var good=Mesh(41);good.Attributes[0].Data[0]=9;var bad=Mesh(7);bad.Attributes[0].Data=new float[12];
            Reject(()=>state.Apply(new(){Meshes=[good,bad]}));
            Reject(()=>state.Apply(new(){Meshes=[good,good]}));
            Reject(()=>state.Apply(new(){Meshes=[good,Mesh(2)]}));
            bad=Mesh(7);bad.Matrix[3]=float.NaN;Reject(()=>state.Apply(new(){Meshes=[good,bad]}));
            bad=Mesh(7);bad.DrawCount=4;Reject(()=>state.Apply(new(){Meshes=[good,bad]}));
            bad=Mesh(7);bad.Attributes[0].Data[8]=float.PositiveInfinity;Reject(()=>state.Apply(new(){Meshes=[good,bad]}));
            Reject(()=>state.Apply(new(){Meshes=[good,Mesh(7)],Textures=[new(){Id=2,Width=2,Height=2,Data=[1]}]}));
            var badInitial=Mesh(7);badInitial.Attributes[0].Data[8]=float.NaN;
            Reject(()=>new SceneState(new(){Meshes=[badInitial]}));
            Reject(()=>new SceneState(new(){Meshes=[Mesh(7)],Textures=[new(){Id=2,Width=2,Height=2,Data=[1]}]}));
            Check(state.Revision==0 && ReferenceEquals(old,state.Frame) && state.Meshes[41].Attributes["position"].Data[0]==0,"Rejected update partially published");
        });
        test("hidden instanced draw can grow within baked capacity", () => {
            var a=Mesh(4);a.Count=0;a.Attributes.Add(new(){Name="instanceMatrix",Size=16,Divisor=1,Data=new float[32]});
            var state=new SceneState(new(){Meshes=[a]});var next=Mesh(4);next.Attributes=[];next.Count=2;state.Apply(new(){Meshes=[next]});
            next=Mesh(4);next.Attributes=[];next.Count=3;Reject(()=>state.Apply(new(){Meshes=[next]}));
            Check(state.Meshes[4].State.Count==2,"Capacity rejection changed instance count");
        });
        test("camera clip conversion preserves XY lens shift and maps near/far", () => {
            var projection=Matrix4x4.CreatePerspectiveFieldOfView(.8f,1.6f,.5f,1200);
            projection.M31=.12f;projection.M32=-.08f;
            var camera=new SceneCamera(Matrix4x4.Identity,projection,ClipDepth.ZeroToOne,853,479);camera.Validate();
            var gl=camera.ProjectionFor(ClipDepth.NegativeOneToOne);
            foreach(var (z,expected) in new[]{(-.5f,-1f),(-1200f,1f)}){
                var p=new Vector4(.15f,.3f,z,1);var a=Vector4.Transform(p,projection);var b=Vector4.Transform(p,gl);
                Check(Math.Abs(b.Z/b.W-expected)<.00001f,"Depth range mismatch");
                Check(a.X==b.X&&a.Y==b.Y&&a.W==b.W,"Conversion changed the lens");
            }
            var roundtrip=(camera with{Projection=gl,Depth=ClipDepth.NegativeOneToOne}).ProjectionFor(ClipDepth.ZeroToOne);
            Check(SceneCamera.Values(roundtrip).Zip(SceneCamera.Values(projection)).All(p=>Math.Abs(p.First-p.Second)<.000001f),"Projection roundtrip changed matrix");
            var model=Matrix4x4.CreateRotationY(.4f)*Matrix4x4.CreateTranslation(3,5,7);
            var values=SceneCamera.Values(model);Check(values[12]==3&&values[13]==5&&values[14]==7&&values[3]==0,"Wrong matrix serialization convention");
        });
    }
}
