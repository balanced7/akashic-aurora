using System.Buffers.Binary;
using System.Text.Json;

namespace Arsenal.Piano.Core;

public sealed record MidiDriverCounts(long Opens=0,long Starts=0,long Stops=0,long Closes=0);
public sealed record MidiHostRequest(int Version,long Id,string Operation,string? Instance=null,
    int Generation=0,string? Device=null,int Data=0);
public sealed record MidiDelivery(long Sequence,int Data,double Time,int Generation);
public sealed record MidiHostReply(int Version,long Id,string Instance,int ProcessId,long ClockFrequency,
    int Generation,bool Listening,MidiEndpoint? Retained,bool NeedsReconnect,MidiDriverCounts Calls,
    MidiEndpoint[] Catalog,MidiDelivery[] Events,bool Lost=false,string? Error=null);

/// <summary>Fixed typed, bounded frames; no polymorphic types or arbitrary commands.</summary>
public static class MidiHostProtocol
{
    public const int Version=1, MaximumFrame=65536, MaximumBatch=256;
    static readonly JsonSerializerOptions json=new(){MaxDepth=16};
    public static async Task Write<T>(Stream stream,T message,CancellationToken cancel)
    {
        byte[] body=JsonSerializer.SerializeToUtf8Bytes(message,json);
        if(body.Length is <=0 or >MaximumFrame)throw new InvalidDataException("MIDI frame exceeds its limit.");
        byte[] header=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(header,body.Length);
        await stream.WriteAsync(header,cancel).ConfigureAwait(false);
        await stream.WriteAsync(body,cancel).ConfigureAwait(false);
        await stream.FlushAsync(cancel).ConfigureAwait(false);
    }
    public static async Task<T> Read<T>(Stream stream,CancellationToken cancel)
    {
        byte[] header=new byte[4];await stream.ReadExactlyAsync(header,cancel).ConfigureAwait(false);
        int length=BinaryPrimitives.ReadInt32LittleEndian(header);
        if(length is <=0 or >MaximumFrame)throw new InvalidDataException("Invalid MIDI frame length.");
        byte[] body=new byte[length];await stream.ReadExactlyAsync(body,cancel).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(body,json)??throw new InvalidDataException("Empty MIDI frame.");
    }
}
