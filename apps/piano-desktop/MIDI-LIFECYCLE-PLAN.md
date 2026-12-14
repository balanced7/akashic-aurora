# MIDI connection lifecycle

2026-12-12. Initial source preparation was limited to quiet work while Daniel was
gaming. He subsequently confirmed he had finished and requested a test session.
Builds and isolated visual validation have now run; no Windows MIDI configuration
changes or automatic hardware connect/disconnect tests were performed.
M1-LITE: apps-only capability; independent plan/code review by
`engine_foundation_review`. Review confirmation and findings recorded below.

## Evidence and boundary

The web piano's `bindMidi` in `arsenal/web/piano.js` replaces message listeners;
it does not close the MIDI input. Native `WindowsMidi.OpenInput` instead closes,
resets and reopens on every call. `MainWindow.RefreshDevices` repeats that on
unrelated input-list changes, and reopens the output on output-list changes.
Its `Panic` also resets the output and sends all-sound-off on all channels.
These are observed code paths, not proof of the reported FL Studio driver error.

[Chromium's WinMM manager](https://chromium.googlesource.com/chromium/src/+/refs/heads/main/media/midi/midi_manager_win.cc)
retains logical ports, reindexes existing endpoints and distinguishes physical
sessions from reused handles. This supports separating subscription from device
ownership; it does not identify the backend of Daniel's installed browser.

[Microsoft's close contract](https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/nf-mmeapi-midiinclose)
requires pending input buffers to be returned before close. Our input accepts
short messages only and never prepares or queues SysEx buffers, so stop/close
can replace unconditional reset on physical release. If SysEx is added, buffer
ownership, reset/unprepare and close must be designed together.
[Callbacks must avoid multimedia API calls](https://learn.microsoft.com/en-us/previous-versions/dd798460(v=vs.85)).

[Windows MIDI Services](https://microsoft.github.io/MIDI/kb/api-back-compat/)
can provide multi-client access through existing APIs. Support depends on the
installed OS/service/API mode and driver; changing APIs alone is not a verified
fix. No service, driver or system setting will be changed here.

## Build contract

1. Portable input session owns one physical connection. Disconnect disables
   delivery immediately and retains the port; reconnect to that same port does
   not call open/start/stop/reset/close. Selecting another endpoint or explicit
   Release device performs physical cleanup. Calls are serialized by the host
   UI owner; callbacks only validate a subscription snapshot and enqueue.
2. Each physical connection has a distinct object identity; each subscription
   has a generation and its own bounded queue/overflow state. Old physical
   callbacks and queued pre-disconnect events cannot enter a resumed session.
   Driver event timestamps also reject events buffered before resume. WinMM
   timestamps have millisecond precision: the ambiguous boundary millisecond
   is deliberately discarded, which can miss a new strike within that one
   millisecond. Reconnect starts fresh; it does not reconstruct held keys.
   Wrap conversion assumes delivery lag below half the 49.7-day counter period.
   This is not proof of a particular driver's clock alignment.
   Start failures remain owned for cleanup;
   close failure retains ownership and the native callback until a successful
   retry. Disposal attempts both input and output even if one fails.
3. Enumeration refresh updates unique endpoint identities without reopening
   surviving ports. Manufacturer/product/name identify WinMM fallback endpoints,
   not guaranteed unique hardware. Ambiguous or missing endpoints pause; they
   require explicit selection/reconnect. No periodic open-failure retry loop.
4. Native and DirectX hosts expose Connect/Disconnect plus Release device.
   Status explains a disconnected port is retained. Saved pause state is honored.
   The DirectX preview remains opt-in for hardware input.
5. Input changes clear ALL local performance voices (the current NoteEngine
   shares voices across sources) and release only notes/pedals forwarded by
   this app, without a driver output reset or blanket all-sound-off. Explicit
   Panic remains available. Output changes and shutdown use the same targeted
   release. Repeated note-ons have matching release counts; failed releases stay
   pending while other releases are attempted. Normal release errors remain
   visible in the MIDI panel without escaping timer/UI handlers. Output remains
   optional and is never guessed from an input name. Targeted releases can still
   affect another producer sharing the same destination/channel/key; use a
   separate channel or keep output disabled when FL receives the keyboard itself.

## Acceptance and contraindications

Fake-driver cases must exercise idempotent connection; pause/resume; stale
callback/queue rejection; catalog reorder, removal and duplicate identity;
explicit reconnect; open/start/close failures; retryable disposal; and targeted
forwarded-note release. No fake can prove coexistence with FL Studio's driver.

After gaming, compile both hosts and run `apps/piano-desktop/Tests` and engine
tests first. Then, in a separately agreed hardware session, leave FL Studio
playing/receiving MIDI and exercise 100 logical toggles, catalog changes,
explicit release/reconnect, unplug/replug, and shutdown. Record driver-call
counts, MIDI input/output state, missed note-offs, errors and render/input stalls.
Stop at the first FL MIDI error; do not reset its driver or retry repeatedly.

Retaining a port is unsuitable when a legacy exclusive driver must be handed
to another app; use Release device. Switching keyboards still crosses a physical
driver boundary. This slice does not support SysEx or guarantee seamless
relaunches: process exit closes its ports. A persistent MIDI broker with a
versioned local protocol, ownership and recovery tests is the next step if
physical teardown still disrupts FL Studio. Do not hide that limitation behind
the logical Disconnect label.

## Validation record

M1-LITE confirmed by `engine_foundation_review` before implementation. Plan review
required per-subscription overflow isolation, latched identity uncertainty and
explicit local-reset/output-sharing boundaries; all incorporated above.

Source review caught output-release exceptions escaping normal UI/timer handlers,
undercounted repeated notes, the timestamp boundary ambiguity and nullable saved
identities. Source changes and dedicated regression cases address these findings.
The final review also required emergency reset to run after failed CC messages;
its delta was reviewed and closed. Independent source review is complete, with
no further blocker identified. This is not a compilation or execution result.

Fresh validation after gaming (2026-12-12):

- Engine CPU suite: 18/18 passed, including resource retirement and cleanup.
- Piano CPU suite: 97/97 passed, including all 21 fake-driver/sender MIDI cases.
- Scripting suite: 19/19 passed, without GPU or hardware MIDI access.
- Self-contained native build published successfully to the local test folder:
  `C:/Users/L5/AppData/Local/ArsenalPianoBuild/Testing/midi-20261212`.
- OpenGL smoke exited 0: 2,585 frames, all three camera captures, resize and
  minimized input pumping passed, zero non-finite HDR values. Its MIDI-panel
  capture was inspected. Input open/start/stop/close counters are all zero.
- DirectX debug smoke exited 0 with `passed: true`: five captures, eight presented
  resize cycles, forced graphics rebuild, exact held-pose pixel equality and
  queued note/pedal release passed. Zero validation messages, pending cleanup,
  stuck notes or pedal. Hardware MIDI disabled and all driver-call counts zero.

Receipts are under the local test folder's `checks/opengl/smoke/verification.json`
and `checks/directx/captures/verification.json`. These lifecycle captures are not
a controlled frame-rate comparison between renderers.

A separate interactive test copy was opened with copied visual preferences, Crystal
grand, KeyLab preselected but paused, and output None. `active-test.json` records
its PID/profile. The original Live Preview and FL Studio processes were left
running. Daniel was asked to perform five logical disconnect/connect cycles,
including sustained notes, before attempting physical Release device.

### Reported relaunch failure, 2026-12-12 13:01 local

Daniel reported that both applications received notes on the first launch, but
after quitting and reopening the piano, FL Studio again showed its MIDI error
while the piano still received notes. This is a reported hardware failure, not
a successful coexistence test. The exact failing call and whether FL noticed
the failure during close or subsequent open have not been established.

Read-only process and launcher inspection found a confounder: the reopened
process, PID 69192, runs `hosts/20261212-062040-a9c5b6/Arsenal Piano.exe`,
published at 06:20 UTC (01:20 local). Both original desktop shortcuts resolve
`current-host.json` to that older Live Preview host. The updated MIDI test build
was published at 12:55 local in `Testing/midi-20261212`; its process, PID 55904,
has exited. Its saved profile remains paused with no output. This does not prove
which window Daniel initially connected, nor whether the new shutdown path ran
with an open input. Do not count the report as a controlled test of the updated
build, and do not count it as evidence that full relaunch is safe.

The updated source still calls `MidiInputSession.Dispose` from window disposal,
which physically stops/closes its input. Logical subscription changes therefore
cannot by themselves guarantee safe full-process relaunch. A persistent MIDI
owner remains a possible next architecture step; it has not been implemented or
validated against this failure. Do not infer a specific driver defect from this
observation alone.

No application, service or MIDI port was restarted during investigation. FL's
available startup log ended the previous evening and contained no event for this
failure. No crash log was present in the test profile. Those absences do not rule
out a driver failure visible only inside FL.

A distinct desktop shortcut, `Arsenal Piano - MIDI Test`, now resolves directly
to the updated test executable and an isolated profile copied from current
visual preferences, initially paused with output None. Its persisted target,
arguments and settings were read back; it has **not** been launched. The local
`Testing/midi-20261212/relaunch-investigation.json` records its executable hash,
profile and observed older process. Existing desktop routes and running apps
were left unchanged. The next hardware check remains logical Connect/Disconnect
in that identified build, once FL is receiving normally; stop at the first error.
Do not use repeated physical close/reopen cycles to chase this failure.

Physical release/reconnect, unplug/replug and full relaunch remain unverified.
Changes are local and uncommitted; no GitHub publication or replacement of the
existing live executable.

### Identified test-build relaunch failure, 2026-12-12 afternoon

Daniel subsequently tested the distinct MIDI build: visualizer first, then FL;
both received notes. He reports Release/reconnect and selecting None/back worked,
but quitting and reopening that visualizer caused FL's MIDI error again. The
running test DLL and published test DLL hashes were freshly compared and matched
(`54E0AA3DB107D84231756BFAC2AF32789B51EBFE1067458B8F36CD6C363EA4D4`).
This supersedes the older-build confounder above. Do not dismiss the new report
based on the earlier shortcut diagnosis or a virtualized profile's paused flag.

The failure is associated with full process restart; neither a specific failing
driver call nor exit-versus-next-start timing is proven. In particular, reported
successful explicit Release also invokes the close path, so ordinary close alone
is not established as the cause. The original window-owned session still closes
its physical input on process disposal. The next bounded change gives that input
a separate persistent owner; see MIDI-RESTART-PLAN.md. Real FL coexistence after
this change remains unverified until a later user-controlled hardware check.
