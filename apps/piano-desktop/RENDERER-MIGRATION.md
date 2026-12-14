# Renderer migration

The first migration slice separates simulation from graphics API ownership. The
shipping desktop path remains OpenGL with D3D11 scRGB presentation. The D3D12 lab
now uses the same piano core and script runtime to animate the Crystal grand's
keys and mechanisms. It is not yet an alternate production renderer.

```mermaid
flowchart TB
    Input[Platform MIDI and input] --> Core[Piano.Core: notes, presets, scene state]
    Math[Arsenal.Engine: camera math and animation] --> Core
    Core --> Script[Piano.Scripting: current V8 adapter]
    Script --> Scene[CPU scene deltas]
    Scene --> GL[Existing OpenGL renderer]
    Scene --> DX[D3D12 renderer under development]
    Scene -. future .-> Mobile[Android GLES or Vulkan renderer]
```

## Boundaries

Keep music state, scene identity, transforms and material intent independent of
GPU handles. Keep shader pipelines, descriptor heaps, resource transitions,
upload scheduling and presentation inside each graphics backend. Do not insert
an interface for every OpenGL call. Introduce a production renderer interface when
both hosts consume its lifecycle: load, resize, submit frame, present and dispose.

The current collection schema is a practical migration bridge. Its shader payloads
are explicitly desktop GLSL and many uniforms are instrument-specific. Next,
define the shared material families from working implementations: physical opaque,
glass, emissive, analytic ribbons and procedural key finishes. Each family needs
matching HLSL and GL implementations plus capability requirements. Do not pretend
arbitrary playground GLSL runs unchanged on D3D12.

Platform MIDI remains outside renderer lifetime. A renderer reload or device loss
must not close/reopen the hardware port, reset the music clock or end a recording.
The existing WinForms shell, native MIDI driver, V8 adapter and canvas text
rasterization are separate platform work for Android.

## Completed first slice

- One portable core assembly is consumed by the desktop app, tests and D3D lab.
- V8 scene generation no longer owns GL programs, buffers or textures.
- Stable mesh IDs, delta ownership, instance capacity and projection conventions
  are explicit; invalid buffer/texture payloads reject before publication.
- D3D reads the shared typed asset instead of independently parsing its JSON. It
  updates existing GPU buffers for world/instance transforms and key emission.
- Native-source hashing, release provenance and CI include the new projects.

The lab still fences and reads back every frame for diagnostics. Its upload
buffers are persistent and only changed mesh data is transferred, but this is not
the production frame scheduler. Its GPU timings exclude script execution, upload,
readback, UI and presentation. They are not an app FPS or API speed comparison.

## Remaining sequence

1. Build the production D3D12 device/swapchain path: FP16 scRGB, frames in flight,
   per-frame upload storage, bounded descriptors, resize/device-loss recovery and
   window/display transitions. Preserve platform MIDI ownership throughout.
2. Integrate Crystal in the existing app shell using the shared runtime and camera
   state. Port the full lighting, glass transmission, note effects, bloom and HDR
   grading; compare matched images and presentation against OpenGL.
3. Add current/previous transforms, view/projection history, depth and reactive
   coverage. Only then connect reconstruction to the real animated scene and
   validate disocclusion, jitter and transparent effects before enabling FSR/DLSS.
4. Port all material/effect families and actual animated previews. Test every
   instrument, key finish, rune/scale overlay and shader-playground compatibility.
5. Profile matched workloads, add batching/culling and LOD where measurements
   justify them, then switch the default backend after parity and recovery gates.

## Android direction

Keep OpenGL while the DirectX port develops. Android provides **OpenGL ES**, which
still requires shader, extension and platform adaptation; desktop GL retention is
useful but does not produce an Android build automatically. Vulkan is Android's
primary modern low-level API. Design capability profiles so a future GLES fallback
and Vulkan renderer can consume the same core without limiting desktop fidelity.

Mobile needs an Android shell, touch/MIDI integration, a supported script runtime,
text rendering, lifecycle handling and a measured bandwidth/thermal budget. No
Android build or device validation has been performed in this slice.

References: [Android OpenGL ES](https://developer.android.com/develop/ui/views/graphics/opengl/about-opengl),
[Android Vulkan guidance](https://developer.android.com/games/develop/vulkan/overview).

## Verification

Run from repository root:

```powershell
dotnet run --project apps/piano-desktop/Tests/Piano.Tests.csproj -c Release
dotnet run --project apps/arsenal-engine/Tests/Arsenal.Engine.Tests.csproj -c Release
dotnet run --project apps/piano-scripting/Tests/Piano.Scripting.Tests.csproj -c Release -- apps/piano-desktop/Assets
node apps/piano-desktop/tools/test-native-source-hash.mjs
dotnet run --project apps/piano-render-lab/Piano.RenderLab.csproj -c Release -- --piano-animation apps/piano-desktop/Assets --capture-dir <new-directory>
```

The animation study checks the requested MIDI pitches independently, including a
black key, plus mechanism motion, key emission, pedal release and rendered return
to rest. It opens no MIDI device. Retain the material-study spatial quality gates;
animation correctness alone does not establish sampling or lighting parity.

The [2026-12-12 receipt](verification/renderer-boundary-20261212.json) records the
76 piano, 14 engine and 19 scripting checks, 21 byte-identical OpenGL captures,
74 unchanged raw D3D HDR captures, 121 animation frames and 16 direct visual-reload
checks. The full watcher/UI drill remains incomplete: its diagnostic window became
minimized after its planned restore, pausing rendering and update polling. A
standalone small-window smoke reproduced that state. Do not report that drill as
passing or infer an extraction regression from the timeout alone.
