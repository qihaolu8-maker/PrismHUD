using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PrismHUD;

public static class LatencyCases
{
    public static int Run()
    {
        int tests=0;
        void Check(bool ok,string detail){if(!ok)throw new Exception(detail);tests++;}
        var w=new LatencyWindow();
        long run=w.Begin().Generation;
        Check(w.Read()==default,"no sample");
        default(LatencyWindow.Sample).Follow(Task.CompletedTask);
        w.Begin().Follow(null);
        w.Record(run,-1);
        Check(w.Read()==default,"unattached probe or invalid sample");
        w.Record(run,0);
        Check(w.Read()==new LatencyStats(1,0,0,0),"zero is a valid duration");
        w.Record(run,11);
        Check(w.Read()==new LatencyStats(2,11,5.5,11),"even median");
        w.Record(run,2);
        Check(w.Read()==new LatencyStats(3,2,2,11),"odd median and most recent, not maximum");
        Check(w.Read()==w.Read() && w.Read().Count==3,"read does not add samples");
        w.Reset();
        Check(w.Read()==default,"clear statistics");
        w.Record(run,122);
        Check(w.Read()==default,"ignore old generation");
        run=w.Begin().Generation;
        for(int i=1;i<=20;i++)w.Record(run,i);
        Check(w.Read()==new LatencyStats(20,20,10.5,19),"P95 rank at 20");
        for(int i=21;i<=32;i++)w.Record(run,i);
        Check(w.Read()==new LatencyStats(32,32,16.5,31),"full");
        w.Record(run,33);
        Check(w.Read()==new LatencyStats(32,33,17.5,32),"evict the oldest");
        w.Record(run,2);
        Check(w.Read()==new LatencyStats(32,2,17.5,32),"wrap with small recent value");
        w.Reset();run=w.Begin().Generation;
        w.Record(run,long.MaxValue);w.Record(run,long.MaxValue);
        Check(w.Read().MedianMs>0 && w.Read().P95Ms==long.MaxValue,"median cannot overflow");

        w.Reset();run=w.Begin().Generation;
        var oracle=new Queue<long>();
        var random=new Random(42);
        for(int i=0;i<1024;i++){
            int value=random.Next(0,250);
            if(oracle.Count==32)oracle.Dequeue();
            oracle.Enqueue(value);
            w.Record(run,value);
            var sorted=oracle.OrderBy(x=>x).ToArray();
            int n=sorted.Length;
            var expected=new LatencyStats(n,value,n%2==0?(sorted[n/2-1]+sorted[n/2])/2d:sorted[n/2],
                sorted[(int)Math.Ceiling(.95*n)-1]);
            if(w.Read()!=expected)throw new Exception("ring diverged from reference at sequence "+i);
        }
        Check(w.Read().Count==32,"1,024 mixed samples against a bounded reference queue");

        w.Reset();
        var success=new TaskCompletionSource<int>();
        var failure=new TaskCompletionSource<int>();
        var cancel=new TaskCompletionSource<int>();
        w.Begin().Follow(success.Task);
        w.Begin().Follow(failure.Task);
        w.Begin().Follow(cancel.Task);
        Check(w.Read()==default,"pending tasks excluded");
        cancel.SetCanceled();
        failure.SetException(new Exception("synthetic failure"));
        _=failure.Task.Exception;
        Check(w.Read()==default,"faulted and canceled completions excluded");
        Task.Run(()=>success.SetResult(1)).GetAwaiter().GetResult();
        var done=w.Read();
        Check(done.Count==1 && done.RecentMs>=0 && done.P95Ms==done.RecentMs,"worker completion");
        w.Begin().Follow(Task.CompletedTask);
        Check(w.Read().Count==2,"synchronous completion");
        w.Begin().Follow(failure.Task);
        w.Begin().Follow(Task.FromCanceled(new CancellationToken(true)));
        Check(w.Read().Count==2,"already failed tasks excluded");
        var between=w.Begin();
        var pending=new TaskCompletionSource<int>();
        w.Begin().Follow(pending.Task);
        w.Reset();run=w.Begin().Generation;
        w.Record(run,73);
        between.Follow(Task.CompletedTask);
        pending.SetResult(1);
        Check(w.Read()==new LatencyStats(1,73,73,73),"reset before returning or completing a task");

        w.Reset();run=w.Begin().Generation;
        Parallel.For(0,2048,_=>{
            w.Record(run,16);
            var s=w.Read();
            if(s.Count is <1 or >32 || s.MedianMs!=16 || s.RecentMs!=16 || s.P95Ms!=16)
                throw new Exception("torn snapshot");
        });
        Check(w.Read()==new LatencyStats(32,16,16,16),"parallel writers and readers");
        Parallel.Invoke(()=>Parallel.For(0,1024,i=>w.Record(run,i)),w.Reset);
        Check(w.Read()==default,"even racing old writes cannot survive reset");
        return tests;
    }
}
