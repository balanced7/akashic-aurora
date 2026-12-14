using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Arsenal.Piano.Core;
using Arsenal.Piano.Scripting;

namespace Arsenal.Piano.RenderLab;

internal static class PianoAnimationStudy
{
    public static int Run(string assetRoot, string output)
    {
        try
        {
            Directory.CreateDirectory(output);
            Stream Resource(string suffix)=>File.OpenRead(suffix.StartsWith("collection.")
                ?Path.Combine(assetRoot,"collection",suffix[11..]):Path.Combine(assetRoot,suffix));
            using var runtime=new V8SceneRuntime(Resource,watchdog:true);
            var settings=new Settings{Instrument="glass-piano",Motion=false,KeyLook="original"};
            runtime.Load(settings.Instrument,settings);
            string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(assetRoot,"collection/glass-piano.json.gz"))));
            var asset=PianoAsset.FromScene(runtime.State.Asset,hash);
            using var renderer=new PianoStudyRenderer(asset);
            var camera=new StudyCamera(new(8,21,32),new(0,0,-4),34);
            const int width=1280,height=720;
            var sceneCamera=new SceneCamera(Matrix4x4.CreateLookAt(camera.Eye,camera.Target,Vector3.UnitY),
                Matrix4x4.CreatePerspectiveFieldOfView(camera.Fov*MathF.PI/180,width/(float)height,.1f,1000),
                ClipDepth.ZeroToOne,width,height);
            var notes=new NoteEngine();int[] played=[48,60,61,64,67];
            var captures=new Dictionary<string,StudyImage>();var timing=new List<double>();
            var initialKeys=new Dictionary<int,float[]>();
            int changedKeys=0,changedMechanisms=0,emissiveKeys=0;
            for(int frame=0;frame<=120;frame++)
            {
                double time=frame/60.0;
                if(frame==8)foreach(int n in played)notes.Message(NoteEngine.Pack(0x90,n,100),time);
                if(frame==32)notes.Message(NoteEngine.Pack(0xB0,64,127),time);
                if(frame==40)foreach(int n in played)notes.Message(NoteEngine.Pack(0x80,n,0),time);
                if(frame==64)notes.Message(NoteEngine.Pack(0xB0,64,0),time);
                notes.Step(time,1/60f);
                runtime.Update(notes,sceneCamera,settings,time,1/60f);
                renderer.UpdateScene(runtime.State);
                if(frame==0)foreach(var m in asset.Meshes)initialKeys[m.SourceId]=(float[])m.Instances.Clone();
                if(frame==24){
                    foreach(var m in asset.Meshes){
                        if(m.Name.Contains("keys")){
                            for(int i=0;i<m.InstanceCount;i++){
                                if(!m.Instances.AsSpan(i*28,16).SequenceEqual(initialKeys[m.SourceId].AsSpan(i*28,16)))changedKeys++;
                                if(m.Glow.AsSpan(i*4,3).ToArray().Max()>.1f)emissiveKeys++;
                            }
                            // Check the actual requested pitches, including the black
                            // key C#, rather than accepting any five changed instances.
                            bool black=m.Name=="Ebony keys";
                            int index=0;
                            for(int midi=21;midi<=108;midi++)if(IsBlack(midi)==black){
                                float delta=m.Instances[index*28+13]-initialKeys[m.SourceId][index*28+13];
                                float expected=-notes.Notes[midi-21].Dip*.25f;
                                if(Math.Abs(delta-expected)>.00001f)throw new InvalidDataException($"Wrong D3D key transform for MIDI {midi}");
                                index++;
                            }
                        }
                        else if(!m.Instances.AsSpan().SequenceEqual(initialKeys[m.SourceId]))changedMechanisms++;
                    }
                    if(changedKeys!=played.Length||emissiveKeys!=played.Length||changedMechanisms==0)
                        throw new InvalidDataException($"Missing animation: keys={changedKeys}, glow={emissiveKeys}, mechanisms={changedMechanisms}");
                }
                var image=renderer.Render(width,height,4,camera,1);
                if(frame>=4)timing.Add(image.GpuMs);
                string? name=frame switch{0=>"rest",24=>"held",52=>"pedal",120=>"released",_=>null};
                if(name!=null){captures[name]=image;PianoMaterialStudy.Save(Path.Combine(output,name),image);}
            }
            foreach(var m in asset.Meshes.Where(m=>m.Name.Contains("keys")))
                if(m.Glow.Any(x=>x!=0)||!m.Instances.AsSpan().SequenceEqual(initialKeys[m.SourceId]))
                    throw new InvalidDataException("Key motion/emission did not return to rest");
            double heldError=PianoMaterialStudy.Error(captures["held"],captures["rest"]).Mse;
            double releaseError=PianoMaterialStudy.Error(captures["released"],captures["rest"]).Mse;
            if(heldError<.00001||releaseError>heldError*.01||notes.SoundingCount!=0)
                throw new InvalidDataException($"Rendered note lifecycle failed: held={heldError}, release={releaseError}");
            var receipt=new{
                utc=DateTimeOffset.UtcNow,backend="Direct3D 12",renderer.Adapter,renderer.DebugLayer,assetSha256=hash,
                scope="Shared NoteEngine + V8 scene runtime consumed by D3D12. Key/hammer transforms and standard key emission; no hardware MIDI, UI, HDR presentation, themes or full VFX parity.",
                frames=121,width,height,samples=4,changedKeys,emissiveKeys,changedMechanisms,
                heldImageMse=heldError,releasedImageMse=releaseError,stuckNotes=notes.SoundingCount,
                gpuRenderResolveMedianMs=timing.Order().ElementAt(timing.Count/2),
                renderer.ValidationMessages
            };
            string json=JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true});
            File.WriteAllText(Path.Combine(output,"animation-verification.json"),json);Console.WriteLine(json);return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
    static bool IsBlack(int midi)=>midi%12 is 1 or 3 or 6 or 8 or 10;
}
