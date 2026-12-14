# MIDI helper IPC counter-check

Date: 2026-12-12. Reviewer: native_review. Tier: full M1, confirmed: this slice introduces a local IPC authentication and resource-ownership boundary.

This is an independent source counter-check of `MIDI-RESTART-PLAN.md`, the production server/client/protocol/entry point, and adjacent retained-owner and fake-owner tests. No application/helper process, build, test executable, hardware, service, or GPU operation was started. The only code execution beyond file inspection was querying the local runtime's exception inheritance. Only this review document was written. Runtime acceptance remains the primary author's responsibility.

## Verdict

Do not accept the lifetime invariant yet. One definite connection-error bug can terminate the owner and release its retained input. The reciprocal logon boundary and inherited-job lifetime also need resolution or narrower claims plus explicit evidence.

## IPC-1 — P1: malformed input disposes the retained owner

**Verified source defect.** [MidiHostServer.cs:105](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:105) catches `IOException`, cancellation, JSON and authorization errors, but not `InvalidDataException`. The local runtime reports `InvalidDataException.BaseType == System.SystemException`; it is not an `IOException`.

[MidiHostProtocol.cs:32](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Core/MidiHostProtocol.cs:32) throws that exception for an invalid length, and server lines 94/101 throw it for a missing handshake or repeated/out-of-order command ID. Those errors escape `Serve`; the `using var owner` at [MidiHostServer.cs:71](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:71) then disposes the physical input session. A bad peer therefore crosses the hardware lifetime boundary instead of losing only its subscription.

Minimum correction: treat `InvalidDataException` as a per-connection rejection, preserving the owner. Exercise the actual server after retaining a fake port: oversized/zero/negative length; JSON `null`; non-hello first request; duplicate and decreasing IDs after hello. Reattach after each and require identical instance/PID, one Open/Start, and zero Stop/Close. Standalone `MemoryStream` parser rejection does not cover this cleanup path.

## IPC-2 — P2: the logon check is one-way

**Verified source gap; no alternate-token process was launched.** The server checks its peer's impersonated logon SID before executing commands. The client at [MidiBrokerInput.cs:110](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiBrokerInput.cs:110) checks only `CurrentUserOnly`, then sends hello. The reply PID is accepted merely when positive at line 136. It is not bound to the actual server process or its logon.

Microsoft documents `CurrentUserOnly` as checking account and elevation, not logon-session identity. A logon-derived name separates normal endpoints, but does not authenticate a server that deliberately creates that name. Thus the implementation does not establish a reciprocal same-logon guarantee. This is separate from authenticating a particular binary against malicious programs in the same permitted logon, which the plan correctly excludes.

Minimum correction if reciprocal logon isolation is intended: get the connected pipe's server PID from the OS, verify its token logon SID before hello, fail closed on inspection failure, and bind the reply PID to that verified PID. Alternatively explicitly narrow the client-side guarantee and document why cross-logon server substitution is outside the chosen threat model; do not report it as tested same-logon authentication.

Primary references: [PipeOptions](https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.pipeoptions?view=net-10.0), [GetNamedPipeServerProcessId](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getnamedpipeserverprocessid).

Required fake-only evidence: expected logon/elevation succeeds; different logon and elevation fail before owner/catalog execution; an inconsistent claimed PID is rejected. Pure policy tests are useful but do not substitute for the Windows identity seam. If alternate-token execution is unavailable, report that gap explicitly.

## IPC-3 — P1 acceptance gap: launch independence is not enforced against inherited jobs

**Verified launch mechanism; conditional failure is documented by Windows, not reproduced here.** [MidiHostServer.cs:25](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:25) starts the current executable with ordinary `Process.Start`. There is no job-membership check or controlled breakaway. A parent in a kill-on-close job can therefore give the helper that same lifetime coupling. `CreateNoWindow` and disposing the `Process` wrapper do not establish independent ownership.

The plan already requires an inherited-job drill. Run the actual production launch mechanism with fake hardware under a controlled kill-on-close job, then close only the test-owned job handle/client. Require the helper to survive with unchanged owner instance and native counts, or fail before hardware can be opened with a clear unsupported-launch error. A normal child surviving ordinary parent exit does not falsify this case. Do not kill or replace an existing real owner to test recovery.

Primary reference: [Windows job objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects), especially inherited membership and `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`.

## Additional required connection/lifecycle drills

- Keep a timed-out client's pipe handle open while reconnecting. The server currently recreates a `FirstPipeInstance` stream outside the connection catch at [MidiHostServer.cs:81](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:81). Verify that a stale client handle cannot turn listener recreation failure into owner disposal. This is a missing test, not a reproduced platform failure.
- Hold a valid controller while starting a second helper and controller. The second helper must exit before `createOwner`; the second controller must not pause or steal the first subscription. Repeat around handshake loss and server reconnect boundaries.
- Stall both before hello and after hello, including a reader that stops consuming replies. Each deadline must discard the client, retain the physical port, and allow a later healthy attachment.
- Drop acknowledgement after an explicit Connect/Release has entered fake native code. Query status on the next explicit attachment; require no automatic physical replay. Failed close followed by helper Stop must leave the owner alive and retryable.
- Check every graphics/no-MIDI route with `--midi-broker` and with helper-control flags: zero helper launch/attachment/native calls. Test the real process routing, not only `HardwareMidiEnabled` in isolation.

## Positive source findings and limits

- The singleton is acquired before owner/driver construction and held by the original `Run` thread through serving and cleanup. The duplicate-helper path exits before `createOwner`.
- Pipes are local clients (`.`), typed and length-bounded; reads/writes have deadlines. Server authentication precedes owner execution. Control commands validate owner instance, generation and retained-device identity.
- Headless helper dispatch precedes Forms/render/V8 initialization. Real helper startup constructs an unopened input driver; physical input opens only on explicit Connect. Startup Resume cannot create a missing retained port. Persistent output enumeration/opening is excluded by the WindowsMidi facade.
- Ordinary client transport failure reaches `Detach`, which pauses the subscription without releasing the retained port. Explicit Stop sets its stop flag only after Release succeeds. The broker has no direct-WinMM fallback and does not automatically reconnect after loss.
- These are source observations. No result here proves real FL Studio coexistence, actual alternate-token rejection, process independence, or fake integration acceptance.
