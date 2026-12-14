using OpenTK.Mathematics;
using Arsenal.Piano.Graphics;

// Frozen pre-extraction framing equation: detects changed composition, not merely containment.
static class EngineExtractionChecks
{
    public static void Run()
    {
        foreach (float lo in new[] { -25.5f, -14, 0, 12 })
        foreach (float width in new[] { 0f, 7, 20, 51 })
        foreach (float yaw in new[] { -.52f, 0, .4f })
        foreach (float elevation in new[] { .4f, .8f, 1.48f })
        foreach (float aspect in new[] { .125f, .5625f, 1.6f, 3.5f })
        foreach (float shift in new[] { 0f, .08f, .22f, .35f }) {
            var target = new Vector3(3, .7f, -1.3f);
            float fov = MathHelper.DegreesToRadians(36);
            float expected = Legacy(lo, lo + width, target, yaw, elevation, MathF.Tan(fov * .5f), aspect, shift);
            float actual = Camera.FitDistance(lo, lo + width, target, yaw, elevation, fov, aspect, shift);
            if (Math.Abs(actual - expected) > Math.Max(.0001f, expected * .000001f))
                throw new Exception($"Framing composition changed: {actual} != {expected}");
        }
    }

    static float Legacy(float lo,float hi,Vector3 target,float yaw,float elevation,float tan,float aspect,float shift)
    {
        float c=MathF.Cos(elevation);
        var forward=-new Vector3(MathF.Sin(yaw)*c,MathF.Sin(elevation),MathF.Cos(yaw)*c);
        var right=Vector3.Cross(forward,Vector3.UnitY).Normalized();var up=Vector3.Cross(right,forward);
        float required=18;
        for(int corner=0;corner<8;corner++){
            float x=(corner&1)==0?lo-.6f:hi+.6f,y=(corner&2)==0?0:1.7f,z=(corner&4)==0?-4:4;
            var q=new Vector3(x,y,z)-target;float vx=Vector3.Dot(q,right),vy=Vector3.Dot(q,up),depth=Vector3.Dot(q,forward);
            float need=Math.Max(Math.Abs(vx)/(tan*aspect*.9f),Math.Abs(vy)/(tan*(.9f+(vy>=0?2:-2)*shift)));
            required=Math.Max(required,Math.Max(1,need)-depth);
        }
        return required;
    }
}
