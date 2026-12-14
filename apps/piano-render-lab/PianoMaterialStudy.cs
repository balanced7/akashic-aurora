using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Arsenal.Piano.RenderLab;

internal static class PianoMaterialStudy
{
    public static int Run(string assetPath, string output, bool quick, int samples = 8)
    {
        try
        {
            if (samples is not (4 or 8)) throw new ArgumentException("Study samples must be 4 or 8");
            Directory.CreateDirectory(output);
            var asset = PianoAsset.Load(assetPath); ValidateTransforms(asset);
            using var renderer = new PianoStudyRenderer(asset);
            var hero = new StudyCamera(new(106.4f, 72.8f, 78.7f), new(-7.3f, 10.5f, -23.4f), 30);
            var keys = new StudyCamera(new(36, 27, 39), new(0, 1, -10), 34);
            var bevel = new StudyCamera(new(28, 2, 58), new(0, -2, -4), 34);
            var results = new List<object>();
            foreach (var (name, camera) in new[] { ("hero", hero), ("keys", keys), ("bevel", bevel) })
            {
                int w = quick ? 960 : 1280, h = quick ? 600 : 720;
                var baseline = renderer.Render(w, h, samples, camera, 0); var filtered = renderer.Render(w, h, samples, camera, 1);
                Save(Path.Combine(output, name + "-baseline"), baseline); Save(Path.Combine(output, name + "-filtered"), filtered);
                results.Add(new { name, width = w, height = h, samples, baselineGpuMs = baseline.GpuMs, filteredGpuMs = filtered.GpuMs, peak = filtered.Pixels.Max() });
            }
            var occlusionA = renderer.Render(640, 360, 1, keys, 0, 3, false, true);
            var occlusionB = renderer.Render(640, 360, 1, keys, 0, 3, true, true);
            double occlusionError = Error(occlusionA, occlusionB).Mse;
            Save(Path.Combine(output, "occlusion-forward"), occlusionA); Save(Path.Combine(output, "occlusion-reverse"), occlusionB);
            var changedIds = Enumerable.Range(0, 640 * 360).Where(p => Enumerable.Range(0, 3).Any(c => occlusionA.Pixels[p * 4 + c] != occlusionB.Pixels[p * 4 + c])).ToArray();
            var depthChanged = Enumerable.Range(0, 640 * 360).Count(p => occlusionA.Depth![p] != occlusionB.Depth![p]);
            // Intersecting source meshes can quantize to the exact same D32 depth.
            // Require bit-identical nearest depth everywhere; permit only a bounded
            // number of ownership changes at those ties (not depth-order changes).
            int covered = occlusionA.Depth!.Count(z => z < 1 && z > 0);
            if (depthChanged != 0 || changedIds.Length > 640 * 360 * .0001 || covered < 10000 || occlusionA.Depth!.Any(z => !float.IsFinite(z) || z < 0 || z > 1))
                throw new InvalidDataException($"Opaque occlusion failure: depth changes={depthChanged}, ID ties={changedIds.Length}, covered={covered}");
            var quality = new List<object>();
            var highlights = new List<object>(); var acceptanceFailures = new List<string>();
            if (!quick)
            {
                foreach (var (name, camera) in new[] { ("keys", keys), ("bevel", bevel) }) for (int frame = 0; frame < 4; frame++)
                {
                    var pose = camera with { Eye = camera.Eye + new Vector3(frame * .035f, frame * .008f, frame * .07f) };
                    var baseline = renderer.Render(640, 360, samples, pose, 0); var filtered = renderer.Render(640, 360, samples, pose, 1);
                    var high = renderer.Render(2560, 1440, 4, pose, 0, referenceScale: 4); var reference = Downsample(high, 4);
                    var rawError = Error(baseline, reference); var filteredError = Error(filtered, reference);
                    quality.Add(new { name, frame, baseline = rawError, filtered = filteredError, improvement = 1 - filteredError.Mse / Math.Max(rawError.Mse, 1e-20) });
                    if (filteredError.Mse > rawError.Mse * .9) acceptanceFailures.Add($"{name}/{frame}: less than 10% scene error improvement");
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-baseline"), baseline);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-filtered"), filtered);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-reference"), reference);
                    var specBaseline = renderer.Render(640, 360, samples, pose, 0, 4, opaqueOnly: true);
                    var specCandidate = renderer.Render(640, 360, samples, pose, 1, 4, opaqueOnly: true);
                    var specReference = Downsample(renderer.Render(2560, 1440, 4, pose, 0, 4, opaqueOnly: true), 4);
                    var regions = Downsample(renderer.Render(2560, 1440, 4, pose, 0, 5, opaqueOnly: true), 4);
                    var lowRegions = renderer.Render(640, 360, samples, pose, 0, 5, opaqueOnly: true);
                    foreach (var (region, channel) in new[] { ("gold", 0), ("keys", 1) })
                    {
                        // Reference-defined mask: predominantly this material and a
                        // specular response above 0.1 in at least one linear channel.
                        // Same pixels in both candidates; no background/diffuse energy.
                        bool[] mask = Enumerable.Range(0, 640 * 360).Select(p => regions.Pixels[p * 4 + channel] > .5f &&
                            Math.Max(specReference.Pixels[p * 4], Math.Max(specReference.Pixels[p * 4 + 1], specReference.Pixels[p * 4 + 2])) > .1f).ToArray();
                        var a = Error(specBaseline, specReference, mask); var b = Error(specCandidate, specReference, mask);
                        double coverageMse = Enumerable.Range(0, mask.Length).Where(p => mask[p]).Select(p => Math.Pow(lowRegions.Pixels[p * 4 + channel] - regions.Pixels[p * 4 + channel], 2)).DefaultIfEmpty().Average();
                        highlights.Add(new { name, frame, region, pixels = mask.Count(x => x), baseline = a, filtered = b, materialCoverageMse = coverageMse });
                        File.WriteAllBytes(Path.Combine(output, $"{name}-motion-{frame:D2}-{region}-mask.r8"), mask.Select(x => (byte)(x ? 255 : 0)).ToArray());
                        if (mask.Count(x => x) < 25 || b.Mse > a.Mse * 1.05 || Math.Abs(b.LinearRgbEnergyRatio - 1) > .05)
                            acceptanceFailures.Add($"{name}/{frame}/{region}: highlight error, energy or coverage gate failed");
                    }
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-specular-baseline"), specBaseline);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-specular-filtered"), specCandidate);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-specular-reference"), specReference);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-regions"), lowRegions);
                    Save(Path.Combine(output, $"{name}-motion-{frame:D2}-regions-reference"), regions);
                }
                foreach (var (w, h) in new[] { (1919, 1079), (3840, 2160) })
                {
                    var baselineTimes = new List<double>(); var timings = new List<double>(); StudyImage? image = null;
                    for (int frame = 0; frame < 14; frame++)
                    {
                        // Alternate order to reduce systematic clock/thermal bias.
                        StudyImage a, b;
                        if (frame % 2 == 0) { a = renderer.Render(w, h, samples, keys, 0); b = renderer.Render(w, h, samples, keys, 1); }
                        else { b = renderer.Render(w, h, samples, keys, 1); a = renderer.Render(w, h, samples, keys, 0); }
                        image = b; if (frame >= 4) { baselineTimes.Add(a.GpuMs); timings.Add(b.GpuMs); }
                    }
                    Save(Path.Combine(output, $"keys-{w}x{h}"), image!);
                    results.Add(new { name = "resolution", width = w, height = h, samples, baseline = Timing(baselineTimes), sampleShading = Timing(timings), frames = timings.Count });
                }
            }
            var receipt = new
            {
                utc = DateTimeOffset.UtcNow,
                backend = "Direct3D 12",
                renderer.Adapter,
                renderer.DebugLayer,
                quick,
                samples,
                assetPath = Path.GetFullPath(assetPath),
                asset.Sha256,
                meshCount = asset.Meshes.Count,
                instances = asset.Instances,
                triangles = asset.Triangles,
                asset.Skipped,
                imported = asset.Meshes.Select(m => new { m.Name, m.InstanceCount, triangles = m.Indices.Length / 3, m.Glass, m.Strings }),
                filter = "Sample-frequency material evaluation at covered MSAA locations for opaque and glass surfaces; strings retain analytic pixel coverage; authored roughness unchanged.",
                limits = "Rest-state material study. CullNone with backface normal flipping; reflection-only glass is blended after opaque/strings without depth writes (source uses front culling and glass depth writes). No refraction, musical shaders, display swapchain or FSR. Not production material/raster parity. SDR PNG previews are not HDR presentation evidence.",
                reference = "4x linear resolution with 4x MSAA, unfiltered shader, linear-light box downsample. 16 shading pixels and 64 geometric coverage samples per output pixel; not a converged ground truth.",
                timing = "GPU render/resolve only, excluding upload, shader compile, readback and CPU fence waits. Live piano shares GPU; not an application frame-rate promise.",
                metrics = "MSE uses per-channel x/(1+x) on linear RGB. Energy ratio is a linear RGB sum, not luminance. Whole-frame energy includes background; highlight masks use only opaque specular-pass pixels with majority reference material coverage and max RGB > 0.1. Camera samples measure spatial error, not motion-compensated flicker.",
                readbacks = "Little-endian RGBA16F rows, top to bottom, no row padding. R8 masks are authoritative reference-selected highlight pixels (255 included, 0 excluded). Averaged references are rounded to FP16 for storage; threshold-adjacent mask re-derivation can differ. Metrics use pre-storage float references.",
                acceptance = new { evaluated = !quick, passed = !quick && acceptanceFailures.Count == 0, failures = acceptanceFailures, sceneImprovementMinimum = .1, highlightEnergyTolerance = .05, highlightMseRegressionTolerance = .05 },
                checks = new { transformFixture = true, opaqueDrawOrderMse = occlusionError, depthChanged, exactDepthOwnershipTies = changedIds.Length, covered, nonFinitePixels = 0, validationMessages = renderer.ValidationMessages },
                results,
                quality,
                highlights
            };
            string json = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(output, "receipt.json"), json);
            if (!quick) StudyReviewPage.Save(output, json);
            Console.WriteLine(JsonSerializer.Serialize(new { renderer.Adapter, asset.Instances, asset.Triangles, receipt.acceptance, receipt = Path.GetFullPath(Path.Combine(output, "receipt.json")) })); return acceptanceFailures.Count == 0 ? 0 : 1;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    static object Timing(List<double> times) => new { medianMs = times.Order().ElementAt(times.Count / 2), p95Ms = times.Order().ElementAt((int)Math.Ceiling(times.Count * .95) - 1) };
    static void ValidateTransforms(PianoAsset asset)
    {
        // Independent known affine fixture: scale, +90deg Z rotation, translation.
        var m = PianoAsset.Matrix([0, 2, 0, 0, -3, 0, 0, 0, 0, 0, 4, 0, 10, 20, 30, 1]);
        var p = Vector3.Transform(new Vector3(1, 2, 3), m);
        Matrix4x4.Invert(m, out var inverse); var n = Vector3.Normalize(Vector3.TransformNormal(Vector3.Normalize(new Vector3(1, 1, 0)), Matrix4x4.Transpose(inverse)));
        if (Vector3.Distance(p, new(4, 22, 42)) > 1e-5 || Vector3.Distance(n, Vector3.Normalize(new Vector3(-1f / 3, .5f, 0))) > 1e-5)
            throw new InvalidDataException("World / inverse-transpose transform fixture failed");
        // Independently evaluated from the THREE column-major source arrays,
        // using explicit scalar matrix products (not this importer's helpers).
        foreach (var (name, index, expected) in new[]{
            ("Mesh-12",101,new Vector3(.8863636f,2.45f,-7.825f)),
            ("Ivory keys",17,new Vector3(-8.055359f,-.025358975f,3.074641f))})
        {
            var mesh = asset.Meshes.Single(x => x.Name == name);
            var model = PianoAsset.Matrix(mesh.Instances.AsSpan(index * 28, 16));
            var vertex = new Vector3(mesh.Vertices[0], mesh.Vertices[1], mesh.Vertices[2]);
            if (Vector3.Distance(Vector3.Transform(vertex, model), expected) > 1e-5)
                throw new InvalidDataException($"Imported {name} transform fixture changed; review the source asset");
        }
    }
    internal static StudyImage Downsample(StudyImage source, int factor)
    {
        int w = source.Width / factor, h = source.Height / factor; var data = new float[w * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int sy = 0; sy < factor; sy++) for (int sx = 0; sx < factor; sx++) for (int c = 0; c < 4; c++)
            data[(y * w + x) * 4 + c] += source.Pixels[((y * factor + sy) * source.Width + x * factor + sx) * 4 + c] / (factor * factor);
        return new(w, h, data, 0);
    }
    internal sealed record ErrorMetrics(double Mse, double LinearRgbEnergyRatio, double MaxError);
    internal static ErrorMetrics Error(StudyImage image, StudyImage reference, bool[]? mask = null)
    {
        if (image.Width != reference.Width || image.Height != reference.Height) throw new ArgumentException("Reference dimensions differ");
        double mse = 0, energy = 0, refEnergy = 0, max = 0; int channels = 0;
        for (int i = 0; i < image.Pixels.Length; i++) if (i % 4 != 3 && (mask == null || mask[i / 4]))
        {
            double a = image.Pixels[i], b = reference.Pixels[i]; energy += a; refEnergy += b;
            double delta = a / (1 + a) - b / (1 + b); mse += delta * delta; max = Math.Max(max, Math.Abs(delta)); channels++;
        }
        return new(mse / Math.Max(channels, 1), energy / Math.Max(refEnergy, 1e-20), max);
    }
    internal static unsafe void Save(string stem, StudyImage image)
    {
        var half = image.Pixels.Select(x => (Half)x).ToArray();
        File.WriteAllBytes(stem + ".rgba16f", MemoryMarshal.AsBytes(half.AsSpan()).ToArray());
        fixed (Half* ptr = half) PreviewPng.Save(stem + ".png", ptr, 0, (uint)(image.Width * 8), image.Width, image.Height);
    }
}
