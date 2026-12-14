# Windows HDR collection preview verification

## Scale continuity, Nashville controls and sample coverage — 2026-12-12

The regression reproduced a Likely-to-Possible confidence dip blanking the scale
mask (3418 became zero). Auto now holds its established guide during a continuing
ambiguous phrase, with dashed treatment, and settles a new likely candidate for
600 ms. Listening/reset, disabled guidance and worker data older than 500 ms clear
the guide. A small played-key marker survives the normal performance-color takeover.

Fresh checks: 70/70 core checks; 187 keyboard checks; scale-guide regression;
403 harmony checks in source and isolated bundle; 2,872 shared Nashville checks;
10 real native V8 worker checks including a held inversion re-numbered after a
song-key change. Twenty GPU captures verify visible markers for all five black-key
tonics, held and released, in Original and Jade River (at least 45 changed pixels
in every local comparison). All are finite with no GL errors. The native Harmony
panel was operated in a MIDI-disabled window: its toggle, explicit song key,
minor convention, header and glass-etch reading were visibly verified.

Ultra and Reference now request 8x MSAA when the exact FP16 color and depth
formats support it. High retains up to 4x. All 216 GPU coverage cases passed,
including SDR/HDR bright edges and odd-sized output reduction. Seven matching
1281x721 zoom captures show a more even lower case edge. In the selected center
capture, adjacent-column variation along that edge fell from 10.61 to 8.10 while
integrated strip brightness changed by less than 0.1%. This is a local static
comparison, not a universal aliasing score or a claim of shimmer-free motion.
The current low camera angle was also captured at its actual 3514x2008 size:
the same local strip comparison fell from 17.09 to 12.02 with 8x. Faint subpixel
dots remain, so this improves rather than completely removes the artifact.
Experimental refracted-texture and decorative Fresnel filters did not materially
improve this edge and were removed. No fullscreen blur or temporal history was introduced.

On the RX 9070 XT, Ultra at 1281x721 measured GPU p95 4.13 ms before and 5.50 ms
with 8x (120 samples each). A 2560x1440 Ultra run with 3840x2160 internal pixels
and 8x measured mean 5.58 ms, p95 8.31 ms and maximum 12.55 ms over 240 samples.
These are OpenGL rendering timings, excluding DXGI and physical scanout; desktop
GPU load was not controlled. Hardware MIDI was disabled throughout. The user's
existing piano and FL Studio processes were preserved. Native menu/sample-count
changes require a new host; visual-only scale changes can reload into the old host.

Receipts and comparison captures: `%USERPROFILE%\PianoVisualReview-20261212`.

## Native keyboard finishes and preview gallery — 2026-12-11

The fourteen authored browser keyboard recipes and their original field/material
shaders are now local build inputs. `Runtime/key-material-source.json` records
the import provenance. The native adapter retains two instanced key draws and
adds two optional scale draws, each containing top and front faces. Per-key
activity, energy, identity, rest coordinates and scale role remain independent.
The browser's body material themes and locally saved custom looks are not ported
by this keyboard slice.

Fresh checks: 67/67 core checks; 187 keyboard material, scale and rune checks;
20 existing theme checks; 394 harmony checks in both source and bundled runtime.
Scale coverage includes every supported family in all twelve tonics, uncertain
and stale Auto results, and low-velocity held/pedal activity. Strike checks cover
released sub-frame taps, same-clock restrikes and no delayed burst after freeze.
Independent review caught and verified repairs to the scale-style Boolean versus
index contract, quiet-note priority, and top/front face identity.

The actual GPU first exposed truncated GLSL uploads from OpenTK's convenience
overload with non-ASCII shader comments. NativeProgram now supplies the UTF-8 byte
count explicitly. The subsequent catalog run produced 68 finite native captures:
16 instruments, 15 finishes at rest and playing, 13 scale overlays, 4 rune sets,
and 5 Ultra 4K samples. All compiled and passed GL error and HDR finiteness checks.
Receipts: `%LOCALAPPDATA%\ArsenalPianoBuild\key-catalog-v2-20261211\catalog`.

On this RX 9070 XT, the five short offscreen 4K Ultra timing samples had GPU means
7.85–8.92 ms and p95 9.96–11.45 ms (23–24 asynchronous samples per look). This
includes the 1.5x scene size and 4x MSAA, excludes DXGI presentation, and is not a
sustained delivered-frame-rate guarantee. The 1114x762 HDR window smoke captured
2,045 frames, measured 169.7 mean FPS and 8.13 ms p95 frame intervals, and reported
finite signed scRGB with no presentation fallback. Hardware MIDI was disabled.
Receipt: `%LOCALAPPDATA%\ArsenalPianoBuild\key-ui-20261211\smoke\verification.json`.

The native preview gallery contains 48 packaged images. Menu captures at 144 DPI
were inspected; controls fit beside dark scrollbars. A separate 8-second,
30-frame-per-second SDR review video of flowing keys and live strikes is at
`%LOCALAPPDATA%\ArsenalPianoBuild\key-catalog-v3-20261211\flowing-keys.mp4`.
These captures validate the rendering path, not perceived HDR brightness through
Windows screenshots. The user's existing HDR calibration is preserved.

Final gallery art comes from `key-catalog-v4-20261211/catalog`: the four rune
previews use a close front view so their distinct alphabets can be read. The
packager verified 48 finite captures against the bundled runtime hash. The
published host `20261211-135812-3d572d` was launched with `--no-midi --demo` and a
separate `VisualReview-20261211-1400` profile. Live window inspection confirmed
the cached gallery, animated Jade River keys, under-key glyphs, scale markers,
dynamic camera movement and HDR/scRGB status. The user's normal profile was
not changed. No crash log was present after the live inspection.

No FL Studio MIDI relaunch fix, public release, Git commit or push is claimed by
this visual slice. Diagnostics now skip device enumeration/opening; a persistent
MIDI owner for graceful native restarts remains outstanding.

## 0.5.0: native harmony and phrase color

December 10, 2026. The Harmony panel adds full chord quality names, alternatives,
omissions, compound degrees, channel-aware pedal boundaries and phrase-based
mode detection. Rendering consumes an immutable cached result from a dedicated
V8 worker. The previous chord detector on the render path has been removed.

- 394 musical checks pass in both the source module and the actual isolated bundle.
  These cover twelve roots, inversions, extended/minor-major/ambiguous/rootless
  readings, rolls, brief melody additions, pedal ownership, duplicate releases,
  held retriggers, staccato chords, rapid nonoverlapping runs, successive staccato
  triads, phrase changes, tonic ambiguity, characteristic tones, short passing
  notes, history limits, silence and all twelve supported scale families.
- Shared reader regression: 6,823 passed. Spelling regression: 122 passed, including
  251,394 reads and 408,087 readings with no invalid triple accidentals or
  double-accidental roots/basses. The existing boundary regression also passed.
- Independent review reproduced four integration defects; focused regressions
  verified their fixes. A subsequent adversarial check prevented the brief Recent
  display from merging notes that never overlapped. The final bounded recheck
  found no remaining blocker in those corrections.
- Minimum 950 x 640 and standard 1440 x 880 native layouts were inspected. Long
  labels scale within their cards, the sidebar scrolls, and the compact header
  retains the current chord and phrase color. Native Windows control painting is
  captured directly alongside the rendered framebuffer.

The final build passed 38/38 core checks, 72 collection checks, all 16 isolated
collection runtimes and 20 theme checks. Nine native tests exercised the packaged
V8 worker: real chord and staccato output, immutable results, panic, queue overflow,
configuration races, silence expiry, tonic changes on an existing phrase, script
failure, script timeout and shutdown during execution. The infinite-loop drill
returned in 528 ms; closing during execution returned in 109 ms.

The final ZIP was extracted outside the checkout to a path with spaces, then run
with PATH restricted to Windows directories and DOTNET_ROOT set to a nonexistent
directory. Its all-instrument switching probe retained the C chord, three sounding
notes, pedal and active recording through all 16 selections. Eight recorded MIDI
events round-tripped and release left zero stuck voices. No non-finite HDR values
or analysis recovery occurred.

Sustained runs of that extracted executable included the live chord/phrase demo,
on the RX 9070 XT / driver 26.11.2 at 150% Windows scaling:

| 4K Ultra with harmony analysis | Neon Archive | Astral Reliquary |
| --- | ---: | ---: |
| Total run / measured interval | 100 / 90.89 s | 190 / 180.90 s |
| Measured frames | 14,865 | 30,840 |
| Mean render-loop delivery | 163.55 fps | 170.48 fps |
| 95th-percentile frame interval | 6.95 ms | 6.56 ms |
| Worst frame interval | 22.45 ms | 9.87 ms |
| Intervals over 16.7 ms | 2 (0.0135%) | 0 |
| Mean / p95 OpenGL GPU time | 3.95 / 4.03 ms | 3.88 / 3.94 ms |
| Analysis evaluations | 1,621 | 3,061 |
| Mean / p95 analysis time | 0.259 / 0.490 ms | 0.243 / 0.493 ms |
| Worst analysis time, including initialization | 20.09 ms | 19.64 ms |
| Analysis recoveries | 0 | 0 |

Both used 3840x2160 output, a 5760x3240 internal scene, 4x MSAA and full sample
shading. FP16 scRGB presentation-buffer readback exceeded SDR white, reaching the
display-reported 240-nit ceiling with zero non-finite scene/output components.
Settings reload, fullscreen resize/restore and continued input pumping while
minimized passed. Frame intervals exclude capture pauses and the following
one-second warmup; GPU timestamps cover OpenGL rendering, excluding DXGI
presentation. These are application measurements on this workstation, not panel
luminance, physical scanout or input-to-photon measurements. No renderer shader or
sampling-quality change was made in 0.5.0; the 0.4.0 resolution matrix remains the
visual baseline, not a new universal pixel-perfection claim.

Final executable SHA-256:
`794fabc5c795a4f663b9d05ecb229b78a2fb24a7fcc04abeaa7aa424c9c6444f`.
Harmony bundle SHA-256:
`89c487cd1b2eeeca94502e7905631f69c5e246619e0c1cd9e0ce0d4d09132f77`.
Animation runtime SHA-256:
`8119f26503f1fdea3f7ecc0b3230d0ed323e00ba6025e2451af1693a926e0e79`.
Final portable receipts use the `harmony-050-final-*` directories under
`%LOCALAPPDATA%\ArsenalPianoBuild`. The native worker receipt is
`harmony-test-profile/harmony-validation.json` beside the final staging folder's
`Arsenal Piano` directory.

Mode labels express heuristic musical evidence, not probabilities or certainty
about the performer's intended tonic. Validation uses injected MIDI; a fresh
physical keyboard performance remains a user check.

## 0.4.0: Neon Archive and Astral Reliquary

December 10, 2026. The two new native worlds join the original fourteen instruments.
All verification uses isolated profiles, preserving the installed user's MIDI,
camera and HDR settings. See [THEMES.md](THEMES.md) for the design and reviewed fixes.

- 36/36 core checks, 72 collection checks and all 16 isolated collection runtimes passed.
- 20/20 theme checks passed, including live onset, sustain, short taps, same-clock
  retriggers, aged history on switching, release, dense energy, motion freeze/resume
  and deterministic construction under different settings. An independent reviewer
  reran these checks and rebuilt the bundle byte-for-byte from its 47 source inputs.
- 42 final native matrix images covered two instruments, seven physical dimensions
  (640x360, 853x479, 1114x762, 1920x1080, 2560x1440, 3840x2160 and 720x1280) and
  High/Ultra/Reference. No non-finite HDR values occurred. Ultra was closer to 2x
  Reference than High in all 14 comparisons, for both whole-image RMSE and edge
  error. Maximum average brightness difference was 0.2831%. A reference comparison
  diagnoses sampling; it does not prove universal pixel perfection.
- Both instruments produced 180 deterministic camera/note motion frames at
  1114x762 Ultra. Hero/close, compact, portrait, quiet and dense states were inspected.
- Authored Hero framing fills portrait and narrower windows without changing 16:9
  composition. The first orbit, pan or zoom preserves that framing; original
  instruments and the Overhead camera retain their previous aspect allowance.
- The real native switching probe retained three voices and sustain while recording
  through four instrument selections. Eight recorded MIDI events round-tripped;
  subsequent release left zero stuck voices. This uses injected MIDI messages,
  not a fresh physical keyboard performance.

The packaged runtime SHA-256 is
`5edbda1d5707ebe54f3c24d127754ebd1017d626f40716d4626f528174830a87`.
The final executable SHA-256 is
`c292fbdb99a49d1a2b90e2d4ca53b4d55f147ba2a60c18b570f3f7210b879dbd`.
Independent final review reran the 36 core checks, reproduced the bundle and
verified all 47 source-input hashes and all 16 baked scene hashes. Detailed final
receipts are in `release-040-*` under `%LOCALAPPDATA%\ArsenalPianoBuild`; earlier
`themes-*` and `package-040-*` directories are intermediate checkpoints.

The final ZIP was extracted to a path with spaces outside the checkout and run
with PATH restricted to Windows directories and DOTNET_ROOT pointing at a missing
directory. Sustained fullscreen measurements used the extracted executable on
the RX 9070 XT / driver 26.11.2 at 150% Windows scaling:

| 4K Ultra, final portable executable | Neon Archive | Astral Reliquary |
| --- | ---: | ---: |
| Total run / measured interval | 100 / 92.59 s | 190 / 182.60 s |
| Measured frames | 14,924 | 31,043 |
| Mean render-loop delivery | 161.19 fps | 170.00 fps |
| 95th-percentile frame interval | 7.02 ms | 6.56 ms |
| Worst frame interval | 17.42 ms | 18.19 ms |
| Intervals over 16.7 ms | 1 (0.0067%) | 1 (0.0032%) |
| Mean / p95 OpenGL GPU time | 3.95 / 4.03 ms | 3.87 / 3.93 ms |

Both used 3840x2160 output, a 5760x3240 internal scene, 4x MSAA and full sample
shading. The 190-second run covers Astral's slowest approximately 180-second orbit.
Actual FP16 scRGB presentation-buffer readback contained values above SDR white,
with highlights reaching the display-reported 240-nit ceiling and zero non-finite
values. Settings reload, resize/fullscreen restoration and minimized MIDI/demo
pumping passed. GPU timing excludes DXGI presentation; frame delivery is not a
physical scanout or input-to-photon measurement. Display luminance was not measured
with a photometer. These results describe this workstation, not all supported GPUs.

The same executable completed two passes through all 16 native instrument cards
(32 switches) with matching mesh/program/texture counts between passes and zero
non-finite HDR values. Native menu captures were inspected. A separate SDR run
matched the independent OpenGL capture with a mean error of 0.0046 of one 8-bit
color step and a maximum error of one step. The monitor remained in Windows HDR;
this checks the app's SDR presentation mode, not a separate SDR monitor.

## 0.3.0 renderer baseline (historical)

Local validation on December 10, 2026. Version 0.3.0 is an unsigned native Windows
preview. These are observations on one RX 9070 XT, not universal GPU guarantees.

## HDR presentation and recovery

- OpenGL rendered 0.25, 1 and 4 into a shared RGBA16F texture. Direct3D11 staging
  readback returned those exact values, including values above SDR white.
- The window uses an FP16 flip-discard swapchain with linear scRGB color space.
  The attached 3840 x 2160 display reported Windows HDR active. Rendered highlights
  reached 240 nits, the peak reported by this display configuration. No monitor or
  Windows HDR setting was changed. This validates the application output and OS
  presentation path; it is not a photometer measurement of panel luminance.
- Windows reported 480 nits for SDR content white but only 240 nits for HDR peak.
  The automatic HDR ceiling respects the reported peak, including when paper white
  is set above it. An isolated 400-nit paper-white / 4000-nit ceiling test remained
  below 240 nits. A manual peak override is available for calibrated display presets.
- SDR Direct3D readback matched the independently rendered OpenGL SDR screenshot:
  mean error 0.005 of one 8-bit color step, maximum error one step. This checks
  orientation, linear-to-sRGB encoding and Windows SDR white scaling.
- Injected failures inside resize, a locked GPU handoff, and presentation all fell
  back to OpenGL SDR without closing the app, even with the diagnostic log held
  exclusively open. MIDI recording continued after a handoff failure; the recovered
  format-0 MIDI file parsed successfully with 519 messages over 9.04 seconds.
- An isolated 40-resize test exposed a driver resource-retention problem when
  re-registering the shared texture. The presenter now reserves attached-display
  capacity and reuses it. The repeated test held exactly 1160 process handles;
  the live scene's 40-resize test stayed at 1338/1339 handles, with memory fluctuating
  rather than growing per resize. Larger-than-reserved windows may grow capacity.

## Sampling and visual checks

All three quality modes retain the physical output dimensions and 4x MSAA on this
GPU. High renders at 1x, Ultra at 1.5x, Reference at 2x each dimension. Ultra is the
default. Full sample shading, preserved texture filtering and anisotropy, filtered
procedural reflections/string edges, and a prefiltered bloom pass reduce aliasing.
Strings and particles preserve their output-pixel size across quality modes.

The final deterministic matrix contains 84 GPU-rendered images: Crystal, Concert,
Upright and Solstice at 640 x 360, 853 x 479, 1114 x 762, 1920 x 1080,
2560 x 1440, 3840 x 2160 and portrait 720 x 1280, in all three quality modes.
All floating-point checks found zero non-finite values. Ultra was closer to the
2x Reference image than High in all 28 comparisons; mean image brightness differed
from Reference by at most 0.388%. Native-pixel crops were inspected. A 180-frame
camera/note motion sequence also passed finite checks and was inspected as a
preview and native-pixel crops. These finite samples cannot establish literal
pixel perfection at every possible resolution or eliminate all temporal shimmer.

The matrix renders exact offscreen dimensions; it is not a window benchmark.
The actual window was exercised at 150% Windows scaling, including fullscreen,
resize/restore, three cameras and a two-second minimize interval. MIDI/demo input
continued while minimized and GPU rendering stopped. F12 captures an SDR image
from an owned output-sized framebuffer, independent of the window backbuffer.

## Performance and test scope

GPU: AMD Radeon RX 9070 XT. OpenGL driver string:
`3.3.0 Core Profile Context 26.11.2.261114`.

The final renderer completed a 135-second fixed-4K Solstice run, with 127.61 seconds
and 18,346 frames measured after warmup/minimize/restore:

| Final renderer, Ultra quality | Observed |
| --- | ---: |
| Physical window output | 3840 x 2160 |
| Internal scene | 5760 x 3240, 4x MSAA |
| Mean render-loop delivery | 143.77 fps |
| 95th-percentile frame interval | 7.63 ms |
| Worst frame interval | 9.92 ms |
| Intervals over 16.7 ms | 0.00% |
| Mean / p95 OpenGL GPU time | 4.85 / 4.91 ms |
| Non-finite scene/output values | 0 |

CPU frame intervals include presentation. GPU timestamp queries cover OpenGL
rendering and exclude DXGI presentation. Neither measures input-to-photon latency
or physical scanout. Capture/readback and instrument-switch runs are functional
checks; shader compilation can briefly pause drawing when changing instruments.

The release build passed 35/35 core checks and 64 collection checks, plus isolated
execution of every bundled instrument. Core tests cover MIDI parsing/playback/
recording, settings and camera behavior. Collection tests cover all 14 original
catalogue entries, authored geometry,
texture metadata, DFG data, dynamic attributes, note response and isolated V8
execution. The native menus remain Windows controls; no WebView is used.

Earlier 0.2.0 testing received 135 MIDI channel packets, including 68 note-ons, from
the KeyLab 88 mk3 MIDI port. This turn's automated runs used demo notes and do not
establish a new physical-keyboard performance or sound test.

## Extracted portable package

The self-contained 0.3.0 ZIP was extracted outside the checkout into a path with
spaces and launched with PATH restricted to Windows directories and DOTNET_ROOT
pointing at a nonexistent directory. All 28 instrument-card switches passed with
matching mesh/program/texture counts between passes and zero non-finite values.
The final collection contact sheet and native menu captures were inspected.
Settings reload, resize/fullscreen restoration and minimized input pumping passed.
A separate packaged SDR run repeated 40 resizes and the D3D color/orientation
comparison successfully. The embedded runtime hash matches package provenance:
`ee0035c6119048171bbf1993e56977fe3b2fe81000f564d965de0f5d4d64ede0`.

The extracted executable also completed a separate 30-second fixed-4K Solstice
run: 22.60 seconds measured, 144.74 fps, p95 7.61 ms, worst 15.23 ms, no intervals
above 16.7 ms. GPU time was 4.92 ms mean / 5.00 ms p95. Output remained HDR scRGB
with zero non-finite values. This short package check supplements the sustained
renderer measurement above.

The packaged executable repeated the locked-log handoff-failure test successfully:
485 recorded events, continued SDR rendering, and a recovery MIDI file. An isolated
manual 1000-nit calibration profile produced 495-nit scene highlights (above the
display-reported 240-nit ceiling) with no non-finite output. This checks the override
path, not the panel's physical brightness; the installed user profile keeps Auto HDR.

## Release limits and provenance

Only one HDR display and GPU were available. An actual SDR monitor, HDR toggling
in Windows, display hotplug, hybrid-GPU migration, lower-end GPUs, a second PC,
physical USB unplug/replug, audible MIDI output and an extended human performance
remain untested. The app's SDR mode and legacy OpenGL fallback were exercised
without changing the monitor's HDR setting. A true device-removal event was not
induced; the fallback tests inject failures at the actual GPU ownership stages.

Native studio reflections replace the web renderer's environment-map bake; exact
lighting/shadow parity and under-key runes remain outside this preview. Live Lab,
AI accompaniment and video recording are not included. The GitHub workflow is
prepared but has not run on hosted Actions. No public release has been published.

Source is local and uncommitted. The package's build-info.json records executable,
runtime and asset hashes, base commit and sourceDirty. A base commit alone does
not identify an uncommitted preview build. Source input and exported asset hashes
are in asset-provenance.json. Detailed JSON/PNG receipts are in isolated local
validation directories under `%LOCALAPPDATA%\ArsenalPianoBuild`.

## Studio lighting revision, 2026-12-11 UTC

These results describe the local development build and running Live Preview, not
the older packaged 0.3.0 measurements above. The source rig now supplies diffuse
illumination and roughness-filtered specular reflections from the same five
bounded light cards. HDR output mapping and user calibration were not changed.

The final studio test passed 32 constant-radiance checks, 2,166 source-texel checks,
independent irradiance quadrature, FP16 finiteness and dense checks of all cube
edges at all eight levels. Maximum normalized irradiance error was 1.28%; maximum
edge difference was 0.00191 at a direction perturbation of 0.00001 and converged
toward zero under smaller perturbations in independent review. The atlas contains
780 x 336 RGBA16F texels (2,096,640 bytes). Bake provenance covers the rig,
integrator and baker, and the live builder snapshots all dependencies.

Core checks passed 44/44, collection checks 72/72 with all sixteen isolated
runtimes, theme checks 20/20 and color checks 1,056 palette cases. GPU validation
produced 18 color ramps and 18 instrument/view renders with no non-finite values;
Crystal's black-corner checks passed. A 180-frame camera/note sequence at
1114 x 762 Ultra completed with no GL or non-finite failures. Source-isolated
captures and final Custom, Hero, Action and Overhead images were inspected.

At the saved low camera angle, projected idle key-top samples in the HDR buffer
changed from a median 23.72 to 0.64 nits for black keys, while white-key samples
changed from 52.04 to 80.78 nits. This compares the old lighting with the new rig
at the same calibration; it is a small geometric sample, not a panel measurement
or a claim about every pixel. The previous broad rear source reflected directly
into the grazing-angle black keys. Gold now has a warm body with bounded bright
reflections instead of a broad pale wash.

A paced offscreen Crystal check at 3840 x 2160, Ultra (5760 x 3240 internal scene,
4x MSAA), collected 120 GPU timestamp samples: mean 4.92 ms, p95 6.81 ms, maximum
11.08 ms on the RX 9070 XT. Scene/output non-finite values were zero. The HDR image
peaked at 222.08 luminance nits with a 240-nit ceiling. This is a short render-cost
check with explicit GL completion between frames, excludes DXGI presentation,
and is not a sustained frame-rate benchmark.

Automatic-save testing passed initial publication, exclusive builder ownership,
shader saves without host restart, invalid shader rejection, correction recovery,
editor rename/save, failed source builds, native-change restart reporting and
watcher shutdown with its test host. The real performance host accepted the final
visual revision without restarting; its held/pedal notes remained active.

The separate native rollback test passed all 15 cases, including non-finite output
in each presentation branch, initialization/frame watchdogs, delayed failure,
collection switching and four MIDI messages queued during a blocked reload.
Camera/performance state survived and no notes remained stuck.

A 25-second native presentation smoke run confirmed HDR scRGB, signed wide-gamut
components, exact-black pixels, zero non-finite output, settings reload,
resize/restore and minimized input pumping. An 18-second SDR run repeated those
lifecycle checks and compared the actual D3D shared texture with the OpenGL SDR
capture: maximum error one 8-bit code value, mean 0.00593. Both used silent demo
input in private profiles. Capture and lifecycle pauses make these functional
runs unsuitable as frame-pacing benchmarks.

Receipts under `%LOCALAPPDATA%\ArsenalPianoBuild`:
`lighting-before`, `lighting-scene-stitched`, `lighting-collection-final`,
`lighting-motion`, `lighting-4k-paced-final`, `studio-authoring-check`,
`lighting-rollback-final`, `lighting-present-final` and `lighting-sdr-final`.
SDR and peak-normalized reference PNGs support visual comparison; raw `.scrgb`
files preserve linear HDR values. Neither PNG proves physical HDR brightness,
gamut coverage or calibrated appearance. No new public GitHub release was made.

## Native performance camera repair — 2026-12-10

This M1-LITE slice restores phrase framing from the browser camera: per-note
sustain, recent short taps, eased pan and span-derived zoom, and a separate Dynamic
mode with bounded sway. Silence holds the last framing. Manual takeover retains
the effective pose and lens shift, enters Custom, and accumulates input events
between frames. Camera controls synchronize without triggering another preset.

The initial four regression pins failed against the old implementation (44/48):
pedal-held focus, sub-frame taps, static preset tracking shutdown and Dynamic
settings persistence. Independent review found batched drag events being lost;
that pin failed before the transition-only capture fix (56/57). The final core
suite passed 57/57, including projection bounds at 640x360, 1114x762, 3840x2160
and 720x1280, 30/60/144 Hz consistency, engine-clock expiry after minimization,
channel-specific sustain and Custom projection persistence.

`--render-matrix --camera-check --smoke --data-dir <private-profile>` exercises
the real native renderer with bass, sustain, treble, full-range and manual-takeover
states. All 15 renders passed at 1114x762, 720x1280 and 3840x2160, with synchronized
controls and keyboard bounds checks. Images were inspected. Receipts and images:
`%LOCALAPPDATA%\ArsenalPianoBuild\camera-final\matrix`.
The 15-case reload/rollback suite also passed, preserving camera and performance
state, handling four queued MIDI messages and leaving zero stuck voices; receipt:
`camera-rollback-final\matrix\live-preview-check.json` under the same build root.

The actual live startup exposed a separate initialization-order bug: a preview
revision could load before the saved camera was configured, bypassing the first
scene's normal camera setup. Startup now configures the embedded scene and camera
before accepting live revisions. The relaunched live host's receipt confirmed
Dynamic, Follow enabled, 32-degree FOV and 0.22 lens shift; a subsequent visual
reload preserved them. Its KeyLab input and all lighting settings were retained.
This is local preview validation, not a published release or a hardware MIDI
performance recorded by the assistant.
An 18-second smoke run of the final published host with live preview enabled also
passed settings reload, all three preset captures, resize/restore and minimized
input pumping (`camera-startup-smoke\smoke\verification.json`).

## Coverage-aware presentation resolve — 2026-12-11

The initial GPU probes failed four Ultra pixel-footprint cases and 94 of 96
bright-sample coverage cases. High and Reference footprint probes passed, which
isolated the noninteger reduction separately from tone-mapping order. The final
`--render-matrix --aliasing-check --smoke` passed 216 cases: 12 vertical coverage
cases, 108 thin diagonal cases and 96 bright-sample cases. Coverage references use
independent source/destination rectangle intersections and full-coverage GPU
endpoint colors in display-linear RGB. Tests include odd dimensions, all three
quality settings, SDR and HDR peaks through 3234 nits.

Seven matched Crystal zoom captures and a 60-frame slow zoom were inspected.
Native-pixel crops show smoother key diagonals, fewer rim speckles and a more
continuous front edge. Temporal second-difference RMS in fixed rim, key and apron
regions fell about 30%, 40% and 23%; mean regional luminance changed by at most
1.2%. These measurements include legitimate camera motion and apply only to this
sequence; they are not a universal aliasing or perceptual-quality score.

At 3840x2160 Ultra, 1200 paced offscreen GPU samples with six sustained notes
measured mean 5.65 -> 6.06 ms and p95 6.07 -> 6.36 ms on the RX 9070 XT. Submission
was paced with GL completion; timings exclude DXGI presentation and are not a
sustained end-to-end frame-rate guarantee. The new FP16 grading buffer adds about
142 MiB at that internal resolution. Source-sample storage replaces the previous
multisample renderbuffer.

Core tests passed 57/57. The color suite passed 18 ramp combinations and 18
captures covering all sixteen instruments; bloom passed 110 stimuli. The preview
suite passed 16 cases including an obsolete resolve shader, shader/script errors,
non-finite output branches, rollback and queued MIDI, with camera/performance
state preserved and zero stuck voices. Independent source review caught and
verified fixes for sample-count negotiation and conditional bloom feedback.

Final published-host HDR and SDR smoke runs passed resize/restore, minimized
input pumping and settings reload. HDR scRGB readback retained signed wide-gamut
components and exact-black pixels, with zero non-finite values. Windows SDR
presentation differed from the app capture by at most one byte value (mean
0.00373). These are digital output checks, not physical panel calibration.

Receipts are under `%LOCALAPPDATA%\ArsenalPianoBuild`: `aliasing-before`,
`aliasing-final`, `zoom-before`, `zoom-after`, `zoom-motion-baseline`,
`zoom-motion-final`, `aliasing-4k-baseline`, `aliasing-4k-final`, `aliasing-color`,
`aliasing-bloom`, `aliasing-live-preview`, `aliasing-hdr-present` and
`aliasing-sdr-present`. The live preview was replaced with host
`20261211-edge-resolve`; its accepted revision retained every saved user setting,
including the current Custom camera, KeyLab input and HDR grading. No public
GitHub release was made. Finite sampling still has limits for subpixel geometry.

## Musical camera director and launch correction — 2026-12-11

The reported regression had two verified causes. The desktop Native shortcut
opened the older installed 0.5.0 executable, while the updated renderer lived in
Live Preview. The newer camera's Dynamic mode still provided only a three-degree
sway and a large minimum framing span; Follow also resumed Performance after
manual takeover. Four new acceptance checks failed before this repair.

Dynamic now blends among keyline, left/right shoulder, elevated and dolly shots.
Phrase width drives the desired camera distance before a final projection fit.
That fit uses fresh held, sustained and recent-note bounds after shot blending,
and includes the actual viewport aspect and lens shift. A newly struck distant
key widens the view immediately; the camera returns closer smoothly. Follow
remembers its last tracking mode across manual takeover and settings reload.

Core tests passed 64/64, including ordinary octave versus two-hand zoom at the
same director phase, substantial angle changes, 30/60/144 Hz consistency,
minimized-time recovery, every-frame bounds during abrupt register/resize changes,
and zero-delta gestures, batched input and save/reload midway through a shot blend.

The real renderer produced 36 selected captures across Crystal and opaque Concert
grand at 1114x762, 720x1280 and 3840x2160. All 15,840 simulated frames passed padded
key-corner visibility/depth checks. Selected shoulder and elevated images were
inspected for unobstructed keys. A 44-second, 20 fps rendered sequence is retained
with the receipts under `%LOCALAPPDATA%\ArsenalPianoBuild\camera-director-20261211`.
Projection checks cover the active key faces, not every tall instrument decoration.

The published host `20261211-132015-31306e` passed an 18-second HDR smoke run:
settings reload, resize/restore, minimized input pumping, three preset captures,
finite scRGB output and signed wide-gamut values. Receipt:
`%LOCALAPPDATA%\ArsenalPianoBuild\camera-director-smoke\smoke\verification.json`.

Both desktop shortcuts now use the same installed `start-current.ps1` launcher,
which reads the latest successfully published host pointer. The Native shortcut
cold-launched that exact executable (SHA256
`7A97C8D4D15169D3FDC7F7653991E5C9E8379DAAF6D31D8734969182DADC41E4`). The Live Preview
shortcut was invoked while it was running and correctly reused that instance;
a second cold launch was not performed while the user was playing. Live UI and
process/preview receipts confirmed Dynamic, Follow, KeyLab MIDI and the retained
OLED grading settings. Old hosts and shortcut/profile backups remain available.
No public release, Git commit or push was performed in this slice.


## Animated native gallery and Shader Studio — 2026-12-11

The gallery now uses a separate OpenGL worker, with one hidden surface created
on the UI thread and context ownership transferred to the worker. It renders
up to three visible scenes with independent notes, camera and settings. Hover
receives 24 fps scheduling; other active cards receive 12 fps, with cost-based
backoff. Hidden requests retire scenes. Latest-frame mailboxes are bounded and
reject obsolete dimensions/source/settings. No preview opens MIDI.

The full native GPU catalog run rendered 59 cases: 16 instruments, 15 key looks,
27 VFX techniques, and the saved Blend Demo graph. Every instrument and finish
changed between separated frame captures. Two VFX techniques (radial-mask and
sphere-glass) are static by design; the other 57 cases changed. At 320x180,
per-case mean render/readback costs averaged 2.08 ms, with a highest case mean
of 5.88 ms; scene construction is excluded. These are thumbnail timings, not
4K performance claims. Receipts and paired images: `%LOCALAPPDATA%/ArsenalPianoBuild/StudioFull-20261211/studio-validation`.

After uniform-contract and mailbox fixes, the published-host quick GPU suite
passed syntax, wrong-uniform-type, uniform-array and sampler rejection while
preserving the previous pixels. A valid subsequent shader recovered, a resized
request returned only the new dimensions, eight requests kept three resident
scenes/three latest images, and submitting no requests stopped rendering and
released all scenes. Receipt: `StudioPublished-20261211/studio-validation` under
the same build root. UTF-8 shader comments are included in the real GL test.

Final core tests passed 69/69 (all previous 67 retained), keyboard/scale/rune
checks 187/187, and VFX composer checks 36/36. The composer checks compare the
native embedded bundle against the original Bench generator byte for byte.
Sketch tests cover Unicode, separately retained uncompiled edits, schema and
size/chain limits. Independent review caught unsupported uniforms, partial
load mutation, duplicate Studio instances, blocking worker shutdown and the
editor's chain/save limit mismatch; these were corrected before delivery.

A dedicated three-phase main-window run, at 1114x762 Ultra on the RX 9070 XT,
measured 4.170/4.166/4.167 ms mean frame intervals with previews absent, three
cards live, and one card highlighted. Corresponding p95 intervals were
5.100/5.142/5.180 ms. Each phase collected six seconds after four seconds of
warmup. This short run was refresh-limited near 240 fps; it does not establish
worst-case 4K or arbitrary custom-shader performance. The initial baseline was
contaminated by the general smoke test's minimize drill; it was excluded and
rerun with that drill disabled. Final receipt: `GalleryTimingFinal-20261211/gallery-validation`.

The app and Shader Studio were inspected through the actual Windows UI. The
layout inspection exposed LF-only source display and overflowing sidebar
controls; the editor normalizes display line endings and panels now fit their
controls. Studio closing preserved its local draft. Visual test profiles used
`--no-midi`; FL Studio and the normal hardware-MIDI profile were left intact.
The persistent MIDI-owner/relaunch fix remains separate outstanding work.

This port includes the house Bench library/chain compiler and graph JSON,
editable GLSL, twelve uniform controls and local file/image operations. It is
not full Shader Lab parity: no visual node wiring, multipass or media/audio
inputs, external corpus, or browser-local custom-preset migration. Chunk
provenance is recorded; legacy body license verification is still required
before public redistribution. No Git commit, push or public release was made.

Final interactive host: `20261211-142245-7fbc62`. Its separate visual profile is
`StudioReview-20261211`; the native piano and Shader Studio were left open for
inspection. A library technique was selected through the UI and visibly rendered.
The normal performance profile and FL Studio were not reconfigured.
