# Piano renderer development lab

An isolated Direct3D 12 executable for validating real piano material sampling and
temporal reconstruction before changing Arsenal Piano's renderer. It opens no window or MIDI ports and reads no
piano settings. It does **not** replace the running piano application.

## Shared animation runtime

The lab now consumes `Arsenal.Piano.Core` and `Arsenal.Piano.Scripting`, the same
assemblies as the OpenGL app. The importer retains original mesh IDs and uploads
changed instance transforms and standard key emission into existing GPU buffers.

```powershell
dotnet run --project apps/piano-render-lab/Piano.RenderLab.csproj -c Release -- --piano-animation apps/piano-desktop/Assets --capture-dir captures/piano-animation
```

This renders 121 deterministic frames and saves rest, held, pedal and released
images plus a receipt. It checks the five requested pitches (including C#),
mechanism motion, emission and exact key return. It does not port the other
material families, animated strings, glass transmission, lighting rig, overlays,
HDR presentation or UI. GPU measurements remain diagnostic render/resolve times,
not whole-app performance. See the [migration plan](../piano-desktop/RENDERER-MIGRATION.md).

## Real piano material study

The lab now imports the current `collection/glass-piano.json.gz`: 17 meshes,
574 instances and 105,621 instanced triangles. It uses GPU-resident indexed and
instanced buffers, FP16 color, D32 depth, the existing GGX studio atlas, linear
wood mipmaps and anisotropic sampling. The HLSL material pass carries authored
colors, roughness, metalness and clearcoat; the DFG term is an approximation.

The new shared sampling path evaluates positions, normals, UVs and lighting at
covered MSAA samples. It does not increase material roughness or apply a screen
blur. This is spatial sample-frequency shading, not temporal AA or the projected
NDF algorithm. Strings retain their analytic coverage path.

The paired RX 9070 XT study compared pixel-frequency and sample-frequency lighting
at the same MSAA count, against a 4x-linear-resolution reference. Eight poses,
named gold/key specular masks, exact depth readback, odd dimensions and 4K are
covered. Reference masks and raw HDR captures are retained for independent review.

| Mode | 4K render + resolve median | Result |
| --- | ---: | --- |
| 4x MSAA, sample-frequency shading | 3.10 ms | Lower scene error, but two key-highlight energy checks fail |
| 8x MSAA, sample-frequency shading | 9.30 ms | All defined spatial and highlight gates pass |

These are ten warmed GPU samples per mode with the live piano sharing the GPU,
not application frame-rate estimates. The expensive 8x path is a quality reference,
not a recommendation to make it the production default. At 8x, whole-frame error
falls 46–47% in the keys view and 62–75% in the bevel view; gold-highlight error
falls 90–94% relative to pixel-frequency lighting at the same 8x coverage. Gold
linear RGB energy is within 1.4% of reference, key energy within 3.9%. These finite
spatial tests do not establish ghost-free motion or perfection at every zoom.

Receipts: [8x accepted](verification/piano-materials-8x-rx9070xt.json),
[4x limitation](verification/piano-materials-4x-rx9070xt.json).
[MATERIAL-STUDY.md](MATERIAL-STUDY.md) records the scope, rejected first approach,
acceptance gates and independent review details.

```powershell
dotnet run --project apps/piano-render-lab/Piano.RenderLab.csproj -c Release -- --piano-study apps/piano-desktop/Assets/collection/glass-piano.json.gz --study-samples 8 --capture-dir apps/piano-render-lab/captures/materials-8x
```

The output contains `compare.html`, SDR PNGs, linear RGBA16F readbacks, R8 highlight
masks and `receipt.json`. Eight samples is the study default; `--study-samples 4`
reproduces the faster candidate and currently exits 1 for its two failed gates.
`--study-quick` runs import/render/depth smoke checks and explicitly leaves quality
acceptance unevaluated. Unsupported sample counts fail with a capability message.

**Still provisional:** glass uses reflection-only blending without refraction or
depth writes, and culling is disabled with backface normal flipping. The source
uses front-face rendering and glass depth writes. No musical effects, live camera,
MIDI, display swapchain or FSR are connected to this scene. This is not production
material/rasterization parity, and the preview grading is not the app's HDR look.

## Synthetic reconstruction study

- Real FidelityFX SDK **2.4.0**, selected upscaler provider **4.1.2** on RX 9070 XT.
- RGBA16F scene-linear HDR, R32 depth, RG16F motion, R8 reactive/composition mask.
- Native-resolution AA at 1280×720, 1919×1079 and 3840×2160; 2560×1440 to 4K upscaling.
- A moving HDR card, thin gold diagonals, alternating keys, flashing emission,
  Halton projection jitter, and a discontinuity with history reset.
- Pixel readback at flash-on, flash-off, camera cut and final frame. Finite-value
  scans cover each complete output; color and trail assertions inspect named
  sample locations. These checks do not establish ghost-free motion everywhere.
- GPU timestamp measurements around reconstruction, excluding scene rendering,
  presentation, eight warm-up frames and the discontinuity reset.
- A 256-sample-per-pixel numerical reference for the final frame's static diagonal
  region. This spatial metric does not measure temporal flicker.

The current receipt is [verification/rx9070xt.json](verification/rx9070xt.json).
It records eight cases and 352 reconstruction dispatches. In the final native-4K
moving-pattern case, the static diagonal region's linear-red squared error was
37.5% lower than the raw point-sampled baseline. Reconstruction median GPU time
was 2.08 ms, with a 6.54 ms 95th percentile. The existing piano was running on the
same GPU; this is a development observation, not a promised frame rate. See the
receipt for other resolutions and exact measurement scope.

The upscaler is not an identity transform: bright sample energy varies by roughly
one percent in these cases. The gate permits two percent error in the bright red
patch. Full gamut, gradients, black levels and display calibration need separate
production tests. The PNGs are SDR inspection copies using Reinhard and sRGB;
their brightness is not evidence of actual HDR display output.

**Not implemented here:** a complete piano scene with temporal inputs, a swapchain/presentation path,
production asynchronous scheduling, projected-NDF filtering, DLSS evaluation,
or live application integration. No UI option claims otherwise.

## Reproduce

Requires Windows x64, .NET 10 SDK and a compatible D3D12 GPU/driver. The lab uses
DXGI adapter 0 and reports its name and the selected FSR provider. Other GPUs may
select a different provider; they have not been validated by this receipt.

From the repository root:

```powershell
py apps/piano-render-lab/fetch_sdk.py --output apps/piano-render-lab/sdk
dotnet run --project apps/piano-render-lab/Piano.RenderLab.csproj -c Release -- --fsr-sdk apps/piano-render-lab/sdk --output apps/piano-render-lab/captures/receipt.json --capture-dir apps/piano-render-lab/captures
```

The downloader pins the upstream tag and SHA-256 hashes, preserves existing
mismatched files, and retrieves AMD's license alongside the binaries. SDK DLLs
are ignored by Git. Nothing is installed into the live application. The receipt
contains the loaded SDK hashes and runtime provider version. Exit 0 means the
defined test gates passed; exit 1 reports the failure; missing arguments exit 2.

The command allocator is reused only after a fence completes. CPU waiting is
intentional in this test harness. A production renderer needs several frame
contexts and fence-based retirement without waiting after every dispatch.

## Renderer direction

Recommend a focused D3D12 rendering backend while retaining the current music,
instrument definitions, presets and authoring layer. Changing APIs alone will
not remove aliasing. The new backend must implement the shared image-formation
pipeline below and earn the default through matched scene comparisons.

| Option | Benefit for this project | Migration cost / reason not selected now |
| --- | --- | --- |
| Focused D3D12 backend | Direct FSR/DLSS integration, native Windows HDR, explicit GPU scheduling; keeps the existing app and music systems | We must build and maintain the material, motion, lighting and resource systems |
| Unreal Engine | Mature lighting, temporal reconstruction, HDR and material tooling | Port instruments, custom shader behavior, MIDI connection, UI and live authoring into its engine model; measure its runtime cost on our actual scene |
| Keep OpenGL and add internal TAA | Smallest backend change; preserves existing GLSL | Current vendor SDK integration requires an additional supported API; it does not solve the shader filtering problem by itself |
| Vulkan backend | Current FSR support and cross-platform potential | More platform and shader-porting work; Windows is the present release target |

An OpenGL/D3D12 shared-texture prototype was evaluated outside this project.
Resource import succeeded, but the process repeatedly raised access violation
0xc0000005 in the AMD OpenGL module when executing work on imported textures,
including a test without semaphore handoff. This does **not** establish an AMD
driver bug: the interoperability failure's underlying cause remains unresolved.
It is enough to reject that prototype as the foundation for the live app.
The all-D3D12 tests above avoid that boundary and pass on the same hardware.

## What belongs in shared renderer code

1. **Band-limit shading before reconstruction.** Filter the specular normal
   distribution using the pixel footprint, including base and clearcoat lobes.
   Use properly prefiltered environment radiance, normal-map variance, mipmaps
   and anisotropic texture filtering. Procedural grain and runes need derivative
   filtering; thin strings need coverage-aware rendering. These are common
   material-library responsibilities, not instrument-specific roughness edits.
2. **Generate complete temporal inputs.** Retain previous camera, model,
   instance and deformation state. Key dips, vibrating strings, moving particles
   and animated surfaces need current-to-previous motion. Motion excludes camera
   jitter; depth and color include it. Validate coordinate signs, dynamic sizes,
   disocclusions and high-contrast edges with dedicated views.
3. **Reconstruct once, before display grading.** FSR Native AA is the first target
   on this machine; upscaling is optional. DLAA/DLSS is a parallel provider for
   supported NVIDIA hardware. Keep bloom, HDR tone mapping and native-resolution
   UI after reconstruction. Do not stack another TAA pass on either provider.
4. **Keep HDR coverage correct.** The current renderer grades each MSAA sample
   before averaging to avoid inflated thin highlights. A new single-sample
   temporal path must reproduce its reference coverage and preserve highlight
   energy; simply resolving bright MSAA color first can reintroduce the old bug.
5. **Reset history deliberately.** Resize, scene replacement, camera cut,
   incompatible shader reload and output-mode changes invalidate history.
   Reactive masks distinguish animated light, transparency and emission from
   persistent geometry. Debug views should show history rejection and motion.
6. **Keep latency and performance measurable.** GPU timestamps per pass,
   resource reuse and batched instancing come before frame generation. Frame
   generation would not correct the source reflections and is a separate latency
   tradeoff for a live musical instrument. Do not claim it as an AA solution.

## Migration gates still required

1. Complete the initial Crystal grand material study above. Compare opaque,
   glass, emission and reflection
   passes against deterministic current-renderer captures. Preserve all camera,
   note, scale, finish and rune behavior before switching the default.
2. Add previous-state scene buffers and inspect motion/depth against known key
   presses, camera orbit/zoom and particle motion. Prove immediate note-on/off
   response and reset correctness on resize and instrument changes.
3. Apply common specular filtering and compare the reported underside bevel,
   gold rim, black keys and strings at 1080p, 1440p, 4K and odd dimensions, over
   camera sequences. Measure error against high-sample references and flicker
   between correctly reprojected frames. Retain authored highlights and colors.
4. Connect the working FSR backend to those verified scene buffers. Add a D3D12
   FP16 scRGB swapchain with the existing HDR calibration behavior. Validate
   signed wide-gamut output, black, near-black, SDR white and peak highlights.
5. Integrate DLSS through the public NVIDIA API/Streamline layer, query actual
   feature support and keep FSR or another supported path as fallback. The
   public DLSS SDK checked for this work is **310.9.16**. No DLSS feature has been
   implemented or image-validated in this lab; RX 9070 XT cannot validate NVIDIA
   DLSS output. RTX hardware is required for that release gate.
6. Add asynchronous frame contexts and stress resize, minimize, display changes,
   shader failures and device loss. Keep MIDI ownership independent of renderer
   lifetime before any live-host replacement. Run feature parity checks across
   all instruments and preview shaders before releasing.

For the current GLSL playground, shader translation is a distinct compatibility
project. Preserve the existing playground while testing a GLSL-to-SPIR-V-to-HLSL
toolchain against its actual shader corpus, or author native HLSL equivalents
with matched reference images. Do not promise source compatibility from an API
change alone.

## Published techniques and sources

- [Guerrilla / Kojima: Decima lighting and AA](https://www.guerrilla-games.com/read/decima-engine-advances-in-lighting-and-aa)
  and [SIGGRAPH slides](https://www.guerrilla-games.com/media/News/Files/DecimaSiggraph2017.pdf):
  shared lighting plus temporal reconstruction, history rejection and adaptive
  sharpening. The detailed AA examples concern Horizon; they are not proof of
  the exact renderer in every Death Stranding release.
- [Halo Infinite settings](https://support.halowaypoint.com/hc/en-us/articles/4407649252116-Guide-to-Halo-Infinite-Game-Settings):
  official confirmation of temporal AA. No claim here about unpublished
  Slipspace specular-filter implementation. The transferable lesson is stable
  sampling and coherent shading, not a guessed proprietary algorithm.
- [Tokuyoshi and Kaplanyan, 2021](https://yusuketokuyoshi.com/papers/2021/Tokuyoshi2021SAA.pdf):
  projected-space normal-distribution filtering addresses grazing-angle and
  edge artifacts. This is a source for our proposed common material filter,
  not evidence that Decima or Slipspace uses that exact technique.
- [AMD FSR 4.1.2 integration](https://gpuopen.com/manuals/fsr_sdk/techniques/super-resolution-ml/),
  [SDK 2.4.0](https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/releases/tag/v2.4.0),
  [NVIDIA DLSS 310.9.16](https://github.com/NVIDIA/DLSS/releases/tag/v310.9.16),
  [Streamline](https://github.com/NVIDIA-RTX/Streamline).
- [Unreal temporal upscalers](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-upscalers-in-unreal-engine)
  and [HDR output](https://dev.epicgames.com/documentation/en-us/unreal-engine/high-dynamic-range-display-output-in-unreal-engine)
  establish the relevant alternative-engine capabilities. Migration-cost
  judgments above are project-specific engineering assessments.
