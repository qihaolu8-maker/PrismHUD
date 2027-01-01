using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// Only value snapshots can be cached. Neither an approval nor an executable
// object is retained. The actual submission must repeat the whole search.
internal sealed class FinishMemo
{
    FinishSearch result;

    internal static bool Same(FinishInput a,FinishInput b)=>a==null?b==null:
        a.Same(b);

    internal void Clear()=>result=null;
    internal FinishSearch Compare(FinishInput input,bool submitting){
        if(input==null || submitting){
            Clear();
            return input==null?null:FinishSearch.Build(input);
        }
        if(result?.Matches(input)==true)return result;
        return result=FinishSearch.Build(input);
    }
}

internal sealed partial class Bridge
{
    readonly FinishMemo pilotFinish=new();

    TacticalChoice RankFinish(Player p,NCombatRoom room,Decision menu,Threat hit,double[] scores,
        int model,byte[] frame,bool submitting,out PilotBasis basis)
    {
        basis=null;
        if(!PlannerReady || !Solo || UnsafeSave || Stats.SaveProblem || PilotGuard.Locked ||
           PilotGuard.KeepingPotions || PilotGuard.Confirmation.Waiting || PilotGuard.Watch.Recovering ||
           Policy.CheckingIntent || PulseRefreshing || hit.PracticeTurns!=0 || hit.UpdatingIntent ||
           hit.RespawnFading || !hit.InDread && (hit.HasEndCost || hit.DreadLimit.HasValue) ||
           hit.InDread && (hit.UnclearDread || hit.DreadLimit==0 || hit.Level==Danger.Heavy) ||
           RunManager.Instance?.ActionQueueSet is not {IsEmpty:true} queue ||
           scores.Length>64 || scores.Any(v=>!double.IsFinite(v) || v<0 || v>1 || v>scores[model]))return null;
        bool full=FullActive;
        uint serial=queue.NextActionId;
        int count=0,ends=0;
        bool near=false;
        for(int i=0;i<menu.Choices.Count;i++){
            var c=menu.Choices[i];
            switch(c.Kind){
                case ActionKind.PlayCard:
                    count++;
                    near|=i!=model && scores[i]>=.025 && scores[model]-scores[i]<=.10000001;
                    break;
                case ActionKind.EndTurn:if(++ends>1)return null;break;
                case ActionKind.UsePotion:
                case ActionKind.DiscardPotion:
                    if(!PotionFocus.Valid(p,c,out _))return null;
                    break;
                default:return null;
            }
        }
        bool priority=Policy.BlastPriority && hit.InDread && hit.MaxBlast>0;
        if((!near && !priority) || count>FinishSearch.MaxRows ||
           ReadFinish(p,room,menu,hit) is not {Complete:true} input || input.Cards.Length!=count ||
           input.Hit.InDread!=hit.InDread || !hit.InDread && !input.Cards.Any(c=>c.Damage>0))return null;
        var report=pilotFinish.Compare(input,submitting);
        // Unknown domains abstain; no fallback to the standard finisher.
        var dread=hit.InDread?DreadPlan.Build(input,report,model):null;
        var pick=hit.InDread?dread.Pick:report.Recommend(model);
        if(pick==null || (uint)pick.Index>=scores.Length || menu.Choices[pick.Index].Kind!=ActionKind.PlayCard ||
           !Driving || full!=FullActive || !queue.IsEmpty || serial!=queue.NextActionId ||
           !ReferenceEquals(queue,RunManager.Instance.ActionQueueSet) ||
           !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(p)),menu))return null;
        bool outside=scores[pick.Index]<.025 || scores[model]-scores[pick.Index]>.10000001;
        if(outside && (!priority || scores[model]<=0 || dread?.CanPrioritizeBlast(input)!=true ||
           menu.Choices[model].A==null || !ReferenceEquals(menu.Choices[model].A,menu.Choices[pick.Index].A) ||
           menu.Choices[model].B==null || menu.Choices[pick.Index].B==null ||
           ReferenceEquals(menu.Choices[model].B,menu.Choices[pick.Index].B)))return null;
        var line=pick.Line;
        basis=new(full,p.Creature.CombatState,queue,serial,hit,input.Stars,input.CardLimit,
            line.Steps.ToArray(),frame.ToArray(),input);
        string target=line.Steps[0].Target>=0?$" → #{line.Steps[0].Target}":"";
        if(hit.InDread)return new(pick.Index,false,line,
            (outside?"恐惧 · 防爆优先 · ":"恐惧 · ")+dread.Reason){Dread=true};
        string gain=pick.Full?$"{line.Steps.Length} 步可清场":$"优先处理来袭 {pick.ThreatRemoved} 的目标";
        return new(pick.Index,false,line,$"斩杀{target} · {gain} · 每步重算"){Finish=true};
    }
}
