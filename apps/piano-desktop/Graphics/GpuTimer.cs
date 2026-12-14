using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano.Graphics;

// Delayed nonblocking queries measure GPU execution, separately from UI intervals.
public sealed class GpuTimer : IDisposable
{
    readonly Queue<int> free=new(),pending=new();readonly List<double> samples=[];int active;
    public GpuTimer(){for(int i=0;i<8;i++)free.Enqueue(GL.GenQuery());}
    public void Begin(){while(pending.TryPeek(out int q)){GL.GetQueryObject(q,GetQueryObjectParam.QueryResultAvailable,out int available);if(available==0)break;GL.GetQueryObject(q,GetQueryObjectParam.QueryResult,out long ns);pending.Dequeue();free.Enqueue(q);if(samples.Count<100000)samples.Add(ns/1e6);}if(free.TryDequeue(out active))GL.BeginQuery(QueryTarget.TimeElapsed,active);}
    public void End(){if(active!=0){GL.EndQuery(QueryTarget.TimeElapsed);pending.Enqueue(active);active=0;}}
    public void Reset()=>samples.Clear();
    public object Statistics(){var s=samples.Order().ToArray();return new{samples=s.Length,meanMs=s.Length>0?s.Average():0,p95Ms=s.Length>0?s[(int)((s.Length-1)*.95)]:0,maxMs=s.LastOrDefault(),scope="OpenGL rendering GPU time; excludes DXGI presentation"};}
    public void Dispose(){End();foreach(int q in free.Concat(pending))GL.DeleteQuery(q);}
}
