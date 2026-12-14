# MIDI restart isolation: adversarial code review

Date: 2026-12-12. Reviewer: engine_foundation_review.
Scope: the reconciled MIDI-RESTART-PLAN.md, portable owner/protocol, named-pipe server/client, WindowsMidi adapter and both visual hosts.
Method: source inspection only. No build, test, process launch/kill, UI, graphics or MIDI operation was performed by this reviewer. Findings below describe the inspected source before corrective edits; they are not runtime reproductions.

## Blocking findings

### C01 — CERTAIN — P1: malformed protocol input can terminate the physical owner

[The per-client catch](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:105) handles IOException, cancellation, JSON and authorization failures, but not InvalidDataException. [Invalid frame lengths](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Core/MidiHostProtocol.cs:32), [a missing hello](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:94), and [repeated/out-of-order IDs](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:101) throw InvalidDataException. That type is not an IOException.

Consequently, a malformed peer escapes Serve into [Run's using-owner scope](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiHostServer.cs:71); owner disposal closes the retained input and the helper exits. An invalid transport operation therefore crosses the physical ownership boundary, contradicting the fixed-frame and retained-owner contract.

**Smallest fix:** classify InvalidDataException as a per-client protocol failure. Keep the physical owner alive while rejecting/disconnecting that peer. Audit the listener-creation boundary separately so a recoverable pipe error is not accidentally converted into retained-input teardown.

**Required regression:** retain a fake physical input, detach the normal client, then send an oversized length, a non-hello first command, and a duplicate command ID through the real pipe server. After each rejection, reattach and assert identical owner PID/instance and zero Stop/Close calls. Keep one rejected peer's client handle open while trying the next attachment; this also exercises the FirstPipeInstance/listener recreation boundary.

### C02 — CERTAIN — P2: broker Pause failures escape OpenGL UI error handling

[SelectMidiInput](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/MainWindow.cs:235), [ToggleMidiInput](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/MainWindow.cs:247) and [ReleaseMidiInput](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/MainWindow.cs:252) call DisconnectInput before entering their Try protection. Previously this was a local, non-throwing Pause. [Broker Pause](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiBrokerInput.cs:58) now issues IPC and can throw on owner death, response loss or timeout.

A helper failure between the displayed connected state and a click can reach [Program.ThreadException](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Program.cs:37), which exits the visualizer. It also skips the intended local-note reset and final MIDI-control refresh.

**Smallest fix:** protect the whole transition, including Pause. Clear local performance and refresh controls even if the remote Pause cannot acknowledge. Keep connection failure visible; do not turn it into an automatic physical reconnect. DirectX already wraps its corresponding calls in MidiAction.

**Required regression:** inject a Pause transport failure at each OpenGL action boundary. The action must return control, leave local voices released, show the failure and keep explicit recovery available. A passing owner-only fake test does not exercise these host wrappers.

### C03 — CERTAIN — P2: failed first attachment has no reachable UI recovery

[Catalog](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiBrokerInput.cs:51) marks initialized before the first hello succeeds. If the initial attempt fails while another visualizer owns the controller, during helper startup, or before any status reply, Remote remains null. Subsequent automatic catalog reads return an empty array without retry, as intended for quiet polling.

Both hosts then expose only None and disable Connect because no endpoint is selected: [OpenGL enablement](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/MainWindow.cs:263) and [DirectX enablement](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/DirectXWindow.cs:102). After the original controller exits or the helper becomes available, this visualizer has no explicit recovery action. Restarting the visualizer is the only route currently exposed.

**Smallest fix:** provide explicit attach/retry that works without a cached catalog or selected endpoint, obtains fresh authoritative status, and repopulates the UI. Keep periodic polling inert after loss. This operation must not implicitly select/open a device; only the subsequent explicit Connect may do that.

**Required regression:** first hello fails, leaving no Remote/catalog; the condition then clears. The same client and host recovery path must attach explicitly and discover retained status with no new physical Open. Also test a fresh owner with no retained device: retry may enumerate, but must not open.

### C04 — CERTAIN — P2: DirectX can keep displaying Listening after helper loss

[RefreshMidiDevices](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/DirectXWindow.cs:123) returns early when the catalog signature is unchanged and invokes MidiAction with updateStatus false. Broker transport loss deliberately retains the last known catalog, so this common path never reaches [the status-label assignment](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/DirectXWindow.cs:133). The label can indefinitely show its previous Listening/helper-alive text even though the queue was invalidated and the connection is offline.

**Smallest fix:** update connection/status state independently of catalog-list rebuilding, while preserving a specific action error until an appropriate successful recovery. The catalog signature is not a connection-state version.

**Required regression:** preserve the cached catalog, inject transport loss, then perform the ordinary refresh tick. The label must show loss/reconnect guidance without a device-list change or an extra user click.

### C05 — CERTAIN — P2: combined no-MIDI/list flags still enumerate real devices

[The list-midi branch](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Program.cs:39) directly invokes WindowsMidi.Inputs/Outputs even when [HardwareMidiEnabled](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Program.cs:11) is false due to --no-midi or a graphics diagnostic. The new host-command branch is guarded, but this existing native-enumeration route remains outside the gate.

This conflicts with the reconciled diagnostic boundary and can contaminate an otherwise isolated invocation when flags are combined.

**Smallest fix:** reject or safely handle --list-midi whenever hardware MIDI is disabled before calling the enumeration functions.

**Required regression:** --no-midi --list-midi --midi-broker, and a graphics diagnostic combined with --list-midi, must perform zero native enumeration and zero helper launch/attach calls.

## Confirmed source properties and remaining acceptance

**C06 — CERTAIN.** The main retention path is present: [Detach](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Core/MidiInputOwner.cs:75) pauses and drops attachment without disposing input; [client Dispose](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiBrokerInput.cs:162) cancels/disposes only its transport; [explicit stop](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Core/MidiInputOwner.cs:60) sets StopRequested only after successful physical release. Failed owner operations return the resulting generation/retained status, and [the client applies that status](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/MidiBrokerInput.cs:89) before raising the command error. These are source observations, not execution results.

**C07 — CERTAIN.** Persistent mode excludes ordinary output enumeration and rejects physical output selection at [adapter enumeration](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/WindowsMidi.cs:105) and [OpenOutput](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Platform/WindowsMidi.cs:162). The normal no-MIDI visual-host selection is gated through [UseMidiBroker](C:/Users/L5/.codex/worktrees/6101/AI-Setup/apps/piano-desktop/Program.cs:9). C05 concerns the separate explicit list route.

**C08 — DESIGN.** In addition to the fixes above, retain real fake-process acceptance for a lost reply after successful Connect/Release, failed Close followed by helper-stop retry, client death while a note-off is queued, local/remote overflow and stale-epoch rejection, and concurrent launchers/first-instance races. Assert owner identity and native call counts, not merely successful reattachment. A startup Resume must never create a new physical input. A timed-out action has an unknown outcome until fresh status is obtained; no test should treat timeout as proof that no native work occurred.

## Review verdict

Source review is blocked on C01–C05 in the inspected revision. The ordinary retention path is directionally consistent with the contract, but transport and host failure boundaries need the listed fixes and regression evidence. No claim of FL coexistence, runtime correctness, or executed validation is made here.
