# Native keyboard optics — 2026-12-14

The Windows OpenGL app now includes Copper prism, Tidal caustics and Opal vault.
These are native GL draws executed by the existing WinForms renderer; they need
no browser or local server. The separate DirectX 12 migration preview does not
yet implement these optical passes.

## Contract and review

M1-LITE slice, authored by sol and independently reviewed by harmony_review.
The user's correction was that RGB contours must illuminate the fog themselves,
and that the feature must exist in the app. The old browser mist computed a
separate rainbow and had no connection to emissive contour light.

The renderer now evaluates the same fieldPattern/fieldEmission GLSL, uniforms,
rest coordinates, instance transforms, note activity and camera view into a
1024 × 256 FP16 emission map. White top surfaces are drawn first; black upper
surfaces overwrite them, including rounded bevels. Their coverage matches the
visible key shader. The fog samples progressively wider footprints of this map
with increasing height, integrates 48 bounded samples, and fades with distance.
An opaque scene-depth resolve stops each ray at the actual visible surface.
There is no independent colour oscillator in the fog. Zero source glow hides
both the lighting pass and mist; zero mist skips its map while retaining water
caustics needed by the visible keys. Existing presets have no optical passes.

Tidal caustics use a separate 1024 × 256 refracted-footprint pass. Optical depth
changes the ray travel and layered parallax. This is approximate planar light
transport and single scattering, not full scene ray tracing or global illumination.
Transparent piano glass does not contribute to the opaque depth clip.

Targets are lazy and bounded, cleared every active frame, released on resize
and disposal, and regenerated after scene/revision changes. Material texture
units 0–11 are bounded; depth, caustics, emission and transmission own 12–15.
Native-managed samplers bypass numeric JSON uniform uploads. Both passes are
inside the renderer's GPU timer. Settings, validation, V8 options and native
preview workers all carry the mist/depth controls.

## Verification

- Release build: zero warnings/errors. Native core suite: 114/114 pass. Its first
  run hit an unrelated file-sharing race in the MIDI test log reader; rerun passed.
- 190 keyboard/scale/rune checks; dedicated native optics test passes source
  sharing, instance/depression ownership, occlusion order, zero-source gating,
  water with zero emission, pause, old-preset behavior and bundled source hashes.
- 72 collection checks and all 16 isolated V8 instrument executions passed.
- 28 captures at 3840 × 2160, High quality, with zero non-finite scene values.
  Emission/caustic target readbacks are finite. All three exact pixel comparisons
  pass for paused consecutive frames and zero glow versus zero glow plus no mist.
- Inspected overhead, grazing-angle and separated motion frames. The light pools
  follow contour colours and key gaps remain readable. This is a frame-sequence
  inspection, not a long physical MIDI performance evaluation.
- Native live-preview validation: 16 cases, including shader/script failures,
  non-finite output, delayed rollback and instrument replacement; performance,
  camera and recorded-note continuity retained with Copper prism selected.
- Self-contained executable smoke test: 1,839 native frames, finite HDR output,
  HDR/scRGB presentation, resize/restore and settings reload passed with hardware
  MIDI disabled. The separate interactive preview uses its own profile.
- 51 native catalog preview images regenerated and packaged against the same
  runtime hash. The new finishes appear in native Finishes and Keyboard controls.

4K short GPU-only measurements on the Radeon RX 9070 XT: Copper p95 5.78 ms,
Tidal 8.26 ms, Opal 10.03 ms. Only 20–22 timer samples completed per case in
the unpaced diagnostic loop; these exclude CPU, DXGI and sustained presentation.
They are not an end-to-end frame-rate guarantee.

Receipts are under `%LOCALAPPDATA%/ArsenalPianoBuild/`:
`Optics-20261214-final4k/catalog`, `Optics-20261214-catalog/catalog`,
`Optics-20261214-reload/matrix` and `Optics-20261214-package`.
The self-contained executable is in `Contour Optics Preview`.
All diagnostics use isolated profiles and disable hardware MIDI.

The native source lives in the `6101` checkout. The earlier web work remains in
the separate `6a6f` checkout; its live tab has not been reset. Shared optical
math was brought across after reviewing the diff. The new scene-depth/fog host
integration is native-specific and has not been backported into that web host.

Reproduce from this directory:

```powershell
node tools/build-instruments.mjs
node tools/test-key-optics.mjs
node tools/test-keylooks.mjs
node tools/test-collection.mjs
dotnet run --project Tests/Piano.Tests.csproj -c Release
dotnet build Arsenal.Piano.csproj -c Release
& '.\bin\Release\net10.0-windows\win-x64\Arsenal Piano.exe' --render-catalog --catalog-optics --optics-4k --no-midi --data-dir <isolated-directory>
```
