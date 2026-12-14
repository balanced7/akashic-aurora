using System.Drawing.Drawing2D;
using Arsenal.Piano.Core;
namespace Arsenal.Piano.UI;

internal sealed class HarmonyCard(bool modeCard) : Control
{
    HarmonySnapshot snapshot=new();
    public void ShowSnapshot(HarmonySnapshot value){snapshot=value;AccessibleName=modeCard?value.Mode.Name+". "+value.Mode.Detail:value.Chord.FullName+". "+value.Chord.Status;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float scale=Width/282f;
        int P(float value)=>(int)Math.Round(value*scale);
        using var shape=StudioTheme.Round(new RectangleF(1,1,Width-3,Height-3),P(12));
        using var fill=new SolidBrush(StudioTheme.Card);g.FillPath(fill,shape);
        using var edge=new Pen(StudioTheme.Border);g.DrawPath(edge,shape);
        void Text(string text,float y,float height,float size,Color color,bool wrap=false,string face="Segoe UI"){
            var bounds=new Rectangle(P(16),P(y),Width-P(32),P(height));
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.Top|(wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine);
            Font font=new(face,size);
            while(size>7.5f){var measured=TextRenderer.MeasureText(g,text,font,new Size(wrap?bounds.Width:int.MaxValue,int.MaxValue),flags);if(measured.Height<=bounds.Height&&(wrap||measured.Width<=bounds.Width))break;font.Dispose();size-=.5f;font=new Font(face,size);}
            using(font)TextRenderer.DrawText(g,text,font,bounds,color,flags|TextFormatFlags.EndEllipsis);
        }
        void Rule(float y){using var p=new Pen(StudioTheme.Border);g.DrawLine(p,P(16),P(y),Width-P(16),P(y));}
        if(modeCard){
            var m=snapshot.Mode;
            Text("PHRASE COLOR  /  "+m.Status.ToUpperInvariant(),16,18,8,StudioTheme.Accent,false,"Segoe UI Semibold");
            Text(m.Name.Length>0?m.Name:"Find your center",44,58,18,StudioTheme.Ink,true,"Segoe UI Semibold");
            Text(m.Detail,108,46,9,StudioTheme.Muted,true);
            Text(m.Characteristic.Length>0?"CHARACTER  "+string.Join("  ·  ",m.Characteristic):"Listening for characteristic tones",162,22,9,StudioTheme.Accent);
            Rule(194);
            Text(m.Alternatives.Length>0?"Other readings  "+string.Join("  /  ",m.Alternatives.Take(2)):m.Name.Length>0?"No close alternative in the current phrase.":"Seven modes · pentatonics · blues\nHarmonic and melodic minor",207,50,8.5f,StudioTheme.Muted,true);
        }else{
            var c=snapshot.Chord;
            if(snapshot.Status.StartsWith("Analysis unavailable")){
                Text("ANALYSIS OFFLINE",16,20,8,StudioTheme.Accent);
                Text("Your music keeps playing",54,76,18,StudioTheme.Ink,true);
                Text("Restart the app to resume harmony analysis. MIDI and the visual instruments remain available.",148,92,10,StudioTheme.Muted,true);return;
            }
            Text("HARMONIC READING  /  "+(snapshot.Latched?"PEDAL HOLD":c.Status.ToUpperInvariant()),16,18,8,StudioTheme.Accent,false,"Segoe UI Semibold");
            Text(c.Name.Length>0?c.Name:"—",40,60,c.Name.Length>15?23:32,StudioTheme.Ink,false,"Segoe UI Light");
            Text(c.FullName.Length>0?c.FullName:c.Status=="Tone cluster"?"A cluster of neighboring tones":"Play a chord. Its identity unfolds here.",107,44,10.5f,StudioTheme.Ink,true);
            Text(c.Notes.Length>0?string.Join("  ·  ",c.Notes):"Actual notes",160,28,10,StudioTheme.Accent);
            Text(c.Formula.Length>0?string.Join("  ·  ",c.Formula):"Chord degrees",191,22,9,StudioTheme.Muted);
            Rule(222);
            var alternatives=c.Alternatives.Select(a=>a.Name+(a.Rootless?" (rootless)":""));
            Text(c.Alternatives.Length>0?"Also  "+string.Join("  /  ",alternatives):"Alternative readings appear when the notes admit another name.",235,48,8.5f,StudioTheme.Muted,true);
            Text(c.Omissions.Length>0?"Not played: "+string.Join(", ",c.Omissions):string.Join(" · ",c.Tags),288,22,8.5f,StudioTheme.Accent);
        }
        base.OnPaint(e);
    }
    protected override void OnHandleCreated(EventArgs e){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);base.OnHandleCreated(e);}
}

internal sealed class PhraseTrail : Control
{
    HarmonySnapshot snapshot=new();
    public void ShowSnapshot(HarmonySnapshot value){snapshot=value;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.Clear(StudioTheme.Card);g.SmoothingMode=SmoothingMode.AntiAlias;
        float s=Width/282f;using var label=new Font("Segoe UI",8);
        TextRenderer.DrawText(g,"YOUR LAST EIGHT SECONDS",label,new Point((int)(12*s),(int)(9*s)),StudioTheme.Muted,TextFormatFlags.NoPadding);
        var visible=snapshot.Trail.Where(n=>snapshot.Time-n.Time<8).ToArray();
        int low=visible.Length>0?Math.Min(48,visible.Min(n=>n.Midi)):48,high=visible.Length>0?Math.Max(84,visible.Max(n=>n.Midi)):84;
        float top=34*s,bottom=Height-16*s,left=12*s,right=Width-12*s;
        using var grid=new Pen(StudioTheme.Border);for(int i=0;i<4;i++){float y=top+(bottom-top)*i/3;g.DrawLine(grid,left,y,right,y);}
        foreach(var note in visible){
            float age=(float)(snapshot.Time-note.Time),x=right-(right-left)*age/8,y=bottom-(bottom-top)*(note.Midi-low)/(high-low);
            float end=Math.Min(right,x+(float)note.Duration*(right-left)/8);int alpha=(int)(220*Math.Clamp(1-age/8,.08,1));
            double hue=note.Midi%12*Math.PI/6;var color=Color.FromArgb(alpha,(int)(175+65*Math.Cos(hue)),(int)(175+65*Math.Cos(hue-2.1)),(int)(175+65*Math.Cos(hue+2.1)));
            using var line=new Pen(color,4*s){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(line,x,y,Math.Max(x+.5f,end),y);
        }
        base.OnPaint(e);
    }
    protected override void OnHandleCreated(EventArgs e){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);base.OnHandleCreated(e);}
}
