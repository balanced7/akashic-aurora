using System.Text.Json;
using Microsoft.ClearScript.V8;
using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
namespace Arsenal.Piano.UI;

internal sealed class ShaderStudio : Form
{
    readonly V8ScriptEngine compiler=new();
    readonly JsonDocument catalog;
    readonly PreviewWorker worker=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=33};
    readonly PictureBox preview=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Black};
    readonly TextBox editor=new(){AccessibleName="Shader source editor",Multiline=true,AcceptsTab=true,AcceptsReturn=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,Font=new Font("Consolas",10),BackColor=Color.FromArgb(12,18,27),ForeColor=StudioTheme.Ink,BorderStyle=BorderStyle.None};
    readonly Label status=new(){Dock=DockStyle.Fill,ForeColor=StudioTheme.Muted,AutoEllipsis=true,Padding=new Padding(8)};
    readonly StudioCombo source=new(),modifier=new(),technique=new(),saved=new();
    readonly ListBox chain=new(){Width=228,Height=125,BackColor=StudioTheme.Card,ForeColor=StudioTheme.Ink,BorderStyle=BorderStyle.None};
    readonly Label description=new(){AutoSize=true,MaximumSize=new Size(228,0),ForeColor=StudioTheme.Muted,Margin=new Padding(0,6,0,12)};
    readonly Label editorLabel=new(){Text="FRAGMENT SHADER",Dock=DockStyle.Fill,ForeColor=StudioTheme.Accent,Padding=new Padding(6)};
    readonly Dictionary<string,StudioSlider> dials=[];
    string running="",mode="shader",graphText="";bool paused;int epoch;DateTime noticeUntil;
    readonly string draft=Path.Combine(Program.DataRoot,"ShaderStudio","draft.json");
    internal ShaderStudio()
    {
        compiler.Execute(SceneAsset.Text("vfx-studio.js"));catalog=JsonDocument.Parse((string)compiler.Invoke("vfxCatalog"));
        Text="Arsenal · Shader Studio";BackColor=StudioTheme.Background;ForeColor=StudioTheme.Ink;Font=new Font("Segoe UI",10);Size=new(1320,900);MinimumSize=new(1030,680);StartPosition=FormStartPosition.CenterParent;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(14)};
        layout.ColumnStyles.Add(new(SizeType.Absolute,252));layout.ColumnStyles.Add(new(SizeType.Percent,100));layout.ColumnStyles.Add(new(SizeType.Absolute,242));Controls.Add(layout);
        var left=Pane();var right=Pane();layout.Controls.Add(left,0,0);layout.Controls.Add(right,2,0);
        var center=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Margin=new Padding(12,0,12,0)};
        center.RowStyles.Add(new(SizeType.Percent,40));center.RowStyles.Add(new(SizeType.Absolute,38));center.RowStyles.Add(new(SizeType.Percent,60));center.RowStyles.Add(new(SizeType.Absolute,44));center.RowStyles.Add(new(SizeType.Absolute,70));layout.Controls.Add(center,1,0);
        center.Controls.Add(preview,0,0);center.Controls.Add(editorLabel,0,1);center.Controls.Add(editor,0,2);center.Controls.Add(status,0,4);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};center.Controls.Add(actions,0,3);
        AddButton(actions,"Compile & run",CompileEditor,142);AddButton(actions,"Pause",()=>{paused=!paused;((Button)actions.Controls[1]).Text=paused?"Resume":"Pause";},85);AddButton(actions,"Restart",()=>{epoch++;running+="\n// restart "+epoch;},90);AddButton(actions,"Save image",SaveImage,110);
        Title(left,"VFX LIBRARY");Help(left,"The original Bench techniques, running as native GLSL. Choose a block to see its effect.");
        Combo(left,technique);var chunks=catalog.RootElement.GetProperty("chunks").EnumerateArray().Where(c=>c.GetProperty("kind").GetString()!="helper").ToArray();
        technique.Items.AddRange(chunks.Select(c=>c.GetProperty("name").GetString()!).ToArray());
        technique.SelectedIndexChanged+=(_,_)=>{var c=chunks.First(c=>c.GetProperty("name").GetString()==technique.Text);description.Text=c.GetProperty("note").GetString();};left.Controls.Add(description);
        AddButton(left,"Preview technique",()=>Generate(new{thumb=technique.Text}));
        Title(left,"COMPOSE");Help(left,"Source, then modifiers in order.");Combo(left,source);source.Items.AddRange(chunks.Where(c=>c.GetProperty("kind").GetString()=="source").Select(c=>c.GetProperty("name").GetString()!).ToArray());
        Combo(left,modifier);modifier.Items.AddRange(chunks.Where(c=>c.GetProperty("kind").GetString()=="modifier").Select(c=>c.GetProperty("name").GetString()!).ToArray());
        AddButton(left,"Add modifier",()=>{if(chain.Items.Count>=32){Notice("A chain supports up to 32 modifiers.");return;}if(modifier.SelectedIndex>=0)chain.Items.Add(modifier.Text);});left.Controls.Add(chain);
        var order=new FlowLayoutPanel{Width=228,Height=38,WrapContents=false};left.Controls.Add(order);AddButton(order,"↑",()=>MoveStep(-1),54);AddButton(order,"↓",()=>MoveStep(1),54);AddButton(order,"Remove",()=>{if(chain.SelectedIndex>=0)chain.Items.RemoveAt(chain.SelectedIndex);},102);
        AddButton(left,"Build chain",BuildChain);
        Title(left,"SAVED BENCH DESIGNS");Combo(left,saved);
        foreach(var p in catalog.RootElement.GetProperty("compositions").EnumerateObject())saved.Items.Add("Chain · "+p.Name);
        foreach(var p in catalog.RootElement.GetProperty("graphs").EnumerateObject())saved.Items.Add("Graph · "+p.Name);
        AddButton(left,"Open design",OpenDesign);AddButton(left,"Edit graph JSON",()=>{if(graphText.Length==0){OpenDesign();return;}mode="graph";editorLabel.Text="GRAPH · JSON";SetEditor(graphText);});
        AddButton(left,"Open sketch…",Open);AddButton(left,"Save sketch…",Save);
        Title(right,"LIVE CONTROLS");Help(right,"Uniforms update without recompiling. Shader output is SDR; the piano keeps its HDR output.");
        Dial(right,"Speed",0,200,100);Dial(right,"Detail",100,800,300);Dial(right,"Gap",0,100,12);Dial(right,"Spin",0,200,25);Dial(right,"Pulse",0,200,50);Dial(right,"Saturation",0,150,100);Dial(right,"Brightness",0,200,100);Dial(right,"Wire",0,200,80);Dial(right,"Round",0,100,30);Dial(right,"Star",0,100,25);Dial(right,"See",0,100,50);Dial(right,"Hue",0,100,56);
        Help(right,"Compile errors keep the previous shader. This editor runs local GLSL on the GPU; a slow frame holds the preview after it returns.");
        technique.SelectedIndex=0;source.SelectedItem="plasma-field";modifier.SelectedItem="tanh-tonemap";saved.SelectedIndex=0;
        chain.Items.AddRange(["superlinear-highlight","tanh-tonemap","vignette-cubic","triangular-dither"]);BuildChain();
        if(File.Exists(draft))try{LoadFile(draft);}catch(Exception ex){status.Text="Draft not loaded: "+ex.Message;}
        timer.Tick+=(_,_)=>TickPreview();timer.Start();
        FormClosing+=(_,_)=>{try{WriteFile(draft);}catch(IOException){}catch(UnauthorizedAccessException){}};
        FormClosed+=(_,_)=>{timer.Stop();timer.Dispose();worker.Dispose();compiler.Dispose();catalog.Dispose();preview.Image?.Dispose();};
    }
    FlowLayoutPanel Pane(){var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(4)};p.HandleCreated+=(_,_)=>StudioTheme.DarkScrollbars(p.Handle);
        void Fit(){foreach(Control c in p.Controls){int width=Math.Max(100,p.ClientSize.Width-p.Padding.Horizontal-c.Margin.Horizontal);c.Width=width;if(c is Label label&&label.AutoSize)label.MaximumSize=new Size(width,0);}}
        p.SizeChanged+=(_,_)=>Fit();p.ControlAdded+=(_,_)=>Fit();return p;}
    static void Title(Control p,string text)=>p.Controls.Add(new Label{Text=text,ForeColor=StudioTheme.Accent,Width=228,Height=30,Font=new Font("Segoe UI Semibold",9),Margin=new Padding(0,10,0,0)});
    static void Help(Control p,string text)=>p.Controls.Add(new Label{Text=text,ForeColor=StudioTheme.Muted,AutoSize=true,MaximumSize=new Size(220,0),Margin=new Padding(0,3,0,10)});
    static void AddButton(Control p,string text,Action action,int width=228){var b=new StudioButton{Text=text,Width=width,Height=32,Margin=new Padding(0,2,4,4),Compact=true};b.Click+=(_,_)=>action();p.Controls.Add(b);}
    static void Combo(Control p,ComboBox c){c.Width=228;c.DropDownStyle=ComboBoxStyle.DropDownList;c.BackColor=StudioTheme.Card;c.ForeColor=StudioTheme.Ink;c.FlatStyle=FlatStyle.Flat;c.Margin=new Padding(0,3,0,7);p.Controls.Add(c);}
    void Dial(Control p,string name,int min,int max,int value){var label=new Label{Text=name,AutoSize=true,ForeColor=StudioTheme.Muted};p.Controls.Add(label);var slider=new StudioSlider{Width=220,Height=28,Minimum=min,Maximum=max,Value=value,AccessibleName=name};dials[name]=slider;p.Controls.Add(slider);slider.ValueChanged+=(_,_)=>label.Text=name+"  "+(slider.Value/100f).ToString("0.00");}
    ShaderDials Values(){float V(string n)=>dials[n].Value/100f;return new(V("Speed"),V("Detail"),V("Gap"),V("Spin"),V("Pulse"),V("Saturation"),V("Brightness"),V("Wire"),V("Round"),V("Star"),V("See"),V("Hue"));}
    void MoveStep(int delta){int i=chain.SelectedIndex,j=i+delta;if(i<0||j<0||j>=chain.Items.Count)return;var item=chain.Items[i];chain.Items.RemoveAt(i);chain.Items.Insert(j,item);chain.SelectedIndex=j;}
    void SetEditor(string text)=>editor.Text=text.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
    void Notice(string text){status.Text=text;noticeUntil=DateTime.UtcNow.AddSeconds(6);}
    void BuildChain()=>Generate(new{source=source.Text,chain=chain.Items.Cast<string>().ToArray()});
    void Generate(object request){try{running=(string)compiler.Invoke("vfxCompile",JsonSerializer.Serialize(request));mode="shader";editorLabel.Text="FRAGMENT SHADER · EDITABLE GLSL";SetEditor(running);status.Text="Compiling on preview renderer…";}catch(Exception ex){Notice(ex.Message);}}
    void CompileEditor(){if(mode=="graph"){try{using var document=JsonDocument.Parse(editor.Text);graphText=editor.Text;Generate(new{graph=document.RootElement.Clone()});}catch(Exception ex){Notice(ex.Message);}}else{running=editor.Text;status.Text="Compiling on preview renderer…";}}
    void OpenDesign(){string[] parts=saved.Text.Split(" · ");if(parts.Length!=2)return;if(parts[0]=="Chain"){var c=catalog.RootElement.GetProperty("compositions").GetProperty(parts[1]);source.SelectedItem=c.GetProperty("source").GetString();chain.Items.Clear();foreach(var m in c.GetProperty("chain").EnumerateArray())chain.Items.Add(m.GetString()!);BuildChain();}else{var g=catalog.RootElement.GetProperty("graphs").GetProperty(parts[1]);graphText=JsonSerializer.Serialize(g,new JsonSerializerOptions{WriteIndented=true});Generate(new{graph=g});}}
    void TickPreview(){
        if(IsDisposed||Disposing)return;
        if(WindowState==FormWindowState.Minimized||!Visible){worker.Submit([]);return;}
        int width=Math.Clamp(preview.Width,64,640),height=Math.Clamp((int)(width*(double)Math.Max(1,preview.Height)/Math.Max(1,preview.Width)),36,360);
        worker.Submit([new("scratch",new Settings(),width,height,true,"shader",running,Values(),paused,epoch)]);
        foreach(var frame in worker.Drain()){if(frame.Image!=null){var old=preview.Image;preview.Image=frame.Image;old?.Dispose();}if(DateTime.UtcNow>=noticeUntil)status.Text=frame.Status+"\n"+frame.Milliseconds.ToString("0.0")+" ms · "+width+" × "+height;}
        if(worker.Failure.Length>0)status.Text=worker.Failure;
    }
    void SaveImage(){if(preview.Image==null)return;using var d=new SaveFileDialog{Filter="PNG image|*.png",FileName="shader.png"};if(d.ShowDialog(this)==DialogResult.OK)try{preview.Image.Save(d.FileName,System.Drawing.Imaging.ImageFormat.Png);}catch(Exception ex){Notice(ex.Message);}}
    void WriteFile(string path){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(new{version=1,mode,editor=editor.Text,running,graph=graphText,source=source.Text,chain=chain.Items.Cast<string>().ToArray(),dials=dials.ToDictionary(p=>p.Key,p=>p.Value.Value)},new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,path,true);}
    void LoadFile(string path){
        if(new FileInfo(path).Length>1_048_576)throw new InvalidDataException("Sketch exceeds 1 MiB");
        var value=ShaderSketch.Parse(File.ReadAllText(path));
        // Validate the complete document before touching the current unsaved draft.
        if(!source.Items.Contains(value.Source)||value.Chain.Any(c=>!modifier.Items.Contains(c)))throw new InvalidDataException("Sketch references an unknown source or modifier");
        mode=value.Mode;SetEditor(value.Editor);graphText=value.Graph;source.SelectedItem=value.Source;
        chain.Items.Clear();chain.Items.AddRange(value.Chain);foreach(var (name,number) in value.Dials)if(dials.TryGetValue(name,out var knob))knob.Value=Math.Clamp(number,knob.Minimum,knob.Maximum);
        editorLabel.Text=mode=="graph"?"GRAPH · JSON · COMPILE TO PREVIEW":"FRAGMENT SHADER · LOADED DRAFT · COMPILE TO PREVIEW";
    }

    void Open(){using var d=new OpenFileDialog{Filter="Shader Studio sketch|*.json|Fragment shader|*.frag;*.glsl"};if(d.ShowDialog(this)==DialogResult.OK)try{if(Path.GetExtension(d.FileName)==".json")LoadFile(d.FileName);else{if(new FileInfo(d.FileName).Length>262144)throw new InvalidDataException("Shader exceeds 256 KiB");mode="shader";editorLabel.Text="FRAGMENT SHADER · EDITABLE GLSL";SetEditor(File.ReadAllText(d.FileName));status.Text="Loaded. Compile & run to preview.";}}catch(Exception ex){Notice(ex.Message);}}
    void Save(){using var d=new SaveFileDialog{Filter="Shader Studio sketch|*.json|Fragment shader|*.frag",FileName="my-shader.json"};if(d.ShowDialog(this)==DialogResult.OK)try{if(d.FilterIndex==2)File.WriteAllText(d.FileName,mode=="shader"?editor.Text:running);else WriteFile(d.FileName);Notice("Saved "+Path.GetFileName(d.FileName));}catch(Exception ex){Notice(ex.Message);}}
}
