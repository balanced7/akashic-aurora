# CHARTER

Full M1 design/diagnosis review: identify the evidence boundary and a testable way
to preserve piano MIDI input across visualizer process restarts without disrupting
FL Studio, including the local IPC ownership boundary if one is introduced.

# INPUTS

- `apps/piano-desktop/MIDI-LIFECYCLE-PLAN.md`
- `apps/piano-desktop/Platform/WindowsMidi.cs`
- `apps/piano-desktop/Core/MidiInputSession.cs`
- `apps/piano-desktop/Core/MidiQueue.cs`
- `apps/piano-desktop/MainWindow.cs`
- `apps/piano-desktop/DirectXWindow.cs`
- `apps/piano-desktop/Program.cs`
- `apps/piano-desktop/Tests/MidiLifecycleChecks.cs`
- `docs/method-baseline-2026-07.md`

No broker implementation currently exists. Proposed broker claims must be tagged
DESIGN, not cited as existing code. Latest report supersedes the older-build
confounder in the lifecycle plan: Daniel launched the updated MIDI test before
FL, both received notes; Release/reconnect and None/back worked; closing and
relaunching the updated test caused FL's MIDI error. Current executable DLL hash
matches the published MIDI test DLL (54E0AA3DB107D84231756BFAC2AF32789B51EBFE1067458B8F36CD6C363EA4D4).
Exact failing call and whether FL failed during exit or next startup are unknown.

# RULES OF ENGAGEMENT

Independent halves before reconciliation. Reviewer examines source lifecycle and
tries to refute the proposed need for process separation; primary independently
defines process/transport invariants and executable acceptance. Save each half
before reading the other's. No app launch/kill, device enumeration/open/close,
driver/service changes, graphics activity, or live MIDI tests. CPU-only fake
transport tests are permitted after reconciliation. Do not consume bus cursors.
Use M1-CF verdict tags and existing path/line references for implementation claims.

# THE QUESTION

What differs between the successful in-process Release/reconnect and the failed
full quit/relaunch, what can we legitimately conclude, and what smallest robust
change can prevent visualizer restarts from tearing down the MIDI owner while
keeping explicit device release and clear failures available?

# OUTPUT CONTRACT

Reviewer writes `apps/piano-desktop/MIDI-RESTART-REVIEW.md`; primary writes
`apps/piano-desktop/MIDI-RESTART-PRIMARY.md`. Each contains tagged findings,
contraindications, bounded architecture and falsifying tests. Reply with the
path only until primary has saved its half. Root verifies citations, reconciles
into `apps/piano-desktop/MIDI-RESTART-PLAN.md`, then implements and requests a
bounded code review. This is no claim of FL coexistence without hardware evidence.
