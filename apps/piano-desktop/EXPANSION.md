# Native instrument collection and studio controls

User request: bring the remaining instruments and authored HDR lighting into the
Windows app, and make the menus beautiful. Use native controls with custom painting;
keep keyboard focus, accessible names and OS file dialogs. No browser runtime.

Method: M1-LITE, separate adversarial reviewer. Only the desktop app/build workflow
changes; reverting this slice loses work, not shared state. Preserve old settings
with additive fields and use isolated profiles for verification.

The visual experience is a dark instrument gallery framing distinct playable
sculptures, with warm/cool studio reflections, colored light spilling from notes,
and luminous materials retaining their color through restrained bloom.

Implementation order and acceptance:

1. Inventory all 14 catalogue entries, including the built-in Page keys. Inspect
   exported mesh/material/shader attributes and update dependencies before changing
   the native scene format. Preserve original geometry, key ranges and camera framing.
2. Embed V8 for the existing bundled instrument behavior; retain native OpenGL
   draw submission and framebuffers. Reuse pinned Three shader templates/chunks,
   apply material hooks before expansion and supply native matrix/light/texture
   uniforms. Preserve original helper logic rather than maintaining divergent
   C# copies. Use one batched frame snapshot, explicit mutable uniform/material
   snapshots and versioned buffer/texture updates. No browser, WebGL context,
   network access, external scripts or host filesystem APIs in the runtime.
   Extend build-time asset export and native scene loading. Preserve textures,
   instance colors, emission, transparency, roughness and clearcoat. Port custom
   shader effects and note-driven animation; a static shell is not a completed
   light instrument. Supply native canvas text updates for changing displays.
   Reject unsupported asset structures. First exercise Abyssal, KeyLab, Concert
   grand and Solstice to prove the shader, texture and frame-hook bridge before
   completing the collection. Independent reviewer confirmed this approach.
3. Add controllable studio reflections, note-light spill, HDR emissions and bloom
   to the floating-point render passes. The existing web output is sRGB; true HDR
   monitor presentation is a separate output path, not a brightness checkbox.
4. Replace the long inspector with Instruments, Scene and MIDI panels, designed
   buttons, sliders, selectors and instrument cards. Maintain shortcut behavior,
   visible keyboard focus, compact-window usability and persisted selections.
5. Run core/settings/asset checks, render every instrument at idle and under MIDI,
   inspect captures and compare frame-time distributions at native resolution.
   Exercise repeated switching, resize, minimize, settings reload and packaged
   startup outside the repository. Require sustained 60 fps on this host; record
   any exceptions rather than reducing scene resolution.

Stop and revise the approach if an exported effect loses its distinctive motion,
the collection leaks GPU resources when switching, input stalls under menus, or
materials wash out to white. Do not claim HDR display output from an FP16 scene
buffer or HDR file metadata alone. Do not publish a GitHub release automatically.

## Integration checks added during implementation

- PBR exports include Three's DFG lookup texture; actual FP16 framebuffer readbacks
  reject non-finite pixels. Transmission reads a mipmapped opaque resolve.
- Texture exports distinguish typed pixel buffers from a canvas `data()` method;
  canvas surfaces use PNG data and pixel array sizes are checked before upload.
- Authored activation, viewport resize, blending factors/equations, per-drawable
  dirty attributes and strike identity are preserved. Regression checks exercise
  an unchanged-size instrument switch and a held/retriggered light-instrument note.
- Camera gesture checks verify that entering Custom from a fitted preset does not
  change the effective eye position. The chosen lens persists with custom views.
- The native switch diagnostic invokes real menu cards twice through the catalogue,
  captures each selection, reads the HDR buffer, and compares native resource counts.
  It is separate from the sustained single-instrument performance measurement.

See VERIFICATION.md for the observed results and remaining release limits.
