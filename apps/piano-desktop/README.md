# Arsenal Piano for Windows

A native Windows edition of the Arsenal piano instrument collection. It draws directly with
OpenGL, reads Windows MIDI devices, and runs without a browser, local server,
Python, Node.js or a separately installed .NET runtime.

The application now consumes the reusable [Arsenal Engine foundation](../arsenal-engine/README.md)
for camera placement/framing and animation response. Musical camera decisions,
MIDI device ownership remains in this application. Notes, presets and CPU scene
state now live in the [portable piano core](../piano-core/README.md), with the
instrument scripts in a [separate V8 adapter](../piano-scripting/README.md). The shared
library is platform-neutral and currently contains math primitives, not a new
renderer or physics solver. Its tests run alongside the piano tests during packaging.

The [DirectX migration](RENDERER-MIGRATION.md) has started: an isolated D3D12 lab
consumes the same animated scene data. The normal app continues using OpenGL
while the DirectX lighting, effects, presentation and UI path reach parity.

This is **0.5.0, a preview release**. The native gallery includes Page keys, KeyLab
88 mk3, Concert grand, Upright, Suitcase EP, Vintage synth, Crystal grand, Aether,
Solstice, Nocturne, Aurora Harp, Orrery of Light, Ornithopter, Abyssal, Neon Archive
and Astral Reliquary. Their
authored geometry, note response and effects run through a native OpenGL renderer.
A bundled V8 engine executes the original animation logic; there is no browser,
WebView, JavaScript installation or runtime asset download.

The gallery's **Worlds** section adds two original instruments: **Neon Archive**
projects cyan and rose holograms above moving optical rails; **Astral Reliquary**
suspends a faceted crystal inside brass celestial rings. Each responds to all 88
notes and sustain. Ornamental motion freezes their decorative movement without
stopping musical response, and resumes from the same phase. Note colors affect
the musical filaments and keys; studio reflections affect their physical materials;
Light from notes controls nearby spill. Exposure and bloom affect the full scene.
See [THEMES.md](THEMES.md) for design references and verification.

**Finishes** restores the fourteen authored keyboard looks, including Jade River,
Amethyst Plasma, Patina Currents, Kintsugi Afterglow and Living Calligraphy.
These are keyboard treatments; selecting them preserves your instrument, camera,
room lighting, MIDI and HDR calibration. **Keyboard** adjusts their coverage,
glow and speed, and restores Crystal grand's under-key glow and four rune alphabets.
Held and sustained notes retain visual priority over the decorative finish.

**Keyboard > Scale light** offers thirteen overlay styles on the key tops and
fronts. Auto waits for a fresh, likely phrase mode, then retains that guide during
confidence dips; a dashed guide marks uncertainty. A new likely scale must settle
for 600 ms before replacing it. A new phrase, reset or stale analysis clears it.
Manual mode selects any of the twelve scale families and twelve tonics. The
guide shows the full scale; played keys retain their performance colors and a
small membership marker. A diamond identifies the tonic on white and black keys.
Settings persist across app restarts.

Instrument, finish, scale and rune previews now render the actual native scenes
and shaders, with their own synthetic notes and camera. Hover adds a subtle lift,
accent border and smoother motion. One background renderer keeps at most three
visible cards live; hover takes priority. The LIVE badge identifies an animating
card. Other cards retain their last frame or packaged still. Hidden pages and
minimized windows stop preview work. Previews never open MIDI ports.
These are the built-in browser recipes; importing browser-local custom saved
looks is not yet implemented.

**Scene > Sky beneath the strings** restores the Crystal grand's three original
cosmic beds and four flowing body shaders. **Midnight reprise** pairs Midnight
Starfield with Dragon veins; **Starlit observatory** adds a richer sky with layered
clouds, dark dust, finer stars and camera parallax. These two buttons preserve your
keyboard finish and camera. Adjust stars, clouds, depth, drift and body light
independently, or return to Spruce and Clear glass. Choices save with your profile.
These effects run in the native OpenGL app; the experimental Direct3D study keeps
the original wood and clear body. See [STARRY-BED.md](STARRY-BED.md) for provenance
and native validation receipts.

**Scene > Open Shader Studio** opens the native VFX playground. It includes the
house Bench library (31 chunks: 27 techniques and four shared helpers), ordered
modifier chains, the saved Aurora Plasma composition and Blend Demo graph.
Edit GLSL, compile explicitly, adjust twelve live controls, pause/restart time,
save a PNG, or save/load a sketch or fragment shader. Invalid shader compilation
retains the last working shader. Drafts preserve uncompiled edits separately from
the running source and reopen without executing those edits. The preview is SDR,
matching the original Bench; the performance window retains its HDR pipeline.

This is the Bench port, not full Shader Lab parity: graphs can be composed from
JSON, but there is not yet a visual node-wiring editor, multipass buffers, texture,
audio or video inputs, or the external shader corpus. Local GLSL executes on the
GPU; a slow frame is held after it returns, not forcibly interrupted. Library
source hashes are embedded in `Assets/vfx-catalog.json`; redistribution rights for
legacy chunk bodies need an explicit audit before a public package includes them.

To regenerate the preview art after changing materials, build the native host,
run `"Arsenal Piano.exe" --render-catalog --data-dir <isolated-test-directory>`,
then `node tools/package-previews.mjs <isolated-test-directory>/catalog` and rebuild.
The packager checks the runtime fingerprint and successful finite native captures.
`--catalog-benchmark` adds 4K GPU timing; `--catalog-motion` exports a motion sequence.
All render diagnostics bypass hardware MIDI. For an interactive visual-only
window while a DAW is in use, pass `--no-midi --demo` with a separate `--data-dir`.
This avoids port access during visual work; it does not fix the outstanding
FL Studio MIDI error on a normal hardware-connected relaunch.

The **Harmony** panel explains what you play: compact chord symbols, full quality
names, spelled notes, chord degrees, missing tones and alternative readings.
It understands major/minor, sixths and sevenths, diminished and half-diminished,
augmented and suspended chords, extensions, alterations and inversions. “Clear,”
“Likely” and “Ambiguous” describe the reader's judgment; they are not probabilities.

Phrase analysis listens for the seven diatonic modes, major/minor pentatonic,
minor blues, harmonic minor and melodic minor. A fading trail shows the last eight
seconds. It weighs duration, repetition and resting tones, and requires characteristic
notes before settling on a mode. The same notes can imply several tonal centers:
use **Phrase tonic** to resolve one, including a phrase you have already played.
**Spelling key** supplies chord context independently of the phrase's tonic.

**Harmony > Nashville numbers** enables numbers alongside chord names in the
header and Crystal grand's glass etching. Choose the **Song key** explicitly:
G7/B in C major is **5⁷/7**, while in G major it is **1⁷/3**. The slash gives the
bass degree, not a different chord root. Minor keys offer tonic-based numbering
(Am in A minor = 1m) or relative-major numbering (6m). The song key does not alter
chord detection or assume that a possible phrase mode is the key of the song.

**Notes** follows the sounding harmony after a brief attack group; additions receive
about 300 ms to distinguish a held color from a passing melody note. **Pedal** retains
a chord when fresh notes overlap released, sustained notes, until the pedal owning
that carryover is lifted. Independent MIDI channels keep independent pedal state.
These analysis delays never delay MIDI output or key animation. A dedicated worker
publishes immutable results; rendering never waits for chord or mode analysis.
Staccato chords remain briefly visible as **Recent** after their keys are released.
Automatic mode detection is a phrasing aid, not a claim of compositional intent.

The **Camera** menu offers **Performance**, which pans and zooms to frame your
phrase, and **Dynamic**, which moves through keyline, shoulder, elevated and dolly
shots. Dynamic selects a new angle after nine seconds of playing and blends over
three seconds. The register influences shoulder choice; the width of your phrase
controls distance, including ordinary octave-to-two-hand changes. Tracking
includes every held or sustained pitch and the last 2.5 seconds of short taps.
Wide chords widen the shot; silence holds the last composition. Portrait windows
adapt the distance to keep the active keys in view. Hero, Action and Overhead
are static compositions. Drag to orbit, right-drag to pan or scroll to zoom:
manual movement takes over as Custom without a framing jump. Turn **Follow the
keys** back on to resume your last tracking mode, including Dynamic.
Camera mode and a Custom view's lens shift survive restart. Ornamental motion
controls the instrument's decorations independently of the camera.

The **Scene** panel controls studio reflections, note-light spill, exposure, bloom,
palette, camera, ornamental motion and Solstice's four canopy forms. These use
floating-point lighting and **true Windows HDR output** when Windows HDR is enabled
on the target display. The GPU shares an FP16 image directly with a Direct3D11
flip-model scRGB swapchain; no per-frame CPU copy is used. HDR highlights retain
values above SDR white. The app detects the display's reported peak brightness,
provides paper-white/peak controls and follows display changes. **Auto HDR** uses
SDR on an SDR display. **SDR** explicitly selects tone-mapped output; HDR-capable
presentation falls back to ordinary OpenGL when GPU sharing is unavailable or lost.
Your monitor's HDR setting is not changed. F12 saves a tone-mapped SDR PNG.
If Windows reports an incorrect peak, disable **Use reported display peak** and
calibrate the peak ceiling to your monitor's active HDR preset. The manual setting
is an override, not a measurement of the panel. Paper white cannot exceed the
effective peak. SDR mode follows Windows' SDR content brightness setting.
**Preserve highlight headroom** treats paper white as a ceiling and limits it to
75% of the peak, with an 80-nit floor. A reported 240-nit peak therefore
uses 180-nit paper white with the default 203-nit ceiling; 400 nits uses 203.
This leaves brighter ordinary surfaces on low-peak OLED modes, at the cost of
less separation from the brightest highlights. The Scene panel shows the effective
values and whether the peak came from the display. This is an artistic exposure
policy, not monitor calibration; disabling it restores the manual paper white.

**OLED stage** uses a finite dark floor pool, a warm softbox, neutral fill, a cool
edge light and brighter musical emissions. A faint blue background halo separates
the glass silhouette and fades to zero black at the edges. The
note palettes are cached OKLCH colors with balanced pitch brightness, converted
to linear RGB before lighting. **Color richness** expands the finished image
toward Display P3; zero retains the original working gamut. Negative scRGB
components carry the extra gamut through the FP16 Windows output. SDR captures
compress that gamut toward equal-luminance gray instead of clipping channels.
This creative treatment does not guarantee a particular display's calibrated
gamut or peak luminance. Leave the monitor in the HDR preset you calibrated.
The native studio uses five bounded light cards in an environment probe. Diffuse
illumination and roughness-filtered reflections come from the same sources;
Crystal's gold uses a measured gold reflectance color. The probe is precomputed,
so no runtime light-sampling loop is needed. It approximates distant studio
sources, without local source falloff or geometry shadows. Exact visual parity
with the web renderer is not claimed.

Live Lab, AI accompaniment and video recording remain outside this
preview. Use OBS Window/Game Capture for video. Instrument switching compiles the
selected instrument's shaders and can briefly pause drawing; MIDI input is queued.

## Run

Extract the entire `Arsenal-Piano-0.5.0-win-x64.zip`, open `Arsenal Piano`, and run
`Arsenal Piano.exe`. Windows 10/11 x64 and a GPU driver supporting OpenGL 3.3 are
required. The unsigned preview may trigger Windows SmartScreen; there is no code
signing certificate in this repository. No administrator access is requested.

The default **Ultra** quality renders at 1.5 times the window's physical dimensions,
then resolves to the exact output pixels. **High** uses native dimensions;
**Reference** uses 2 times each dimension. High uses up to 4× MSAA; Ultra and
Reference use up to 8× where FP16 color and depth both support it. All use full sample shading
where supported, filtered procedural reflections, authored mipmaps/anisotropy and
prefiltered bloom. Pixel-sized strings and particles keep their apparent size when
quality changes. Resolution is never silently reduced below the window size.
Ultra and Reference use more GPU memory; High is appropriate for smaller GPUs.

Open the **MIDI** panel and choose your **MIDI input**. A connected KeyLab MIDI port is selected on first launch
when available. **MIDI output / sound** is optional: select the Windows GS synth or
an external MIDI destination to hear notes, or leave it off when your DAW/instrument
already provides sound. The app does not synthesize sampled piano audio itself.
The latest source adds **Connect / Disconnect input** and **Release device**.
Disconnect pauses listening while retaining the port; Connect resumes it without
reopening the driver. Release closes the port, including for an exclusive driver
needed by another app. Input changes clear local performance voices; play fresh
notes after reconnecting. A device-list refresh preserves surviving connections.
Missing or ambiguous devices require explicit reconnect, and failed opens are not
retried by the timer. **Connect / reconnect output** retries an optional output.

These MIDI changes compile and pass the automated fake-driver tests. **Actual
FL Studio coexistence is still being tested.** See the [lifecycle plan and acceptance cases](MIDI-LIFECYCLE-PLAN.md).
They do not keep hardware handles alive across a full executable relaunch. Leave
output at None when FL Studio receives the keyboard directly; even targeted
note-offs can affect another producer using the same destination/channel/key.

- **Play demo** previews live keys, hammers, dampers, vibrating strings and sustain.
- **Open MIDI file** plays format 0/1 PPQ files; drag and drop also works. F6 pauses
  and resumes with held notes, pedal and channel state restored. F5 toggles the demo.
- **Record MIDI** captures channel messages and opens a Save dialog when stopped.
  A recovery copy is written first, so cancellation or an unwritable destination
  does not discard the take. Closing during recording also saves a recovery copy.
- Camera presets: Hero, Performance, Action and Overhead. Drag to orbit, right-drag
  to pan, scroll to zoom. Follow the keys gently follows the played range.
- F11 toggles fullscreen; F1 hides the control panel; F12 saves the rendered image;
  Escape releases notes and stops playback/demo.
- Computer piano: Z S X D C V G B H N J M and the punctuation keys to their right.
  Space sustains; Up/Down change octave. Click the piano view to enable these keys.

Settings, recovery MIDI, captures and crash logs live in
`%LOCALAPPDATA%\Arsenal Piano`. Normal close saves settings. A malformed settings
file is preserved until **Save settings** is explicitly selected. Browser settings
are not imported or altered. MIDI keeps running when minimized; GPU rendering stops.

## Build from this repository

Install the .NET 10.0.405 SDK (later 10.0.4xx patches accepted) and Node.js 22+.
From `apps/piano-desktop`, run:

```powershell
./build.ps1
```

This installs locked build dependencies, exports the complete collection and bundles its authored behavior,
runs core tests, publishes the self-contained Windows application, and creates a zip
and SHA-256 checksum in `artifacts`. `-Dotnet <path-to-dotnet.exe>` selects a private SDK.
`-Version 0.3.1` changes the package and executable version. Do not use `-SkipTests`
for release validation. Native DLLs extract to the normal .NET bundle cache on first
launch; startup can therefore take longer on the first run.

Development:

```powershell
npm ci
npm run assets
dotnet run --project Arsenal.Piano.csproj
dotnet run --project Tests/Piano.Tests.csproj -c Release
```

The asset builder imports the original instrument catalogue, geometry and helpers.
The pure theory block is extracted from the marked source fence in `piano.js` and
uses the same chord reader as the web app. Generated assets contain native GLSL,
textures and geometry; a bundled script supplies animated transforms, attributes,
material values and labels. Source-input hashes, asset hashes and the script hash
are recorded in `asset-provenance.json` inside the release package.

Studio source geometry and power live in `Runtime/studio-rig.mjs`. After changing
that rig or its integration code, run `node tools/bake-studio.mjs`, then
`node tools/test-studio.mjs` and `npm run assets`. The builder rejects a stale bake.
The generated FP16 atlas contains seven GGX reflection levels and diffuse
irradiance. Ordinary image mipmaps are not a substitute for these integrals.

## Verify a build

```powershell
& '.\Arsenal Piano.exe' --smoke --instrument solstice --debug-hdr --fullscreen --seconds 130 --data-dir .\test-profile --smoke-dir .\verification
```

The diagnostic run uses demo input, visits three cameras, resizes, minimizes and
restores, saves frame/control captures and settings, writes `verification.json`, and exits.
`--instrument <catalogue-id>` selects a test instrument. `--debug-hdr` also reads
back the floating-point buffer and reports non-finite values. Native menu captures
combine the actual Windows control painting with the GL framebuffer.
Add `--cycle --seconds 84` to click through every instrument twice, save a frame
from every selection, check the HDR buffer, and record native mesh/program/texture
counts for comparison. These capture/readback runs are functional checks; use a
separate single-instrument run for performance measurements.
`--render-matrix --theme-probe` tests held notes, sustain and MIDI recording across
theme switches, then captures quiet and all-88-note states in an isolated profile.
Use at least 14 seconds to exercise all basic stages. Always use a separate
`--data-dir` so a diagnostic run does not change your performance settings.
Render diagnostics disable hardware MIDI, including saved inputs and outputs.
Receipts include input-driver call counts as well as received packet/note-on counts.
`--list-midi --output devices.json` enumerates ports without opening them.
`--test-harmony` runs the actual bundled V8 worker's overload, configuration,
staccato, Nashville, panic, idle, failure and shutdown checks without opening a window.
`node tools/test-scale-guide.mjs` checks Auto guide continuity and reset boundaries.
`--no-midi --render-matrix --scale-check --data-dir <isolated-directory>` compares
rendered pixels at every black-key tonic, both held and at rest, on Original and
Jade River. `--no-midi --render-matrix --aliasing-check --data-dir <isolated-directory>`
checks actual GPU coverage through SDR and HDR grading at every quality level.
`--smoke --harmony-demo` plays a deterministic chord/run sequence and captures the
Harmony panel. `--render-matrix --harmony-switch-probe` verifies all sixteen native
instruments preserve held/pedal notes, harmony and MIDI recording while switching.

Frame intervals measure CPU render-loop delivery including presentation. Separate
delayed GPU timestamp queries measure OpenGL rendering; neither measures physical
scanout. Report the actual output and internal scene dimensions,
GPU/driver and p95/worst intervals with any performance claim. Native scene resolution
is never reduced automatically; only the bloom blur uses quarter-resolution targets.
See [VERIFICATION.md](VERIFICATION.md) for observed results and validation limits.

Additional diagnostic switches: `--quality High|Ultra|Reference`, `--sdr`,
`--legacy-output`, `--probe-hdr`, `--probe-resize`, `--resize-churn`,
`--simulate-present-loss --failure-stage Bind|Present|Resize`, `--screen <index>` and
`--list-displays`. `--render-matrix --smoke` creates deterministic offscreen images
at seven physical resolutions in all three quality modes. Add `--motion` to create
a 180-frame camera/note motion sequence. These diagnostics use the app's real GPU
renderer; they do not change Windows display settings.
`--render-matrix --lighting-check --source-isolation` separates direct lights,
environment lighting, diffuse, specular, key, fill and rim contributions at four
camera views. Add `--lighting-view Custom --lighting-pass all --capture-size
3840x2160 --notes` for one held-note capture at the saved camera and 4K output.
Each capture includes an SDR PNG, a peak-normalized HDR reference PNG, and raw
linear scRGB floats. The reference PNG cannot reproduce HDR peak brightness or
wide gamut on its own; inspect the raw data or the actual HDR presenter as well.

## Live visual development

Run `./start-live.ps1 -Dotnet <path-to-dotnet.exe>` from PowerShell. This builds a
separate native host, opens a visible preview, and starts a hidden local asset
builder. The first preview uses a separate settings profile with MIDI input/output
disabled and the demo running. Stop the demo with F5 and select your keyboard in
the MIDI tab when ready. The released app and its settings are untouched.

Saving visual source edits (instrument modules, animation, materials, lighting,
palettes, `Runtime/shaders.mjs`, or the final shaders) builds a frozen source snapshot
and publishes one complete revision. The open preview loads it automatically.
Scene > Live Preview shows the revision, reload time and errors; pause holds the
current visuals, and F9 retries the latest revision even while paused. Broken builds
and rejected shaders retain the previous version. A later script failure rolls back
to the previous accepted scene. MIDI, sustain, chord analysis, recording, camera and
the HDR presenter remain alive. GPU compilation/upload can briefly pause drawing
and MIDI passthrough; input packets are queued. Visual animation history may restart.

Native C# changes, including menu structure, MIDI and chord-worker code, require
closing and restarting the preview. The builder reports that distinction. It watches
local files only, opens no network listener, and exits when its preview exits.
The launcher will not overwrite a running executable. Installed release builds keep
using embedded assets unless explicitly launched with `--live-preview <directory>`.

`start-live.ps1` also publishes `current-host.json` after a successful native build.
Use `start-current.ps1 -NoDemo` for a fast desktop launch of that latest host,
without compiling again. It uses the same preview profile and restarts the local
asset builder when Node and the source tree are available. Desktop shortcuts should
target this launcher instead of a versioned executable, which would reopen stale
code after an update. The old host folders remain available for rollback.

Keep `launch-paths.ps1` beside both launch scripts. Builds resolve physical Windows
paths before publishing: a packaged editor can redirect AppData into its private
cache, which Explorer cannot see through the original path. A desktop shortcut
must pass `-PreviewRoot` with that resolved directory and `-DataRoot` with the
existing profile directory. Copy both `start-current.ps1` and `launch-paths.ps1`
when updating an installed launcher. Failures now show an error dialog and leave
`launch-error.log` beside the launcher. For launch diagnostics while a DAW is open,
use `-NoMidi` with a separate `-DataRoot`; it never opens hardware MIDI ports.

`node tools/live-preview.mjs --root <directory> --once` builds one revision without
launching an app. `--render-matrix --live-preview-check --live-preview <directory>`
runs valid/invalid reloads, a stuck-script watchdog, delayed rollback and performance
state checks. Use a separate `--data-dir` containing settings with empty `Input` and
`Output` for diagnostics. `live-preview-status.json` in that profile records the
running process and the accepted/rejected revision for local development tools.
The builder retains its latest eight generated revisions; loaded and rollback scenes
keep their own immutable assets. `node tools/test-live-preview.mjs --exe <test-host.exe>
--root <new-directory>` exercises the automatic-save path on an isolated source copy,
including broken edits, editor renames, competing builders and orderly shutdown.

## Persistent MIDI restart test

`--midi-broker` opts into an input-only MIDI helper shared by this Windows logon.
The helper owns the keyboard connection; the piano window subscribes to its
events. Closing or restarting the window leaves that connection open. MIDI output
is None in this mode; FL Studio handles sound. This is a test mode, not yet a
verified solution to every controller/FL Studio driver conflict.

The MIDI page shows the helper PID. Connect input explicitly opens a keyboard
when no input is retained. A saved unpaused selection on a later window launch
can resume only the helper's existing healthy input. Disconnect input pauses
delivery without closing the device. Release device physically closes it;
Release and stop MIDI helper closes it and ends the helper. Failed release keeps
the owner alive so the operation can be inspected and retried.

If the helper is lost or busy, the app clears local notes and reports the error.
Retry MIDI helper connection is available even when the device list is empty.
Retry attaches/enumerates only; selecting Connect performs any required physical
open. There is no automatic fallback to direct WinMM and no replay of failed or
timed-out commands. While a driver operation is blocked, its outcome may remain
unknown; never kill a retained owner to force an upgrade. One visualizer can
subscribe at a time. Unplugging, logout, helper failure and explicit release
still cross the hardware lifetime boundary.

The headless `--midi-host` route initializes no graphics, V8 or Forms. The helper
uses bounded local named pipes restricted to the same Windows account, elevation
and logon; this does not authenticate a same-user program's binary. Launch fails
if Windows jobs prevent independent lifetime. A compatible retained helper is
reused across build/profile directories. `--midi-host-stop` requests an explicit
release and shutdown; it does not launch a missing helper. Control-only lifecycle
logs live under `%LOCALAPPDATA%\Arsenal Piano\MidiHost`; no note data is logged.
Graphics diagnostics and `--no-midi` never attach to the helper or enumerate hardware.

See [MIDI-RESTART-PLAN.md](MIDI-RESTART-PLAN.md) for evidence and test limits.

## GitHub release

The `Windows Piano` workflow builds a portable artifact on pull requests and changes
to the app or its source geometry. A manual workflow run can also create a **draft**
GitHub release when explicitly requested with a version. Review the packaged executable,
screenshots, MIDI behavior and notices before publishing the draft. No auto-updater,
telemetry, login, listening port or network service is included in the app.
