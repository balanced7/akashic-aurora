using Arsenal.Piano.Core;
using Arsenal.Piano.Platform;
using Arsenal.Piano.UI;
namespace Arsenal.Piano;
public sealed partial class MainWindow
{
    readonly Dictionary<string,StudioButton> instrumentCards=[];
    readonly Dictionary<string,FlowLayoutPanel> pages=[];
    readonly Dictionary<string,StudioButton> tabs=[];
    FlowLayoutPanel currentPage=null!;
    Panel canopyPanel=null!,lidPanel=null!;
    CheckBox followCamera=null!;
    bool syncingCamera;
    readonly HarmonyCard harmonyChord=new(false),harmonyMode=new(true);
    readonly PhraseTrail phraseTrail=new();
    readonly Label numberReading=new(){AutoSize=true,MaximumSize=new Size(ContentWidth,0),ForeColor=Accent,Font=new Font("Segoe UI",12),Margin=new Padding(0,4,0,10)};
    const int ContentWidth=270;
    void BuildUi()
    {
        header.Dock=DockStyle.Top;header.Height=84;header.BackColor=Background;
        var title=new Label{Text=Program.Arguments.Contains("--no-midi")?"ARSENAL  /  VISUAL PREVIEW · MIDI OFF":previewRoot==null?"ARSENAL  /  PIANO":"ARSENAL  /  LIVE PREVIEW",AutoSize=true,Font=new Font("Segoe UI Semibold",11),ForeColor=Accent,Location=new Point(26,15)};
        caption.AutoSize=true;caption.ForeColor=Muted;caption.Location=new Point(26,45);caption.Font=new Font("Segoe UI",9);
        var harmonyHeader=new Panel{Dock=DockStyle.Right,Width=410};
        chord.AutoSize=false;chord.TextAlign=ContentAlignment.MiddleRight;chord.Dock=DockStyle.Top;chord.Padding=new Padding(0,0,26,0);chord.Height=52;chord.Font=new Font("Segoe UI Light",21);
        modeCaption.Dock=DockStyle.Fill;modeCaption.TextAlign=ContentAlignment.TopRight;modeCaption.Padding=new Padding(0,0,26,0);modeCaption.Font=new Font("Segoe UI",9);modeCaption.ForeColor=Accent;modeCaption.AutoEllipsis=true;
        harmonyHeader.Controls.Add(modeCaption);harmonyHeader.Controls.Add(chord);header.Controls.AddRange([title,caption,harmonyHeader]);header.SizeChanged+=(_,_)=>harmonyHeader.Width=Math.Min(410,header.Width/2);Controls.Add(header);
        sidebar.Dock=DockStyle.Right;sidebar.Width=326;sidebar.BackColor=PanelColor;Controls.Add(sidebar);
        var navigation=new FlowLayoutPanel{Dock=DockStyle.Top,Height=94,Padding=new Padding(16,10,0,0),BackColor=PanelColor};sidebar.Controls.Add(navigation);
        navigation.Height=130;
        foreach(string name in new[]{"Instruments","Finishes","Keyboard","Harmony","Scene","MIDI"}){
            var page=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(20,8,12,20),BackColor=PanelColor,Visible=false};pages[name]=page;sidebar.Controls.Add(page);page.BringToFront();
            page.HandleCreated+=(_,_)=>StudioTheme.DarkScrollbars(page.Handle);
            var tab=new StudioButton{Text=name,Compact=true,Width=140,Height=34,Margin=new Padding(0,0,6,5),Font=new Font("Segoe UI",9)};tabs[name]=tab;navigation.Controls.Add(tab);tab.Click+=(_,_)=>ShowPage(name);
        }
        navigation.BringToFront();
        void LayoutPages(){foreach(var page in pages.Values)page.Bounds=new Rectangle(0,navigation.Height,sidebar.ClientSize.Width,Math.Max(1,sidebar.ClientSize.Height-navigation.Height));}
        sidebar.SizeChanged+=(_,_)=>LayoutPages();LayoutPages();
        status.Dock=DockStyle.Bottom;status.Height=34;status.Padding=new Padding(20,7,10,0);status.Font=new Font("Segoe UI",9);status.ForeColor=Muted;Controls.Add(status);
        currentPage=pages["Instruments"];Section("THE COLLECTION");Hint($"{InstrumentCatalog.All.Length} instruments. A different world for every performance.");
        string family="";foreach(var instrument in InstrumentCatalog.All){if(instrument.Family!=family){family=instrument.Family;Section(family.ToUpperInvariant());}var card=new StudioButton{Text=instrument.Name,Detail=instrument.Detail,Preview=PreviewArt.Load("instrument-"+instrument.Id),Tint=Color.FromArgb(255,Color.FromArgb(instrument.Accent)),Width=ContentWidth,Height=214,Margin=new Padding(0,0,0,10),AccessibleName=instrument.Name};instrumentCards[instrument.Id]=card;RegisterPreview("instrument-"+instrument.Id,card,()=>InstrumentPreview(instrument.Id),"instrument");card.Click+=(_,_)=>{SelectInstrument(instrument.Id);canvas.Focus();};currentPage.Controls.Add(card);}
        BuildKeyboardUi();
        currentPage=pages["Harmony"];
        Section("NASHVILLE NUMBERS");
        Check("Show Nashville numbers",settings.NashvilleNumbers,v=>{settings.NashvilleNumbers=v;harmony.Configure(settings);});
        var numberKey=new StudioCombo();Combo(numberKey,"Song key · numbers are relative to this");numberKey.Items.AddRange(Settings.HarmonyKeys.Skip(1).ToArray());numberKey.SelectedItem=settings.NashvilleKey;numberKey.SelectedIndexChanged+=(_,_)=>{settings.NashvilleKey=numberKey.Text;harmony.Configure(settings);};
        var minorNumbers=new StudioCombo();Combo(minorNumbers,"Minor-key convention");minorNumbers.Items.AddRange(["Tonic is 1m","Relative major · tonic is 6m"]);minorNumbers.SelectedIndex=settings.NashvilleMinor=="relative"?1:0;minorNumbers.SelectedIndexChanged+=(_,_)=>{settings.NashvilleMinor=minorNumbers.SelectedIndex==1?"relative":"tonic";harmony.Configure(settings);};
        currentPage.Controls.Add(numberReading);
        Hint("Choose the song's key. A number names the chord's root in that key; a slash names its bass degree. Chord names remain visible alongside the numbers.");
        harmonyChord.Size=new Size(ContentWidth,322);harmonyChord.Margin=new Padding(0,6,0,12);currentPage.Controls.Add(harmonyChord);
        harmonyMode.Size=new Size(ContentWidth,268);harmonyMode.Margin=new Padding(0,0,0,12);currentPage.Controls.Add(harmonyMode);
        phraseTrail.Size=new Size(ContentWidth,132);phraseTrail.Margin=new Padding(0,0,0,12);currentPage.Controls.Add(phraseTrail);
        Section("LISTEN YOUR WAY");
        var boundary=new StudioCombo();Combo(boundary,"Chord changes");boundary.Items.AddRange(["Notes","Pedal"]);boundary.SelectedItem=settings.ChordBoundary;boundary.SelectedIndexChanged+=(_,_)=>{settings.ChordBoundary=boundary.Text;harmony.Configure(settings);};
        Hint("Notes follows your fingers. Pedal holds a reading through overlapping harmonies until its sustaining pedal lifts.");
        var tonic=new StudioCombo();Combo(tonic,"Phrase tonic");tonic.Items.AddRange(["Auto · listen for a center","C","C♯ / D♭","D","E♭","E","F","F♯ / G♭","G","A♭","A","B♭","B"]);tonic.SelectedIndex=settings.ModeTonic+1;tonic.SelectedIndexChanged+=(_,_)=>{settings.ModeTonic=tonic.SelectedIndex-1;harmony.Configure(settings);};
        var key=new StudioCombo();Combo(key,"Spelling key");key.Items.AddRange(Settings.HarmonyKeys);key.SelectedItem=settings.HarmonyKey;key.SelectedIndexChanged+=(_,_)=>{settings.HarmonyKey=key.Text;harmony.Configure(settings);};
        Hint("A tonic lock anchors the phrase. The spelling key helps name chords; it does not decide the mode. Possible means the phrase still admits alternatives.");
        currentPage=pages["Scene"];
        BuildSpaceUi();
        if(previewRoot!=null){Section("LIVE PREVIEW");currentPage.Controls.Add(previewLabel);Check("Pause live updates",false,v=>{previewPaused=v;UpdatePreviewLabel();});Button(new StudioButton(),"Reload visuals                 F9",ReloadPreview);Hint("Visual edits appear here automatically. Native menu and MIDI code changes need a restart.");UpdatePreviewLabel();}
        Section("SHADER STUDIO");Button(new StudioButton(),"Open Shader Studio…",OpenShaderStudio);Hint("Compose the VFX library, edit GLSL and explore live shader sketches.");
        Section("SHAPE THE LIGHT");Hint("Floating-point lighting, soft studio reflections and color that follows your touch.");
        var light=new StudioCombo();Combo(light,"Lighting atmosphere");light.Items.AddRange(["OLED stage","Studio","Aurora","Ember","Nocturne"]);light.SelectedItem=settings.Lighting;light.SelectedIndexChanged+=(_,_)=>settings.Lighting=light.Text;
        Slider("Exposure",30,250,(int)(settings.Exposure*100),v=>settings.Exposure=v/100f);Slider("Bloom",0,100,(int)(settings.Glow*100),v=>settings.Glow=v/100f);Slider("Studio reflections",0,300,(int)(settings.Reflection*100),v=>settings.Reflection=v/100f);Slider("Light from notes",0,300,(int)(settings.NoteLight*100),v=>settings.NoteLight=v/100f);
        Combo(palette,"Note colors");palette.Items.AddRange(["Prism","Aurora","Ember"]);palette.SelectedItem=settings.Palette;palette.SelectedIndexChanged+=(_,_)=>settings.Palette=palette.Text;
        Section("DISPLAY & DETAIL");
        var displayMode=new StudioCombo();Combo(displayMode,"Dynamic range");displayMode.Items.AddRange(["Auto HDR","SDR"]);displayMode.SelectedItem=settings.DisplayMode;displayMode.SelectedIndexChanged+=(_,_)=>settings.DisplayMode=displayMode.Text;
        var quality=new StudioCombo();Combo(quality,"Detail quality");quality.Items.AddRange(["High","Ultra","Reference"]);quality.SelectedItem=settings.Quality;quality.SelectedIndexChanged+=(_,_)=>settings.Quality=quality.Text;
        Hint("High: native pixels, up to 4× MSAA. Ultra: 1.5× sampling, up to 8× MSAA. Reference: 2× sampling, up to 8× MSAA. Full sample shading where supported; the status bar shows the active sample count.");
        Check("Preserve highlight headroom",settings.AdaptivePaperWhite,v=>settings.AdaptivePaperWhite=v);
        Hint("Limits paper white to 75% of the peak, with an 80-nit floor. The effective white is shown below.");
        Slider("Paper white ceiling",80,400,(int)settings.PaperWhite,v=>settings.PaperWhite=v,true);
        Check("Use reported display peak",settings.AutomaticPeak,v=>settings.AutomaticPeak=v);
        Slider("HDR peak ceiling",80,4000,(int)settings.PeakNits,v=>settings.PeakNits=v,true);
        Slider("Color richness",0,100,(int)(settings.ColorRichness*100),v=>settings.ColorRichness=v/100f);
        displayInfo.ForeColor=Muted;displayInfo.AutoSize=true;displayInfo.MaximumSize=new Size(ContentWidth,0);displayInfo.Margin=new Padding(0,4,0,12);currentPage.Controls.Add(displayInfo);
        Hint("Auto HDR follows Windows HDR. Turn off reported peak only to calibrate against your display's HDR preset. F12 saves SDR copies.");
        Section("COMPOSE YOUR VIEW");Combo(view,"Camera");view.Items.AddRange(["Hero","Performance","Dynamic","Action","Overhead","Custom"]);view.SelectedItem=settings.View;view.SelectedIndexChanged+=(_,_)=>{if(!syncingCamera){camera.Preset(view.Text);SyncCameraUi();}};
        followCamera=(CheckBox)Check("Follow the keys",settings.Follow,v=>{if(!syncingCamera){camera.SetFollow(v);SyncCameraUi();}}).Controls[0];
        Hint("Dynamic moves between shoulder views, elevated shots and dolly moves, widening for both hands and moving closer for a narrower phrase. Performance keeps a steady angle. Drag or scroll to take over; Follow resumes your last tracking mode.");
        Check("Ornamental motion",settings.Motion,v=>settings.Motion=v);
        lidPanel=Check("Open crystal lid",settings.Lid,v=>settings.Lid=v);
        canopyPanel=new Panel{Width=ContentWidth,Height=76,Margin=new Padding(0,8,0,0)};var canopyLabel=new Label{Text="Solstice overhead lights",ForeColor=Muted,AutoSize=true};var canopy=new StudioCombo{Top=28};StyleCombo(canopy);canopy.Items.AddRange(["ribbons","fan","halo","sails"]);canopy.SelectedItem=settings.Canopy;canopy.SelectedIndexChanged+=(_,_)=>settings.Canopy=canopy.Text;canopyPanel.Controls.AddRange([canopyLabel,canopy]);currentPage.Controls.Add(canopyPanel);
        Button(new StudioButton(),"Reset camera",()=>{camera.Preset("Hero");SyncCameraUi();});Button(new StudioButton(),"Save image                 F12",()=>screenshot=Path.Combine(Program.DataRoot,"Captures",$"{settings.Instrument}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png"));Button(new StudioButton(),"Fullscreen                  F11",ToggleFullscreen);
        currentPage=pages["MIDI"];Section("MAKE IT YOURS");Combo(input,"MIDI input");
        Button(midiConnect,"Connect input",ToggleMidiInput);Button(midiRelease,"Release device",ReleaseMidiInput);
        midiState.ForeColor=Accent;midiState.MaximumSize=new Size(ContentWidth,0);midiState.Margin=new Padding(0,4,0,8);currentPage.Controls.Add(midiState);
        Hint("Disconnect stops listening and keeps the device ready. Release closes it for another app. Connection changes clear local voices; reconnect receives new notes.");
        if(Program.UseMidiBroker){
            Hint("Persistent MIDI: the helper keeps your keyboard connection when this window closes. FL Studio handles sound. A lost helper requires an explicit Connect.");
            Button(new StudioButton(),"Retry MIDI helper connection",()=>{Try(midi.RetryInputHost);RefreshDevices();});
            Button(new StudioButton(),"Release and stop MIDI helper",()=>{settings.InputPaused=true;Try(()=>{Panic();midi.DisconnectInput();midi.StopInputHost();});UpdateMidiUi();});
        }
        Combo(output,"MIDI output / sound");Button(new StudioButton(),"Connect / reconnect output",SelectMidiOutput);
        Hint("Output is optional. Leave None when FL Studio already receives your keyboard. Use a dedicated MIDI channel when routing into a shared instrument.");
        input.SelectedIndexChanged+=(_,_)=>{if(!refreshing&&input.SelectedItem is WindowsMidi.Device d)SelectMidiInput(d);};
        output.SelectedIndexChanged+=(_,_)=>{if(!refreshing)SelectMidiOutput();};
        Button(demoButton,"Play demo                    F5",ToggleDemo);Button(playButton,"Open MIDI file…",()=>{using var d=new OpenFileDialog{Filter="MIDI music|*.mid;*.midi"};if(d.ShowDialog()==DialogResult.OK)OpenSong(d.FileName);});Button(recordButton,"Record MIDI",ToggleRecord);Button(new StudioButton(),"All notes off                Esc",EmergencyPanic);
        Section("AT YOUR FINGERTIPS");Hint("Drag to orbit · Right-drag to pan\nScroll to zoom · F1 hides the panel\n\nZ S X D C V G B H N J M = piano\nSpace = sustain · ↑ ↓ = octave\nF6 = pause or resume MIDI playback");
        Button(new StudioButton(),"Save settings",()=>Try(()=>{settings.Save(settingsPath);saveAllowed=true;Notify("Settings saved");}));Hint("Your choices also save when you close.");
        UpdateMidiUi();UpdateInstrumentUi();ShowPage("Instruments");
    }
    void ShowPage(string name){foreach(var (key,page)in pages)page.Visible=key==name;foreach(var (key,tab)in tabs){tab.Selected=key==name;tab.Invalidate();}if(name=="Instruments"&&instrumentCards.TryGetValue(settings.Instrument,out var selected))pages[name].ScrollControlIntoView(selected);}
    void SelectInstrument(string id){settings.Instrument=id;camera.Preset(settings.Follow?settings.View:"Hero");SyncCameraUi();UpdateInstrumentUi();Notify($"Loading {InstrumentCatalog.Find(id).Name}…");}
    void SyncCameraUi(){syncingCamera=true;try{if(view.SelectedItem as string!=settings.View)view.SelectedItem=settings.View;if(followCamera!=null)followCamera.Checked=settings.Follow;}finally{syncingCamera=false;}}
    void UpdateInstrumentUi(){var item=InstrumentCatalog.Find(settings.Instrument);Text=$"Arsenal Piano{(Program.UseMidiBroker?" · Persistent MIDI Test":"")}{(previewRoot!=null?" Live Preview":"")} · {item.Name}";caption.Text=$"{item.Name}   /   {item.Family}";foreach(var (id,card)in instrumentCards){card.Selected=id==item.Id;card.Invalidate();}if(lidPanel!=null)lidPanel.Visible=item.Id=="glass-piano";if(canopyPanel!=null)canopyPanel.Visible=item.Id=="solstice";SyncSpaceUi();}
    void Section(string text)=>currentPage.Controls.Add(new Label{Text=text,ForeColor=Accent,Font=new Font("Segoe UI Semibold",8.5f),Width=ContentWidth,Height=27,Margin=new Padding(0,12,0,0)});
    void Hint(string text)=>currentPage.Controls.Add(new Label{Text=text,ForeColor=Muted,Font=new Font("Segoe UI",9),AutoSize=true,MaximumSize=new Size(ContentWidth,0),Margin=new Padding(0,3,0,12)});
    void StyleCombo(ComboBox box){box.Width=ContentWidth;box.DropDownStyle=ComboBoxStyle.DropDownList;box.BackColor=StudioTheme.Card;box.ForeColor=Ink;box.FlatStyle=FlatStyle.Flat;box.Margin=new Padding(0,0,0,12);box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=26;box.DrawItem+=(_,e)=>{if(e.Index<0)return;using var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(38,63,70):StudioTheme.Card);e.Graphics.FillRectangle(brush,e.Bounds);TextRenderer.DrawText(e.Graphics,box.Items[e.Index]?.ToString()??"",box.Font,new Rectangle(e.Bounds.X+8,e.Bounds.Y,e.Bounds.Width-12,e.Bounds.Height),Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);e.DrawFocusRectangle();};}
    void Combo(ComboBox box,string label){Hint(label);StyleCombo(box);box.AccessibleName=label;currentPage.Controls.Add(box);}
    void Button(Button b,string label,Action action){b.Text=label;b.Width=ContentWidth;b.Height=40;b.Margin=new Padding(0,2,0,7);b.Click+=(_,_)=>{action();canvas.Focus();};currentPage.Controls.Add(b);}
    Panel Check(string text,bool value,Action<bool> action){var panel=new Panel{Width=ContentWidth,Height=37,Margin=new Padding(0,1,0,2)};var c=new StudioToggle{Text=text,Checked=value,Dock=DockStyle.Fill,BackColor=PanelColor,AccessibleName=text};c.CheckedChanged+=(_,_)=>action(c.Checked);panel.Controls.Add(c);currentPage.Controls.Add(panel);return panel;}
    void Slider(string label,int min,int max,int value,Action<int> change,bool nits=false){string Format(int v)=>nits?v+" nits":(v/100f).ToString("0.00");var row=new Panel{Width=ContentWidth,Height=60,Margin=new Padding(0,2,0,4)};var text=new Label{Text=label,ForeColor=Muted,AutoSize=true};var number=new Label{Text=Format(value),ForeColor=Ink,TextAlign=ContentAlignment.TopRight,Width=80,Left=ContentWidth-80};var slider=new StudioSlider{Top=23,Width=ContentWidth,Minimum=min,Maximum=max,Value=Math.Clamp(value,min,max),AccessibleName=label};slider.ValueChanged+=(_,_)=>{number.Text=Format(slider.Value);change(slider.Value);};row.Controls.AddRange([text,number,slider]);currentPage.Controls.Add(row);}
}
