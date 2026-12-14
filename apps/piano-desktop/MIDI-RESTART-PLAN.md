# MIDI restart isolation build contract, 2026-12-12

Full M1: introduces an IPC ownership boundary. Independent halves are
`MIDI-RESTART-PRIMARY.md` and `MIDI-RESTART-REVIEW.md`, answering
`MIDI-RESTART-BRIEF.md`. Both were saved before cross-reading. Primary frozen
SHA256: 9B0B33F896E3EA3CEA889D7F37E4F6AB1C8CE108509C6CAA68B87306CCE0494F.
These are local review records, not a Git publication or hardware acceptance.

## Reconciliation

All cited implementation paths and line numbers were checked against existing
files before reading the review conclusions; none was invalidated. The primary
explicitly corrected its Release/Dispose line references before freezing.

- CONVERGED: explicit Release uses the same input cleanup as disposal. The new
  successful Release/reconnect report rules out claiming that every input close
  causes FL's failure. The exact external defect remains unknown. Keep that
  distinction in documentation and user-facing claims.
- CONVERGED: retain one headless input owner across disposable visual clients;
  no close/reopen on ordinary UI exit, crash or resubscription. Input-only mode
  must also prevent output enumeration/opening in the UI process. Opt-in test
  mode, no direct-WinMM fallback, no OS configuration changes.
- COMPLEMENTARY: reviewer requires command instance/epoch checks, sequence-gap
  detection, single-controller behavior, logon/elevation boundary checks, bounded
  I/O and clear acknowledgement ambiguity. Adopt these before implementation.
- COMPLEMENTARY: account for inherited job objects. Test the real child launch
  with fake MIDI and actual client-process exit; don't equate CreateProcess with
  proven independent lifetime. No automatic kill/replacement on timeouts.
- COMPLEMENTARY: retain failed physical-close ownership; helper-stop must fail
  without exiting if release did not succeed. Adopt explicit stop independent
  of ordinary visualizer exit.
- DIVERGENT: dedicated executable versus headless app mode. Use a mode branching
  before Forms/rendering/V8 initialization for this bounded slice, as allowed by
  both halves. Measure fake helper lifetime. A dedicated executable remains a
  packaging refinement, not a premise of the initial ownership invariant.

## Implementation and checks

1. Add a portable input-session interface and a driver-free retained-owner state
   machine. First pin a failing test for a disappearing client: current disposal
   closes its port; required detach must preserve it. The same production owner
   state machine is then exercised with fake native ports, including failed close,
   stale epochs, device identity changes and output exclusion.
2. Add fixed typed request/reply frames, protocol 1, maximum 64 KiB, maximum 256
   events per batch and 4,096 queued events. Commands carry owner instance and
   expected subscription generation; events carry monotonic time, generation and
   ordered sequence. Unknown commands, malformed/truncated frames and version or
   epoch mismatch do not invoke the driver. Overflow pauses delivery and reports
   loss; fresh explicit Connect is required and the hardware remains retained.
3. One helper per product/current Windows logon, stable across build/profile
   paths; one attached controller. Hold a mutex through all serving and cleanup.
   CurrentUserOnly pipes on both sides enforce account/elevation; server verifies
   the impersonated client's logon SID before accepting protocol commands. The
   client checks the kernel-reported server PID and process-token logon SID, and
   compares that PID with each reply. Native TokenLogonSid is required because
   WindowsIdentity.Groups intentionally excludes logon-ID groups. Use
   only local `.` pipe clients. No network, admin service, scheduled task or
   executable/file-path command in the protocol. Same-user malicious programs
   are outside binary authentication guarantees.
4. Headless `--midi-host` branches before visual initialization. It opens no
   device on startup. Ordinary EOF/client death pauses subscriptions and leaves
   the helper/port alive. Explicit Release or select/switch performs hardware
   work. Explicit helper stop releases first; failures remain alive/retryable.
   Owner/native-call trace is bounded, contains control transitions and counts,
   never performance notes, and runs outside callbacks.
5. Opt-in `--midi-broker` makes both UI hosts use the pipe client and offers output
   None only. A background worker polls a bounded batch every 4 ms while listening
   (a scheduling target, not a claimed latency bound), less often while paused.
   Device enumeration and control responses are also served by the helper.
   No-MIDI/graphics diagnostics instantiate the existing zero-open path and must
   never start or attach to a real helper. Normal input callbacks only enqueue.
6. The existing helper's retained selection is authoritative on attachment.
   Saved unpaused startup can only Resume that healthy retained input. It cannot
   physically reopen a missing/lost owner; explicit Connect is required. After
   transport loss, clear local held voices via queue invalidation, show the error,
   and make automatic catalog polling inert. Explicit Connect may recover;
   timed-out physical commands are never automatically replayed.
7. Fake integration uses the actual server and client with an isolated random
   namespace, no hardware driver reachable. Test graceful client disposal, abrupt
   client process death, repeated reconnects with identical host identity/native
   counts, duplicate owners/controllers, helper death, malformed/stalled peers,
   and startup Resume refusing new opens. Preserve timestamps and reject old
   generations. Kill only processes created by the isolated test harness.
8. Run engine/piano/scripting CPU suites and compile/publish the Windows app.
   Independently review source and failure tests. Publish a new test folder with
   canonical physical executable/profile paths (packaged AppData redirection
   must not create ambiguous launch profiles) and a distinct shortcut. Do not
   launch it or alter the current live test/FL processes. No GPU/hardware check
   is part of this preparation. Record unverified UI rendering explicitly.

## Limits and hardware acceptance

This removes visualizer-process teardown from input ownership; it does not prove
which driver/FL call was failing or guarantee coexistence. Output passthrough,
SysEx and multiple simultaneous visualizers are excluded from persistent mode.
Exclusive devices still require Release. Owner crashes, OS logout, hardware
unplug and explicit shutdown still cross the physical lifetime boundary. A
blocked unmanaged driver call cannot be safely cancelled by an IPC timeout.
Incompatible helpers cannot be silently upgraded while holding a device.

No live processes or MIDI ports will be changed during this slice. Later hardware
acceptance records FL reception before visualizer exit, after exit before reopen,
and after reattachment, plus stable helper PID/instance and native-call counts.
Stop at the first failure. Source tests and process receipts are never reported
as proof of real FL coexistence.

## Validation record

2026-12-12: implementation is compiled and locally packaged for a user trial;
real FL coexistence is **not verified**. Source remains local/uncommitted.

- RED: the old per-window owner test observed open=1/start=1/stop=1/close=1
  after client disposal; desired detach requires stop=0/close=0.
- Final piano suite: **113/113**, exit 0, no warnings. It includes 100 portable
  owner detach/resume cycles, 30 actual named-pipe subscription restarts, normal
  child-process exit and forced child-job termination with an already independent
  fake owner. All retain the same PID/instance with open=1/start=1/stop=0/close=0.
  Tests use random namespaces and injected fake devices only.
- Failure drills pass: malformed lengths/JSON/handshakes, duplicate/reordered
  command IDs, wrong versions, stalled peers, stale instance/generation/device,
  duplicate helper/client, lost release acknowledgement, failed release, queue
  overflow, catalog changes, helper death and explicit recovery. Passive polling
  never resurrects a dead helper. Timestamp/data transport is checked.
- Process launcher uses suspended CreateProcess with mandatory breakaway, checks
  that no enclosing job remains, then resumes. The execution tool's outer job
  forbids full escape. Both ordinary and nested forbidden-job probes correctly
  reject before fake-owner entry. **Successful independent helper creation from
  an unrestricted desktop launch remains unverified.** The child-exit tests
  instead prestart their fake owner outside the client-only job; they are proof
  of retained-owner lifetime, not proof of unrestricted launch success.
- Engine suite: **18/18**, including 7,200 independently projected corners.
  Scripting suite: **19/19**, no graphics context or MIDI device. The first scripting
  invocation omitted its required asset-root argument and failed before tests;
  rerunning the documented command with `apps/piano-desktop/Assets` passed.
- Windows Release build: **0 warnings, 0 errors**. Self-contained win-x64 folder
  publication succeeded. No GPU rendering or UI inspection was run this turn.
- Published app `--no-midi --midi-broker --list-midi` returned exit 0 with
  hardwareEnabled=false and empty device arrays. The additional diagnostic-list
  check was deferred by the game guard (Overwatch, exit 2). The remaining helper
  rejection invocation was not run after that detection. No guard was bypassed.

Review corrections are in MIDI-RESTART-CODE-REVIEW.md and
MIDI-RESTART-IPC-REVIEW.md. The initial tests also caught two runtime issues:
the managed group API hid logon SIDs, and a broken pipe required Disconnect even
though IsConnected was false. Both corrections pass the fake-process suite.
Rejected-handshake/stop replies now have a bounded peer-close wait so disconnect
cannot discard the reply before the client reads it. The first pipe instance is
held across clients to preserve the namespace reservation.

Relevant implementation references:

- [WindowsIdentity group filtering](https://source.dot.net/System.Security.Principal.Windows/System/Security/Principal/WindowsIdentity.cs.html)
- [Pipe connection and disconnect states](https://github.com/dotnet/runtime/blob/main/src/libraries/System.IO.Pipes/src/System/IO/Pipes/NamedPipeServerStream.cs)
- [Nested job restrictions](https://learn.microsoft.com/en-us/windows/win32/procthread/nested-jobs)

Test artifact: `%LOCALAPPDATA%\ArsenalPianoBuild\Testing\midi-restart-20261212`
as resolved by launch-paths.ps1 to the Codex package's physical LocalCache directory.
The distinct desktop shortcut **Arsenal Piano - MIDI Restart Test** stores physical
executable and profile paths, `--midi-broker`, and a separate copied visual profile
with InputPaused=true and output None. Shortcut and settings were read back.
`restart-test.json` beside the executable records paths, hashes, checks and limits.
It has not been opened interactively and no real MIDI helper has been launched.

Live FL PID 64648 and original test piano PID 30836 were left untouched. No
hardware enumeration/open/close, service/driver changes or live-app restart was
performed. Later user test: start with the old visualizer closed; launch this
distinct shortcut, connect input, then establish FL reception. Close only the
visualizer, check FL before reopening, then reopen this same shortcut. Record
whether the helper PID stays the same and whether FL still receives; stop on
the first failure. Do not repeatedly release/reopen hardware to chase an error.
