using Arsenal.Engine.Lifetime;

namespace Arsenal.Piano.Core;

/// <summary>Targeted cleanup of messages sent by this app, without a channel-wide reset.</summary>
public sealed class MidiOutputNotes
{
    readonly int[,] held = new int[16, 128];
    readonly bool[,] pedals = new bool[16, 2];

    public void Observe(int data)
    {
        int status = data & 240, channel = data & 15, note = (data >> 8) & 127, value = (data >> 16) & 127;
        if (status == 0x90 && value > 0) held[channel, note] = checked(held[channel, note] + 1);
        else if (status == 0x80 || status == 0x90) held[channel, note] = Math.Max(0, held[channel, note] - 1);
        else if (status == 0xB0) {
            if (note is 64 or 66) pedals[channel, note == 64 ? 0 : 1] = value >= 64;
            if (note is 120 or 123) for (int key = 0; key < 128; key++) held[channel, key] = 0;
            if (note == 121) { pedals[channel, 0] = false; pedals[channel, 1] = false; }
        }
    }

    // Observe only after each successful send, so a failed release can be retried.
    public IEnumerable<int> Releases()
    {
        for (int channel = 0; channel < 16; channel++) {
            for (int key = 0; key < 128; key++) for (int voice = 0; voice < held[channel, key]; voice++) yield return NoteEngine.Pack(0x80 + channel, key, 0);
            if (pedals[channel, 0]) yield return NoteEngine.Pack(0xB0 + channel, 64, 0);
            if (pedals[channel, 1]) yield return NoteEngine.Pack(0xB0 + channel, 66, 0);
        }
    }

    public void Release(Action<int> send) => Cleanup.Run(Releases().Select(data => (Action)(() => {
        send(data);
        Observe(data);
    })).ToArray());

    // Explicit emergency action only. A failed CC must not prevent the reset attempt.
    public void EmergencyReset(Action<int> send, Action reset)
    {
        var actions = Enumerable.Range(0, 16).SelectMany(channel => new[] { 64, 120 }.Select(controller => (Action)(() => {
            int data = NoteEngine.Pack(0xB0 + channel, controller, 0);
            send(data); Observe(data);
        }))).ToList();
        actions.Add(() => { reset(); Clear(); });
        Cleanup.Run(actions.ToArray());
    }

    public void Clear() { Array.Clear(held); Array.Clear(pedals); }
}
