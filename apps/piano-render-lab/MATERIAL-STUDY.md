# D3D12 piano material study

This slice is a spatial sampling and material-port experiment, not a replacement
for the live application. M1-LITE applies: additive capability, clean file revert,
no changes to MIDI, settings, launchers or the live renderer. Independent review
is required before reporting the slice complete.

## Acceptance established before implementation

- Read the existing collection/glass-piano.json.gz directly. Record its SHA-256,
  imported mesh and instance counts, and explicitly report skipped surfaces.
- Preserve source positions, normals, instance transforms, linear base colors,
  metalness, roughness, clearcoat, and the existing prefiltered studio light atlas.
- Render into FP16 color with a real D3D12 graphics pipeline and depth buffer.
  Exercise indexed and instanced geometry, an odd framebuffer size, and 4K.
- Include the actual piano rim, body bevel, keys and rest-state string ribbons.
  Glass reflection is a provisional thin-surface approximation; refraction,
  animated note shaders, scale overlays, shadows and full production parity are
  outside this first experiment and must not be claimed.
  Rasterization is also provisional: the lab disables culling and flips backface
  normals; glass is blended after opaque/strings without depth writes. The source
  uses front faces and glass depth writes. This affects visible layers and prevents
  a claim of production material or rasterization parity.
- Filtering on/off must use identical camera, exposure, lighting and geometry.
  Compare against a supersampled render of the same shader; report error and
  highlight energy, not only an appealing screenshot. Include a short camera
  sequence. Do not call unaligned frame differences temporal stability metrics.
- Record GPU timestamps excluding uploads, readback, shader compilation and CPU
  fence waits. This is an isolated lab with serialized submission, not a promised
  application frame rate. Reject any nonfinite pixels or D3D12 validation errors.
- Keep raw linear HDR readbacks and explicitly labeled SDR inspection images.
  The lab has no display swapchain and cannot prove HDR monitor presentation.
- Re-run the original FSR lab and camera/animation foundation checks after changes.

The real source meshes produce five pixel ownership changes at exactly equal
D32 depth in the 640x360 reversed-order occlusion drill. The check therefore
requires bit-identical nearest depth everywhere, actual depth coverage, and at
most 0.01% ownership ties. Different depths or a broad ordering change still fail.
This refinement followed readback of both D32 buffers, not a relaxed image score.

## Implementation order

1. Asset importer with strict topology/transform validation and provenance.
2. Reusable GPU mesh/texture lifetime and instanced forward material pass.
3. Shared coverage-aware material sampling with a pixel-frequency control.
4. Deterministic captures, numerical reference comparisons and independent review.

## Source basis and limits

Valve's Advanced VR Rendering (GDC 2015) separates normal-map variance, geometric
specular aliasing and centroid interpolation. Tokuyoshi/Kaplanyan (JCGT 2021)
shows why derivative-based filters need special care at grazing angles. This
experiment must name its implemented filter accurately rather than claiming to
implement that paper solely because it uses derivatives.

- https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf
- https://yusuketokuyoshi.com/papers/2021/Tokuyoshi2021SAA.pdf
- https://google.github.io/filament/main/filament.html

Do not promote the new path if material import silently drops required data,
if filtering merely removes highlights, or if performance exceeds the measured
benefit. Keep the OpenGL application available until complete feature parity.

## Candidate selection and acceptance drill

The first local normal/view quadrature candidate was rejected: it worsened the
low-angle bevel reference error by 34–49%. Its full-pixel taps extrapolated beyond
thin triangles, and centroid-derived gradients did not have regular pixel spacing.
The retained candidate evaluates normals, positions, UVs and lighting at each
covered MSAA sample. It changes sampling, not authored roughness. This is not a
projected-NDF filter or temporal reconstruction, and four samples are not an
unlimited-bandwidth solution.

After this diagnosis, before the highlight acceptance run, the quantitative gate
was set to: at least 10% whole-frame error reduction in each of eight poses; no
more than 5% error regression or 5% linear RGB energy deviation in each named
gold/key highlight mask; at least 25 pixels per mask. Masks come from the same
high-resolution reference (majority material coverage, specular max RGB > 0.1).
Specular-only opaque passes exclude diffuse light, background and glass blending
from highlight energy. These finite camera samples do not prove temporal stability
or accuracy at every resolution. Paired warmed timings alternate execution order.

The four-sample candidate improved spatial error but failed two key-highlight
energy checks. Eight samples passed the unchanged gates. This is an expensive
quality reference, not a production default recommendation. Each comparison uses
the same sample count for pixel-frequency and sample-frequency shading. The
material-group coverage diagnostic cannot distinguish different faces within a
key, so it does not establish the exact source of the remaining four-sample error.

Saved R8 masks are authoritative. Metrics use float downsampled references, while
saved RGBA16F references round to half precision; reconstructing masks from those
files can flip threshold-adjacent pixels. Independent recomputation with the saved
masks reproduced all gate outcomes in both modes.

## Final bounded result

An independent agent reviewed the importer and shader interfaces, identified the
rejected centroid/coverage defect, and recomputed 32 highlight cases plus 16 scene
comparisons across the final 4x/8x runs. All acceptance outcomes matched. Its
diagnostic-background and saved-mask findings were addressed before final runs;
its culling/glass-depth limitation is retained above. The reference is the same
shader at higher sampling density, so these checks measure sampling accuracy,
not whether the material model itself matches the original renderer.

Fresh regression checks: Release build with zero warnings/errors; 8 synthetic
FSR cases / 352 dispatches; 14 camera/animation checks covering 7,200 independently
projected bound corners. No production files, settings, launchers or MIDI handles
were changed. The source remains local and uncommitted.

The generated comparison HTML passed JavaScript syntax and asset-reference checks.
Automated browser opening was blocked by the local-file URL policy, so its visual
layout was not verified. The actual PNG renders were inspected directly.
