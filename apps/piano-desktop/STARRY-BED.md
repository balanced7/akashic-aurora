# Starry soundboard recovery and native refinement

The visual aim is a deep, luminous sky held below the real strings: sparse sharp
stars, layered clouds and dark dust lanes, with slow motion and restrained musical
response. Existing key optics, glass and instrument geometry remain the host.

## Provenance and scope

The requested TikTok reference is video 7708254835711167758. TikTok playback
stopped at an age/login screen. The user supplied the downloaded recording,
`C:/Users/L5/Desktop/Got some more work done on the piano visualizer, the auto camera now .mp4`.
Its 59.884 seconds of 1080 x 1920 / 60 fps footage were visually sampled across the
whole clip (0 to 58.83 seconds). The recording is sideways. Audio was not reviewed.
The dark starry bed, mint/violet body flow, gold frame, glass case, and changing
close/wide camera views are visible. Dragon veins is the closest visual match of
the recovered four body designs; exact saved settings are unavailable. This is
a source recovery with a visual match, not an assertion of identical settings.

The recovered source is `arsenal/web/piano/instruments/space-soundboard.js` in the
6a6f checkout. It contains Violet Nebula, Midnight Starfield and Spiral Galaxy,
three virtual star depths and register envelopes. The 6101 native checkout lacked
this module. These designs now sit beside the new Starlit Observatory design.
The body source is the four legacy branches of `body-surface-shader.mjs` from
6a6f: Circuit tide, Rune current, Dragon veins, and Prismatic lattice. The port
uses existing note colors through vec4 uniforms, avoiding new texture resources.

Method: M1-LITE under `docs/method-baseline-2026-07.md`. sol authors;
harmony_review independently reviews the plan and implementation.

## Implementation and acceptance registered before implementation

1. Use two static drawables sharing the original soundboard geometry: original
   spruce and a cosmic shader. Exactly one is visible. Both enter the native
   initial scene export, so live choices change uniforms and visibility without
   replacing a shader or rebuilding note/camera state.
2. Preserve the three recovered shader designs. Add an authored nebula with
   bounded depth integration, occluding dust, multiple star sizes/depths and
   filtered bright cores. Use local-space camera rays, existing note envelopes,
   and the host's ornamental-motion switch; no separate timers or image assets.
3. Persist validated native bed, brightness, depth, star, cloud and speed controls.
   Carry them through V8 and preview settings. Keep wood as the old-file default.
4. Before delivery, run `tools/test-space-bed.mjs`, the native core suite, key
   optics and collection checks against the rebuilt bundle. Acceptance includes
   repeated wood/cosmic switches with stable topology/material identities,
   transformed local eye, silence/release, pause/resume, invalid values and
   source hashes. No geometry or spruce disposal by the effect.
5. Inspect exact 3840 x 2160 native full/close/grazing captures, several phases,
   idle and dense notes; finite HDR, true paused pixel equality, stars/clouds
   disabled and original wood restored. Record GPU timings separately from
   end-to-end delivery. Package and smoke-test with a separate MIDI-off profile.

Contraindications: do not infer the reference camera from its title or thumbnail;
do not overwrite the user's saved profile or current browser angle; do not claim
physical MIDI, sustained performance or ray-traced volumetrics from these checks.
The scene-depth-aware fog remains the separate key-light effect.

## Verification results

Verified 2026-12-14 on AMD Radeon RX 9070 XT, native OpenGL. Runtime bundle SHA256:
`3da7271062d94ee47d906ab1006905e58a3fd657ef35528c09b3f5a33c9fd41a`.

- Release builds: zero warnings/errors. Core suite: 118 passed. Keyboard material,
  scale and rune checks: 190 passed. Collection: 72 checks and 16 isolated V8
  instrument runs passed. Native optics and new space-bed runtime checks passed.
- `Starry-20261214-final4k/catalog` under `%LOCALAPPDATA%/ArsenalPianoBuild`
  contains 24 captures at 3840 x 2160, three preview drill images, and 90 motion
  frames (3 seconds at 30 fps). All 24 HDR checks contain zero nonfinite values.
  Program count stays 18 and mesh count stays 32 through live switching.
- Original wood restored and zero body light match the wood baseline pixel for
  pixel. Paused frames match exactly. Same-scene preview lid open/closed/reopened
  changes pixels and restores the identical image with one resident scene.
- Full, close, grazing, playing and native-pixel views were inspected; the motion
  sequence was sampled through 0, 0.5, 1, 1.5, 2 and 2.5 seconds. First visual draft
  was too caustic-like; broad density clouds and softer filaments replaced bright
  contour ridges. This remains virtual depth within the bed, not ray-traced GI.
- At 3840 x 2160 High, Observatory plus Dragon veins plus Copper prism keys:
  GPU mean 3.21 ms, p95 3.84 ms, max 5.36 ms (1823 samples). Completed offscreen
  CPU + GPU frame mean 5.51 ms, p95 6.27 ms, worst 15.87 ms, zero frames above
  16.667 ms (1815 samples / 10.01 seconds). These exclude presentation and are
  not a sustained delivery or physical-MIDI benchmark.
- Independent M1-LITE review found a stale preview lid setting. It is fixed in
  request comparison and per-frame copying; the native settled-pixel drill proves
  the correction. Reviewer independently checked recovered source equality,
  geometry ownership, camera preservation, phase wrap, and runtime tests.
- 52 menu images were regenerated using the same native runtime, with finite HDR
  and matching source hashes checked by `tools/package-previews.mjs`.
- Self-contained portable executable launched from `%TEMP%` outside the repository.
  The 24-second package smoke exercised synthetic notes, three camera views, resize,
  minimized note pumping and saved settings reload. All passed; HDR values were
  finite and MIDI driver calls were all zero. The Scene menu capture was inspected.
  Receipt: `Starry-20261214-package-smoke/smoke/verification.json` under the same
  build directory. No physical MIDI or DAW coexistence claim follows from this test.
- Experimental Direct3D fallback check (`--renderer d3d12 --d3d-smoke`) rendered
  five finite captures and passed recreation, resize, state restoration and cleanup
  with zero debug-layer validation errors. Its overall smoke result FAILED because
  `maxInFlight` was 1 while the existing assertion requires exactly 2. This is an
  unresolved diagnostic requirement, not a pass. Receipt:
  `Starry-20261214-d3d-fallback/directx/verification.json`. The recovered/new GLSL
  looks are delivered through the default native OpenGL renderer, whose package
  smoke passed; no shader parity or full acceptance is claimed for Direct3D.

The bed uses one static sibling sharing the original board geometry. Body coats
borrow case/lid/desk geometry and use a corrected clone for inward-wound leg faces;
original geometry is untouched. Modes change visibility/uniforms without rebuilding
the scene. GLSL's reserved `noise2` name is renamed only in the compiled legacy
variant. Camera ray extraction reads matrices without mutating native camera pose.
The Direct3D study explicitly retains wood/clear glass because it cannot execute
these GLSL materials. Existing key optics remain available in the native app.

Reproduce the visual checks with `--render-catalog --catalog-space --space-motion
--space-preview-check --no-midi --data-dir <isolated-profile>`; add `--space-draft`
for 1600 x 900 iteration. No user MIDI port, browser camera, or normal profile was
modified. These receipts describe the verified local build before Git publication;
they are not a public release certification or a physical MIDI test.

## Source publication and desktop launcher

The native app and its shared project dependencies are prepared on the isolated
`codex/piano-native-observatory` branch, based on the existing GitHub history.
Build output, dependency caches, test logs, and three unrelated unpublished local
commits are excluded. The full `build.ps1` passed from this checkout: 119 piano
checks, 18 engine checks, 19 scripting checks, source/bundled harmony and collection
checks, locked restore, self-contained packaging and 10 packaged harmony checks.
The fake MIDI host's log observer now permits concurrent writes; an exclusive
reader had caused a false release failure. A deterministic regression covers it.

Repository gate maintenance removes an unused expired reference exemption and
revalidates the intentionally offline shadow-shelf exemption. Both live checkers
pass. Their focused Python suite passes 61 of 63 checks: two pre-existing wiring
inventory assertions still see 23 undated entries against a ceiling of 18, exactly
as in the publication base. Neither count nor the ceiling was changed here.

The existing **Arsenal Piano (Native)** shortcut resolves `current-host.json`.
Its pointer and matching live visual revision were refreshed on 2026-12-14.
The saved user profile is byte-for-byte unchanged. A MIDI-disabled smoke launch of
that exact host with the live revision passed rendering, three camera views,
resizing and settings reload. Scene now exposes both Midnight reprise and Starlit
observatory. The launcher script also passes its duplicate-launch and error checks.
