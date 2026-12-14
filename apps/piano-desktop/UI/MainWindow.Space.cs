using Arsenal.Piano.UI;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    readonly List<Control> crystalSpaceControls=[];
    readonly List<Action> spaceRefresh=[];
    readonly StudioCombo bedChoice=new(),bodyFlowChoice=new();
    static readonly string[] BedIds=["wood","midnight","nebula","galaxy","observatory"];
    static readonly string[] BodyIds=["off","tide","rune","veins","lattice"];
    void BuildSpaceUi()
    {
        Section("SKY BENEATH THE STRINGS");
        Hint("Crystal grand: a deep sky below the real strings, with flowing light across the glass. These looks change the bed and body together.");
        int first=currentPage.Controls.Count;
        Button(new StudioButton(),"Midnight reprise",()=>ApplySpaceLook(false));
        Button(new StudioButton(),"Starlit observatory",()=>ApplySpaceLook(true));
        Combo(bedChoice,"Soundboard");bedChoice.Items.AddRange(["Spruce · original","Midnight starfield · recovered","Violet nebula · recovered","Spiral galaxy · recovered","Starlit observatory"]);
        bedChoice.SelectedIndex=Array.IndexOf(BedIds,settings.Soundboard);
        bedChoice.SelectedIndexChanged+=(_,_)=>{if(bedChoice.SelectedIndex>=0)settings.Soundboard=BedIds[bedChoice.SelectedIndex];};
        var preview=SmallPreview("space-observatory");RegisterPreview("space-live",preview,()=>settings with{Instrument="glass-piano"},"instrument");
        void Dial(string label,Func<float> read,Action<float> write){
            Slider(label,0,200,(int)(read()*100),v=>write(v/100f));
            var row=currentPage.Controls[currentPage.Controls.Count-1];var slider=row.Controls.OfType<StudioSlider>().Single();
            spaceRefresh.Add(()=>slider.Value=(int)(read()*100));
        }
        Dial("Starlight",()=>settings.SpaceBrightness,v=>settings.SpaceBrightness=v);
        Dial("Sky depth",()=>settings.SpaceDepth,v=>settings.SpaceDepth=v);
        Dial("Stars",()=>settings.SpaceStars,v=>settings.SpaceStars=v);
        Dial("Clouds & dust",()=>settings.SpaceClouds,v=>settings.SpaceClouds=v);
        Dial("Sky drift",()=>settings.SpaceSpeed,v=>settings.SpaceSpeed=v);
        Section("FLOWING GLASS");
        Combo(bodyFlowChoice,"Body shader");bodyFlowChoice.Items.AddRange(["Clear glass","Circuit tide","Rune current","Dragon veins","Prismatic lattice"]);
        bodyFlowChoice.SelectedIndex=Array.IndexOf(BodyIds,settings.BodyFlow);
        bodyFlowChoice.SelectedIndexChanged+=(_,_)=>{if(bodyFlowChoice.SelectedIndex>=0)settings.BodyFlow=BodyIds[bodyFlowChoice.SelectedIndex];};
        Dial("Body light",()=>settings.BodyGlow,v=>settings.BodyGlow=v);
        Hint("Mint and violet flow across the case, lid and legs. Ornamental motion pauses the sky and body; notes still respond.");
        foreach(Control c in currentPage.Controls.Cast<Control>().Skip(first))crystalSpaceControls.Add(c);
        SyncSpaceUi();
    }
    void ApplySpaceLook(bool upgraded)
    {
        settings.Soundboard=upgraded?"observatory":"midnight";
        settings.SpaceBrightness=upgraded?1.25f:1;settings.SpaceDepth=upgraded?1.15f:1;
        settings.SpaceStars=upgraded?1.15f:1;settings.SpaceClouds=1;settings.SpaceSpeed=upgraded?.65f:1;
        settings.BodyFlow="veins";settings.BodyGlow=upgraded?.85f:1;
        SyncSpaceUi();
    }
    void SyncSpaceUi()
    {
        bedChoice.SelectedIndex=Array.IndexOf(BedIds,settings.Soundboard);bodyFlowChoice.SelectedIndex=Array.IndexOf(BodyIds,settings.BodyFlow);
        foreach(var refresh in spaceRefresh)refresh();
        foreach(var c in crystalSpaceControls)c.Enabled=settings.Instrument=="glass-piano";
    }
}
