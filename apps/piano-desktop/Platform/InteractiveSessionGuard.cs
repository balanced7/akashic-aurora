using System.Diagnostics;

namespace Arsenal.Piano.Platform;

/// <summary>Conservative local diagnostic guard, not an exhaustive game detector.</summary>
internal static class InteractiveSessionGuard
{
    static readonly HashSet<string> Games=new(StringComparer.OrdinalIgnoreCase) {
        "League of Legends","VALORANT-Win64-Shipping","cs2","dota2","Overwatch",
        "FortniteClient-Win64-Shipping","RocketLeague","HaloInfinite","eldenring",
        "Cyberpunk2077","bg3","bg3_dx11","helldivers2","Diablo IV","Wow","WowClassic",
        "Starfield","r5apex","RainbowSix","RainbowSix_Vulkan","Minecraft.Windows","GTA5"
    };
    public static string[] RunningGames()
    {
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcesses())using(process){
            try {string name=process.ProcessName;
                if(Games.Contains(name)||name.EndsWith("-Win64-Shipping",StringComparison.OrdinalIgnoreCase))result.Add(name);
            } catch(InvalidOperationException){} // Process exited during enumeration.
        }
        return result.Order().ToArray();
    }
    public static bool IsDiagnostic(string[] args)=>args.Any(a=>a is "--smoke" or "--d3d-smoke" or "--render-matrix" or "--render-catalog" or "--validate-studio" or "--probe-hdr" or "--probe-resize");
}
