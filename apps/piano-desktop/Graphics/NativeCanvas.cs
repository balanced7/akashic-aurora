using System.Drawing.Drawing2D;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Arsenal.Piano.Graphics;

// Small Canvas2D command surface for changing instrument LCD/book labels. Static
// textures are rasterized by the original builders at build time.
public static class NativeCanvas
{
    public static void Paint(Bitmap bitmap,JsonElement commands)
    {
        using var g=System.Drawing.Graphics.FromImage(bitmap);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var path=new GraphicsPath();JsonElement fill=JsonSerializer.SerializeToElement("#fff"),stroke=JsonSerializer.SerializeToElement("#fff");string font="16px Segoe UI",align="start",baseline="alphabetic";float alpha=1,lineWidth=1;PointF current=default;var stack=new Stack<(GraphicsState State,JsonElement Fill,JsonElement Stroke,string Font,string Align,string Baseline,float Alpha,float LineWidth)>();
        float N(JsonElement[] a,int i)=>a.Length>i&&a[i].ValueKind==JsonValueKind.Number?a[i].GetSingle():0;
        Color C(string css){try{var nums=Regex.Matches(css,@"[\d.]+").Select(m=>float.Parse(m.Value,System.Globalization.CultureInfo.InvariantCulture)).ToArray();if(css.StartsWith("rgb")&&nums.Length>=3)return Color.FromArgb((int)(255*alpha*(nums.Length>3?nums[3]:1)),(int)Math.Clamp(nums[0],0,255),(int)Math.Clamp(nums[1],0,255),(int)Math.Clamp(nums[2],0,255));var c=ColorTranslator.FromHtml(css);return Color.FromArgb((int)(alpha*c.A),c);}catch{return Color.FromArgb((int)(255*alpha),210,220,230);}}
        Brush B(JsonElement style){
            if(style.ValueKind!=JsonValueKind.Object)return new SolidBrush(C(style.GetString()??"#fff"));
            var coords=style.GetProperty("gradient").EnumerateArray().Select(x=>x.GetSingle()).ToArray();var stops=style.GetProperty("stops").EnumerateArray().Select(x=>(At:x[0].GetSingle(),Color:C(x[1].GetString()??"#fff"))).OrderBy(x=>x.At).ToList();
            if(stops.Count==0)return new SolidBrush(Color.Transparent);if(stops.Count==1)return new SolidBrush(stops[0].Color);
            if(stops[0].At>0)stops.Insert(0,(0,stops[0].Color));if(stops[^1].At<1)stops.Add((1,stops[^1].Color));
            var blend=new ColorBlend{Colors=stops.Select(x=>x.Color).ToArray(),Positions=stops.Select(x=>x.At).ToArray()};
            if(coords.Length==4){if(coords[0]==coords[2]&&coords[1]==coords[3])return new SolidBrush(stops[^1].Color);var linear=new LinearGradientBrush(new PointF(coords[0],coords[1]),new PointF(coords[2],coords[3]),stops[0].Color,stops[^1].Color);linear.InterpolationColors=blend;return linear;}
            using var shape=new GraphicsPath();float radius=Math.Max(.1f,coords[5]);shape.AddEllipse(coords[3]-radius,coords[4]-radius,2*radius,2*radius);var radial=new PathGradientBrush(shape){CenterPoint=new PointF(coords[0],coords[1])};radial.InterpolationColors=new ColorBlend{Colors=stops.Select(x=>x.Color).Reverse().ToArray(),Positions=stops.Select(x=>1-x.At).Reverse().ToArray()};return radial;
        }
        foreach(var cmd in commands.EnumerateArray()){
            var a=cmd.EnumerateArray().ToArray();if(a.Length==0)continue;string op=a[0].GetString()??"";
            if(op=="set"){string name=a[1].GetString()??"";string value=a[2].ValueKind==JsonValueKind.String?a[2].GetString()!:"#d0e5ee";switch(name){case "fillStyle":fill=a[2];break;case "strokeStyle":stroke=a[2];break;case "font":font=value;break;case "textAlign":align=value;break;case "textBaseline":baseline=value;break;case "globalAlpha":alpha=Math.Clamp(N(a,2),0,1);break;case "lineWidth":lineWidth=Math.Max(.1f,N(a,2));break;}continue;}
            using var brush=B(fill);using var strokeBrush=B(stroke);using var pen=new Pen(strokeBrush,lineWidth);
            switch(op){
                case "save":stack.Push((g.Save(),fill,stroke,font,align,baseline,alpha,lineWidth));break;case "restore":if(stack.Count>0){var saved=stack.Pop();g.Restore(saved.State);fill=saved.Fill;stroke=saved.Stroke;font=saved.Font;align=saved.Align;baseline=saved.Baseline;alpha=saved.Alpha;lineWidth=saved.LineWidth;}break;
                case "translate":g.TranslateTransform(N(a,1),N(a,2));break;case "rotate":g.RotateTransform(N(a,1)*180/MathF.PI);break;case "scale":g.ScaleTransform(N(a,1),N(a,2));break;
                case "setTransform":g.Transform=new Matrix(N(a,1),N(a,2),N(a,3),N(a,4),N(a,5),N(a,6));break;case "resetTransform":g.ResetTransform();break;
                case "clearRect":var mode=g.CompositingMode;g.CompositingMode=CompositingMode.SourceCopy;using(var clear=new SolidBrush(Color.Transparent))g.FillRectangle(clear,N(a,1),N(a,2),N(a,3),N(a,4));g.CompositingMode=mode;break;
                case "fillRect":g.FillRectangle(brush,N(a,1),N(a,2),N(a,3),N(a,4));break;case "strokeRect":g.DrawRectangle(pen,N(a,1),N(a,2),N(a,3),N(a,4));break;
                case "beginPath":path.Reset();break;case "closePath":path.CloseFigure();break;
                case "moveTo":current=new(N(a,1),N(a,2));path.StartFigure();break;
                case "lineTo":var point=new PointF(N(a,1),N(a,2));path.AddLine(current,point);current=point;break;
                case "bezierCurveTo":var end=new PointF(N(a,5),N(a,6));path.AddBezier(current,new PointF(N(a,1),N(a,2)),new PointF(N(a,3),N(a,4)),end);current=end;break;
                case "quadraticCurveTo":var q=new PointF(N(a,1),N(a,2));var qe=new PointF(N(a,3),N(a,4));path.AddBezier(current,new PointF(current.X+(q.X-current.X)*2/3,current.Y+(q.Y-current.Y)*2/3),new PointF(qe.X+(q.X-qe.X)*2/3,qe.Y+(q.Y-qe.Y)*2/3),qe);current=qe;break;
                case "rect":case "roundRect":path.AddRectangle(new RectangleF(N(a,1),N(a,2),N(a,3),N(a,4)));break;
                case "arc":float r=N(a,3);if(r>0)path.AddArc(N(a,1)-r,N(a,2)-r,2*r,2*r,N(a,4)*180/MathF.PI,(N(a,5)-N(a,4))*180/MathF.PI);break;
                case "ellipse":float rx=N(a,3),ry=N(a,4);if(rx>0&&ry>0)path.AddEllipse(N(a,1)-rx,N(a,2)-ry,rx*2,ry*2);break;
                case "fill":g.FillPath(brush,path);break;case "stroke":g.DrawPath(pen,path);break;case "clip":g.SetClip(path,CombineMode.Intersect);break;
                case "fillText":case "strokeText":string text=a[1].GetString()??"";var match=Regex.Match(font,@"([\d.]+)px");float size=match.Success?float.Parse(match.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture):16;using(var f=new Font("Segoe UI",size,font.Contains("bold")||font.Contains("600")?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){using var format=new StringFormat(StringFormat.GenericTypographic){Alignment=align=="center"?StringAlignment.Center:align is "right" or "end"?StringAlignment.Far:StringAlignment.Near};float y=N(a,3)-(baseline is "top" or "hanging"?0:baseline=="middle"?size*.5f:size*.86f);g.DrawString(text,f,brush,new PointF(N(a,2),y),format);}break;
            }
        }
    }
}
