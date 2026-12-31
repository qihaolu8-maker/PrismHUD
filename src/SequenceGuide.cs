using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Preview only. No stored step is passed to the pilot. Store the actual
    // actor, card and node, not just a slot number or a localized card name.
    sealed record SequenceStep(int Index,PulseMove Move,NHandCardHolder Holder,Control Body,
        NCreature Target,uint? Id,int Hp,int Block);

    sealed record SequencePreview(ReadPoint At,object Battle,object Key,double[] Scores,object Frame,
        PulseMove Root,int Index,int Model,int Stars,Threat Hit,CardModel[] Cards,PulseMove[] Offers)
    {
        // May be rebound to a fresh read of the exact same model position.
        internal Decision Menu;
        internal SequenceStep[] Steps;
    }
    SequencePreview followPreview;
    internal void ClearSequence()=>followPreview=null;

    bool SequenceReady(NCombatRoom room,Player player)
    {
        if(!Solo || !InCombat || Thinking || AwaitingScreen || PulseRefreshing || PilotGuard.Moving ||
           PilotGuard.InSettings || !Forecast.Complete || Forecast.UpdatingIntent || Forecast.RespawnFading ||
           Value(controller,"pending")!=null || Value(controller,"preparing")!=null ||
           !ReferenceEquals(NCombatRoom.Instance,room) || !Live(room) || room.IsQueuedForDeletion() ||
           !ReferenceEquals(RunSession.State,player.RunState) || RunSession.State?.Players.Count!=1 ||
           !ReferenceEquals(RunSession.State.Players[0],player) ||
           player.PlayerCombatState is not {Phase:PlayerTurnPhase.Play} turn ||
           turn.TurnNumber!=Forecast.Turn || turn.Energy!=Forecast.Energy ||
           player.Creature.CurrentHp!=Forecast.HP || player.Creature.Block!=Forecast.Block ||
           NModalContainer.Instance?.OpenModal!=null || NTargetManager.Instance?.IsInSelection==true ||
           room.Ui?.Hand is not {IsInCardSelection:false,InCardPlay:false} hand ||
           !Live(hand) || hand.PeekButton?.IsPeeking!=false)return false;
        var window=Layer.GetWindow();
        return GodotObject.IsInstanceValid(window) && window.HasFocus();
    }

    // A new wrapper is not a new decision if every action still maps to the
    // same entity pair and model features. Reject ambiguous matches too.
    int SequenceRoot(Decision menu,List<Choice> targets,double[] scores,PulseMove root,int model,PulseMove[] prior)
    {
        if(menu.Kind!=DecisionKind.Combat || menu.Choices.Count<2 || targets.Count!=menu.Choices.Count ||
           targets.Count!=scores.Length || (prior!=null && prior.Length!=targets.Count) ||
           (uint)model>=scores.Length || !root.Same(PulseChoice(TacticalVisual(menu.Choices[model]))))return -1;
        int index=-1;
        for(int i=0;i<targets.Count;i++){
            var move=PulseChoice(menu.Choices[i]);
            if(!double.IsFinite(scores[i]) || !move.Same(PulseChoice(targets[i])) ||
               (prior!=null && !move.Same(prior[i])))return -1;
            if(!root.Same(move))continue;
            if(index>=0)return -1;
            index=i;
        }
        return index;
    }

    internal void ReadSequence(NCombatRoom room,Player player,Choice primary)
    {
        if(followPreview!=null)followPreview.Menu=null;
        try{
            if(primary?.Kind!=ActionKind.PlayCard || !SequenceReady(room,player) ||
               !ReferenceEquals(CurrentAdvice(),primary))return;
            var at=PilotGuard.Sample(player);
            var root=PulseChoice(primary);
            if(!ReferenceEquals(at.Screen,room) || PilotGuard.Watch.Peek(at) is not Decision menu ||
               Value(controller,"lastKey") is not object key || Value(key,"Kind") is not DecisionKind.Combat ||
               !ReferenceEquals(Value(key,"Run"),player.RunState) || Value(key,"Frame") is not byte[] {Length:>0} frame ||
               Value(key,"Targets") is not List<Choice> targets ||
               Value(controller,"lastScores") is not double[] scores ||
               Value(controller,"lastBestIndex") is not int model)return;
            int index=SequenceRoot(menu,targets,scores,root,model,
                ReferenceEquals(followPreview?.Key,key)?followPreview.Offers:null);
            if(index<0)return;
            var turn=player.PlayerCombatState;
            var cards=turn.Hand.Cards;
            if(followPreview is { } prior && ReferenceEquals(prior.Key,key) && prior.Root.Same(root) &&
               prior.At.Same(at) && ReferenceEquals(prior.Battle,player.Creature.CombatState)){
                if(prior.Index==index && prior.Model==model && ReferenceEquals(prior.Scores,scores) &&
                   ReferenceEquals(prior.Frame,frame))
                    prior.Menu=menu;
                return;
            }
            var snapshot=new CardModel[cards.Count];
            for(int i=0;i<snapshot.Length;i++)snapshot[i]=cards[i];
            // Cache a miss too: unsupported cards should not keep launching
            // the search on every HUD update.
            followPreview=new(at,player.Creature.CombatState,key,scores,frame,root,index,model,turn.Stars,Forecast,
                snapshot,targets.ConvertAll(PulseChoice).ToArray());
            var study=PlanTurn(player,room,menu,Forecast,true,firstOnly:index);
            var line=RouteCompare.ForChoice(study,index);
            if(line is not {Potions:0,Steps.Length:2 or 3})return;
            var holders=room.Ui.Hand.ActiveHolders;
            var pins=new SequenceStep[line.Steps.Length];
            for(int i=0;i<pins.Length;i++){
                var step=line.Steps[i];
                if(step.Potion || (uint)step.ChoiceIndex>=menu.Choices.Count || (uint)step.Slot>=holders.Count)return;
                var choice=menu.Choices[step.ChoiceIndex];
                var holder=holders[step.Slot];
                if(choice.Kind!=ActionKind.PlayCard || choice.A is not CardModel card ||
                   !ReferenceEquals(card.Owner,player) || !Live(holder) || !ReferenceEquals(holder.CardModel,card) ||
                   !Live(holder.CardNode) || !Live(holder.CardNode.Body) || room.Ui.Hand.IsAwaitingPlay(holder) ||
                   !Array.Exists(snapshot,item=>ReferenceEquals(item,card)))return;
                for(int j=0;j<i;j++)if(ReferenceEquals(pins[j].Move.Item,card))return;
                NCreature node=null;
                if(step.Target>=0){
                    if(choice.B is not Creature {IsEnemy:true,IsAlive:true,IsHittable:true} foe ||
                       foe.CombatId!=(uint)step.Target || !ReferenceEquals(foe.CombatState,followPreview.Battle))return;
                    node=room.GetCreatureNode(foe);
                    if(!Live(node) || !ReferenceEquals(node.Entity,foe))return;
                }else if(choice.B!=null && !ReferenceEquals(choice.B,player.Creature))return;
                pins[i]=new(step.ChoiceIndex,PulseChoice(choice),holder,holder.CardNode.Body,node,
                    node?.Entity.CombatId,node?.Entity.CurrentHp??0,node?.Entity.Block??0);
            }
            followPreview.Steps=pins;
            followPreview.Menu=menu;
        }catch(Exception e){Stats.Issue("后续出牌预览",e);}
    }

    // Only compare known references and sample their current transforms here.
    // In particular ActiveHolders materializes a list: do not read it per paint.
    internal FollowPins FollowSequence()
    {
        if(followPreview is not {Menu:{ } menu,Steps:{ } steps} plan)return default;
        try{
            if(plan.At.Screen is not NCombatRoom room || plan.At.Player is not Player p ||
               !SequenceReady(room,p) || !ReferenceEquals(plan.Battle,p.Creature.CombatState) ||
               !ReferenceEquals(Value(controller,"lastKey"),plan.Key) ||
               !ReferenceEquals(Value(controller,"lastScores"),plan.Scores) ||
               Value(controller,"lastBestIndex") is not int model || model!=plan.Model ||
               menu.Kind!=DecisionKind.Combat || menu.Choices.Count!=plan.Scores.Length ||
               !ReferenceEquals(Value(plan.Key,"Frame"),plan.Frame) ||
               Value(plan.Key,"Targets") is not List<Choice> targets || targets.Count!=menu.Choices.Count ||
               p.PlayerCombatState.Stars!=plan.Stars || Forecast.Incoming!=plan.Hit.Incoming ||
               Forecast.EnemyCount!=plan.Hit.EnemyCount || Forecast.Turn!=plan.Hit.Turn ||
               Forecast.HP!=plan.Hit.HP || Forecast.Block!=plan.Hit.Block || Forecast.Energy!=plan.Hit.Energy ||
               CurrentAdvice() is not { } advice || !plan.Root.Same(PulseChoice(advice)))return default;
            var now=PilotGuard.Sample(p);
            if(!plan.At.Same(now) || PilotGuard.Watch.Peek(now) is not Decision latest)return default;
            // The adapter can refresh between HUD ticks. Recheck a replacement
            // menu once, without walking the scene or running PlanTurn again.
            if(!ReferenceEquals(latest,menu)){
                if(SequenceRoot(latest,targets,plan.Scores,plan.Root,model,plan.Offers)!=plan.Index){
                    plan.Menu=null;return default;
                }
                plan.Menu=menu=latest;
            }
            var cards=p.PlayerCombatState.Hand.Cards;
            if(cards.Count!=plan.Cards.Length)return default;
            for(int i=0;i<cards.Count;i++)if(!ReferenceEquals(cards[i],plan.Cards[i]))return default;
            Vector2? second=null,third=null;
            for(int i=0;i<steps.Length;i++){
                var pin=steps[i];
                var holder=pin.Holder;
                if((uint)pin.Index>=menu.Choices.Count || !pin.Move.Same(PulseChoice(menu.Choices[pin.Index])) ||
                   !pin.Move.Same(PulseChoice(targets[pin.Index])) || !Live(holder) || holder.IsQueuedForDeletion() ||
                   !ReferenceEquals(holder.CardModel,pin.Move.Item) || !ReferenceEquals(holder.CardModel.Owner,p) ||
                   room.Ui.Hand.IsAwaitingPlay(holder) || !Live(holder.CardNode) ||
                   !ReferenceEquals(holder.CardNode.Body,pin.Body) || !Live(pin.Body) || pin.Body.IsQueuedForDeletion() ||
                   pin.Body.Size.X<32 || pin.Body.Size.Y<48)return default;
                if(pin.Target!=null && (!Live(pin.Target) || pin.Target.IsQueuedForDeletion() ||
                   !ReferenceEquals(pin.Target.Entity,pin.Move.Target) || pin.Target.Entity is not
                   {IsEnemy:true,IsAlive:true,IsHittable:true} foe || !ReferenceEquals(foe.CombatState,plan.Battle) ||
                   foe.CombatId!=pin.Id || foe.CurrentHp!=pin.Hp || foe.Block!=pin.Block))return default;
                if(i==0)continue;
                var point=pin.Body.GetGlobalTransformWithCanvas()*new Vector2(pin.Body.Size.X*.5f,0);
                if(!float.IsFinite(point.X) || !float.IsFinite(point.Y))return default;
                if(i==1)second=point;else third=point;
            }
            return new(second,third);
        }catch(Exception e){followPreview.Steps=null;Stats.Issue("后续出牌定位",e);return default;}
    }
}
