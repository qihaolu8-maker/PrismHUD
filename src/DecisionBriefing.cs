using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Players;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal void ResetAudit(){Audit.Clear();memo.Clear();pilotFinish.Clear();}
    internal void StagePilot(Player p,Decision menu,int chosen,DecisionBrief brief){
        Audit.Cancel();
        if(selectedPlan is not { } plan || !ReferenceEquals(menu,plan.Menu) || plan.Rank.Index!=chosen ||
           menu.Choices[chosen] is not {Kind:ActionKind.PlayCard} action)return;
        Audit.Arm(new(brief,FullActive,plan.Rank.Robust,plan.Rank.WorstGain),
            p.Creature.CombatState,action.A,action.B);
    }
    void ObservePilotPlay(CombatHistoryEntry entry){
        if(entry is not CardPlayStartedEntry {CardPlay:{IsAutoPlay:false,IsFirstInSeries:true} play})return;
        var p=play.Player;
        var state=p.Creature.CombatState;
        if(state==null || !entry.HappenedThisTurn(state)){Audit.Cancel();return;}
        Audit.Played(state,p.PlayerCombatState?.TurnNumber??0,play.Card,play.Target);
    }

    // Only invoked after live validation. Current screens can render one
    // frame later than Apply, so never use the cached HUD label here.
    internal DecisionBrief DescribeGate(Player player,Decision menu,int original,int chosen,string kind,Threat hit)
    {
        var action=menu.Choices[chosen];
        bool changed=original!=chosen;
        string model=changed?Clean(menu.Choices[original].Label):"";
        string why="按接管策略，本次操作需要确认";
        if(changed && selectedPlan is { } turn && ReferenceEquals(turn.Menu,menu))
            why=turn.Rank.Reason;
        else if(changed && journey is { } trip && ReferenceEquals(trip.Menu,menu))
            why=trip.Plan.Note.Reason;
        else if(action.Kind==ActionKind.EndTurn && hit.PracticeTurns>0)
            why=$"限时木桩 · 剩 {hit.PracticeTurns} 回合 · 无直接攻击";
        else if(action.Kind==ActionKind.DiscardPotion)
            why="仅丢弃这一瓶，不会使用药水";
        if(action.Kind==ActionKind.Buy){
            int price=(int)action.F0;
            why=$"仅买这件 · {price} 金 · 买后余 {player.Gold-price} 金"+
                (Policy.Reserve>0?$" · 预留 {Policy.Reserve} 金":"");
        }
        return new(player.RunState.TotalFloor,player.PlayerCombatState?.TurnNumber??0,
            kind,model,Clean(action.Label),why);
    }
}
