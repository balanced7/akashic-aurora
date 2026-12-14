using System.Diagnostics;
using System.Text.Json;
using Arsenal.Piano.Core;
using Microsoft.ClearScript.V8;

namespace Arsenal.Piano.Scripting;

/// <summary>
/// Existing instrument scripts, without a graphics context. Hosts supply baked
/// assets and a native V8 library for their platform. This is an adapter, not an
/// Android VM implementation. All calls and returned state have one thread owner.
/// </summary>
public sealed class V8SceneRuntime : IDisposable
{
    readonly V8ScriptEngine engine = new();
    readonly Func<string, Stream> resource;
    readonly Timer? watchdog;
    readonly object deadlineGate = new();
    long deadline;
    bool stopped, faulted;
    SceneState? state;
    public SceneState State => state ?? throw new InvalidOperationException("Load an instrument first.");
    public string Id { get; private set; } = "";
    public double ScriptMs { get; private set; }
    public bool IsFaulted => faulted;

    public V8SceneRuntime(Func<string, Stream> resource, bool watchdog = false)
    {
        this.resource = resource;
        if (watchdog) this.watchdog = new(_ => {
            lock (deadlineGate) if (!stopped && deadline > 0 && Stopwatch.GetTimestamp() >= deadline) engine.Interrupt();
        }, null, 25, 25);
        try
        {
            using var reader = new StreamReader(resource("instruments.js"));
            Script(() => { engine.Execute(reader.ReadToEnd()); return 0; }, 3000);
        }
        catch { Dispose(); throw; }
    }

    T Script<T>(Func<T> call, int milliseconds = 500)
    {
        ObjectDisposedException.ThrowIf(stopped, this);
        if (watchdog == null) return call();
        lock (deadlineGate) deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * milliseconds / 1000;
        try { return call(); }
        finally { lock (deadlineGate) deadline = 0; }
    }

    public void Load(string id, Settings settings)
    {
        ObjectDisposedException.ThrowIf(stopped, this);
        using var stream = resource($"collection.{id}.json.gz");
        var next = SceneState.ReadCompressed(stream);
        // Keep the baked snapshot: the script's fake canvases cannot encode PNGs.
        // nativeInit rebuilds simulation state; its returned snapshot is discarded.
        try { Script(() => engine.Invoke("nativeInit", id, Options(settings)), 3000); }
        catch { faulted = true; throw; }
        state = next; Id = id; faulted = false;
    }

    public SceneFrame Update(NoteEngine notes, SceneCamera camera, Settings settings,
        double time, float dt, HarmonySnapshot? harmony = null)
    {
        ObjectDisposedException.ThrowIf(stopped, this);
        if (faulted) throw new InvalidOperationException("Scene runtime faulted; reload before requesting another frame.");
        _ = State;
        camera.Validate();
        if (!double.IsFinite(time) || !float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
        var input = new {
            pedal = notes.Pedal,
            harmony = harmony == null ? null : new { time = harmony.Time, status = harmony.Status,
                mode = new { id = harmony.Mode.Id, tonic = harmony.Mode.Tonic, status = harmony.Mode.Status } },
            chord = new { name = harmony?.Chord.Name ?? "", nns = settings.NashvilleNumbers ? harmony?.Numbers.Display ?? "" : "",
                key = settings.NashvilleNumbers ? settings.NashvilleKey : settings.HarmonyKey == "Auto" ? "" : settings.HarmonyKey },
            notes = notes.Notes.Select((n, i) => new { midi = i + 21, velocity = n.Velocity * 127,
                strike = n.Strike, strikeId = n.StrikeId, held = n.Held, sounding = n.Sounding, level = n.Level, dip = n.Dip })
        };
        var watch = Stopwatch.StartNew();
        try
        {
            string json = (string)Script(() => engine.Invoke("nativeFrame", dt, time, JsonSerializer.Serialize(input),
                JsonSerializer.Serialize(SceneCamera.Values(camera.View)),
                JsonSerializer.Serialize(SceneCamera.Values(camera.ProjectionFor(ClipDepth.NegativeOneToOne))),
                camera.Width, camera.Height, Options(settings)));
            var next = JsonSerializer.Deserialize<SceneFrame>(json, SceneState.JsonOptions)
                ?? throw new InvalidDataException("Empty instrument frame.");
            State.Apply(next);
            return next;
        }
        catch
        {
            // V8 may already have consumed buffer versions/canvas commands. A
            // rejected frame cannot be followed by another incremental update.
            faulted = true;
            throw;
        }
        finally { ScriptMs = watch.Elapsed.TotalMilliseconds; }
    }

    static string Options(Settings s) => JsonSerializer.Serialize(new {
        palette=s.Palette,motion=s.Motion,canopy=s.Canopy,lid=s.Lid,spill=s.NoteLight,lighting=s.Lighting,
        soundboard=s.Soundboard,spaceBrightness=s.SpaceBrightness,spaceDepth=s.SpaceDepth,spaceStars=s.SpaceStars,
        spaceClouds=s.SpaceClouds,spaceSpeed=s.SpaceSpeed,bodyFlow=s.BodyFlow,bodyGlow=s.BodyGlow,
        keyLook=s.KeyLook,keyMist=s.KeyMist,keyOpticalDepth=s.KeyOpticalDepth,keyFlowSpeed=s.KeyFlowSpeed,keyPatternGlow=s.KeyPatternGlow,keyPatternStrength=s.KeyPatternStrength,
        underkey=s.UnderKey,runes=s.RuneSet,scaleHighlight=s.ScaleHighlight,scaleChoice=s.ScaleChoice,scaleTonic=s.ScaleTonic,scaleStyle=s.ScaleStyle
    });

    public void Dispose()
    {
        lock (deadlineGate) { if (stopped) return; stopped = true; }
        watchdog?.Dispose();
        engine.Dispose();
    }
}
