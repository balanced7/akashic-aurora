using System.Text;
namespace Arsenal.Piano.Core;
public readonly record struct TimedMidi(double Time,int Data);
public sealed record MidiSong(List<TimedMidi> Events,double Duration)
{
    public static MidiSong Read(string path)
    {
        if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("MIDI file exceeds 32 MB.");
        using var f=File.OpenRead(path);using var b=new BinaryReader(f);
        int U16()=>b.ReadByte()<<8|b.ReadByte();
        uint U32()=>(uint)b.ReadByte()<<24|(uint)b.ReadByte()<<16|(uint)b.ReadByte()<<8|b.ReadByte();
        if(Encoding.ASCII.GetString(b.ReadBytes(4))!="MThd"||U32()!=6)throw new InvalidDataException("Missing MIDI header.");
        int format=U16(),tracks=U16(),ppq=U16();
        if(format>1||tracks<1||tracks>256||(ppq&0x8000)!=0||ppq==0)throw new InvalidDataException("Use a format 0/1 MIDI file with PPQ timing (SMPTE is not supported).");
        var raw=new List<(long Tick,int Order,int Data,int Tempo)>();int order=0;
        for(int t=0;t<tracks;t++)
        {
            if(Encoding.ASCII.GetString(b.ReadBytes(4))!="MTrk")throw new InvalidDataException("Missing MIDI track.");
            long length=U32(),end=f.Position+length;if(end>f.Length)throw new InvalidDataException("Truncated MIDI track.");
            byte Byte(){if(f.Position>=end)throw new InvalidDataException("Truncated MIDI event.");return b.ReadByte();}
            int Var(){int n=0;for(int i=0;i<4;i++){byte v=Byte();n=(n<<7)|(v&127);if(v<128)return n;}throw new InvalidDataException("Invalid MIDI variable length.");}
            void Skip(int n){if(f.Position+n>end)throw new InvalidDataException("Invalid MIDI event length.");f.Position+=n;}
            long tick=0;int running=0;
            while(f.Position<end)
            {
                tick+=Var();int s=Byte(),first=-1;
                if(s<128){first=s;s=running;if(s<128)throw new InvalidDataException("Invalid running status.");}
                if(s==0xFF){int type=Byte(),n=Var();if(type==0x51){if(n!=3)throw new InvalidDataException("Invalid tempo.");int tempo=Byte()<<16|Byte()<<8|Byte();if(tempo==0)throw new InvalidDataException("Zero tempo.");raw.Add((tick,order++,0,tempo));}else Skip(n);}
                else if(s is 0xF0 or 0xF7){Skip(Var());running=0;}
                else if(s<0xF0){running=s;int a=first>=0?first:Byte(),v=(s&0xF0)is 0xC0 or 0xD0?0:Byte();if(a>127||v>127)throw new InvalidDataException("Invalid MIDI data byte.");raw.Add((tick,order++,NoteEngine.Pack(s,a,v),0));}
                else throw new InvalidDataException("Unexpected MIDI status.");
                if(raw.Count>1_000_000)throw new InvalidDataException("MIDI file has too many events.");
            }
        }
        raw.Sort((a,c)=>a.Tick==c.Tick?a.Order.CompareTo(c.Order):a.Tick.CompareTo(c.Tick));
        var events=new List<TimedMidi>();double seconds=0;long last=0;int micros=500000;
        foreach(var e in raw){seconds+=(e.Tick-last)*micros/(1_000_000d*ppq);last=e.Tick;if(e.Tempo>0)micros=e.Tempo;else events.Add(new(seconds,e.Data));}
        return new(events,seconds);
    }
    public static void Write(string path,IReadOnlyList<TimedMidi> events)
    {
        using var track=new MemoryStream();
        void Var(long v){Span<byte> bytes=stackalloc byte[4];int i=3;bytes[i]=(byte)(v&127);while((v>>=7)>0&&i>0)bytes[--i]=(byte)((v&127)|128);track.Write(bytes[i..]);}
        track.Write([0,0xFF,0x51,3,7,0xA1,0x20]);long last=0;
        foreach(var e in events){if(!double.IsFinite(e.Time)||e.Time<0||(e.Data&255)<0x80||(e.Data&255)>=0xF0)throw new InvalidDataException("Only timestamped MIDI channel events can be recorded.");
            long tick=Math.Max(last,(long)Math.Round(e.Time*960));long delta=tick-last;if(delta>0x0FFFFFFF)throw new InvalidDataException("Recording gap is too long.");Var(delta);last=tick;
            int s=e.Data&255;track.WriteByte((byte)s);track.WriteByte((byte)((e.Data>>8)&127));if((s&240)is not(0xC0 or 0xD0))track.WriteByte((byte)((e.Data>>16)&127));}
        track.Write([0,0xFF,0x2F,0]);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write("MThd"u8);f.Write([0,0,0,6,0,0,0,1,1,0xE0]);f.Write("MTrk"u8);
                uint size=(uint)track.Length;f.Write([(byte)(size>>24),(byte)(size>>16),(byte)(size>>8),(byte)size]);track.Position=0;track.CopyTo(f);f.Flush(true);
            }File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
