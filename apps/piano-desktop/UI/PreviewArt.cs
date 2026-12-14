using System.Reflection;
namespace Arsenal.Piano.UI;

// Build-time native renders: browsing never creates contexts or competes with
// performance rendering. Each control owns its decoded image for clean disposal.
internal static class PreviewArt
{
    public static Image? Load(string id)
    {
        var assembly=Assembly.GetExecutingAssembly();string? name=assembly.GetManifestResourceNames().FirstOrDefault(n=>n.EndsWith(".Previews."+id+".png",StringComparison.Ordinal));
        if(name==null)return null;using var stream=assembly.GetManifestResourceStream(name)!;using var image=Image.FromStream(stream);return new Bitmap(image);
    }
    public static void Set(PictureBox box,string id){var previous=box.Image;box.Image=Load(id);previous?.Dispose();}
}
