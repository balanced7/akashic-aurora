# Native visual studio

Implementation contract, 2026-12-11. M1-LITE: reversible application code; no identity, IPC, MIDI ownership, or shared repository state changes. Independent review: native_review.

## Acceptance before implementation

* Instrument and finish cards render the actual native scene and shaders with synthetic notes. Visible cards animate; hover gives smoother motion, a subtle image lift and accent edge. Invisible cards and minimized windows stop requesting frames.
* A single background OpenGL context serves a bounded scene cache. Notes, camera, settings and clocks belong to each preview; previews never enumerate or open MIDI. Bitmap transfer retains only the latest frame per card. Closing releases scenes, bitmaps, timers and the GL context on its owning thread.
* Port the house VFX Bench chunk library and composer with recorded source hashes. Native Shader Studio offers the library, ordered chains, saved compositions and graphs, editable fragment shaders, uniform controls, pause, restart, image export and local save/load. Compile failures retain the running program and report compiler errors.
* Do not silently import or execute the external Shader Lab corpus. The VFX Bench and the multipass Shadertoy runtime are different systems. Native multipass/media/audio input parity and a visual graph wiring editor require separate implementation; report these boundaries explicitly.
* Verify actual animation with separated frame captures, all instrument/finish shaders, VFX techniques/compositions/graphs, invalid shader rollback, visibility/minimize suspension, bounded residency and cleanup, and main-frame timing with previews active. Existing core/key-material suites stay green. Use --no-midi throughout interactive review while FL Studio is open.

## Architecture

The UI thread creates the hidden GLFW surface, then transfers its OpenGL context to one STA worker. The worker owns all scene resources and a maximum of three active piano scenes. The main UI submits immutable requests and drains latest-frame mailboxes; it never waits for a render. A card uses the existing still until its first live frame arrives. Compilation/scene construction happen on the worker. Hover targets 24 fps, other active visible cards target 12 fps; work exceeding the budget lowers cadence instead of building a queue. Hover takes priority when more than three cards are visible. Only active cards carry the LIVE badge. A hidden sidebar submits no work. Closing signals the worker and destroys the surface on the UI thread after it exits, without blocking the performance.

The VFX studio uses the same worker implementation in its own window with one active shader preview. Source files are local, explicit user edits; compilation is explicit rather than every keystroke. The original composer resolves helpers and generates chain/graph GLSL. The desktop adapter changes only the shader version/precision declarations. The shader canvas is SDR, matching the Bench's output contract; the piano retains its existing HDR presenter.

## Contraindications

Do not create a context per card, share mutable render state with the performance, render hidden controls, open hardware MIDI for a preview, or advertise arbitrary imported shaders as protected from GPU hangs. A CPU worker cannot interrupt an executing GPU shader. Do not label static fallback art as live.

## Public release boundary

The imported Bench files are existing local repository sources, recorded with SHA256 provenance in the embedded catalog. Some legacy chunk headers reference adapted shader formulas without complete license declarations. The composer scaffold license does not establish redistribution rights for every chunk body. Audit those bodies and provide the applicable notices before public redistribution. No external Shader Lab corpus or noncommercial avatar shader was imported by this slice.
