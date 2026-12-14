using Arsenal.Piano.Core;
using Arsenal.Piano.UI;
namespace Arsenal.Piano;
public sealed partial class MainWindow
{
    readonly Dictionary<string,StudioButton> keyLookCards=[];
    readonly StudioCombo keyLookChoice=new();
    readonly PictureBox keyLookPreview=new(){Width=ContentWidth,Height=150,SizeMode=PictureBoxSizeMode.Zoom,Margin=new Padding(0,0,0,12)};
    void SelectKeyLook(string id){settings.KeyLook=id;foreach(var (key,c)in keyLookCards){c.Selected=key==id;c.Invalidate();}int index=Array.FindIndex(KeyboardLooks.All,l=>l.Id==id);if(keyLookChoice.SelectedIndex!=index)keyLookChoice.SelectedIndex=index;PreviewArt.Set(keyLookPreview,"key-"+id);}
    PictureBox SmallPreview(string id){var box=new PictureBox{Width=ContentWidth,Height=150,SizeMode=PictureBoxSizeMode.Zoom,Margin=new Padding(0,0,0,12)};PreviewArt.Set(box,id);box.Disposed+=(_,_)=>box.Image?.Dispose();currentPage.Controls.Add(box);return box;}
    void BuildKeyboardUi()
    {
        currentPage=pages["Finishes"];Section("KEYBOARD FINISHES");
        Hint("Flowing finishes across the whole keyboard. Select a finish to see it move on your instrument; adjust it in Keyboard. Visible previews run the real native shaders. Hover for smoother motion.");
        foreach(var look in KeyboardLooks.All){
            var card=new StudioButton{Text=look.Name,Detail=look.Detail,Preview=PreviewArt.Load("key-"+look.Id),Width=ContentWidth,Height=214,Margin=new Padding(0,0,0,10),Selected=settings.KeyLook==look.Id,AccessibleName=look.Name};
            keyLookCards[look.Id]=card;RegisterPreview("key-"+look.Id,card,()=>KeyPreviewSettings(look.Id),"key");card.Click+=(_,_)=>{SelectKeyLook(look.Id);canvas.Focus();};currentPage.Controls.Add(card);
        }
        currentPage=pages["Keyboard"];Section("YOUR KEYBOARD");
        Combo(keyLookChoice,"Finish");keyLookChoice.Items.AddRange(KeyboardLooks.All.Select(l=>l.Name).ToArray());keyLookChoice.SelectedIndex=Array.FindIndex(KeyboardLooks.All,l=>l.Id==settings.KeyLook);
        keyLookChoice.SelectedIndexChanged+=(_,_)=>{if(keyLookChoice.SelectedIndex>=0)SelectKeyLook(KeyboardLooks.All[keyLookChoice.SelectedIndex].Id);};
        RegisterPreview("keyboard-live",keyLookPreview,()=>KeyPreviewSettings(settings.KeyLook),"key");currentPage.Controls.Add(keyLookPreview);PreviewArt.Set(keyLookPreview,"key-"+settings.KeyLook);keyLookPreview.Disposed+=(_,_)=>keyLookPreview.Image?.Dispose();
        Section("PATTERN & LIGHT");
        Slider("Pattern coverage",0,100,(int)(settings.KeyPatternStrength*100),v=>settings.KeyPatternStrength=v/100f);
        Slider("Pattern glow",0,200,(int)(settings.KeyPatternGlow*100),v=>settings.KeyPatternGlow=v/100f);
        Slider("Flow speed",0,200,(int)(settings.KeyFlowSpeed*100),v=>settings.KeyFlowSpeed=v/100f);Hint("Zero holds the flow in place. Played notes still respond to your touch.");
        Slider("Contour-lit mist",0,300,(int)(settings.KeyMist*100),v=>settings.KeyMist=v/100f);
        Slider("Optical depth",0,200,(int)(settings.KeyOpticalDepth*100),v=>settings.KeyOpticalDepth=v/100f);Hint("Copper prism, Tidal caustics and Opal vault: mist takes its colour from the glowing pattern. Turning pattern glow off extinguishes it.");
        Section("CRYSTAL RUNES");Hint("Light written beneath the Crystal grand's keys. Each glyph responds to its own note and sustain.");
        var light=new StudioCombo();Combo(light,"Under-key light");light.Items.AddRange(["off","glow","runes","both"]);light.SelectedItem=settings.UnderKey;light.SelectedIndexChanged+=(_,_)=>settings.UnderKey=light.Text;
        var runes=new StudioCombo();Combo(runes,"Glyph set");runes.Items.AddRange(["runes","clockwork","ogham","zodiac"]);runes.SelectedItem=settings.RuneSet;runes.SelectedIndexChanged+=(_,_)=>settings.RuneSet=runes.Text;
        var runePreview=SmallPreview("rune-"+settings.RuneSet);RegisterPreview("rune-live",runePreview,()=>KeyPreviewSettings("original") with{UnderKey="both",RuneSet=settings.RuneSet},"rune");runes.SelectedIndexChanged+=(_,_)=>PreviewArt.Set(runePreview,"rune-"+settings.RuneSet);
        Section("SCALE LIGHT");Check("Highlight the scale",settings.ScaleHighlight,v=>settings.ScaleHighlight=v);
        var scale=new StudioCombo();Combo(scale,"Scale · Auto follows the phrase");scale.Items.AddRange(KeyboardLooks.Scales);scale.SelectedItem=settings.ScaleChoice;scale.SelectedIndexChanged+=(_,_)=>settings.ScaleChoice=scale.Text;
        var tonic=new StudioCombo();Combo(tonic,"Manual scale tonic");tonic.Items.AddRange(["C","C♯ / D♭","D","E♭","E","F","F♯ / G♭","G","A♭","A","B♭","B"]);tonic.SelectedIndex=settings.ScaleTonic;tonic.SelectedIndexChanged+=(_,_)=>settings.ScaleTonic=tonic.SelectedIndex;
        var style=new StudioCombo();Combo(style,"Scale overlay");style.Items.AddRange(KeyboardLooks.ScaleStyles);style.SelectedItem=settings.ScaleStyle;style.SelectedIndexChanged+=(_,_)=>settings.ScaleStyle=style.Text;
        var scalePreview=SmallPreview("scale-"+settings.ScaleStyle);RegisterPreview("scale-live",scalePreview,()=>KeyPreviewSettings("original") with{ScaleHighlight=settings.ScaleHighlight,ScaleChoice=settings.ScaleChoice=="Auto"?"dorian":settings.ScaleChoice,ScaleStyle=settings.ScaleStyle,ScaleTonic=settings.ScaleTonic},"scale");style.SelectedIndexChanged+=(_,_)=>PreviewArt.Set(scalePreview,"scale-"+settings.ScaleStyle);
        Hint("A diamond marks the tonic. Auto holds an established scale through uncertain notes; a dashed guide means the phrase is ambiguous. A new phrase clears it. Choose a scale and tonic for a fixed guide. Played keys keep their colors and a small scale marker.");
    }
}
