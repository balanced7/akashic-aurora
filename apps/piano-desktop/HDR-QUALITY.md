# Native HDR and sampling build specification

Scope: reversible M1-LITE changes confined to the standalone piano app. Existing
MIDI, authored instruments and user settings remain supported. Discord contact is
task-local under LocalAppData and is not distributed with the piano application.

## Implementation and acceptance

1. Probe the actual RX 9070 XT: RGBA16F D3D11 texture registered with WGL, locked,
   drawn by GL, unlocked and read by D3D11. Values 0.25, 1 and 4 must survive.
   If registration fails, retain SDR and investigate a supported GPU-sharing path;
   do not introduce per-frame CPU readback.
2. Use a separate child window for a two-buffer FP16 flip-model swapchain. Render
   linear scRGB (1 = 80 nits), with an explicit SDR branch and HDR display status.
   Reserve a display-sized shared texture and keep it persistent across ordinary
   resizes; only grow beyond capacity. Test resize and disposal.
   Preserve monitor settings; check the target display rather than treating a
   supported swapchain color space as proof that Windows HDR is enabled.
3. Preserve authored texture minification/mipmaps/anisotropy. Filter procedural
   reflections and string edges; prefilter bloom. Compare small/odd/1080p/1440p/4K
   physical viewports and motion. Never silently lower scene resolution.
4. Expose quality and HDR calibration in native menus. Preserve existing settings
   and provide clear output/physical-resolution diagnostics and an SDR screenshot.
5. Run collection and core tests, all-14 native switches, non-finite/GL checks,
   resize/minimize/fullscreen checks, then sustained fixed-4K performance. Separate
   CPU intervals from GPU timing. Inspect captures at native pixels and publish
   limits honestly; finite sampling cannot promise perfection at every resolution.
6. Independent review before packaging; publish a new local portable preview and
   install beside 0.2.0 with rollback available. Do not claim a GitHub release.

Independent review found lost texture filtering metadata, single-tap quarter-size
bloom sampling, shader-generated edge aliasing, and SDR-only final presentation.
Reviewer recommended persistent shared resources and resize memory/handle checks.

References:

- [Microsoft Advanced Color and scRGB](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range)
- [DXGI flip model](https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/dxgi-flip-model)
- [Windows SDR white level](https://learn.microsoft.com/en-us/windows/win32/api/wingdi/ns-wingdi-displayconfig_sdr_white_level)
- [WGL_NV_DX_interop2](https://registry.khronos.org/OpenGL/extensions/NV/WGL_NV_DX_interop2.txt)
- [ARB_sample_shading](https://registry.khronos.org/OpenGL/extensions/ARB/ARB_sample_shading.txt)

Windows scRGB is linear Rec.709 with extended numeric range.

## Studio-source lighting slice, 2026-12-11 UTC

Reconciled M1-LITE scope: replace the native studio's disconnected reflection
bands and directional illumination inside the standalone app, preserve the HDR
transfer/calibration and live performance state, and evaluate the saved low camera
angle as well as Hero, Action and Overhead. No global display settings change.

Source-isolation captures identified an unbounded rear reflection band in the
grazing-angle reflection of the black keys. Separate lights and nearly constant
ambient illumination produced bright specular glare with a dark body. Darkening
the entire image could not correct that lighting relationship.

The replacement shares five finite-angular light cards between diffuse and
specular integration: a warm key softbox, front bounce, ceiling fill, left return
and a narrow cool rim. Their positions are directions at infinity, not local
rectangular area lights. GGX importance sampling produces seven roughness levels;
cosine-weighted integration produces irradiance. The RGB atlas channels store
key/fill/rim groups so presets can tint the same baked geometry. Materials retain
their physical BRDF and authored note lights. Crystal gold uses sRGB #ffd891
conductor reflectance, full metalness, moderate roughness and no dielectric coat.

The shared cube-edge grid removes face seams; shader lookup interpolates the
GGX levels rather than using ordinary image mipmaps. Probe upload is cached per
instrument runtime. The opaque floor fades to the same background function as the
post pass, preventing a horizon cut. Background edges remain exact zero black.
Studio reflections controls specular strength independently of diffuse light.

Acceptance and verification:

- Constant-radiance checks require specular L and diffuse pi*L; compare baked
  irradiance against independent uniform-sphere quadrature.
- Check source texels, FP16 finiteness, every cube edge and the problematic key
  reflection direction. Hash the rig, integrator and baker; reject stale output.
- Render all sixteen instruments, source-isolated Crystal views, real HDR/SDR
  paths and a moving-camera sequence; inspect actual pixels and raw scRGB.
- Preserve MIDI, sustain, recording and camera during accepted/rejected live
  updates; retain the last working render after failed edits.
- Measure 4K Ultra GPU time separately from presentation. Do not infer a sustained
  frame rate or a physical OLED calibration result from short offscreen timings.

Independent review caught cube-edge discontinuities, a floor/background horizon
and incomplete bake provenance. All three were corrected and re-reviewed. The
remaining model limits are distant illumination, no geometry shadowing or local
falloff, and an artistic crystal reflection weight rather than physical glass
transmission. Numerical checks do not establish subjective beauty on a monitor.
Current results and receipt locations are in [VERIFICATION.md](VERIFICATION.md).

Lighting references:

- [ARRI Lighting Handbook](https://www.arri.com/resource/blob/83996/409091c612f371b0c68b41d9dcb636db/arri-lighting-handbook-english-data.pdf): source size, specular reflection, key/fill/separation and spill control.
- [Filament lighting model](https://google.github.io/filament/main/filament.html): consistent image-based diffuse/specular illumination, GGX prefiltering and measured conductor reflectance.

## Zoom-dependent edge sampling — 2026-12-11

M1-LITE, reversible renderer-only slice. Diagnosis separated two operations:
the 1.5x scene reduction sampled a point bilinearly instead of integrating its
footprint, and tone mapping a resolved HDR average made partial bright coverage
too bright for stable display edges. Preserve scene-linear resolves for glass
transmission and bloom. For presentation, grade each MSAA sample, average in
display-linear FP16, integrate exact positive area weights at the output size,
then encode SDR once. This is a coverage-oriented presentation choice; it is
not equivalent to integrating scene radiance before tone mapping.

Use actual allocated multisample counts and preserve the OpenGL 3.3 feedback
rules even for conditional shader reads. Old preview shaders without the new
resolve contract must reject without replacing the current visuals. No temporal
history, sharpening, exposure, light rig or material changes are part of this
slice. Contraindication: topology, intersecting surfaces or unfiltered source
shading must be diagnosed separately; this resolve cannot repair those causes.

Acceptance: independent pixel-rectangle coverage checks at even/odd sizes and
all quality levels, thin diagonals at several slopes/phases, bright sample masks
in SDR/HDR, color/black/bloom preservation, real Crystal zoom sequences, all
instrument renders, live rollback, HDR/SDR presentation and 4K GPU cost. Inspect
native-pixel crops; temporal difference metrics support only the measured views.

Sources: [Khronos texture filtering](https://wikis.khronos.org/opengl/Sampler_Object),
[Apple sample-aware HDR resolve example](https://developer.apple.com/documentation/metal/improving-edge-rendering-quality-with-multisample-antialiasing-msaa),
and [OpenGL 3.3 framebuffer feedback rules](https://registry.khronos.org/OpenGL/specs/gl/glspec33.core.pdf).
