using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Session-only, immutable observations. Distinguish targets, paid costs,
// afflictions, stacked enchantments and the timing of an optional potion.
internal readonly record struct ReplayMove(string Card,int Upgrade,string Target,
    int Energy=0,int Stars=0,string Effects="",int Turn=0,bool Potion=false);
internal readonly record struct FightKey(long Started,ulong Seed,int Act,int Floor,int Col,int Row,
    string Hero,string Encounter,string Opening);

internal enum RetryStart { NewRoom, Matched, OpeningChanged, Expired }
internal enum RetryFork { None, TooFew, OffPath, Changed, Exhausted, Fresh, Later }

internal sealed class RematchPlan
{
    internal const int Limit=12,MaxSteps=200;
    sealed record Fork(string State,ReplayMove[] Options)
    {
        internal bool Same(Fork other)=>other.State==State && Options.Length==other.Options.Length &&
            Options.All(other.Options.Contains);
    }
    sealed record Route(ReplayMove[] Played,Dictionary<int,Fork> States,int Turn,int Overkill)
    {
        internal int Untried;
        internal bool BetterThan(Route r)=>r==null || Turn>r.Turn ||
            Turn==r.Turn && (Overkill<r.Overkill || Overkill==r.Overkill && Untried>r.Untried);
    }
    // Descending by the actual history (including potions and forced actions)
    // avoids treating a similar hand reached by another route as the same fork.
    sealed class Branch
    {
        internal readonly Dictionary<ReplayMove,Branch> Next=new();
        internal readonly List<Route> Visits=new();
    }
    readonly List<Route> lost=new();
    readonly Dictionary<int,Fork> states=new();
    FightKey? fight;
    Route pending;
    // A dedicated restart may prefer a different card, not just a different
    // target. This preference belongs to one exact pending receipt, never to
    // a historical Route that might be reused when losses are deduplicated.
    Route reorder;
    int reorderAt=-1;
    Branch root=new();
    ulong expires;
    internal int Attempts=>lost.Count;
    internal int Furthest {get;private set;}
    internal int BestOverkill {get;private set;}
    internal bool Armed=>pending!=null;
    internal bool CanRestart(ulong now)=>Armed && now<=expires;
    internal bool Active=>fight.HasValue;
    internal FightKey? Opening=>fight;
    // Identity-only receipts, scoped to this in-memory attempt. Matching
    // never follows merely from a completed restart task or encounter name.
    internal object PendingTicket=>pending;
    internal object MatchedTicket {get;private set;}
    // Use the exact preceding attempt, not the best-scoring historical
    // route retained after deduplication. Do not expose the mutable array.
    internal ReadOnlySpan<ReplayMove> MatchedPlays=>MatchedTicket is Route r?r.Played:ReadOnlySpan<ReplayMove>.Empty;
    internal bool PendingMatches(int turn,List<ReplayMove> current,ulong now)=>
        CanRestart(now) && pending.Turn==turn && pending.Played.SequenceEqual(current);
    internal bool CanExplore=>FirstUntried(pending,false)>=0;
    internal bool CanReorder=>FirstUntried(pending,true)>=0;

    static bool SameCard(ReplayMove a,ReplayMove b)=>(a with{Target=b.Target})==b;

    int FirstUntried(Route path,bool changeCard)
    {
        if(path==null)return -1;
        var node=root;
        for(int i=0;i<path.Played.Length;i++){
            var played=path.Played[i];
            if(path.States.TryGetValue(i,out var fork)){
                foreach(var candidate in fork.Options){
                    if(candidate==played || changeCard && (candidate.Potion || SameCard(candidate,played)))continue;
                    if(node==null || !node.Visits.Exists(r=>r.Played[i]==candidate &&
                        r.States.TryGetValue(i,out var seen) && seen.Same(fork)))return i;
                }
            }
            if(node!=null)node.Next.TryGetValue(played,out node);
        }
        return -1;
    }

    internal bool PreferReorder(object ticket)
    {
        if(ticket==null || !ReferenceEquals(ticket,pending) || !CanReorder)return false;
        reorder=pending;
        return true;
    }

    internal void CancelReorder(object ticket)
    {
        if(ReferenceEquals(ticket,reorder))reorder=null;
    }

    void IndexRoutes()
    {
        root=new();
        Route best=null;
        foreach(var path in lost){
            path.Untried=-1;
            var node=root;
            foreach(var action in path.Played){
                node.Visits.Add(path);
                if(!node.Next.TryGetValue(action,out var child))node.Next.Add(action,child=new());
                node=child;
            }
        }
        foreach(var path in lost){
            var node=root;
            for(int i=0;i<path.Played.Length;i++){
                if(path.States.TryGetValue(i,out var fork) && fork.Options.Any(option=>
                    !node.Visits.Exists(other=>other.Played[i]==option &&
                        other.States.TryGetValue(i,out var seen) && seen.Same(fork))))path.Untried=i;
                node=node.Next[path.Played[i]];
            }
            if(path.BetterThan(best))best=path;
        }
        Furthest=best?.Turn??0;
        BestOverkill=best?.Overkill??0;
    }

    // Called only on a NEW combat instance, after its initial hand is visible.
    internal RetryStart Enter(FightKey? start,ulong now)
    {
        // A changed opening is meaningful only inside the very same run and
        // encounter. Never mention previous attempts in a different room.
        RetryStart result=RetryStart.NewRoom;
        if(Armed && fight is FightKey old && start is FightKey next && (old with {Opening=next.Opening})==next)
            result=!CanRestart(now)?RetryStart.Expired:old!=next?RetryStart.OpeningChanged:RetryStart.Matched;
        MatchedTicket=result==RetryStart.Matched?pending:null;
        if(result==RetryStart.Matched){
            int index=lost.FindIndex(r=>r.Played.AsSpan().SequenceEqual(pending.Played) &&
                r.States.Count==pending.States.Count && r.States.All(item=>
                    pending.States.TryGetValue(item.Key,out var seen) && seen.Same(item.Value)));
            if(index>=0){
                if(!pending.BetterThan(lost[index]))pending=lost[index];
                lost.RemoveAt(index);
            }
            if(lost.Count==Limit)lost.RemoveAt(0);
            lost.Add(pending);
        }else lost.Clear();
        IndexRoutes();
        if(!ReferenceEquals(reorder,MatchedTicket))reorder=null;
        // Recheck after eviction at Limit: an earlier fork may have become
        // available. Never weaken the ordinary policy for an expired receipt.
        reorderAt=FirstUntried(reorder,true);
        pending=null;states.Clear();fight=start;
        return result;
    }

    internal void Continued(int turn,int count,bool safe=false)
    {
        // The player rescued the turn manually. Don't treat a later restart as
        // proof that this old warning was the end of the attempt.
        if(pending!=null && (safe || turn!=pending.Turn || count!=pending.Played.Length)){
            pending=null;
            reorder=null;
        }
    }

    internal bool Arm(Threat danger,bool ending,int turn,List<ReplayMove> plays,ulong now)
    {
        if(!Active || !ending || !danger.Complete || danger.Level!=Danger.Lethal ||
           turn<=0 || plays.Count>MaxSteps)return false;
        if(pending!=null)return CanRestart(now);
        var confirmed=new Dictionary<int,Fork>();
        foreach(var (index,fork) in states){
            // A potion or manually chosen action not in the original offer
            // is part of the prefix, never evidence against another action.
            if(index<plays.Count && !plays[index].Potion && fork.Options.Contains(plays[index]))
                confirmed.Add(index,fork);
        }
        if(confirmed.Count==0)return false;
        reorder=null;
        pending=new(plays.ToArray(),confirmed,turn,Math.Max(0,(danger.Loss??0)-danger.HP));
        expires=now+20*60*1000;
        return true;
    }

    bool Reordering(List<ReplayMove> plays)
    {
        int index=plays.Count;
        if(reorder==null || !ReferenceEquals(reorder,MatchedTicket) || index>reorderAt ||
           !reorder.States.ContainsKey(index))return false;
        for(int i=0;i<=index;i++){
            if(i<index && plays[i]!=reorder.Played[i])return false;
            if(reorder.States.TryGetValue(i,out var fork) &&
               (!states.TryGetValue(i,out var current) || !fork.Same(current)))return false;
        }
        return true;
    }

    internal HashSet<ReplayMove> Avoid(List<ReplayMove> plays,string state,HashSet<ReplayMove> available,
        out RetryFork reason)
    {
        int index=plays.Count;
        reason=RetryFork.None;
        if(!Active || index>=MaxSteps)return null;
        if(available.Count<2 || state==null){
            states.Remove(index);
            if(Attempts>0)reason=state==null?RetryFork.Changed:RetryFork.TooFew;
            return null;
        }
        if(!states.TryGetValue(index,out var old) || old.State!=state || !available.SetEquals(old.Options))
            states[index]=new(state,available.ToArray());
        if(Attempts==0)return null;
        var node=root;
        foreach(var action in plays)
            if(!node.Next.TryGetValue(action,out node)){reason=RetryFork.OffPath;return null;}
        HashSet<ReplayMove> omit=null;
        Route best=null;
        foreach(var route in node.Visits){
            if(!route.States.TryGetValue(index,out var fork) || fork.State!=state ||
               !available.SetEquals(fork.Options))continue;
            (omit??=new()).Add(route.Played[index]);
            if(route.Untried>index && route.BetterThan(best))best=route;
        }
        if(omit==null){reason=RetryFork.Changed;return null;}
        if(Reordering(plays)){
            var prior=reorder.Played[index];
            if(index<reorderAt){
                // Taking a fresh *target* here could lose the only verified
                // prefix leading to a later, genuinely different card.
                reason=RetryFork.Later;
                return available.Where(x=>x!=prior).ToHashSet();
            }
            if(available.Any(x=>!x.Potion && !SameCard(x,prior) && !omit.Contains(x)))
                foreach(var move in available)if(SameCard(move,prior))omit.Add(move);
        }
        if(omit.Count<available.Count){reason=RetryFork.Fresh;return omit;}
        if(best==null){reason=RetryFork.Exhausted;return null;}
        reason=RetryFork.Later;
        omit.Remove(best.Played[index]);
        return omit;
    }
}
