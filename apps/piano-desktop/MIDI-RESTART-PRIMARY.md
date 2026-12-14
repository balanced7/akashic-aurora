# Independent primary half, 2026-12-12

## Findings

- CERTAIN: Physical Release and final disposal both reach the same input
  `Release` method in `Core/MidiInputSession.cs:109` and `:118`. Therefore a
  blanket assertion that any input close breaks FL contradicts Daniel's new
  successful explicit-release report. `Platform/WindowsMidi.cs:73` stops and
  closes without reset. Process teardown and initialization add behavior beyond
  that method; the exact outside failure remains unknown.
- UNCERTAIN: No trace captures FL's failure or the driver return values from the
  reported run. We cannot distinguish process exit, subsequent initialization,
  backend service bookkeeping or startup timing from this report alone.
- DESIGN: Preserve an input owner across visualizer process exit. An opt-in
  helper owns all MIDI enumeration and input WinMM calls; the visual process
  only has a bounded local pipe connection. Ordinary client detach, crash and
  reconnect must cause zero physical stop/close/open/start calls. Explicit
  Release and switching endpoints retain their existing meanings. No timers,
  sleeps or reset calls pretending to repair the hardware boundary.
- DESIGN: First slice is input-only, because the reproduced setup has output
  None. Persistent mode offers only None for output and rejects output opening.
  This prevents hidden in-process WinMM output initialization. Existing direct
  mode stays available; it is not a silent fallback from a failed helper.

## Proposed bounded design

1. A portable input-session interface lets the Windows facade use either its
   existing direct input or a broker client. The helper runs a headless command
   of the native executable before any Forms/OpenGL/DirectX initialization.
2. One helper per Windows user/logon session, one attached visualizer at a time.
   Hold a stable named mutex for its whole lifetime and a CurrentUserOnly pipe
   on both client/server, validate protocol version before operations. Pipe name
   stays stable across compatible builds; mismatches fail visibly without
   killing/replacing the existing helper. No network listener or admin service.
3. Serialized request/reply worker, bounded length-prefixed frames, finite
   timeouts, bounded MIDI batches/queues. Input callbacks enqueue only. A local
   subscription generation rejects old packets and clears all local notes on
   connection loss; no stale held-note reconstruction. Timestamp transport uses
   the existing Windows monotonic clock, not wall time or client-relative time.
4. Pipe loss detaches the subscriber and retains the input indefinitely. No
   automatic physical recovery loop. Startup may resume a healthy retained
   input; only explicit Connect may physically open if the helper has no port.
   After failure in an active client, require explicit Connect. Catalog polling
   must not silently restart a lost helper. Explicit helper-stop is available
   separately from closing the visualizer. No SysEx support in this slice.
5. Append control-only diagnostics: host PID/session/build, client attach/detach,
   input open/start/stop/close attempts and results, failures and cumulative
   counts. Never log performance notes. Helpers started for tests use a separate
   random pipe namespace and a fake driver that cannot fall through to WinMM.
6. Publish to a new test directory and a clearly labeled restart-test shortcut;
   preserve current processes, profiles and legacy shortcuts. Default startup
   of this new test is paused with output None. Do not start a real helper or
   request real MIDI during preparation.

## Acceptance and falsifiers

- Before implementation, add a failing ownership test: destroying/recreating a
  client leaves a retained fake input with one Open/Start and zero Stop/Close.
  Existing per-process session disposal should fail this desired invariant.
- CPU cases: normal detach and abrupt client death; new subscription discards old
  packets; explicit Release/switch is the only ordinary physical cleanup;
  duplicate client/host; catalog removal/reindex/duplicate identity; bounded
  overflow invalidates notes; malformed/oversized/truncated/version-mismatched
  frames; stalled peer; failed open/close; dead helper no automatic recovery;
  startup Resume cannot reopen lost hardware.
- Separate-process fake integration: terminate only a test-owned client, reconnect
  another, and prove identical live host PID/instance and unchanged hardware
  counts. Terminate only the fake host to prove visible client failure. Diagnostics
  must explicitly record hardware disabled. Run piano and engine CPU suites and
  build both UI hosts. No GPU or physical MIDI tests during implementation.
- Contraindications: exclusive drivers need explicit Release; helper crash or OS
  logout still crosses process lifetime; a mismatched version cannot be hot
  upgraded while retaining handles; other-user/elevated helpers must be rejected.
  Most importantly, software ownership tests do not prove FL coexistence. One
  later user-run real restart test is required, stopping at its first error.

## Primary references

- Microsoft `PipeOptions.CurrentUserOnly`: same user and elevation on Windows,
  https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.pipeoptions?view=net-10.0
- Microsoft `midiInClose`: queued input buffers make close fail; our driver queues
  no SysEx buffers, https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/nf-mmeapi-midiinclose
- Monotonic timestamps use QueryPerformanceCounter through Stopwatch,
  https://learn.microsoft.com/en-us/windows/win32/api/profileapi/nf-profileapi-queryperformancecounter
