# DirectX window slice — 2026-12-12

M1-LITE: reversible apps-only cross-module capability. Independent review by
`engine_foundation_review`; no trust, bus, shared-memory or foundation changes.

The visible milestone is Crystal running interactively in the piano executable
through an opt-in DirectX window, with the existing music and camera state. The
OpenGL window remains the default until material and feature parity is established.

Daniel's 2026-12-12 constraint: check for running games before builds, GPU work or
window launches. Defer those while he is playing. Run the read-only
`tools/assert-desktop-available.ps1` guard first; it recognizes common game
processes but is not exhaustive. The app also refuses diagnostic startup when a
recognized game is running. Quiet source editing can continue. Never steal focus
to inspect a game, and never close the user's game or existing piano.

1. Add a reusable Windows D3D12 device and HWND presentation layer. Three frame
   slots own allocators, command lists, timestamp storage and upload memory. Reuse
   a slot only after its fence; never overwrite in-flight CPU uploads. Bound CPU
   submission and descriptors. Flush only for initialization, resize, capture,
   explicit recreation and shutdown. Normal frames have no image readback.
2. Share the Crystal scene pass between diagnostic and windowed hosts. Preserve
   the diagnostic image output. For window output, grade covered MSAA samples in
   display-linear light before averaging, then write FP16 scRGB. SDR fallback
   applies its transfer function once. Keep the existing peak/paper-white policy.
3. Add `--renderer d3d12` in the existing executable. Reuse NoteEngine, V8 scene
   generation, Camera and WindowsMidi. Controls include camera mode, orbit/zoom,
   demo, HDR/SDR and explicitly selected MIDI input. Graphics recreation must not
   dispose MIDI, reload the script VM, reset notes or recreate the camera.
4. Run an isolated MIDI-disabled lifecycle drill: animated notes, resize, minimize
   and restore, SDR/HDR selection, forced graphics recreation, captures and close.
   Record actual output dimensions, CPU/GPU timing and D3D validation messages.
   Re-run shared-core/script checks and deterministic D3D animation captures.

Acceptance: valid FP16/color-space negotiation, zero D3D errors, finite nonempty
images, continuing scene state across graphics recreation, rendering resumes
after restore, bounded per-frame resources, no hardware MIDI opened in diagnostics.
Do not treat successful Present calls as physical display/scanout verification.

Limits: Crystal's D3D material study is still simpler than the full OpenGL lighting,
glass, VFX and theme implementation. This slice does not claim those features,
FSR/DLSS, Android, complete menus, or API speed superiority. A forced recreation
tests rebuilding and state ownership; it is not a real GPU-removal test. Errors
that are not device removal remain visible rather than triggering endless retries.

References: [D3D12 swap chains](https://learn.microsoft.com/en-us/windows/win32/direct3d12/swap-chains),
[Advanced Color presentation](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range).

## Checkpoint: verification deferred while League is running

The window implementation builds and ran two isolated lifecycle drills before
Daniel corrected the disruptive test launches. Original piano PID 68468 and FL64
PID 67492 were not restarted. All diagnostic windows exited.

- `C:/Users/L5/PianoVisualReview-20261212/directx-window-01/verification.json`:
  1606 HDR presents, two outstanding frames, 1603 slot reuse checks, 43584-byte
  upload high water, eight stable-handle resize cycles, minimized input and CPU
  state recreation passed. This early run captured after Present; its capture
  method was subsequently corrected and is not the final capture evidence.
- `directx-window-sdr/verification.json` under the same root: 1501 SDR-format
  presents, two outstanding frames, captures copied before Present, zero D3D
  validation messages, lifecycle gates passed. This was before the final review
  fixes below and before the game guard was added.
- Shared tests: piano 76/76, engine 14/14, scripting 19/19 passed. D3D animation
  regression retained the prior exact held/rest error values and zero debug errors.
- Source hashing test passed with new project dependencies.

Independent review found capture-failure disposal, initialization message routing
and SDR preview-reference issues. Source fixes are saved, but have NOT been built
or rerun since the game interruption. The new launch/build guards also need a
compiled test after the game ends. The read-only PowerShell guard can be checked
without launching windows or compiling.

Remaining at that checkpoint: constructor failure cleanup, collect validation after
teardown, frozen held-pose capture pair across GPU recreation, queued note-off and
pedal during recreation, final HDR smoke, packaged executable test with embedded
shaders, source-hash HLSL fixture coverage, and documentation/receipt update.
Do not claim production feature parity or compare these mixed-resize timings to
the OpenGL app. Run the game preflight before every resumed build/test/launch.

## Quiet preparation checkpoint

Daniel authorized background preparation while gaming. This work is limited to
source edits, read-only review/research and a small Node filesystem fixture.
No compiler, GPU test, app launch, focus change or hardware MIDI access was used.

Prepared in source, not yet compiled or runtime-verified:

- Partial-construction rollback and all-owner cleanup preserve the first failure.
  A CPU-only `RetirementScope` retains failed GPU releases with strong references;
  validation errors after retirement cannot skip other releases. A timeout keeps
  resources alive and stops submissions until disposal succeeds. The fence wait
  checks the actual target after every wake, including a stale earlier event.
- Host shutdown attempts VM/MIDI/timer cleanup even after graphics failure. GPU
  validation is collected after teardown, and a failed cleanup remains in the
  diagnostic receipt. Replacement creation refuses pending GPU cleanup.
  Nested rollback failures are included explicitly in crash logs and receipts.
- The lifecycle harness now prepares five captures, including a frozen held-note
  image pair across recreation. It injects synthetic note-off and pedal-up through
  the production queue while graphics are absent. It checks release before Panic
  can conceal a stuck note. This remains a forced rebuild, not real device loss.
  Each resize cycle advances only after a frame is presented at its requested
  dimensions; the pass gate requires all eight cycles and the initial resize.
- Four CPU lifetime regression cases are prepared for the engine suite. They have
  not run; the prior 14-test result does not cover these changes.
- HLSL and linked Crystal source changes are now exercised by the source-hash
  fixture. `node apps/piano-desktop/tools/test-native-source-hash.mjs` passed on
  2026-12-12 (filesystem-only, no watcher or build launched).
- [Reconstruction preparation](RECONSTRUCTION-PLAN.md) defines motion, history,
  depth, reactive effects and the validation sequence before FSR/DLSS integration.

Independent review closed the source-level disposal, resize progression and error
reporting findings. This is read-only review, not proof of compilation or execution.

Next safe validation session: run the game preflight, compile both hosts, run the
CPU suites, then the isolated MIDI-disabled HDR and SDR lifecycle drills. Require
five captures, pixel continuity, queued releases, zero validation messages and no
pending cleanup. Re-run the scene regression and embedded-shader packaged smoke.
Do not update or relaunch the user's running piano/FL session as part of this drill.

Subsequent quiet source work adds [shared MIDI connection ownership](MIDI-LIFECYCLE-PLAN.md)
and fake-driver regression cases to both hosts. Include those unexecuted cases in
the next CPU test run. Physical MIDI/FL Studio coexistence needs a separate,
controlled hardware session; the graphics lifecycle drill remains MIDI-disabled.

## Validation after gaming — 2026-12-12

Daniel confirmed his game ended. The game preflight passed. The current native
host compiled/published, and the engine, piano and scripting suites passed
18/18, 97/97 and 19/19 respectively. Both isolated graphical diagnostics exited 0.
The DirectX debug receipt reports `passed: true`, five captures, eight completed
resize cycles, exact pixel continuity (`recreateMaxError: 0`), queued MIDI release
continuity, no debug messages and no pending cleanup. Both diagnostic hosts
report hardware MIDI disabled and zero input-driver calls. This supersedes the
earlier unexecuted checkpoint for these tests, not the remaining parity/device-loss
limitations. Receipts: `C:/Users/L5/AppData/Local/ArsenalPianoBuild/Testing/midi-20261212/checks`.
