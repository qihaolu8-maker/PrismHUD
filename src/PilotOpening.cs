using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // The selected line alone cannot tell us whether an alternative got
    // cheaper or a previously harmless target became dangerous.
    internal sealed record PilotBasis(bool Full,object Combat,object Queue,uint Serial,
        Threat Hit,int Stars,int Limit,HandStep[] Cards,byte[] Frame,FinishInput Finisher=null)
    {
        internal bool Matches(PilotBasis fresh)=>fresh!=null && Full==fresh.Full &&
            ReferenceEquals(Combat,fresh.Combat) && ReferenceEquals(Queue,fresh.Queue) &&
            Serial==fresh.Serial && Hit==fresh.Hit && Stars==fresh.Stars && Limit==fresh.Limit &&
            Cards.AsSpan().SequenceEqual(fresh.Cards) && Frame.AsSpan().SequenceEqual(fresh.Frame) &&
            FinishMemo.Same(Finisher,fresh.Finisher);
    }

    readonly TempoMemo memo=new();
    TacticalChoice RankOpening(Player player,Decision menu,TurnInput input,double[] scores,int model,
        byte[] frame,TacticalChoice original,out PilotBasis basis,bool submitting)
    {
        basis=null;
        var hit=input.Hit;
        if(hit.InDread || hit.Attacks<=0 || !PlannerReady || !Solo || UnsafeSave || Stats.SaveProblem ||
           PilotGuard.Locked || PilotGuard.KeepingPotions || PilotGuard.Confirmation.Waiting ||
           PilotGuard.Watch.Recovering || Policy.CheckingIntent || PulseRefreshing ||
           RunManager.Instance?.ActionQueueSet is not {IsEmpty:true} queue ||
           !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(player)),menu) ||
           !input.Actions.Any(a=>a.ChoiceIndex!=model && scores[a.ChoiceIndex]>=.025 &&
               scores[model]-scores[a.ChoiceIndex]<=.10000001))return original;
        uint serial=queue.NextActionId;
        bool full=FullActive;
        if(!ReadAdaptive(player).CanDeepen)return original;
        int end=-1;
        List<int> potions=null;
        for(int i=0;i<menu.Choices.Count;i++){
            var c=menu.Choices[i];
            switch(c.Kind){
                case ActionKind.PlayCard:break;
                case ActionKind.EndTurn when end<0:end=i;break;
                case ActionKind.UsePotion:
                case ActionKind.DiscardPotion:
                    if(!PotionFocus.Valid(player,c,out _))return original;
                    (potions??=new()).Add(i);
                    break;
                default:return original;
            }
        }
        var pick=memo.Choose(hit,input.Stars,input.Actions,input.Limit,scores,model,end,
            original,potions?.ToArray(),submitting);
        Audit.Sample(memo.Reused,submitting);
        if(pick==null || !Driving || full!=FullActive || !queue.IsEmpty || serial!=queue.NextActionId ||
           !ReferenceEquals(queue,RunManager.Instance.ActionQueueSet) ||
           !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(player)),menu))return original;
        basis=new(full,player.Creature.CombatState,queue,serial,hit,input.Stars,input.Limit,
            input.Actions.ToArray(),frame.ToArray());
        return pick with{Robust=true};
    }
}
