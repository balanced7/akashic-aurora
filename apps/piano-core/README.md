# Portable piano core

`Arsenal.Piano.Core` targets `net10.0` with no graphics API, windowing, MIDI driver,
canvas rasterizer or script VM dependency. The Windows app and the D3D12 lab both
reference this assembly. Existing music/settings sources remain under
`piano-desktop/Core` as linked inputs during migration; neither the desktop app nor
its tests compile a second copy.

The shared code owns note/sustain state, MIDI message/file interpretation, presets,
harmony snapshots, visual package validation and CPU scene state. The generic
camera/framing and damping primitives remain in `Arsenal.Engine`. The current
desktop camera controller still adapts OpenTK math at its boundary.

`SceneState` has two distinct kinds of data:

- `Asset` is the original baked geometry, shader text and initial texture payloads.
- `Frame` contains current draw state, changed attributes and incremental texture
  commands. Upload/apply each delta once. Omission means unchanged, not empty.
- `Meshes[id]` retains static definitions plus current attribute arrays. IDs are
  stable identities, not offsets in a filtered renderer draw list.

All data has one thread owner. Consumers must not mutate its arrays. A complete
delta is validated before managed publication. If a producer has already advanced
its internal version counters, rejection requires a producer reset; the V8 adapter
enforces this by faulting until `Load` succeeds. This protocol is an internal asset
boundary, not a sandbox for arbitrary code or a general image decoder validator.

`SceneCamera` uses right-handed Y-up world coordinates and row-vector matrices.
The clip-depth range is explicit. Conversion multiplies a depth remapping matrix
after projection, preserving lens shifts and jitter. The script adapter always
converts to OpenGL's `[-1,1]` range; D3D uses `[0,1]`.

Material shader strings still contain desktop GLSL. Sharing their transport does
not make them HLSL or OpenGL ES shaders. GPU resources, render passes and platform
capabilities belong to each renderer. See the [migration plan](../piano-desktop/RENDERER-MIGRATION.md).
