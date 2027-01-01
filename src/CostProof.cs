using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

// Reconcile the advice with the existing ticket, never issue a new one from the HUD.
internal static class CostProof
{
    internal static ActionCost? Read(Player p,Threat hit,Choice pick)
    {
        if(!hit.PlayerTurn || p?.Creature is not {CurrentHp:>0} hero || p.PlayerCombatState is not { } hand ||
           hit.HP!=hero.CurrentHp || hit.Block!=hero.Block ||
           pick is not ({Kind:ActionKind.PlayCard,A:CardModel} or {Kind:ActionKind.UsePotion,A:FoulPotion}))return null;
        var point=PilotGuard.Sample(p);
        if(point.Screen is not NCombatRoom || point.Turn!=hit.Turn ||
           PilotGuard.Watch.Peek(point) is not Decision {Kind:DecisionKind.Combat} menu)return null;
        var ask=PilotGuard.Confirmation.Pending;
        if(ask!=null && (ask.Discard || ask.Hp!=hit.HP || ask.Block!=hit.Block || ask.Turn!=point.Turn ||
           !ReferenceEquals(ask.Screen,point.Screen) || !ReferenceEquals(ask.Room,point.Room) ||
           !ReferenceEquals(ask.Actor,p) || !ReferenceEquals(ask.Item,pick.A) || !ReferenceEquals(ask.Target,pick.B)))return null;
        // A new read may wrap the same card or bottle. Identity of the item and
        // target must agree; equal labels, prices or ids are insufficient.
        foreach(var move in menu.Choices){
            if(move.Kind!=pick.Kind || !ReferenceEquals(move.A,pick.A) || !ReferenceEquals(move.B,pick.B))continue;
            if(move.A is CardModel card && ReferenceEquals(card.Owner,p) && PlayableEnergy.Candle(card)){
                foreach(var held in hand.Hand.Cards)
                    if(ReferenceEquals(held,card))return ActionCost.Candle(hit.HP,hit.Block);
            }
            if(move is {A:FoulPotion {TargetType:TargetType.AllEnemies} item,B:null} &&
               PotionFocus.Valid(p,move,out int slot) && (ask==null || ask.BottleSlot==slot))
                return ActionCost.Foul(hit.HP,hit.Block,item.DynamicVars.Damage.BaseValue);
            break;
        }
        return null;
    }
}
