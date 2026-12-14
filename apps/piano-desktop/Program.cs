using Arsenal.Piano.Platform;
using Arsenal.Engine.Lifetime;
namespace Arsenal.Piano;
internal static class Program
{
    static int exitCode;
    public static string DataRoot {get;private set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Arsenal Piano");
    public static string[] Arguments {get;private set;}=[];
    public static bool UseMidiBroker=>HardwareMidiEnabled&&Arguments.Contains("--midi-broker");
    // Visual diagnostics must never borrow a live performance's hardware ports.
    public static bool HardwareMidiEnabled=>!Arguments.Any(a=>a is "--smoke" or "--d3d-smoke" or "--render-matrix" or "--render-catalog" or "--validate-studio" or "--shader-studio" or "--probe-hdr" or "--probe-resize" or "--no-midi");
    public static string? Option(string name){int i=Array.IndexOf(Arguments,name);return i>=0&&i+1<Arguments.Length?Arguments[i+1]:null;}
    [STAThread]
    static int Main(string[] args)
    {
        Arguments=args;if(Option("--data-dir") is string data)DataRoot=Path.GetFullPath(data);
        else if(args.Contains("--smoke")||args.Contains("--d3d-smoke"))DataRoot=Path.Combine(Path.GetTempPath(),"ArsenalPianoSmoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DataRoot);
        if(InteractiveSessionGuard.IsDiagnostic(args)){
            var games=InteractiveSessionGuard.RunningGames();
            if(games.Length>0){File.WriteAllText(Path.Combine(DataRoot,"diagnostic-deferred.txt"),"Game running: "+string.Join(", ",games));return 2;}
        }
        try
        {
            // Headless owner branches before any Forms, renderer or V8 initialization.
            if(args.Any(a=>a is "--midi-host" or "--midi-host-stop")&&!HardwareMidiEnabled)throw new IOException("MIDI helper commands are disabled in diagnostics/no-MIDI mode.");
            if(args.Contains("--midi-host"))return MidiHostServer.RunWindows();
            if(args.Contains("--midi-host-stop")){
                using var client=new MidiBrokerInput(MidiHostEndpoint.Current() with{StartHost=null});
                client.Catalog();client.StopHost();return 0;
            }
            if(args.Contains("--test-harmony"))return HarmonyValidation.Run();
            if(args.Contains("--list-midi")){
                string target=Option("--output")??Path.Combine(DataRoot,"midi-devices.json");
                if(!HardwareMidiEnabled){File.WriteAllText(target,"{\"hardwareEnabled\":false,\"inputs\":[],\"outputs\":[]}");return 0;}
                object devices;
                if(UseMidiBroker){
                    using var client=new MidiBrokerInput(MidiHostEndpoint.Current() with{StartHost=null});
                    devices=new{inputs=client.Catalog(),outputs=Array.Empty<WindowsMidi.Device>()};
                }else devices=new{inputs=WindowsMidi.Inputs(),outputs=WindowsMidi.Outputs()};
                File.WriteAllText(target,System.Text.Json.JsonSerializer.Serialize(devices,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));return 0;
            }
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Contains("--validate-studio"))return StudioValidation.Run();
            if(args.Contains("--shader-studio")){Application.Run(new UI.ShaderStudio());return 0;}
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException+=(_,e)=>{ReportError(e.Exception);Application.Exit();};
            if(args.Contains("--list-displays")){File.WriteAllText(Path.Combine(DataRoot,"displays.json"),System.Text.Json.JsonSerializer.Serialize(Screen.AllScreens.Select((s,i)=>new{index=i,s.DeviceName,s.Bounds,s.Primary})));return 0;}
            Application.Run(Option("--renderer")=="d3d12"?new DirectXWindow():new MainWindow());return exitCode;
        }
        catch(Exception ex)
        {
            ReportError(ex);
            return 1;
        }
    }
    static void ReportError(Exception ex)
    {
        exitCode=1;string log=Path.Combine(DataRoot,"crash.log");File.AppendAllText(log,$"{DateTimeOffset.Now:O}\n{Cleanup.Describe(ex)}\n");
        if(!Arguments.Any(a=>a is "--smoke" or "--d3d-smoke" or "--render-matrix" or "--render-catalog" or "--midi-host" or "--midi-host-stop"))MessageBox.Show($"Arsenal Piano could not continue.\n\n{ex.Message}\n\nDetails: {log}","Arsenal Piano",MessageBoxButtons.OK,MessageBoxIcon.Error);
    }
}
