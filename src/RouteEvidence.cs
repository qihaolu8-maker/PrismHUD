using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// This is proof of the printed base damage only. No assertion about arbitrary
// external modifiers or actual combat completion. Invoke on the main thread,
// immediately after the open desk's PlanTurn(...,preview:true); never cache.
internal static class RouteEvidence
{
    internal static FinisherCheck Read(Player player,NCombatRoom room,Decision menu,TurnStudy study)
    {
        var run=RunSession.State;
        var cm=CombatManager.Instance;
        if(study==null || study.Truncated || !study.Hit.Complete || study.Hit.PracticeTurns>0 ||
           menu?.Kind!=DecisionKind.Combat || !GodotObject.IsInstanceValid(room) ||
           !ReferenceEquals(room,NCombatRoom.Instance) || room.IsQueuedForDeletion() || !room.IsVisibleInTree() ||
           RunManager.Instance?.NetService?.Type!=NetGameType.Singleplayer ||
           player==null || run is not {Players.Count:1,GameMode:GameMode.Standard,Modifiers.Count:0} ||
           run.CurrentRoom is not CombatRoom {RoomType:RoomType.Monster,CombatState:{ } state} ||
           !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(player.Creature.CombatState,state) ||
           !cm.IsInProgress || cm.IsOverOrEnding || cm.IsEnemyTurnStarted || cm.PlayerActionsDisabled ||
           player.PlayerCombatState is not {Phase:PlayerTurnPhase.Play} hand ||
           room.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} ui ||
           state.CurrentSide!=CombatSide.Player || state.Enemies.Count is <1 or >3 ||
           state.Enemies.Count!=study.Hit.EnemyCount || hand.TurnNumber!=study.Turn ||
           hand.Stars!=study.Stars || hand.Energy!=study.Hit.Energy ||
           player.Creature.CurrentHp!=study.Hit.HP || player.Creature.MaxHp!=study.Hit.MaxHP ||
           player.Creature.Block!=study.Hit.Block ||
           player.Creature.Powers.Count!=0 || player.Relics.Any(r=>!r.IsMelted &&
               r is not (BurningBlood or BlackBlood or RingOfTheSnake or CrackedCore or Circlet)))return null;
        var point=PilotGuard.Sample(player);
        if(!ReferenceEquals(point.Screen,room) || !ReferenceEquals(PilotGuard.Watch.Peek(point),menu))return null;
        var foes=new Dictionary<int,Creature>();
        foreach(var foe in state.Enemies){
            if(!foe.IsEnemy || !foe.IsAlive || !foe.IsHittable || foe.Powers.Count!=0 ||
               foe.Monster==null || foe.Monster.GetType().Assembly!=typeof(CardModel).Assembly ||
               foe.CombatId is not uint id || id>int.MaxValue || !ReferenceEquals(foe.CombatState,state) ||
               !foes.TryAdd((int)id,foe))return null;
            var node=room.GetCreatureNode(foe);
            if(!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion() ||
               !node.IsVisibleInTree() || !ReferenceEquals(node.Entity,foe))return null;
        }
        var direct=new List<HandStep>();
        var holders=ui.ActiveHolders;
        foreach(var (index,line) in study.VerifiedFrontiers){
            var first=line.Steps[0];
            if(first.Potion || first.Damage<=0)continue;
            if((uint)index>=menu.Choices.Count || menu.Choices[index] is not
               {Kind:ActionKind.PlayCard,A:CardModel card,B:Creature target} ||
               !foes.TryGetValue(first.Target,out var expected) || !ReferenceEquals(target,expected) ||
               !ReferenceEquals(card.Owner,player) || !hand.Hand.Cards.Any(x=>ReferenceEquals(x,card)) ||
               ActionCue.FindSlot(holders,card,h=>GodotObject.IsInstanceValid(h) &&
                   !h.IsQueuedForDeletion() && h.IsVisibleInTree()?h.CardModel:null)!=first.Slot ||
               ui.IsAwaitingPlay(holders[first.Slot]))return null;
            if(card is not (StrikeDefect or StrikeFool or StrikeIronclad or StrikeNecrobinder or StrikeRegent or StrikeSilent) ||
               card.TargetType!=TargetType.AnyEnemy || card.Enchantment!=null || card.Affliction!=null ||
               card.BaseReplayCount!=0 || card.ExtraReplayThisTurn!=0 || card.EnergyCost.HasLocalModifiers ||
               first.Cost!=card.EnergyCost.Canonical || first.Stars!=0 || first.Hits!=1 ||
               card.DynamicVars.Damage.BaseValue!=first.Damage)continue;
            var effects=ModFacts.Enchantments(card);
            if(effects.Complete && !effects.Unknown && effects.Count==0)direct.Add(first);
        }
        if(direct.Count==0)return null;
        return new(study,ModFacts.CardPlaysLeft(player),
            foes.Select(f=>new FinishTarget(f.Key,f.Value.CurrentHp,f.Value.Block)).ToArray(),direct.ToArray());
    }
}
