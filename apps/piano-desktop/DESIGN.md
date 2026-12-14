# Architecture history

The following contract describes the original 0.1 Crystal-only port. The 0.2
collection architecture and acceptance criteria are in [EXPANSION.md](EXPANSION.md).
The active renderer is `CollectionRenderer`; `PianoRenderer` is retained as the
original implementation for comparison.

# Crystal grand for Windows

Scope approved by Daniel: Crystal grand first, native rendering and MIDI. This is a
native graphics/input port and desktop distribution task. Reverting it loses only
this isolated application; the web visualizer and its saved state are unaffected.
Method tier: M1-LITE, independent adversarial review before delivery.

The focal form is the existing cast-acrylic grand: visible action and gold plate,
fine vibrating strings, restrained glass edges, immediate strikes and sustained light.

## Build contract

1. Export the existing Crystal grand geometry at build time, with the original
   88-key spacing, hammer/damper/pedal transforms and 229 screen-space strings.
   Include source hashes in the asset; never fetch code/assets at runtime.
2. Render through native OpenGL in a DPI-aware Windows window. GPU buffers are
   allocated once; repeated parts use instancing. Opaque scene, screen-space string
   ribbons, refractive glass and tone mapping are explicit passes. No Electron,
   browser, WebView, local server, or Python runtime in the released app.
3. Open MIDI devices with WinMM, keeping the callback short. A bounded queue feeds
   a single owner of per-channel notes/pedal state. Device changes, overflow,
   disconnect and shutdown must release notes. Computer keys and demo input pass
   through the same note engine. Optional MIDI output supplies preview/routing.
4. Ship camera presets/orbit/follow, native-pixel resizing, fullscreen, appearance
   controls, saved settings, MIDI file playback, screenshots and diagnostics.
   Save to LocalAppData with atomic replacement; a malformed file must not crash
   startup or silently destroy the previous settings.
5. Produce a self-contained Windows x64 portable zip with licenses, build instructions,
   dependency locks, checksums and a GitHub Actions build. Public release publication
   is a separate, explicit action; a build artifact is not a published release.

## Acceptance and kill conditions

- Tests cover per-channel overlapping notes, sustain/retrigger/all-notes-off,
  queue overflow, timestamp ordering, MIDI tempo parsing, settings round trips and
  corrupt inputs. MIDI counts/geometry exports must fail on source-layout drift.
- Inspect native framebuffer captures of hero, close and performance views, idle
  and dense input. Record actual pixels, GPU/driver, AA, frame mean/p95/worst and
  missed-16.7-ms percentage after warmup. Target 60 fps at native display resolution;
  do not conceal a miss with automatic downscaling. CPU delivery is not scanout.
- Launch the packaged executable from outside the repository, exercise demo,
  resize, camera, screenshots, settings reload, and graceful shutdown. Enumerating
  a keyboard is not proof of physically played MIDI; report that boundary.
- Stop calling this release-ready if the source geometry is missing, the package
  depends on a development server, note state sticks, rendering fails, or measured
  performance misses the target. Never substitute a browser wrapper for this contract.

This first port does not claim parity with the web studio's other instruments,
Live Lab, AI accompaniment, feedback or capture pipeline. Glass shading is a native
implementation and requires visual review; mesh reuse alone cannot prove parity.

## Primary references

- [OpenTK native OpenGL bindings](https://opentk.net/faq.html)
- [Windows MIDI input callbacks](https://learn.microsoft.com/en-us/windows/win32/multimedia/opening-midi-input-devices)
- [Self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/)
- Existing geometry and musical envelopes: `arsenal/web/piano/instruments/glass-piano.js`.
- Visual acceptance: `arsenal/VISUAL-QUALITY-BASELINE.md`.
