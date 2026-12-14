# Reconstruction preparation — 2026-12-12

Design preparation only. The existing synthetic lab already has a pinned SDK
2.4.0 FSR wrapper (`piano-render-lab/FsrUpscaler.cs`); this slice does not download
or run it. Its recorded results cover synthetic inputs, not the live piano. No
new image-quality or performance result is claimed. Finish the current DirectX
lifecycle verification before changing the rendering sequence.

The next fidelity milestone is a correct motion/depth/history path on the real
animated piano, first at native resolution. Lowering resolution is a later option.
Keep the existing spatial MSAA path as a comparison and fallback.

## What the current code can and cannot supply

`SceneState` has stable mesh IDs and retained current attributes. Its arrays may
change at each update; the renderer must own copies for previous-frame state.
`SceneCamera` preserves an asymmetric lens while explicitly converting GL and D3D
depth conventions. `GraphicsDevice` bounds frames in flight and owns each upload
slot. None of these currently provides previous-instance transforms, a motion
target, reactive coverage or a reconstruction history.

The simplified Crystal pass also lacks full material/effect parity. Temporal
reconstruction cannot restore omitted lighting, fix incorrect material energy,
or make an undersampled procedural pattern band-limited. Continue the spatial
material tests alongside temporal work.

## Shared contract

Add a renderer-owned temporal frame record, independent of the script VM and MIDI:

| Field | Convention |
| --- | --- |
| Frame identity | Monotonic submitted frame ID; CPU updates alone do not advance GPU history |
| Current/previous camera | Row-vector world/view/projection, with unjittered projections plus separate jitter in render pixels |
| Current/previous instance | Stable mesh ID and instance slot; own both transforms and any vertex-deformation phase |
| Render/output extent | Separate physical pixel sizes; never infer either from logical window/DPI size |
| Motion | Previous UV minus current UV, top-left origin, unjittered; adapter applies SDK-specific units |
| Depth | D3D zero-to-one, finite normal-Z initially; declare flags from the actual projection |
| Exposure | Explicit positive linear exposure/pre-exposure convention shared with the color pass |
| Reset | First frame, new instrument, discontinuous camera cut, GPU rebuild, output/quality mode change or invalid history |

Submission is the commit point. Freeze the exact transforms used to generate the
submitted image; do not replace them when a CPU update is skipped or a frame is
abandoned. Each in-flight slot retains its own upload data. The previous rendered
frame is the reference even if CPU simulation stepped several times between images.

For a vertex transformed with current and previous model/view/projection matrices:
divide clip XY by W, map X to `0.5*x + 0.5` and Y to `0.5 - 0.5*y`, then subtract
current UV from previous UV. A separate pixel-space oracle must verify the signs
and scale; do not copy an SDK example's scale without checking its coordinate
conventions. Static geometry still needs camera motion. Animated key deformation
needs its previous state, not merely the mesh's shared world transform.

AMD's 4.1.2 guide documents current-to-previous motion and jitter handling; masks
are optional for FSR4 and their requirements can be queried for each provider.
The older 3.1 path benefits from reactive coverage. NVIDIA's Streamline guide
specifies resource tagging, exposure and its own motion-vector scaling. Keep those
conversions in separate adapters and query actual requirements instead of assuming
every provider consumes the same masks. Retain the existing pinned FSR dependency;
recheck ABI, license and hardware support when moving it into the live host.
[AMD 4.1.2 input contract](https://gpuopen.com/manuals/fsr_sdk/techniques/super-resolution-ml/),
[AMD 3.1 mask contract](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-upscaler/),
[NVIDIA DLSS integration contract](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS.md).

One concrete integration review item: the current lab wrapper chains its backend
descriptor directly from the create descriptor. AMD documents a version descriptor
chain for SDK 2.1 onward. Confirm the pinned headers and update/verify that chain
before promoting this wrapper; the old synthetic receipt does not prove the live
host's API compatibility. [AMD API versioning](https://gpuopen.com/manuals/fsr_sdk/techniques/super-resolution-ml/#new-apis).

## Rendering sequence

1. Add an opt-in single-sample scene branch with HDR color, sampleable depth and
   `R16G16_FLOAT` motion. Preserve the spatial 4x MSAA branch and its current resolve
   for reference. Do not feed an unresolved multisample texture into an upscaler.
2. Render opaque geometry with identical current jitter for color and depth.
   Compute motion from unjittered current/previous positions. Export motion and
   linearized-depth diagnostic views before introducing accumulation.
3. Classify effects explicitly: opaque/alpha-tested surface, refractive glass,
   alpha-blended particles, additive emission, or output-resolution overlay.
   Author reactive coverage for providers that consume it. Animated rune UVs
   and bright fireflies need rejection of stale history, not zero-motion history.
4. Reconstruct scene-linear color before the display transform; render crisp UI
   afterward. Define bloom's placement consistently and keep HDR grading after
   reconstruction. Preserve the existing scRGB paper-white/peak conversion.
5. Connect the existing FSR wrapper first, then the NVIDIA adapter. Query actual device support and retain
   the spatial fallback. SDK resources, descriptors and history belong to the
   graphics lifetime; MIDI and the musical camera do not.

No frame generation in this slice. It adds presentation/input-latency concerns
without proving the accuracy of our base images. No automatic quality switching
until stable measurements establish a useful budget.

## Acceptance before integration

Prepare deterministic offline cases, then run only when the desktop is available:

- Static scene and camera: zero motion despite jitter; independent expected pixel
  coordinates for a fixed translation, rotation and camera pan.
- One white key and one black key: correct local motion and stationary neighbors;
  sustain/release must not leave colored trails after pixels become disoccluded.
- Skipped submission: previous matrices remain those of the last submitted image.
- Rebuild, resize and camera cut: explicit history reset; no old-camera flash.
- Thin gold edge, string and rune: compare stills AND motion at native pixel size,
  including slow subpixel pans and zoom distances reported by Daniel.
- Animated emission and glass: no persistent ghost after note-off. Compare against
  high-resolution spatial references, not a sharpened screenshot alone.
- Record GPU pass timings, CPU submission time, memory and worst-frame cost under
  matched scenes. Keep capture/readback time outside normal-frame measurements.

Material work continues in parallel conceptually: filtered procedural frequencies,
mip-correct textures, stable normals/roughness and analytic thin-geometry coverage.
LOD must preserve silhouettes and emission over distance. Batch compatible draws
and measure pipeline switches before adding more scheduling machinery. More shader
programs alone do not create more detail or higher throughput.
