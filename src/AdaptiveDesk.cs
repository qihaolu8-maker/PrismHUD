using System;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    ulong nextAdaptive;
    ReadPoint adaptiveAt;

    // Only the actual menu just filtered at a known fork may use the
    // optional deeper ranking. No session-wide bonus or cached action.
    internal bool RetryEligible(Player p,Decision d)
    {
        if(d==null || !ReferenceEquals(d,rerouted) || rematch.MatchedTicket==null ||
           !Solo || UnsafeSave || Stats.SaveProblem || PilotGuard.Locked ||
           PilotGuard.KeepingPotions || PilotGuard.Confirmation.Waiting ||
           PilotGuard.Watch.Recovering || PulseRefreshing ||
           !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(p)),d))return false;
        return CheckpointStatus(p).CanCompare && ReadAdaptive(p).CanDeepen;
    }

    internal void UpdateAdaptive(ulong now,bool open)
    {
        if(!open || !Solo || PilotGuard.Moving || RunSession.State==null){
            Adaptive=null;adaptiveAt=default;nextAdaptive=0;
            return;
        }
        try{
            var player=RunSession.TryAdvicePlayer(RunSession.State);
            if(player==null){Adaptive=null;return;}
            var point=PilotGuard.Sample(player);
            bool ready=!Thinking && !AwaitingScreen && !PulseRefreshing && !UnsafeSave && !Stats.SaveProblem;
            if(Adaptive!=null && adaptiveAt.Same(point) && now<nextAdaptive &&
               (Adaptive.Search==null || ready && ReferenceEquals(PilotGuard.Watch.Peek(point),reading)))return;
            nextAdaptive=now+350;adaptiveAt=point;
            var facts=ReadAdaptive(player);
            var proof=CheckpointStatus(player);
            BranchSearch search=null;
            // Dread's visible constraints can be simulated, but this does not
            // grant automatic re-ranking or unattended restart permission.
            if(ready && (facts.CanDeepen || RunSession.State.GameMode==MegaCrit.Sts2.Core.Runs.GameMode.Dread) &&
               point.Screen is NCombatRoom room &&
               reading is {Kind:DecisionKind.Combat} menu && observed.Same(point) &&
               ReferenceEquals(PilotGuard.Watch.Peek(point),menu)){
                var live=CurrentThreat(player);
                if(live.Complete && live.Turn==point.Turn && !live.UpdatingIntent && !live.RespawnFading)
                    search=ExploreTurn(player,room,menu,live);
            }
            string history=proof.CanCompare && rematch.Attempts>0?
                $"已试 {rematch.Attempts} 条 · 最远第 {rematch.Furthest} 回合 · 该线溢伤 {rematch.BestOverkill}":
                "本场尚无已匹配的失败路线";
            string detail=!proof.CanCompare?"重开后需重新核对局次、房间、首回合和候选":
                rematch.CanRestart(now)?rematch.CanExplore?"已记下致命路线，仍有未试分支":"可比对的分支已尝试":
                retryNote.Length>0?retryNote:"记录实际出牌；仅在预计致命时保留换线依据";
            string resume=HandoffStatus.Length>0?HandoffStatus:
                !facts.CanRetry?"续战条件未核实，仅保留手动操作":
                "模组联动 → 重启房间 · 符合条件时可选续战一次";
            Adaptive=point.Same(PilotGuard.Sample(player))?
                new(search,facts,proof.Reason,history,detail,resume):null;
        }catch(Exception e){
            Adaptive=null;Stats.Issue("自适应推演暂不可用",e);
        }
    }
}
