using System.Runtime.InteropServices;
namespace Arsenal.Piano.Platform;

public static unsafe class DisplayColor
{
    [StructLayout(LayoutKind.Sequential)] struct Luid {public uint Low;public int High;}
    [StructLayout(LayoutKind.Sequential)] struct Source {public Luid Adapter;public uint Id,Mode,Flags;}
    [StructLayout(LayoutKind.Sequential)] struct Target {public Luid Adapter;public uint Id,Mode,Technology,Rotation,Scaling,RefreshNumerator,RefreshDenominator,Scanline;public int Available;public uint Flags;}
    [StructLayout(LayoutKind.Sequential)] struct PathInfo {public Source Source;public Target Target;public uint Flags;}
    [StructLayout(LayoutKind.Sequential)] struct Header {public uint Type,Size;public Luid Adapter;public uint Id;}
    [StructLayout(LayoutKind.Sequential)] struct SourceName {public Header Header;public fixed char Name[32];}
    [StructLayout(LayoutKind.Sequential)] struct WhiteLevel {public Header Header;public uint Level;}
    [DllImport("user32.dll")]static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll")]static extern int QueryDisplayConfig(uint flags,ref uint pathCount,PathInfo* paths,ref uint modeCount,void* modes,nint topology);
    [DllImport("user32.dll")]static extern int DisplayConfigGetDeviceInfo(void* request);

    public static float SdrWhiteNits(string display)
    {
        // Display changes can invalidate the counts between the two calls.
        for(int attempt=0;attempt<3;attempt++){
            if(GetDisplayConfigBufferSizes(2,out uint pc,out uint mc)!=0||pc>256||mc>1024)return 80;
            var paths=new PathInfo[pc];var modes=new byte[mc*64];
            fixed(PathInfo* p=paths)fixed(byte* m=modes){int result=QueryDisplayConfig(2,ref pc,p,ref mc,m,0);if(result==122)continue;if(result!=0)return 80;}
            for(int i=0;i<pc;i++){
                var path=paths[i];var name=new SourceName{Header=new(){Type=1,Size=(uint)sizeof(SourceName),Adapter=path.Source.Adapter,Id=path.Source.Id}};
                if(DisplayConfigGetDeviceInfo(&name)!=0||!string.Equals(new string(name.Name),display,StringComparison.OrdinalIgnoreCase))continue;
                var white=new WhiteLevel{Header=new(){Type=11,Size=(uint)sizeof(WhiteLevel),Adapter=path.Target.Adapter,Id=path.Target.Id}};
                if(DisplayConfigGetDeviceInfo(&white)==0&&white.Level>=1000)return Math.Clamp(white.Level*.08f,80,1000);
            }
        }
        return 80;
    }
}
