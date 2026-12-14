# Native worlds — 0.4.0 build specification

## Charter

Fence-lite: add two original, playable instruments with distinct silhouette, materials and motion to the native gallery. This is an additive scene change with a clean revert; it does not change the renderer, trust boundaries or existing settings schema.

## Inputs

- `Runtime/instruments.mjs`, `Runtime/shaders.mjs`, `Core/InstrumentCatalog.cs`
- `Graphics/CollectionScene.cs`, `Graphics/Camera.cs`, `RenderValidation.cs`
- `tools/test-collection.mjs`, `arsenal/VISUAL-QUALITY-BASELINE.md`

## The question

Can cyberpunk holographs and mysterious, magical game-inspired themes become distinct, expressive instruments in the main native build while preserving resolution, HDR, MIDI response and measured frame delivery?

## Output contract and acceptance (before implementation)

1. **Neon Archive:** a dark machined console, cyan rails, moving translucent projection tablets, a layered holographic aperture. Notes send individual vertical signals; sustained energy expands the projection. Slow rail movement must remain continuous when notes repeat.
2. **Astral Reliquary:** ivory and obsidian colored keys, a suspended faceted heart, brass celestial rings and orbiting crystal fragments. Notes ignite distinct resonances; rings and fragments maintain their motion through repeated attacks. Violet, sea-green and restrained gold define the hierarchy.
3. Both are native gallery entries with all 88 keys, authored hero/close cameras, existing palette, reflection, note-light and ornamental-motion controls. No browser assets, network fetches or third-party game artwork. Motion-off freezes decorative phase without stopping note response; resume must not jump.
4. Use a fixed scene topology, shared geometry, instancing for repetition and uniform animation. Shader marks use pixel-footprint filtering and reduce contrast above Nyquist; no unfiltered scanlines, per-frame texture allocation or additional fullscreen passes.
5. Test finite assets/frames, catalog parity, bounded dense-note energy, note onset/release/restrike, motion freeze/resume and lifecycle in the actual isolated runtime. Inspect native hero/close renders and motion before acceptance.
6. Render each theme at seven physical sizes from 640x360 to 3840x2160 and portrait, in High/Ultra/Reference; check finite HDR values and compare Ultra against 2x Reference. Run 180-frame motion captures, all-instrument switching twice, and sustained 4K Ultra smoke per theme. Minimum acceptance: p95 frame delivery <=16.7 ms on this workstation; report actual GPU timing and internal resolution, never silently reduce quality.
7. Build and test the portable 0.4.0 package, then install side-by-side and update the existing desktop shortcut. Preserve the user's settings and 0.3.0 rollback. GitHub publication is outside this slice.

Contraindications: if custom materials require changing the shared renderer contract, pause scene work and review that change separately. If transparent layers obscure the keyboard or dense chords wash out color, simplify composition before adding effects.

## Research translated into design

[Territory Studio's Horizon Zero Dawn work](https://territorystudio.com/project/horizon-zero-dawn/) explores holographic information embedded in space. Our original projection tablets use that spatial hierarchy, not game assets or symbols. [Epic's emissive-material guidance](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-the-emissive-material-input-in-unreal-engine) distinguishes inexpensive unlit emission from lit materials and separates emissive power from bloom. Here metal/mineral surfaces stay lit while sparse holographic lines emit HDR light; the existing bloom control remains independent. Pixel-footprint filtering follows the existing native string/reflection approach and [GPU Gems filtering principles](https://developer.nvidia.com/gpugems/gpugems/part-iv-image-processing/chapter-24-high-quality-filtering).

## Verification record

December 10, 2026, RX 9070 XT / driver 26.11.2. The original 14 instruments remain available; both new worlds are in the native gallery. Physical surfaces use studio reflection lighting, holograms use additive emission, and musical colors follow the existing palette. The note-light control continues to mean nearby light spill, not all emission. No new fullscreen pass was added. Repeated orbital jewels and moving crystal fragments use instanced draws; Astral Reliquary has 44 drawable meshes including native keys/floor.

The independent contract review and implementation counter-check found and resolved three issues: timestamp-only history dropped same-clock retriggers; switching could replay a released old note as a fresh attack; and a single-edge ramp exaggerated very thin procedural lines. History now preserves strike IDs and timestamps, impulses age on entry, and line coverage integrates both edges over the pixel footprint. The reviewer independently passed all 20 isolated theme checks and reproduced the generated bundle byte-for-byte from its 47 source inputs.

- 36/36 core checks, 72 collection checks, 16 isolated collection runtimes, and 20 targeted theme checks passed. A final independent check reproduced the bundle and verified every source-input and baked scene hash.
- 42 native resolution/quality captures: two worlds, seven sizes, three quality levels; all HDR values finite. Ultra improved both whole-image and edge error against 2x Reference in all 14 pairs. Maximum mean-brightness difference was 0.2831%. These SDR image comparisons diagnose sampling differences; they do not certify subjective beauty or universal absence of aliasing.
- 180 camera/note motion frames per world captured at 1114x762 Ultra. Hero/close, compact, portrait, quiet and all-88-note states were inspected. Fine marks lose coverage rather than becoming artificially bright at small sizes; dense notes retain the instrument silhouette and colored structure.
- The taller worlds have a Hero framing allowance of 1.1, keeping their forms larger in portrait windows. Landscape 16:9 composition is unchanged. Original instruments and Overhead retain 1.65; first orbit, pan and zoom preserve the displayed composition.
- A native switching probe held three voices across four scene selections with sustain and recording active. All eight MIDI events round-tripped; release left zero stuck voices. Motion freeze/resume, short taps, repeated attacks and old-history suppression passed the isolated runtime tests.
- Sustained packaged 4K measurements and final distribution receipts are recorded in [VERIFICATION.md](VERIFICATION.md).

Final package receipts live under `%LOCALAPPDATA%\ArsenalPianoBuild\release-040-*`. Earlier `themes-*` and `package-040-*` directories are intermediate checkpoints. Camera/motion captures are tone-mapped SDR images; HDR output is checked separately through the actual FP16 presentation buffer.
