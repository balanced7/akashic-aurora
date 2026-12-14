using System.Text.Json;
namespace Arsenal.Piano.Core;
public sealed record Settings
{
    public int Version {get;init;}=1;
    public string Input {get;set;}="";
    public string Output {get;set;}="";
    public string InputIdentity {get;set;}="";
    public string OutputIdentity {get;set;}="";
    public bool InputPaused {get;set;}
    public string View {get;set;}="Hero";
    public string Palette {get;set;}="Prism";
    public string KeyLook {get;set;}="original";
    public float KeyMist {get;set;}=1;
    public float KeyOpticalDepth {get;set;}=1;
    public float KeyFlowSpeed {get;set;}=1;
    public float KeyPatternGlow {get;set;}=1;
    public float KeyPatternStrength {get;set;}=1;
    public string UnderKey {get;set;}="off";
    public string RuneSet {get;set;}="runes";
    public bool ScaleHighlight {get;set;}=true;
    public string ScaleChoice {get;set;}="Auto";
    public int ScaleTonic {get;set;}=0;
    public string ScaleStyle {get;set;}="piping";
    public string Instrument {get;set;}="glass-piano";
    public string Soundboard {get;set;}="wood";
    public float SpaceBrightness {get;set;}=1;
    public float SpaceDepth {get;set;}=1;
    public float SpaceStars {get;set;}=1;
    public float SpaceClouds {get;set;}=1;
    public float SpaceSpeed {get;set;}=1;
    public string BodyFlow {get;set;}="off";
    public float BodyGlow {get;set;}=1;
    public string Lighting {get;set;}="OLED stage";
    public string Canopy {get;set;}="ribbons";
    public bool Motion {get;set;}=true;
    public float Reflection {get;set;}=1;
    public float NoteLight {get;set;}=1;
    public float Exposure {get;set;}=1.15f;
    public float Glow {get;set;}=.16f;
    public string DisplayMode {get;set;}="Auto HDR";
    public string Quality {get;set;}="Ultra";
    public float PaperWhite {get;set;}=203;
    public float PeakNits {get;set;}=1000;
    public bool AutomaticPeak {get;set;}=true;
    public bool AdaptivePaperWhite {get;set;}=true;
    public float ColorRichness {get;set;}=.5f;
    public bool Lid {get;set;}=true;
    public bool Follow {get;set;}
    public string FollowMode {get;set;}="Performance";
    public string ChordBoundary {get;set;}="Notes";
    public int ModeTonic {get;set;}=-1;
    public string HarmonyKey {get;set;}="Auto";
    public bool NashvilleNumbers {get;set;}
    public string NashvilleKey {get;set;}="C major";
    public string NashvilleMinor {get;set;}="tonic";
    public float FieldOfView {get;set;}=32;
    public float LensShift {get;set;}
    public float Yaw {get;set;}=.8f;
    public float Elevation {get;set;}=.48f;
    public float Distance {get;set;}=195;
    public float TargetX {get;set;}=-4;
    public float TargetY {get;set;}=-2;
    public float TargetZ {get;set;}=-24;
    public void Validate()
    {
        Input??="";Output??="";InputIdentity??="";OutputIdentity??="";
        if(Version!=1) throw new InvalidDataException("Unsupported settings version.");
        if(!new[]{"wood","midnight","nebula","galaxy","observatory"}.Contains(Soundboard))Soundboard="wood";
        if(!new[]{"off","tide","rune","veins","lattice"}.Contains(BodyFlow))BodyFlow="off";
        foreach(float value in new[]{SpaceBrightness,SpaceDepth,SpaceStars,SpaceClouds,SpaceSpeed,BodyGlow})
            if(!float.IsFinite(value))throw new InvalidDataException("Non-finite space setting.");
        SpaceBrightness=Math.Clamp(SpaceBrightness,0,2);SpaceDepth=Math.Clamp(SpaceDepth,0,2);
        SpaceStars=Math.Clamp(SpaceStars,0,2);SpaceClouds=Math.Clamp(SpaceClouds,0,2);
        SpaceSpeed=Math.Clamp(SpaceSpeed,0,2);BodyGlow=Math.Clamp(BodyGlow,0,2);
        if(!new[]{"Notes","Pedal"}.Contains(ChordBoundary))ChordBoundary="Notes";
        if(ModeTonic is < -1 or > 11)ModeTonic=-1;
        if(!HarmonyKeys.Contains(HarmonyKey))HarmonyKey="Auto";
        if(!HarmonyKeys.Skip(1).Contains(NashvilleKey))NashvilleKey="C major";
        if(NashvilleMinor is not ("tonic" or "relative"))NashvilleMinor="tonic";
        foreach(float value in new[]{Exposure,Glow,Yaw,Elevation,Distance,TargetX,TargetY,TargetZ,Reflection,NoteLight,FieldOfView,LensShift,PaperWhite,PeakNits,ColorRichness,KeyMist,KeyOpticalDepth,KeyFlowSpeed,KeyPatternGlow,KeyPatternStrength})
            if(!float.IsFinite(value)) throw new InvalidDataException("Non-finite setting.");
        Exposure=Math.Clamp(Exposure,.3f,2.5f);Glow=Math.Clamp(Glow,0,1);
        if(!KeyboardLooks.All.Any(p=>p.Id==KeyLook))KeyLook="original";
        KeyMist=Math.Clamp(KeyMist,0,3);KeyOpticalDepth=Math.Clamp(KeyOpticalDepth,0,2);
        KeyFlowSpeed=Math.Clamp(KeyFlowSpeed,0,2);KeyPatternGlow=Math.Clamp(KeyPatternGlow,0,2);KeyPatternStrength=Math.Clamp(KeyPatternStrength,0,1);
        if(!new[]{"off","glow","runes","both"}.Contains(UnderKey))UnderKey="off";
        if(!new[]{"runes","clockwork","ogham","zodiac"}.Contains(RuneSet))RuneSet="runes";
        if(!KeyboardLooks.Scales.Contains(ScaleChoice))ScaleChoice="Auto";
        if(!KeyboardLooks.ScaleStyles.Contains(ScaleStyle))ScaleStyle="piping";
        ScaleTonic=Math.Clamp(ScaleTonic,0,11);
        PaperWhite=Math.Clamp(PaperWhite,80,400);PeakNits=Math.Clamp(PeakNits,80,4000);ColorRichness=Math.Clamp(ColorRichness,0,1);
        if(!new[]{"Auto HDR","SDR"}.Contains(DisplayMode))DisplayMode="Auto HDR";
        if(!new[]{"High","Ultra","Reference"}.Contains(Quality))Quality="High";
        Reflection=Math.Clamp(Reflection,0,3);NoteLight=Math.Clamp(NoteLight,0,3);
        if(!InstrumentCatalog.All.Any(x=>x.Id==Instrument))Instrument="glass-piano";
        if(!new[]{"OLED stage","Studio","Aurora","Ember","Nocturne"}.Contains(Lighting))Lighting="Studio";
        if(!new[]{"ribbons","fan","halo","sails"}.Contains(Canopy))Canopy="ribbons";
        FieldOfView=Math.Clamp(FieldOfView,10,70);
        LensShift=Math.Clamp(LensShift,0,.35f);
        Elevation=Math.Clamp(Elevation,.06f,1.5f);Distance=Math.Clamp(Distance,18,10000);
        TargetX=Math.Clamp(TargetX,-100,100);TargetY=Math.Clamp(TargetY,-100,100);TargetZ=Math.Clamp(TargetZ,-150,100);
        if(!new[]{"Hero","Performance","Dynamic","Action","Overhead","Custom"}.Contains(View)) View="Hero";
        if(FollowMode is not ("Performance" or "Dynamic"))FollowMode="Performance";
        if(View is "Performance" or "Dynamic")FollowMode=View;
        if(!new[]{"Prism","Aurora","Ember"}.Contains(Palette)) Palette="Prism";
    }
    public static readonly string[] HarmonyKeys=["Auto","C major","Db major","D major","Eb major","E major","F major","F# major","G major","Ab major","A major","Bb major","B major","C minor","C# minor","D minor","Eb minor","E minor","F minor","F# minor","G minor","G# minor","A minor","Bb minor","B minor"];
    public static Settings Load(string path,out string? warning)
    {
        warning=null;if(!File.Exists(path))return new();
        try {if(new FileInfo(path).Length>65536)throw new InvalidDataException("Settings too large.");
            var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))??throw new InvalidDataException("Empty settings.");s.Validate();return s;}
        catch(Exception e) when(e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {warning=$"Settings could not be loaded: {e.Message}";return new();}
    }
    public void Save(string path)
    {
        Validate();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {JsonSerializer.Serialize(f,this,new JsonSerializerOptions{WriteIndented=true});f.Flush(true);}
            File.Move(temp,path,true);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
