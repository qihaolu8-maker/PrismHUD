using System;

namespace PrismHUD;

// A decision object is rebuilt on every read. Neither its identity nor the
// pilot's attempted-action counter is evidence that the game accepted a move.
internal readonly record struct PulseBoard(ReadPoint At, object Encounter, bool Full,
    uint NextAction, int HistoryCount, object HistoryTail, int Hp, int Block, int Energy, byte[] Frame)
{
    internal bool Same(PulseBoard other)=>At.Same(other.At) && Full==other.Full &&
        ReferenceEquals(Encounter,other.Encounter) && NextAction==other.NextAction &&
        HistoryCount==other.HistoryCount && ReferenceEquals(HistoryTail,other.HistoryTail) &&
        Hp==other.Hp && Block==other.Block && Energy==other.Energy &&
        Frame.AsSpan().SequenceEqual(other.Frame);
}

internal readonly record struct PulseMove(int Kind,object Item,object Target,string Key,float F0,float F1,float F2)
{
    internal bool SameAction(PulseMove other)=>Kind==other.Kind && ReferenceEquals(Item,other.Item) &&
        ReferenceEquals(Target,other.Target);
    internal bool Same(PulseMove other)=>SameAction(other) && Key==other.Key &&
        F0==other.F0 && F1==other.F1 && F2==other.F2;
}

internal enum PulseResult { Pass, Hold, Refresh, Stop }

// Only receives fully validated automatic candidates. No worker, game action,
// save, or callback is held here. Interruptions break continuity, not the
// duplicate guard or the one-refresh budget.
internal sealed class PilotPulse
{
    internal const ulong Window=3000;
    const ulong MaxGap=750;
    internal PulseBoard Board {get;private set;}
    internal bool Active {get;private set;}
    internal bool Refreshing=>oldKey!=null;
    internal bool Rechecked {get;private set;}
    internal bool Delayed=>elapsed>=1000;
    object oldKey,oldScores;
    PulseMove first;
    bool alternative;
    ulong attempts,elapsed;
    ulong? last;

    internal void Reset()
    {
        Active=Rechecked=alternative=false;
        Board=default;first=default;
        oldKey=oldScores=null;
        Pause();
    }

    internal void Pause(){last=null;elapsed=0;}
    internal void Tick(ulong now)
    {
        if(last is ulong prior && (now<prior || now-prior>MaxGap))Pause();
    }

    internal PulseResult Offer(PulseBoard board,PulseMove move,object key,object scores,
        ulong actions,ulong now)
    {
        if(Refreshing){
            // A fresh model receipt must replace both halves together.
            if(key==null || scores==null || ReferenceEquals(oldKey,key) || ReferenceEquals(oldScores,scores))
                return PulseResult.Stop;
            oldKey=oldScores=null;
        }
        if(!Active || !Board.Same(board)){
            Reset();
            Board=board with {Frame=board.Frame.AsSpan().ToArray()};
            Active=true;
            first=move;
            attempts=actions;
            last=now;
            return PulseResult.Pass;
        }
        // One pass may increment Actions exactly once, even if TryManualPlay
        // later rejects the card. An extra attempt has no matching ticket.
        if(actions<attempts || actions-attempts>1)return PulseResult.Stop;
        if(Rechecked && !alternative && !first.SameAction(move)){
            alternative=true;
            attempts=actions;
            last=now;elapsed=0;
            return PulseResult.Pass;
        }
        // Count time on this unchanged board, not on one specific proposal.
        // Scores, features and even the preferred card may alternate at each
        // fast read without a single action actually reaching the game.
        Tick(now);
        if(last is ulong prior)elapsed+=now-prior;
        last=now;
        if(elapsed<Window)return PulseResult.Hold;
        if(Rechecked)return PulseResult.Stop;
        Rechecked=true;
        oldKey=key;oldScores=scores;
        Pause();
        return PulseResult.Refresh;
    }
}
