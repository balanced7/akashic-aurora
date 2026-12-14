using System.Text.Json;

namespace Arsenal.Piano.RenderLab;

internal static class StudyReviewPage
{
    public static void Save(string output, string receiptJson)
    {
        // A local inspection artifact; no network libraries or production UI.
        File.WriteAllText(Path.Combine(output, "compare.html"), """
<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>Arsenal · D3D12 material study</title>
<style>
:root{color-scheme:dark;font:15px/1.6 system-ui;background:#080d12;color:#d5e0e8}body{margin:0 auto;max-width:1600px;padding:32px}h1{font-size:36px;letter-spacing:-1px;line-height:1.2;margin:8px 0}p{max-width:900px;color:#9aadb9}.eyebrow{color:#dfb86a;letter-spacing:.15em;text-transform:uppercase;font-size:12px}.controls{display:flex;gap:24px;align-items:center;flex-wrap:wrap;padding:16px 0}select,input,button{accent-color:#e2b765;font:inherit}select,button{background:#19232d;color:#e5edf2;border:1px solid #384654;border-radius:8px;padding:8px}.comparisons{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px}.panel{margin:0;background:#111b24;border:1px solid #263744;border-radius:10px;overflow:hidden}.panel figcaption{padding:12px;color:#e3c791}.viewport{overflow:auto;aspect-ratio:16/9;background:#05080b}.viewport img{width:100%;display:block;image-rendering:pixelated}.native .viewport img{width:640px;max-width:none}.double .viewport img{width:1280px;max-width:none}.hero{width:100%;display:block;border-radius:12px;margin-top:20px}#status{padding:12px 16px;background:#13232c;border-radius:10px;color:#bcd9d4}a{color:#ddbc7e}.stats{font-variant-numeric:tabular-nums}footer{border-top:1px solid #263744;margin-top:24px;padding-top:16px;color:#8e9fae}@media(max-width:850px){.comparisons{grid-template-columns:1fr}body{padding:18px}h1{font-size:28px}}
</style>
<div class="eyebrow">Arsenal / Native renderer lab</div><h1>Real piano. Measured sampling.</h1>
<p>The same meshes, camera, lighting and authored roughness, evaluated at different sample locations. These are SDR inspection copies of linear HDR renders. They do not demonstrate monitor HDR brightness.</p>
<div id="status"></div><p class="stats" id="stats"></p>
<div class="controls"><label>Camera <select id="camera"><option value="keys">Keys and gold rim</option><option value="bevel">Low-angle bevel</option></select></label><label>Pose <input id="frame" type="range" min="0" max="3" value="0"> <span id="frameValue">0</span></label><label>Pass <select id="pass"><option value="">Full material</option><option value="specular-">Opaque reflections</option></select></label><label>Inspect <select id="zoom"><option value="">Fit</option><option value="native">Native pixels</option><option value="double">2× pixels</option></select></label></div>
<div class="comparisons" id="comparisons"><figure class="panel"><figcaption>Pixel-frequency lighting + MSAA</figcaption><div class="viewport"><img id="baseline" alt="Pixel-frequency baseline"></div></figure><figure class="panel"><figcaption id="candidateLabel">Lighting at covered samples</figcaption><div class="viewport"><img id="filtered" alt="Lighting evaluated at covered samples"></div></figure><figure class="panel"><figcaption>High-resolution reference</figcaption><div class="viewport"><img id="reference" alt="Downsampled high-resolution reference"></div></figure></div>
<p id="metric"></p><h2>4K material render</h2><p>Rest-state glass approximation; no musical effects, refraction, tone-grade matching or live-app integration.</p><a href="keys-3840x2160.png"><img class="hero" src="keys-3840x2160.png" alt="4K Direct3D12 piano material render"></a>
<footer>Reference: 4× linear resolution, 4× MSAA, linear-light box downsample. Finite spatial test poses, not proof of ghost-free animation. GPU timings exclude upload, compilation, readback and presentation. <a href="receipt.json">Full numerical receipt</a>.</footer>
<script>
const receipt=
""" + receiptJson + """
;
const byId=id=>document.getElementById(id);
byId('status').textContent=receipt.acceptance.passed?'All defined material-study gates passed.':'This mode did not pass all acceptance gates: '+receipt.acceptance.failures.join('; ');
byId('candidateLabel').textContent=`Lighting at ${receipt.samples} covered samples`;
const timing=receipt.results.find(r=>r.name==='resolution'&&r.width===3840);
byId('stats').textContent=`${receipt.meshCount} meshes · ${receipt.instances} instances · ${receipt.triangles.toLocaleString()} triangles · ${receipt.Adapter}`+(timing?` · 4K render + resolve: ${timing.sampleShading.medianMs.toFixed(2)} ms median`:'');
function update(){const name=byId('camera').value,frame=+byId('frame').value,pass=byId('pass').value;
byId('frameValue').textContent=frame;const stem=`${name}-motion-${String(frame).padStart(2,'0')}-${pass}`;
for(const mode of ['baseline','filtered','reference'])byId(mode).src=stem+mode+'.png';
byId('comparisons').className='comparisons '+byId('zoom').value;
const q=receipt.quality.find(x=>x.name===name&&x.frame===frame);
byId('metric').textContent=q?`Full material: ${(q.improvement*100).toFixed(1)}% lower reference error than pixel-frequency lighting at the same ${receipt.samples}× MSAA coverage. Error is measured after x/(1+x); highlight energy is tested separately in linear RGB.`:'';}
for(const id of ['camera','frame','pass','zoom'])byId(id).addEventListener('input',update);update();
</script></html>
""");
    }
}
