using Arsenal.Piano.Core;

static class MidiLifecycleChecks
{
    static readonly MidiEndpoint a = new(0, "Keys", "vendor:keys"), b = new(1, "Pads", "vendor:pads");
    static readonly int note = NoteEngine.Pack(0x90, 60, 100);
    static void Check(bool value, string why) { if (!value) throw new Exception(why); }
    static Exception Reject(Action action)
    {
        try { action(); } catch (Exception error) { return error; }
        throw new Exception("Expected a failure");
    }
    sealed class Driver : IMidiInputDriver
    {
        public readonly List<Port> Ports = [];
        public int Opens;
        public bool FailOpen, FailStart;
        public int CloseFailures;
        public IMidiInputPort Open(MidiEndpoint device, Action<int, double> receive)
        {
            Opens++;
            if (FailOpen) throw new IOException("open failed");
            var port = new Port(receive) { FailStart = FailStart, CloseFailures = CloseFailures };
            Ports.Add(port);
            return port;
        }
    }
    sealed class Port(Action<int, double> receive) : IMidiInputPort
    {
        public bool FailStart, Closed;
        public int Starts, Closes, CloseFailures;
        public void Emit(int data, double time) => receive(data, time);
        public void Start()
        {
            Starts++; Emit(note, 0); // Driver can call back synchronously during Start.
            if (FailStart) throw new IOException("start failed");
        }
        public void Dispose()
        {
            if (Closed) return;
            Closes++; Emit(note, 100); // Close/Stop can also deliver pending messages.
            if (CloseFailures-- > 0) throw new IOException("close failed");
            Closed = true;
        }
    }

    public static void Register(Action<string, Action> test)
    {
        test("MIDI 100 disconnect/reconnect cycles reuse one started physical input", () => {
            var driver = new Driver(); double now = 0;
            using var session = new MidiInputSession(driver, () => now);
            session.Connect(a);
            for (int i = 0; i < 100; i++) {
                session.Pause(); now++;
                driver.Ports[0].Emit(note, now);
                Check(!session.Queue.TryRead(out _), "Paused subscription received a note");
                session.Connect(a); session.Connect(a);
                driver.Ports[0].Emit(note, now);
                Check(session.Queue.TryRead(out var packet) && packet.Generation == session.Generation, "Resumed input lost its note");
            }
            Check(driver.Opens == 1 && driver.Ports[0].Starts == 1 && driver.Ports[0].Closes == 0, "Logical switch touched the driver");
            session.Release(); session.Release();
            Check(driver.Ports[0].Closes == 1 && session.Retained == null, "Explicit release did not close exactly once");
        });
        test("MIDI paused callback queue and overflow cannot contaminate a resumed subscription", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a);
            var capturedQueue = session.Queue; int generation = session.Generation;
            session.Pause(); session.Connect(a);
            // Deterministically complete the enqueue side of a callback that captured
            // its immutable subscription before Pause, after the new one is installed.
            for (int i = 0; i < 5000; i++) capturedQueue.Enqueue(new(note, 0, generation));
            Check(capturedQueue.Overflowed, "Fixture did not overflow old delivery");
            Check(!session.Queue.Overflowed && !session.Queue.TryRead(out _), "Old delivery poisoned the new queue");
            driver.Ports[0].Emit(note, 0);
            Check(session.Queue.TryRead(out var fresh) && fresh.Generation != generation, "Fresh event lost");
        });
        test("MIDI reconnect rejects delayed old timestamps and accepts fresh events", () => {
            var driver = new Driver(); double now = 0;
            using var session = new MidiInputSession(driver, () => now);
            session.Connect(a); session.Pause(); now = 10; session.Connect(a);
            driver.Ports[0].Emit(note, 9.9); driver.Ports[0].Emit(note, double.NaN);
            Check(!session.Queue.TryRead(out _), "Buffered pre-resume event resurrected a note");
            driver.Ports[0].Emit(note, 10.1);
            Check(session.Queue.TryRead(out _), "Fresh post-resume event rejected");
        });
        test("MIDI old physical callback cannot deliver into replacement input", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a); session.Connect(b);
            driver.Ports[0].Emit(note, 100);
            Check(!session.Queue.TryRead(out _), "Old physical session was accepted");
            driver.Ports[1].Emit(note, 100);
            Check(session.Queue.TryRead(out _), "Replacement physical session was rejected");
        });
        test("MIDI driver millisecond clock handles wrap and delayed delivery", () => {
            const double start = 100, wrap = 4294967.296;
            Check(Math.Abs(MidiTimestampClock.FromMilliseconds(1250, start, start + 2) - (start + 1.25)) < 1e-8, "Callback delivery replaced event time");
            Check(Math.Abs(MidiTimestampClock.FromMilliseconds(4, start, start + wrap + .01) - (start + wrap + .004)) < 1e-8, "Counter wrap was not unwrapped");
            Check(Math.Abs(MidiTimestampClock.FromMilliseconds(uint.MaxValue, start, start + wrap + .01) - (start + wrap - .001)) < 1e-8, "Delayed pre-wrap event moved to the next period");
        });
        test("MIDI resume discards the ambiguous boundary millisecond, then accepts fresh data", () => {
            var driver = new Driver(); double now = 0;
            using var session = new MidiInputSession(driver, () => now);
            session.Connect(a); session.Pause(); now = 10.0005; session.Connect(a);
            driver.Ports[0].Emit(note, MidiTimestampClock.FromMilliseconds(10000, 0, 10.0008));
            Check(!session.Queue.TryRead(out _), "Ambiguous boundary event replayed");
            driver.Ports[0].Emit(note, MidiTimestampClock.FromMilliseconds(10001, 0, 10.0012));
            Check(session.Queue.TryRead(out _), "First unambiguous millisecond lost");
        });
        test("MIDI catalog reindex and unrelated devices preserve subscription and handle", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a); int generation = session.Generation;
            var moved = a with { Id = 7 };
            session.ObserveCatalog([b, moved]); session.Connect(moved);
            Check(session.Listening && session.Generation == generation && driver.Opens == 1 && driver.Ports[0].Closes == 0, "Catalog refresh reopened input");
        });
        test("MIDI observed disappearance requires explicit physical reconnect even after return", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a); session.ObserveCatalog([b]); session.ObserveCatalog([a, b]);
            Check(!session.Listening && session.NeedsReconnect && driver.Opens == 1, "Reappearance silently resumed stale handle");
            session.Connect(a);
            Check(session.Listening && driver.Opens == 2 && driver.Ports[0].Closes == 1, "Explicit reconnect reused invalidated port");
        });
        test("MIDI duplicate fingerprint fails closed until explicit selection", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a); var duplicate = a with { Id = 2 };
            session.ObserveCatalog([a, duplicate]);
            Check(!session.Listening && session.NeedsReconnect, "Duplicate identity guessed an endpoint");
            Check(MidiEndpoint.Saved([a, duplicate], a.Identity, a.Name) == null, "Saved fingerprint silently chose a duplicate");
            Check(MidiEndpoint.Saved([a, duplicate], "", a.Name) == null, "Saved name silently chose a duplicate");
            session.ObserveCatalog([a]); session.Connect(a);
            Check(driver.Opens == 2, "Ambiguity latch was cleared by a later unique catalog");
        });
        test("MIDI persisted identity distinguishes same-name endpoints and pause survives save", () => {
            var other = a with { Id = 3, Identity = "another-vendor:keys" };
            Check(MidiEndpoint.Saved([a, other], a.Identity, a.Name) == a, "Identity did not distinguish same names");
            Check(MidiEndpoint.Saved([a, other], "", a.Name) == null, "Legacy ambiguous name was guessed");
            var settings = new Settings { Input = a.Name, InputIdentity = a.Identity, InputPaused = true, OutputIdentity = b.Identity };
            var restored = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
            restored.Validate();
            Check(restored.InputPaused && restored.InputIdentity == a.Identity && restored.OutputIdentity == b.Identity, "Pause/identity lost in settings");
        });
        test("MIDI open failure leaves no active or retained connection", () => {
            var driver = new Driver { FailOpen = true }; using var session = new MidiInputSession(driver, () => 0);
            Reject(() => session.Connect(a));
            Check(!session.Listening && session.Retained == null, "Failed open retained an active session");
            driver.FailOpen = false; session.Connect(a);
            Check(session.Listening, "Explicit retry could not connect");
        });
        test("MIDI null persisted device names and identities normalize before refresh", () => {
            var settings = System.Text.Json.JsonSerializer.Deserialize<Settings>("{\"Input\":null,\"Output\":null,\"InputIdentity\":null,\"OutputIdentity\":null}")!;
            settings.Validate();
            Check(settings.Input == "" && settings.Output == "" && settings.InputIdentity == "" && settings.OutputIdentity == "", "JSON null survived validation");
            Check(MidiEndpoint.Saved([a], settings.InputIdentity, settings.Input) == null, "Empty settings selected hardware");
        });
        test("MIDI failed Start and Close keep owner until successful explicit retry", () => {
            var driver = new Driver { FailStart = true, CloseFailures = 1 };
            using var session = new MidiInputSession(driver, () => 0);
            var error = Reject(() => session.Connect(a));
            Check(error.Message == "start failed" && error.Data["Cleanup failure"] is IOException, "Cleanup obscured original failure");
            Check(!session.Listening && session.Retained == a && session.NeedsReconnect, "Failed close lost owner");
            Check(!session.Queue.TryRead(out _), "Start/Stop callback leaked during failure");
            session.Release();
            Check(driver.Ports[0].Closed && session.Retained == null, "Retained owner could not retry release");
        });
        test("MIDI failed release prevents replacement and stays retryable through Dispose", () => {
            var driver = new Driver { CloseFailures = 2 }; var session = new MidiInputSession(driver, () => 0);
            session.Connect(a); Reject(session.Release); Reject(() => session.Connect(b));
            Check(driver.Opens == 1 && session.Retained == a && !session.Listening, "Replacement opened while old close was pending");
            session.Dispose(); session.Dispose();
            Check(driver.Ports[0].Closed && driver.Ports[0].Closes == 3, "Dispose did not retry retained owner");
            Reject(() => session.Connect(a));
        });
        test("MIDI messages emitted synchronously by Start and Stop are not delivered", () => {
            var driver = new Driver(); using var session = new MidiInputSession(driver, () => 0);
            session.Connect(a);
            Check(!session.Queue.TryRead(out _), "Start event predates listening boundary");
            session.Release();
            Check(!session.Queue.TryRead(out _), "Stop event entered disconnected queue");
        });
        test("MIDI output release contains only forwarded held notes and engaged pedals", () => {
            var output = new MidiOutputNotes();
            foreach (int data in new[] { NoteEngine.Pack(0x91, 60, 100), NoteEngine.Pack(0x92, 64, 80), NoteEngine.Pack(0x92, 64, 0), NoteEngine.Pack(0xB1, 64, 127), NoteEngine.Pack(0xB3, 66, 127) }) output.Observe(data);
            var releases = output.Releases().ToArray();
            Check(releases.Order().SequenceEqual(new[] { NoteEngine.Pack(0x81, 60, 0), NoteEngine.Pack(0xB1, 64, 0), NoteEngine.Pack(0xB3, 66, 0) }.Order()), "Release broadened to unrelated notes/channels");
            foreach (int data in releases) output.Observe(data);
            Check(!output.Releases().Any(), "Successful release was sent twice");
        });
        test("MIDI failed output releases remain pending and channel resets are observed", () => {
            var output = new MidiOutputNotes();
            output.Observe(NoteEngine.Pack(0x90, 60, 100)); output.Observe(NoteEngine.Pack(0xB0, 64, 127));
            _ = output.Releases().ToArray(); // Failed sends must not acknowledge anything.
            Check(output.Releases().Count() == 2, "Planning a release discarded ownership");
            output.Observe(NoteEngine.Pack(0xB0, 120, 0)); output.Observe(NoteEngine.Pack(0xB0, 121, 0));
            Check(!output.Releases().Any(), "Already silenced channel retained stale output state");
        });
        test("MIDI overlapping same-key note-ons require matching release counts", () => {
            var output = new MidiOutputNotes();
            output.Observe(note); output.Observe(note); output.Observe(NoteEngine.Pack(0x90, 60, 0));
            Check(output.Releases().SequenceEqual(new[] { NoteEngine.Pack(0x80, 60, 0) }), "One note-off erased a second voice");
            output.Observe(note);
            var sent = new List<int>(); output.Release(sent.Add);
            Check(sent.Count == 2 && !output.Releases().Any(), "Stacked voices not both released");
        });
        test("MIDI failed note-off and pedal-up do not skip other releases and remain retryable", () => {
            var output = new MidiOutputNotes(); output.Observe(note); output.Observe(note);
            output.Observe(NoteEngine.Pack(0xB0, 64, 127)); output.Observe(NoteEngine.Pack(0x91, 67, 100));
            int attempts = 0;
            var failure = Reject(() => output.Release(data => {
                attempts++;
                if (attempts == 1 || (data & 240) == 0xB0) throw new IOException("send failed");
            }));
            Check(failure is AggregateException && attempts == 4, "Failure skipped remaining output owners");
            var remaining = output.Releases().ToArray();
            Check(remaining.Length == 2 && remaining.Contains(NoteEngine.Pack(0x80, 60, 0)) && remaining.Contains(NoteEngine.Pack(0xB0, 64, 0)), "Failed release ownership lost or successful release repeated");
            output.Release(_ => { }); Check(!output.Releases().Any(), "Retry did not drain remaining output");
        });
        test("MIDI emergency reset is attempted after channel-message failure", () => {
            var output = new MidiOutputNotes(); output.Observe(note);
            int attempts = 0, resets = 0;
            Reject(() => output.EmergencyReset(_ => { attempts++; throw new IOException("CC failed"); }, () => resets++));
            Check(attempts == 32 && resets == 1, "Emergency reset or remaining channels were skipped");
            Check(!output.Releases().Any(), "Successful emergency reset did not clear pending notes");
        });
        test("MIDI failed emergency reset retains failed note and pedal ownership", () => {
            var output = new MidiOutputNotes(); output.Observe(note); output.Observe(NoteEngine.Pack(0xB0, 64, 127));
            var error = Reject(() => output.EmergencyReset(_ => throw new IOException("CC failed"), () => throw new IOException("reset failed")));
            Check(error is AggregateException all && all.InnerExceptions.Count == 33, "Emergency failures were discarded");
            Check(output.Releases().Count() == 2, "Failed emergency cleanup discarded ownership");
        });
    }
}
