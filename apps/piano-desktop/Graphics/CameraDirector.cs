using OpenTK.Mathematics;
using Arsenal.Engine.Animation;
namespace Arsenal.Piano.Graphics;

// Authored front-facing shots: enough elevation to see the keys, with shoulder
// views and a higher overview. All poses are safety-fitted by Camera after blending.
public sealed class CameraDirector
{
    public readonly record struct Shot(float Yaw,float Elevation,float Height,float Depth,float Dolly);
    static readonly Shot[] Shots=[
        new(0,.43f,.7f,-.7f,1.02f),
        new(-.48f,.49f,1.2f,-1.3f,.96f),
        new(0,.84f,2,-2.5f,1.06f),
        new(.48f,.49f,1.2f,-1.3f,.96f),
        new(.28f,.62f,1.6f,-2,1.16f)
    ];
    double clock,passageTime,blendTime;
    int current,phraseSection;
    Shot start=Shots[0],pose=Shots[0];
    public string Name=>current switch{1=>"Left shoulder",2=>"Floating keys",3=>"Right shoulder",4=>"Strings dolly",_=>"Keyline glide"};
    public void Reset(){clock=passageTime=0;blendTime=3;current=phraseSection=0;start=pose=Shots[0];}
    public Shot Update(float dt,bool playing,float center,float span)
    {
        clock+=dt;
        if(playing)passageTime+=dt;
        int section=(int)(passageTime/9);
        if(section!=phraseSection){
            phraseSection=section;
            int next=(section%5) switch{1=>center>9?3:1,2=>2,3=>center< -9?1:3,4=>4,_=>0};
            if(span>32&&next is 1 or 3)next=section%2==0?0:2;
            start=pose;current=next;blendTime=0;
        }
        blendTime+=dt;
        float smooth=Easing.SmootherStep((float)blendTime/3);
        var end=Shots[current];
        pose=new(MathHelper.Lerp(start.Yaw,end.Yaw,smooth),MathHelper.Lerp(start.Elevation,end.Elevation,smooth),
            MathHelper.Lerp(start.Height,end.Height,smooth),MathHelper.Lerp(start.Depth,end.Depth,smooth),MathHelper.Lerp(start.Dolly,end.Dolly,smooth));
        // Slow travel remains visible between shots, independently of ornamental motion.
        return pose with{Yaw=pose.Yaw+.035f*MathF.Sin((float)clock*.21f),Elevation=pose.Elevation+.012f*MathF.Sin((float)clock*.16f)};
    }
}
