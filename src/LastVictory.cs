using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// A win clears History before CombatWon. Reset (including room retries)
// clears it too, but drops CurrentCombatId first and does not signal a win.
internal sealed class LastVictory(Action<string,Exception> report,Action<CombatHistoryEntry> observed=null):IDisposable
{
    readonly WeakReference<RunState> owner=new(null);
    readonly WeakReference<CombatState> battle=new(null);
    readonly WeakReference<CombatHistoryEntry> tail=new(null);
    CombatManager manager;
    CombatId? id,wonId;
    DamageTally tally;
    int count;
    FightRecap? pending,last;

    static RunState Solo()=>RunManager.Instance?.NetService?.Type==NetGameType.Singleplayer &&
        RunSession.State is { Players.Count:1 } run?run:null;

    internal void Attach()
    {
        if(manager!=null)return;
        try{
            manager=CombatManager.Instance;
            manager.CombatSetUp+=Begin;
            manager.History.Changed+=Changed;
            manager.CombatWon+=Won;
            manager.CombatEnded+=Ended;
            if(manager.IsInProgress && !manager.IsEnding && Solo()?.CurrentRoom is CombatRoom room)
                Begin(room.CombatState);
        }catch(Exception ex){Dispose();Fault(ex);}
    }

    internal FightRecap? Read()
    {
        if(last.HasValue && (!owner.TryGetTarget(out var run) || !ReferenceEquals(run,Solo())))last=null;
        return last;
    }

    void ForgetBattle()
    {
        id=null;pending=null;count=0;tally=default;
        battle.SetTarget(null);tail.SetTarget(null);
    }

    void Fault(Exception ex)
    {
        ForgetBattle();
        try{report("胜场统计暂不可用",ex);}
        catch(Exception issue){System.Diagnostics.Debug.WriteLine(issue);}
    }

    void Begin(CombatState state)
    {
        ForgetBattle();
        try{
            var run=Solo();
            if(!owner.TryGetTarget(out var prior) || !ReferenceEquals(prior,run))last=null;
            if(run?.CurrentRoom is not CombatRoom room || !ReferenceEquals(room.CombatState,state) ||
               !ReferenceEquals(state.RunState,run) || state.Players.Count!=1 ||
               !ReferenceEquals(state.Players[0],run.Players[0]) || manager.CurrentCombatId is not CombatId active)return;
            battle.SetTarget(state);id=active;
            CatchUp(state,false);
        }catch(Exception ex){Fault(ex);}
    }

    void Changed()
    {
        if(id==null)return;
        try{
            if(manager.CurrentCombatId!=id || !battle.TryGetTarget(out var state)){ForgetBattle();return;}
            if(!pending.HasValue)CatchUp(state,true);
        }catch(Exception ex){Fault(ex);}
    }

    void CatchUp(CombatState state,bool notified)
    {
        if(manager.History.Entries is not IReadOnlyList<CombatHistoryEntry> rows ||
           state.Players.Count!=1){ForgetBattle();return;}
        var player=state.Players[0];
        int end=rows.Count;
        if(notified && end==0){
            // IsEnding can be true on the lethal hit. Do not use the live
            // HUD's gate here. At final clear the hand still has its turn.
            if(manager.IsInProgress || player.PlayerCombatState is not { } hand){ForgetBattle();return;}
            pending=new FightRecap(state.RunState.TotalFloor,tally.Summary(hand.TurnNumber));
            return;
        }
        // A normal notification appends exactly one entry. If we cannot
        // account for the entire prefix, never publish a partial fight.
        if(end<count || end-count>CombatTotals.Batch || count>0 &&
           (!tail.TryGetTarget(out var previous)||!ReferenceEquals(rows[count-1],previous))){
            ForgetBattle();return;
        }
        for(;count<end;count++){
            if(notified)observed?.Invoke(rows[count]);
            if(rows[count] is DamageReceivedEntry hit)tally.Add(player,hit);
        }
        if(end>0)tail.SetTarget(rows[end-1]);
    }

    void Won(CombatRoom room)
    {
        try{
            var run=Solo();
            if(run==null || !ReferenceEquals(run.CurrentRoom,room))return;
            if(last.HasValue && wonId==manager.CurrentCombatId && owner.TryGetTarget(out var prior) &&
               ReferenceEquals(prior,run))return;
            last=null;
            if(id!=null && id==manager.CurrentCombatId && battle.TryGetTarget(out var state) &&
               ReferenceEquals(state,room.CombatState) && ReferenceEquals(state.RunState,run) &&
               state.Players.Count==1 && ReferenceEquals(state.Players[0],run.Players[0]) &&
               pending is { } recap && recap.Floor==run.TotalFloor){
                owner.SetTarget(run);last=recap;wonId=id;
            }
            ForgetBattle();
        }catch(Exception ex){Fault(ex);}
    }

    void Ended(CombatRoom room)
    {
        if(battle.TryGetTarget(out var state) && ReferenceEquals(state,room?.CombatState))ForgetBattle();
    }

    public void Dispose()
    {
        if(manager==null)return;
        manager.CombatSetUp-=Begin;
        manager.History.Changed-=Changed;
        manager.CombatWon-=Won;
        manager.CombatEnded-=Ended;
        manager=null;last=null;wonId=null;owner.SetTarget(null);ForgetBattle();
    }
}
