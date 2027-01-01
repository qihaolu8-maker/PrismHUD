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
    FinishInput prior;
    FinishSearch result;

    internal static bool Same(FinishInput a,FinishInput b)=>a==null?b==null:
        b!=null && a.Hit==b.Hit && a.Complete==b.Complete && a.Weak==b.Weak &&
        a.Strength==b.Strength && a.Stars==b.Stars && a.CardLimit==b.CardLimit &&
        a.Enemies.AsSpan().SequenceEqual(b.Enemies) && a.Cards.AsSpan().SequenceEqual(b.Cards);

    internal void Clear(){prior=null;result=null;}
    internal FinishSearch Compare(FinishInput input,bool submitting){
        if(input==null || submitting){
            Clear();
            return input==null?null:FinishSearch.Build(input);
        }
        if(Same(prior,input))return result;
        var search=FinishSearch.Build(input);
        prior=input with{Enemies=input.Enemies.ToArray(),Cards=input.Cards.ToArray()};
        return result=search;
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
           hit.RespawnFading || hit.HasEndCost || hit.DreadLimit.HasValue ||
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
        if(!near || count>FinishSearch.MaxRows ||
           ReadFinish(p,room,menu,hit) is not {Complete:true} input || input.Cards.Length!=count ||
           !input.Cards.Any(c=>c.Damage>0))return null;
        var report=pilotFinish.Compare(input,submitting);
        if(report.Recommend(model) is not { } pick || scores[pick.Index]<.025 ||
           scores[model]-scores[pick.Index]>.10000001 || menu.Choices[pick.Index].Kind!=ActionKind.PlayCard ||
           !Driving || full!=FullActive || !queue.IsEmpty || serial!=queue.NextActionId ||
           !ReferenceEquals(queue,RunManager.Instance.ActionQueueSet) ||
           !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(p)),menu))return null;
        var line=pick.Line;
        basis=new(full,p.Creature.CombatState,queue,serial,hit,input.Stars,input.CardLimit,
            line.Steps.ToArray(),frame.ToArray(),input);
        string target=line.Steps[0].Target>=0?$" → #{line.Steps[0].Target}":"";
        string gain=pick.Full?$"{line.Steps.Length} 步可清场":$"优先处理来袭 {pick.ThreatRemoved} 的目标";
        return new(pick.Index,false,line,$"斩杀{target} · {gain} · 每步重算"){Finish=true};
    }
}
