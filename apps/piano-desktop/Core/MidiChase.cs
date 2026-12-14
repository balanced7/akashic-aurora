namespace Arsenal.Piano.Core;
/// <summary>Restores a paused song without replaying past strikes or losing pedal-held notes.</summary>
public sealed class MidiChase
{
    readonly int[,] velocity=new int[16,128],controllers=new int[16,128];
    readonly bool[,] held=new bool[16,128];
    readonly int[] programs=new int[16],bend=new int[16],pressure=new int[16];
    public MidiChase()=>Reset();
    public void Reset(){Array.Clear(velocity);Array.Clear(held);for(int c=0;c<16;c++){programs[c]=-1;bend[c]=8192;pressure[c]=0;for(int a=0;a<128;a++)controllers[c,a]=-1;}}
    public void Observe(int data)
    {
        int s=data&255,c=s&15,a=(data>>8)&127,b=(data>>16)&127;
        if((s&240)==0x90&&b>0){velocity[c,a]=b;held[c,a]=true;}
        else if((s&240)==0x80||((s&240)==0x90&&b==0)){held[c,a]=false;if(controllers[c,64]<64)velocity[c,a]=0;}
        else if((s&240)==0xB0){
            if(a<120)controllers[c,a]=b;
            if(a==64&&b<64||a==121){if(a==121){for(int k=1;k<120;k++)if(k!=32)controllers[c,k]=-1;bend[c]=8192;pressure[c]=0;}for(int k=0;k<128;k++)if(!held[c,k])velocity[c,k]=0;}
            if(a is 120 or 123)for(int k=0;k<128;k++){held[c,k]=false;if(a==120||controllers[c,64]<64)velocity[c,k]=0;}
        }
        else if((s&240)==0xC0)programs[c]=a;
        else if((s&240)==0xD0)pressure[c]=a;
        else if((s&240)==0xE0)bend[c]=a|(b<<7);
    }
    public IEnumerable<int> Restore()
    {
        for(int c=0;c<16;c++){
            foreach(int bank in new[]{0,32})if(controllers[c,bank]>=0)yield return NoteEngine.Pack(0xB0+c,bank,controllers[c,bank]);
            if(programs[c]>=0)yield return NoteEngine.Pack(0xC0+c,programs[c],0);
            for(int a=1;a<120;a++)if(a!=32&&controllers[c,a]>=0)yield return NoteEngine.Pack(0xB0+c,a,controllers[c,a]);
            yield return NoteEngine.Pack(0xE0+c,bend[c]&127,bend[c]>>7);
            yield return NoteEngine.Pack(0xD0+c,pressure[c],0);
            for(int k=0;k<128;k++)if(velocity[c,k]>0){yield return NoteEngine.Pack(0x90+c,k,velocity[c,k]);if(!held[c,k])yield return NoteEngine.Pack(0x80+c,k,0);}
        }
    }
}
