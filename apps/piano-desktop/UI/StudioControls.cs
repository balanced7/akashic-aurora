using System.Drawing.Drawing2D;
using System.ComponentModel;
namespace Arsenal.Piano.UI;

internal static class StudioTheme
{
    [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern int SetWindowTheme(nint window,string app,string? id);
    public static void DarkScrollbars(nint window)=>SetWindowTheme(window,"DarkMode_Explorer",null);
    public static readonly Color Background=Color.FromArgb(12,17,25),Panel=Color.FromArgb(19,26,36),Card=Color.FromArgb(26,35,47),Border=Color.FromArgb(48,62,77),Ink=Color.FromArgb(232,238,243),Muted=Color.FromArgb(147,166,184),Accent=Color.FromArgb(144,221,213);
    public static GraphicsPath Round(RectangleF r,float radius=10){var p=new GraphicsPath();float d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
}
internal class StudioButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public Image? Preview {get;set;}
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public string PreviewStatus {get;set;}="";
    public bool Hovered=>hover||Focused;
    float hoverAmount;
    public void AdvanceHover(){float target=Hovered?1:0;float next=hoverAmount+(target-hoverAmount)*.24f;if(Math.Abs(next-hoverAmount)>.002f){hoverAmount=next;Invalidate();}}
    bool hover;[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public bool Compact {get;set;}[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public bool Selected {get;set;}[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public string Detail {get;set;}="";[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public Color Tint {get;set;}=StudioTheme.Accent;
    public StudioButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;ForeColor=StudioTheme.Ink;BackColor=StudioTheme.Panel;Font=new Font("Segoe UI",10);}
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float s=1;using var path=StudioTheme.Round(new RectangleF(1,1,Width-3,Height-3),8*s);using var fill=new SolidBrush(Selected?Color.FromArgb(32,53,61):hover?Color.FromArgb(34,45,58):StudioTheme.Card);g.FillPath(fill,path);using var pen=new Pen(Selected?Tint:Focused?StudioTheme.Ink:StudioTheme.Border,Selected?1.5f:1);g.DrawPath(pen,path);
        int top=0;if(Preview!=null){top=Math.Max(1,Height-64);var state=g.Save();g.SetClip(path);g.InterpolationMode=InterpolationMode.HighQualityBicubic;float lift=hoverAmount*4;g.DrawImage(Preview,new RectangleF(1-lift,1-lift,Width-3+lift*2,top+lift*2));
            if(PreviewStatus=="LIVE"){using var badge=new SolidBrush(Color.FromArgb(185,12,22,28));g.FillRectangle(badge,Width-58,10,46,19);using var font=new Font("Segoe UI Semibold",7.5f);TextRenderer.DrawText(g,"LIVE",font,new Rectangle(Width-57,10,44,19),Tint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
            g.Restore(state);using var edge=new Pen(Color.FromArgb((int)(80+175*hoverAmount),Tint),1+hoverAmount);if(hoverAmount>.02)g.DrawPath(edge,path);else g.DrawPath(pen,path);}
        int x=(int)((Compact?6:14)*s);if(Detail.Length>0){using var marker=new SolidBrush(Tint);g.FillEllipse(marker,x,top+(int)(18*s),6*s,6*s);x+=(int)(16*s);}
        var bounds=new Rectangle(x,top+(int)(Detail.Length>0?8*s:0),Width-x-(int)((Compact?6:12)*s),Detail.Length>0?(int)(26*s):Height-top);
        TextRenderer.DrawText(g,Text,Font,bounds,Enabled?ForeColor:StudioTheme.Muted,(Compact?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left)|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(Detail.Length>0){using var small=new Font("Segoe UI",8.5f);TextRenderer.DrawText(g,Detail,small,new Rectangle(x,top+(int)(32*s),Width-x-(int)(12*s),Height-top-(int)(36*s)),StudioTheme.Muted,TextFormatFlags.Left|TextFormatFlags.Top|TextFormatFlags.EndEllipsis);}
    }
    protected override void Dispose(bool disposing){if(disposing){Preview?.Dispose();Preview=null;}base.Dispose(disposing);}
}
internal sealed class StudioToggle : CheckBox
{
    public StudioToggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;ForeColor=StudioTheme.Ink;}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;float s=1;var r=new RectangleF(Width-38*s,(Height-20*s)/2,36*s,20*s);using var path=StudioTheme.Round(r,10*s);using var b=new SolidBrush(Checked?StudioTheme.Accent:StudioTheme.Border);g.FillPath(b,path);using var dot=new SolidBrush(Checked?StudioTheme.Background:StudioTheme.Muted);g.FillEllipse(dot,r.X+(Checked?19:3)*s,r.Y+3*s,14*s,14*s);TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-(int)(46*s),Height),ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);if(Focused)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);}
}
internal sealed class StudioSlider : Control
{
    int value;[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public int Minimum {get;set;}[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public int Maximum {get;set;}=100;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]public int Value {get=>value;set{int next=Math.Clamp(value,Minimum,Maximum);if(next==this.value)return;this.value=next;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
    public event EventHandler? ValueChanged;
    public StudioSlider(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;AccessibleRole=AccessibleRole.Slider;Cursor=Cursors.Hand;Height=34;}
    protected override bool IsInputKey(Keys keyData)=>keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode is Keys.Left or Keys.Down)Value--;if(e.KeyCode is Keys.Right or Keys.Up)Value++;if(e.KeyCode==Keys.Home)Value=Minimum;if(e.KeyCode==Keys.End)Value=Maximum;base.OnKeyDown(e);}
    void MoveValue(int x)=>Value=Minimum+(int)Math.Round(Math.Clamp((x-8f)/Math.Max(1,Width-16),0,1)*(Maximum-Minimum));
    protected override void OnMouseDown(MouseEventArgs e){Focus();Capture=true;MoveValue(e.X);base.OnMouseDown(e);}protected override void OnMouseMove(MouseEventArgs e){if(Capture)MoveValue(e.X);base.OnMouseMove(e);}protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float x=8+(Width-16)*(Value-Minimum)/(float)Math.Max(1,Maximum-Minimum);using var track=new Pen(StudioTheme.Border,4){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(track,8,Height/2,Width-8,Height/2);using var active=new Pen(StudioTheme.Accent,4){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(active,8,Height/2,x,Height/2);using var knob=new SolidBrush(StudioTheme.Ink);g.FillEllipse(knob,x-6,Height/2-6,12,12);if(Focused)ControlPaint.DrawFocusRectangle(g,ClientRectangle,StudioTheme.Ink,BackColor);}
    protected override AccessibleObject CreateAccessibilityInstance()=>new SliderAccessibility(this);
    sealed class SliderAccessibility(StudioSlider owner):ControlAccessibleObject(owner){public override string? Value{get=>owner.Value.ToString();set{if(int.TryParse(value,out int n))owner.Value=n;}}}
}
internal sealed class StudioCombo : ComboBox
{
    public StudioCombo(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);DropDownStyle=ComboBoxStyle.DropDownList;}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(StudioTheme.Card);using var pen=new Pen(Focused?StudioTheme.Accent:StudioTheme.Border);e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(10,0,Width-35,Height),StudioTheme.Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);using var arrow=new Pen(StudioTheme.Muted,1.5f);int x=Width-18,y=Height/2;e.Graphics.DrawLines(arrow,[new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)]);}
    protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
}
