using System.Collections.Immutable;
namespace Arsenal.Piano.Core;
public sealed record HarmonySnapshot
{
    public double Time {get;init;}
    public HarmonyChord Chord {get;init;}=new();
    public HarmonyMode Mode {get;init;}=new();
    public HarmonyNumbers Numbers {get;init;}=new();
    public bool Latched {get;init;}
    public ImmutableArray<int> Sounding {get;init;}=[];
    public ImmutableArray<HarmonyNote> Trail {get;init;}=[];
    public string Status {get;init;}="Starting";
}
public sealed record HarmonyNumbers
{
    public bool Enabled {get;init;}
    public string Text {get;init;}="";
    public string Display {get;init;}="";
    public string Key {get;init;}="";
    public string Minor {get;init;}="tonic";
}
public sealed record HarmonyChord
{
    public string Name {get;init;}="";
    public string FullName {get;init;}="";
    public int Root {get;init;}=-1;
    public string Status {get;init;}="Listening";
    public ImmutableArray<string> Notes {get;init;}=[];
    public ImmutableArray<string> Formula {get;init;}=[];
    public ImmutableArray<HarmonyAlternative> Alternatives {get;init;}=[];
    public ImmutableArray<string> Omissions {get;init;}=[];
    public ImmutableArray<string> Tags {get;init;}=[];
    public bool Rootless {get;init;}
}
public sealed record HarmonyAlternative(string Name,bool Rootless);
public sealed record HarmonyNote(int Midi,string Name,double Time,double Duration);
public sealed record HarmonyMode
{
    public string Id {get;init;}="";
    public string Name {get;init;}="";
    public int Tonic {get;init;}=-1;
    public string Status {get;init;}="Listening";
    public string Detail {get;init;}="Play a phrase to reveal its tonal color.";
    public ImmutableArray<string> Degrees {get;init;}=[];
    public ImmutableArray<string> Characteristic {get;init;}=[];
    public ImmutableArray<string> Alternatives {get;init;}=[];
}
