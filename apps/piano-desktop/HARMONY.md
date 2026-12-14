# Native harmony — 0.5.0 build specification

## Charter

Fence-lite: build the approved chord and phrase-mode upgrade in the native app, preserving MIDI, visuals and the 0.4.0 rollback. Additive settings and analysis have a clean revert; no trust boundary or shared protocol changes.

## Inputs

- `Runtime/instruments.mjs`, `Graphics/CollectionScene.cs`, `MainWindow.cs`
- `Core/Settings.cs`, `Core/NoteEngine.cs`, `UI/MainWindow.Ui.cs`
- `arsenal/web/piano/chordread.js`, `arsenal/web/piano/spell.js`, `arsenal/web/piano/boundary.js`
- `tests/theory_chordread.test.mjs`, `tests/piano_spell.test.mjs`, `tests/fixtures/theory/scale_cases.json`
- `research/in-flight/piano-theory-nextgen-2026-09-14/design-engine.md`

## The question

Can the native app explain chords and recognise likely modes in live runs without presenting ambiguous notes as certain, confusing pedal carryover with a new chord, or spending the rendering budget on musical analysis?

## Output contract and acceptance

1. Reuse the proven chord reader and speller. Preserve alternatives, ambiguity, omissions and possible rootless readings. Display compact symbols and explicit quality names, spelled notes and interval degrees. Support major/minor, augmented, diminished/half-diminished, sus, sixth/seventh, add/extended/altered and slash forms. Do not fabricate an exact root or quality when the evidence is incomplete.
2. Analyse ordered MIDI events in a dedicated worker with its own isolated V8 runtime. Bound the queue, phrase history, evaluation rate and published payload. The render thread reads immutable results and never waits for analysis. Reset on panic/input discontinuity; fail visibly and keep music/rendering working if analysis fails. Preserve the result across instrument switches.
3. Offer Notes and Pedal chord boundaries. Pedal mode reuses the existing latch: a new attack over released pedal-held notes retains the prior chord until the relevant pedal lift. Group rapid attacks before naming; never delay MIDI playback or key illumination. Treat fresh melody attacks as a brief provisional change before accepting a new held harmony.
4. Rank recent phrases against seven diatonic modes, major/minor pentatonic, blues, harmonic minor and melodic minor. Provide Auto or locked tonic, and Auto or explicit major/minor key for spelling/chord context. Use note duration, repeated/resting tones, bass/harmony and time decay; a first note alone is insufficient tonic evidence. Show candidates for incomplete phrases, require distinguishing tones for a settled mode, tolerate light chromatic passing notes, and clear stale results after silence. Keep mode evidence independent from its own inferred chord prior.
5. Add a native Harmony tab and compact header summary: chord symbol/full name, confidence expressed as words rather than probability, alternatives, formula/actual notes, mode with heard characteristic degrees, and a fading phrase trail. Preserve the existing three pages and their layout. New preferences receive safe defaults and round-trip through existing version-1 settings.
6. Register tests before implementation: chord families across all 12 roots and inversions, omitted/rootless/ambiguous voicings; rolled attacks, channel sustain and legato pedal carryover, short taps/retriggers, panic and queue recovery; modes across all 12 tonics, distinguishing-note absence, identical pitch sets with uncertain tonic, passing notes, phrase changes and silence. Exercise the actual bundled runtime and native worker/UI seam, not only helper functions. Run existing core/collection/theme tests and chord/spelling regressions.
7. Inspect native Harmony images at standard and minimum window sizes, verify settings persistence and all-instrument switching. Measure analysis time separately from rendering. Sustained 4K Ultra p95 frame interval must remain below 16.7 ms on this RX 9070 XT; report the actual numbers, delays and limitations. Package 0.5.0, test it outside the checkout, install side-by-side, and preserve the user's settings file until their normal next save. No GitHub publication in this slice.

Contraindications: do not rewrite the shared chord grammar merely to force a preferred answer in an ambiguous case; correct native context/presentation first. Do not claim a mode from pitch-class fit alone or convert heuristic scores to calibrated probabilities. If analysis backpressure affects MIDI or frame delivery, isolate/reduce analysis work before adding display effects.

Reference: [Tonal chord detection](https://tonaljs.github.io/tonal/docs/groups/chord-detection/) documents ranked alternatives and omissions; [scale detection](https://tonaljs.github.io/tonal/docs/groups/scales/) distinguishes fit/exact matching and tonic. These inform acceptance; no new external runtime service or library is required.

## Independent review reconciliation

The independent native review agreed with M1-LITE and identified five gaps. The implementation will use channel-owned released notes to acquire and release pedal latches; an unrelated channel's pedal cannot release or prolong them. Analysis overflow resets only analysis, advances its generation, and reseeds from a producer-owned MIDI state snapshot. Publication checks generation and configuration revision, including panic and disposal. Events retain arrival order, with a monotonic analysis clock even when playback timestamps arrive behind live input.

Limits: 2,048 queued events, 256 phrase notes over 12 seconds, 48 displayed trail notes, 3 alternative chords/modes, 32 KiB published JSON, chord evaluation at most 20 Hz, mode evaluation at most 5 Hz. Group attacks for 90 ms (cap a roll at 250 ms); accept a stable melody addition after 300 ms. These are analysis delays only. A 50 ms maintenance tick expires quiet phrases; eight seconds without any physically held key clears the phrase, regardless of pedal. A 500 ms script deadline faults analysis visibly. Shutdown interrupts script execution and waits at most 750 ms; a background worker never keeps the application alive. No stale result may publish after invalidation.

Independent phrase tests use ordered notes without an externally supplied chord root or key. Explicit spelling key is context only; it does not establish mode tonic. The previous render-time `Theory.detect` path will be removed entirely. The tests cover a throwing/stalled evaluator, generation races, overflow, and native worker shutdown in addition to musical fixtures.

## Implementation review resolutions

The independent code review found and reproduced four issues: preference changes erased the phrase; repeated release messages lengthened physical note durations; a held-note retrigger could look like a silent boundary; and the parser's canonical `m(maj7)` base needed its full quality name. All four received focused regression checks. Configuration now has a separate revision from the MIDI stream generation and retains both phrase history and pedal latches. Explicit minor-major ninth names and compound 9/11/13 degree labels are covered as well.

Staccato triads can end before the 90 ms group resolves. A physically overlapping chord remains available for up to 350 ms after its attack and is labeled **Recent**; the actual sounding, held, MIDI and visual states stay released. The hold records simultaneous held notes, never a union of sequential melody attacks, and starts fresh after all fingers are lifted.

The stalled-script drill exposed a ClearScript integration detail: its continuation timer wraps Execute/Evaluate, not the Invoke path used here. A host watchdog now invokes the documented thread-safe Interrupt method, with all other engine operations owned by the worker. The native infinite-loop and close-during-execution drills verify the actual cancellation path. See [the 7.5.1.1 source](https://github.com/ClearFoundry/ClearScript/blob/7.5.1.1/ClearScript/V8/V8ScriptEngine.cs).
