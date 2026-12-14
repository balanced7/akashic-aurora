using Arsenal.Engine.Animation;

namespace Arsenal.Piano.Core;

/// <summary>Single render-thread owner. Channels retain independent fingers and pedals.</summary>
public sealed class NoteEngine
{
    readonly bool[,] held = new bool[16,128], ringing = new bool[16,128];
    readonly bool[] pedals = new bool[16];
    public Note[] Notes { get; } = Enumerable.Range(0,88).Select(_ => new Note()).ToArray();
    public bool Pedal => pedals.Any(x=>x);
    public int SoundingCount => Notes.Count(x=>x.Sounding);
    public long Strikes { get; private set; }
    public double Time { get; private set; }
    public sealed class Note
    {
        public bool Held, Sounding;
        public long StrikeId;
        public double Strike = -1e9, Release = -1e9;
        public float Velocity, Level, Flash, Amplitude, Dip, Hammer, Damper;
        internal float Floor, Prompt, After, ReleaseLevel;
    }
    public void Message(int packed, double time)
    {
        int status=packed&255, command=status&240, channel=status&15;
        int a=(packed>>8)&127,b=(packed>>16)&127;
        if(status<128||status>=240) return;
        if(command==0x90&&b>0)
        {
            held[channel,a]=ringing[channel,a]=true;
            if(a is >=21 and <=108)
            {
                var n=Notes[a-21]; float v=b/127f, peak=MathF.Pow(v,1.35f);
                float floor=peak*(.33f+.17f*v), above=peak-floor;
                n.Floor=floor; n.Prompt=above*.45f+Math.Max(0,n.Level-peak);
                n.After=above*.55f; n.Strike=time; n.Velocity=v;
                n.Flash=Math.Max(n.Flash,v*v); n.Sounding=true; n.Release=-1e9;
                n.StrikeId=++Strikes;
            }
        }
        else if(command==0x80||(command==0x90&&b==0))
        { held[channel,a]=false; if(!pedals[channel]) ringing[channel,a]=false; }
        else if(command==0xB0)
        {
            if(a==64) {pedals[channel]=b>=64; if(b<64) ReleaseUnheld(channel);}
            if(a==120) for(int m=0;m<128;m++) held[channel,m]=ringing[channel,m]=false;
            if(a==123) for(int m=0;m<128;m++) {held[channel,m]=false; if(!pedals[channel]) ringing[channel,m]=false;}
            if(a==121) {pedals[channel]=false;ReleaseUnheld(channel);}
        }
        Refresh(time);
    }
    void ReleaseUnheld(int ch) {for(int m=0;m<128;m++) if(!held[ch,m]) ringing[ch,m]=false;}
    void Refresh(double time)
    {
        for(int i=0;i<88;i++)
        {
            bool down=false,sound=false;
            for(int c=0;c<16;c++) {down|=held[c,i+21];sound|=ringing[c,i+21];}
            var n=Notes[i]; n.Held=down;
            if(n.Sounding&&!sound) {n.Release=time;n.ReleaseLevel=n.Level;}
            n.Sounding=sound;
        }
    }
    public void Step(double time,float dt)
    {
        Time=time;
        dt=Math.Clamp(dt,0,.1f);
        for(int i=0;i<88;i++)
        {
            var n=Notes[i]; float pitch=i/87f, age=(float)Math.Max(0,time-n.Strike);
            float prompt=MathF.Pow(.45f,pitch),after=7*MathF.Pow(1.2f/7,pitch);
            float level=n.Floor+n.Prompt*MathF.Exp(-age/prompt)+n.After*MathF.Exp(-age/after);
            if(!n.Sounding)
            {
                float r=(float)Math.Max(0,time-n.Release),w=Math.Clamp(1-r/.3f,0,1);
                // Analytic release, including taps that begin and end inside one frame.
                level*=MathF.Exp(-r/.16f)*w*w*(3-2*w);
            }
            n.Level=level;
            n.Flash=n.Velocity*n.Velocity*MathF.Exp(-age/.09f);
            float rise=.055f-.037f*n.Velocity;
            float top=MathF.Asin(((i+21<48?2.9f:2.4f)-.03f-.4f)/5.2f);
            float goal=age<rise?top*MathF.Pow(age/rise,2):n.Held?top*.32f:0;
            n.Hammer=age<rise?goal:Approach(n.Hammer,goal,dt,.05f);
            if(age>=rise&&age<rise+dt) n.Hammer=top;
            n.Dip=Approach(n.Dip,n.Held?1:0,dt,n.Held?.025f:.07f);
            n.Damper=Approach(n.Damper,n.Held||Pedal?1:0,dt,.045f);
            float gate=n.Sounding?1:MathF.Exp(-(float)Math.Max(0,time-n.Release)/.07f);
            n.Amplitude=.38f*MathF.Pow(.1f,pitch)*MathF.Pow(level,.8f)*gate;
        }
    }
    public void Panic()
    {
        Array.Clear(held);Array.Clear(ringing);Array.Clear(pedals);
        foreach(var n in Notes) {n.Held=n.Sounding=false;n.Floor=n.Prompt=n.After=n.Level=n.Flash=n.Amplitude=n.Dip=n.Hammer=n.Damper=0;n.Strike=n.Release=-1e9;}
    }
    public static float Approach(float from,float to,float dt,float tau)=>Damping.Exponential(from,to,dt,tau);
    public static int Pack(int status,int note,int velocity)=>status|(note<<8)|(velocity<<16);
    public static float KeyX(int midi)
    {
        float[] x=[.5f,.9f,1.5f,2.1f,2.5f,3.5f,3+6/7f,4.5f,5,5.5f,3+22/7f,6.5f];
        return midi/12*7+x[midi%12]-38;
    }
}
