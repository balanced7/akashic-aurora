using OpenTK.Mathematics;
using Arsenal.Piano.Core;
using Arsenal.Engine.Animation;
using Arsenal.Engine.Cameras;
using EngineVector=System.Numerics.Vector3;
namespace Arsenal.Piano.Graphics;
public sealed class Camera(Settings settings)
{
    float phraseX,phraseSpan=57;
    bool posed;
    readonly CameraDirector director=new();
    float followDistance;
    Dictionary<string,CameraPose> views=[];
    float fov=32,fitAspect=1.65f,lastAspect=1.65f;
    public void Configure(Dictionary<string,CameraPose> poses){views=poses;fov=settings.FieldOfView;if(settings.Follow&&settings.View is not ("Performance" or "Dynamic"))Preset(settings.FollowMode);else if(settings.View!="Custom")Preset(settings.View);}
    public void UpdatePresets(Dictionary<string,CameraPose> poses)=>views=poses;
    public Vector3 Eye {get;private set;}
    public Vector3 Target {get;private set;}
    public float FramedSpan=>phraseSpan;
    public string ShotName=>settings.View=="Dynamic"?director.Name:settings.View;
    public Matrix4 View {get;private set;}
    public Matrix4 Projection {get;private set;}
    public void Preset(string name)
    {
        if(name=="Custom"){BeginCustom();return;}
        settings.View=name;settings.Follow=name is "Performance" or "Dynamic";settings.LensShift=0;posed=false;
        settings.TargetX=-4;settings.TargetY=-2;settings.TargetZ=-24;
        (settings.Yaw,settings.Elevation,settings.Distance)=name switch {
            "Performance"=>(0,.40f,131),"Action"=>(.24f,.52f,50),"Overhead"=>(0,1.48f,175),_=>(.8f,.48f,195)};
        if(name=="Action"){settings.TargetX=0;settings.TargetY=1;settings.TargetZ=-16;}
        if(name=="Performance"){settings.TargetY=1;settings.TargetZ=-18;}
        fov=32;fitAspect=1.65f;
        if(views.TryGetValue(name=="Action"?"close":"hero",out var pose)&&pose.From.Length==3&&pose.Target.Length==3){
            if(name=="Hero"&&float.IsFinite(pose.FitAspect))fitAspect=Math.Clamp(pose.FitAspect,.5f,3);
            var target=new Vector3(pose.Target[0],pose.Target[1],pose.Target[2]);var delta=new Vector3(pose.From[0],pose.From[1],pose.From[2])-target;
            settings.TargetX=target.X;settings.TargetY=target.Y;settings.TargetZ=target.Z;
            float margin=settings.Instrument is "keylab88mk3" or "vintage-synth" or "glass-piano"?1.22f:1.08f;
            settings.Distance=delta.Length*(name=="Hero"?margin:1);settings.Yaw=MathF.Atan2(delta.X,delta.Z);settings.Elevation=MathF.Asin(delta.Y/delta.Length);fov=pose.Fov;
            if(name=="Performance"){settings.Yaw=0;settings.Elevation=.4f;settings.TargetX=0;settings.TargetY=1;settings.TargetZ=-8;settings.Distance=Math.Clamp(delta.Length*.72f,105,145);fov=32;}
            if(name=="Overhead"){settings.Yaw=0;settings.Elevation=1.48f;}
        }
        if(settings.Follow){settings.FollowMode=name;settings.Yaw=0;settings.Elevation=.4f;settings.TargetX=0;settings.TargetY=.4f;settings.TargetZ=-.5f;settings.LensShift=name=="Dynamic"?.08f:.22f;fov=name=="Dynamic"?36:32;phraseX=0;phraseSpan=57;followDistance=0;director.Reset();}
        settings.FieldOfView=fov;
    }
    public void SetFollow(bool enabled){if(enabled&&!settings.Follow)Preset(settings.FollowMode);else if(!enabled&&settings.Follow)BeginCustom();}
    void BeginCustom(){
        if(settings.View=="Custom"&&!settings.Follow)return;
        // Capture the rendered pose, including aspect fit, dynamic motion and lens shift.
        if(posed){var delta=Eye-Target;settings.Distance=delta.Length;settings.Yaw=MathF.Atan2(delta.X,delta.Z);settings.Elevation=MathF.Asin(delta.Y/delta.Length);settings.TargetX=Target.X;settings.TargetY=Target.Y;settings.TargetZ=Target.Z;}
        else if(settings.Follow)settings.Distance=phraseSpan/(2*MathF.Tan(MathHelper.DegreesToRadians(fov)*.5f)*lastAspect)+7;
        else if(settings.View is "Hero" or "Overhead")settings.Distance*=Math.Max(1,fitAspect/lastAspect);
        settings.View="Custom";settings.Follow=false;
    }
    public void Orbit(float dx,float dy){BeginCustom();settings.Yaw-=dx*.006f;settings.Elevation=Math.Clamp(settings.Elevation+dy*.006f,.06f,1.5f);settings.View="Custom";}
    public void Pan(float dx,float dy){BeginCustom();settings.TargetX-=dx*settings.Distance*.001f;settings.TargetY+=dy*settings.Distance*.001f;settings.View="Custom";}
    public void Zoom(float delta){BeginCustom();settings.Distance=Math.Clamp(settings.Distance*MathF.Exp(-delta*.001f),18,10000);settings.View="Custom";}
    public void Update(NoteEngine engine,float dt,int w,int h)
    {
        dt=Math.Clamp(dt,0,.1f);
        float aspect=Math.Max(1,w)/(float)Math.Max(h,1),yaw=settings.Yaw,elevation=settings.Elevation,distance=settings.Distance;
        lastAspect=aspect;
        Target=new Vector3(settings.TargetX,settings.TargetY,settings.TargetZ);
        if(settings.Follow){
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            for(int i=0;i<88;i++){
                var n=engine.Notes[i];double age=engine.Time-n.Strike;
                // The engine clock continues while minimized. Recent short taps count even if
                // note-on and note-off arrived in the same render frame; pedal notes stay framed.
                if(n.Held||n.Sounding||(n.StrikeId>0&&age>=0&&age<2.5)){float x=NoteEngine.KeyX(i+21);lo=Math.Min(lo,x);hi=Math.Max(hi,x);}
            }
            if(lo<=hi){
                float span=Math.Clamp(hi-lo+8,settings.View=="Dynamic"?14:Math.Clamp(26*aspect/1.6f,18,28),57);
                float x=Math.Clamp((lo+hi)*.5f,-28.5f+span*.5f,28.5f-span*.5f);
                float outside=Math.Max(phraseX-phraseSpan*.5f+2-lo,hi-phraseX-phraseSpan*.5f+2);
                float hurry=Math.Clamp(outside/2,0,1);
                phraseX=Damping.Exponential(phraseX,x,dt,1.2f-.9f*hurry);
                phraseSpan=Damping.Exponential(phraseSpan,span,dt,1.6f-1.3f*hurry);
            } // Silence holds the last composition instead of returning to center.
            Target=new Vector3(phraseX,.4f,-.5f);
            float tan=MathF.Tan(MathHelper.DegreesToRadians(fov)*.5f);
            distance=phraseSpan/(2*tan*aspect)+7;
            yaw=0;elevation=.4f;
            if(settings.View=="Dynamic"){
                var shot=director.Update(dt,lo<=hi,(lo+hi)*.5f,lo<=hi?hi-lo:0);
                yaw=shot.Yaw;elevation=shot.Elevation;Target=new Vector3(phraseX,shot.Height,shot.Depth);
                distance=phraseSpan/(2*tan*aspect)*shot.Dolly+10;
            }
            // Zoom in gently; widen on the very first distant strike. Fitting happens
            // after every angle/blend/drift, against unsmoothed sounding/recent bounds.
            float required=lo<=hi?FitDistance(lo,hi,Target,yaw,elevation,MathHelper.DegreesToRadians(fov),aspect,settings.LensShift):0;
            distance=Math.Max(distance,required);
            followDistance=settings.View!="Dynamic"||followDistance==0?distance:Math.Max(required,Damping.Exponential(followDistance,distance,dt,1.1f));
            distance=followDistance;
        }else if(settings.View is "Hero" or "Overhead")distance*=Math.Max(1,fitAspect/aspect);
        var position=OrbitCamera.Position(new(Target.X,Target.Y,Target.Z),yaw,elevation,distance);
        Eye=new(position.X,position.Y,position.Z);
        View=Matrix4.LookAt(Eye,Target,Vector3.UnitY);
        var projection=Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(fov),aspect,.5f,Math.Max(1200,distance+150));
        projection.M32=2*settings.LensShift;Projection=projection;posed=true;
    }
    internal static float FitDistance(float lo,float hi,Vector3 target,float yaw,float elevation,float verticalFov,float aspect,float shift)
    {
        // The adapter owns key dimensions and padding; the engine sees arbitrary world points.
        Span<EngineVector> points=stackalloc EngineVector[8];
        for(int corner=0;corner<8;corner++){
            float x=(corner&1)==0?lo-.6f:hi+.6f,y=(corner&2)==0?0:1.7f,z=(corner&4)==0?-4:4;
            points[corner]=new(x,y,z);
        }
        return PerspectiveFraming.RequiredDistance(points,new(target.X,target.Y,target.Z),OrbitCamera.DirectionToEye(yaw,elevation),
            EngineVector.UnitY,new(verticalFov,aspect,-2*shift),minimumDistance:18,minimumDepth:1);
    }
}

