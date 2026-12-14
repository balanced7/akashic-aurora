namespace Arsenal.Piano.UI;

// Dedicated DXGI HWND: no GDI or WGL swaps are permitted on this surface.
public sealed class PresentationSurface : Control
{
    public PresentationSurface(){SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);TabStop=true;}
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnPaintBackground(PaintEventArgs e){}
}
