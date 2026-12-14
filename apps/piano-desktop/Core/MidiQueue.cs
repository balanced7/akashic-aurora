using System.Collections.Concurrent;
namespace Arsenal.Piano.Core;
public readonly record struct MidiPacket(int Data,double Time,int Generation);
/// <summary>Overflow invalidates the entire batch: losing a note-off cannot leave a stuck key.</summary>
public sealed class MidiQueue(int capacity=4096)
{
    readonly ConcurrentQueue<MidiPacket> queue=new();
    int count,overflow;
    public bool Enqueue(MidiPacket message)
    {
        if(Interlocked.Increment(ref count)>capacity) {Interlocked.Decrement(ref count);Interlocked.Exchange(ref overflow,1);return false;}
        queue.Enqueue(message);return true;
    }
    public bool Overflowed=>Interlocked.Exchange(ref overflow,0)!=0;
    public void Invalidate()=>Interlocked.Exchange(ref overflow,1);
    public bool TryRead(out MidiPacket message)
    {if(queue.TryDequeue(out message)){Interlocked.Decrement(ref count);return true;} return false;}
    public void Clear(){while(TryRead(out _)){} }
}
