using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace PrismHUD;

internal readonly record struct LatencyStats(int Count,long RecentMs,double MedianMs,long P95Ms);

// Completed Infer calls, in callback order. Retain only elapsed milliseconds,
// not the request, prediction, model process or scene objects.
internal sealed class LatencyWindow
{
    const int Capacity=32;
    readonly object gate=new();
    readonly long[] values=new long[Capacity];
    long generation;
    int count,next;
    bool changed;
    LatencyStats snapshot;

    // Capture the owner AND generation at entry, before a task is returned.
    // An old callback cannot populate another run, even on a reused worker.
    internal readonly record struct Sample(LatencyWindow Owner,long Generation,long Started)
    {
        internal void Follow(Task task)
        {
            if(Owner==null || task==null)return;
            if(task.IsCompleted){Completed(task);return;}
            _=task.ContinueWith(Completed,CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }

        void Completed(Task task)
        {
            if(task.IsCompletedSuccessfully)
                Owner.Record(Generation,(long)Math.Ceiling(Stopwatch.GetElapsedTime(Started).TotalMilliseconds));
        }
    }

    internal Sample Begin()
    {
        lock(gate)return new(this,generation,Stopwatch.GetTimestamp());
    }

    internal void Reset()
    {
        lock(gate){
            generation++;
            Array.Clear(values);
            next=count=0;
            changed=false;
            snapshot=default;
        }
    }

    internal void Record(long run,long ms)
    {
        lock(gate){
            if(run!=generation || ms<0)return;
            values[next]=ms;
            next=(next+1)%Capacity;
            count=Math.Min(Capacity,count+1);
            changed=true;
        }
    }

    internal LatencyStats Read()
    {
        lock(gate){
            if(!changed)return snapshot;
            Span<long> sorted=stackalloc long[count];
            values.AsSpan(0,count).CopyTo(sorted);
            sorted.Sort();
            double median=(sorted[(count-1)/2]+(double)sorted[count/2])*.5;
            // Nearest rank: ceil(0.95 * n), converted to a zero-based index.
            snapshot=new(count,values[(next+Capacity-1)%Capacity],median,sorted[(95*count-1)/100]);
            changed=false;
            return snapshot;
        }
    }
}
