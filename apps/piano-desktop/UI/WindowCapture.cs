using System.Runtime.InteropServices;
namespace Arsenal.Piano;
public sealed partial class MainWindow
{
    [DllImport("user32.dll")]static extern bool PrintWindow(nint hwnd,nint hdc,uint flags);
    bool capturingMenu;
    // Capture the actual native control painting and the current GL framebuffer.
    // PrintWindow is unreliable for an OpenGL child and cannot capture hidden tests.
    void CaptureMenu(string path){capturingMenu=true;try{using var bitmap=new Bitmap(ClientSize.Width,ClientSize.Height);using(var g=System.Drawing.Graphics.FromImage(bitmap))g.Clear(BackColor);foreach(Control control in Controls)if(control.Visible&&control!=canvas)control.DrawToBitmap(bitmap,control.Bounds);using(var g=System.Drawing.Graphics.FromImage(bitmap))using(var frame=renderer!.Capture())g.DrawImageUnscaled(frame,canvas.Location);bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);}finally{capturingMenu=false;}}
}
