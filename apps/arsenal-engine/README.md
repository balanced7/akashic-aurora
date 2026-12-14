# Arsenal Engine foundation

A reusable runtime grown from working applications. Arsenal Piano is the first
consumer. The engine must not depend on piano settings, MIDI notes, a UI toolkit,
OpenGL, or a particular graphics backend.

## Implemented: animation and camera mathematics

This is a cross-module refactor with a clean revert and no saved-state migration.
The first slice extracts the piano's existing exponential animation response,
quintic transition curve, orbit placement, and perspective bounds fitting into a
plain .NET library using `System.Numerics`. The piano keeps musical shot selection,
note history, key dimensions, input gestures, presets, and serialization.

Acceptance, established before implementation:

- The existing piano core/camera suite passes before and after the extraction.
- An independent consumer can reference only `Arsenal.Engine` and frame arbitrary
  3D points across landscape/portrait aspects, camera angles, and lens shifts.
- Camera framing is checked by independent projection of every supplied point;
  invalid lenses, nonfinite inputs, and degenerate orientation are rejected.
- Animation convergence agrees across 30, 60, and 144 updates per second for a
  constant target. Zero delta holds; a long delta converges without overshoot.
- The Windows piano builds and publishes with the shared assembly. Existing
  launch paths, persisted profiles, hardware MIDI, and the live process stay intact.
- Live Preview notices shared native source changes; CI and release builds include
  the shared library and its checks.

Do not generalize musical policy into this library. Do not change the visual look
or timing while moving the existing math. A mismatch in camera coverage or manual
takeover is a failed extraction, even if the library tests pass.

## Module direction

| Layer | Responsibility | Status |
| --- | --- | --- |
| Foundation | Math, animation curves, camera framing; later time and transforms | Camera and response math extracted |
| Scene | Stable object handles, hierarchy, current/previous transforms, bounds | Planned; extract with the renderer migration |
| Rendering | GPU resources, frame passes, materials, instancing, lighting, HDR, temporal reconstruction | Existing piano OpenGL renderer and isolated D3D12 lab; not yet shared |
| Animation | Transitions, procedural motion, tracks and blending | Exponential response and quintic easing implemented; tracks and skeletal animation later |
| Simulation | Fixed-step updates, collision queries, rigid-body backend | Planned; no physics solver yet |
| Authoring | Inspector, presets, shader editing, diagnostics, safe reload | Existing piano tools; not yet shared |
| Applications | Piano/music rules, or a future game's rules and content | Own their policy; consume the runtime |

Dependencies point from applications to reusable modules. Rendering and physics
consume scene data; the scene does not own a graphics device or a MIDI port.
Platform devices have independent lifetimes so replacing a renderer need not
reopen musical hardware. Musical input remains immediate even when a simulation
uses fixed steps. Rendering keeps previous-frame state for motion vectors.

Reuse proven components where useful. A physics adapter can host an established
solver; we do not need to develop collision detection and constraint solving
before we can animate grass. Avoid empty backend interfaces until a working
consumer establishes the operations they need.

The next rendering milestone remains a compact scene with grass and fireflies,
measured at native output resolution and inspected in motion. An engine abstraction
must pay for itself through a real second use, clearer ownership, or measurable
performance; abstraction count is not progress.

## Using the library

Reference `Arsenal.Engine.csproj` from any .NET 10 application. There are no NuGet,
Windows, MIDI, OpenTK, or graphics-device dependencies. The independent test
executable references this assembly alone; it frames tall, wide, and off-center
objects with no piano types or dimensions.

```csharp
using System.Numerics;
using Arsenal.Engine.Animation;
using Arsenal.Engine.Cameras;

// All corners of the object bounds, in the application's world units.
Vector3[] bounds = [new(-2,-1,-3), new(2,-1,-3), new(-2,1,-3), new(2,1,-3),
                    new(-2,-1,3), new(2,-1,3), new(-2,1,3), new(2,1,3)];
Vector3 target = Vector3.Zero;
float yaw = .5f, elevation = .4f; // radians, Y-up
var lens = new PerspectiveLens(MathF.PI / 4, 16f / 9);
float distance = PerspectiveFraming.RequiredDistance(bounds, target,
    OrbitCamera.DirectionToEye(yaw, elevation), Vector3.UnitY, lens);
Vector3 eye = OrbitCamera.Position(target, yaw, elevation, distance);
float response = Damping.Exponential(0, 1, 1f / 60, .15f);
```

`VerticalOffsetNdc` is additive: positive moves the image up. The current piano's
OpenTK projection uses `M32 = 2 * LensShift`, so its adapter passes an offset of
`-2 * LensShift`. The backend owns the projection matrix, depth convention, and
far clip plane. Fits conservatively round distance outward to retain near-depth
clearance; unrepresentable or degenerate eye positions are rejected. Very large
worlds still require an appropriate origin/rebasing strategy for float matrices.

Animation receives elapsed seconds and a time constant. It does not choose a
clock or clamp stalls; the piano retains its existing 100 ms clamp. This keeps
pause/resume policy in the application. These helpers are not a full animation
timeline, skeletal system, scene graph, renderer, or physics engine.

## Verification

From the repository root:

```powershell
dotnet run --project apps/arsenal-engine/Tests/Arsenal.Engine.Tests.csproj -c Release
dotnet run --project apps/piano-desktop/Tests/Piano.Tests.csproj -c Release
node apps/piano-desktop/tools/test-native-source-hash.mjs
dotnet restore apps/piano-desktop/Arsenal.Piano.csproj --locked-mode
```

The library suite checks 7,200 independently projected corners, time-step
consistency, degenerate/default fits, large-coordinate depth clearance, extreme
animation values, and dependency isolation. The piano suite also compares 2,304
fits against the original equation and retains its dynamic-camera, sustain,
resize, gesture, settings, and MIDI-state regression checks. Release builds run
both suites; Live Preview includes shared sources in its native restart notice.
