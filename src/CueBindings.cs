using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;

namespace PrismHUD;

// The actual references in Choice are the only keys. A localized name, HP,
// item price, combat number or the order of the UI nodes is never a lookup key.
internal static class CueBindings
{
    internal static NCreature Enemy(NCombatRoom room, Creature actor, Choice action)
    {
        if(action?.Kind!=ActionKind.PlayCard || action.A is not CardModel {TargetType:TargetType.AnyEnemy}
           || action.B is not Creature {IsAlive:true,IsEnemy:true} enemy || actor?.CombatState==null
           || !ReferenceEquals(actor.CombatState,enemy.CombatState))return null;
        var node=room.GetCreatureNode(enemy);
        return ReferenceEquals(node?.Entity,enemy)?node:null;
    }

    internal static bool SameEnemy(Choice current,CardModel card,Creature enemy,NCreature node,
        object combat,uint? id)=>
        current?.Kind==ActionKind.PlayCard && ReferenceEquals(current.A,card) &&
        ReferenceEquals(current.B,enemy) && ReferenceEquals(node.Entity,enemy) &&
        enemy.IsAlive && enemy.IsEnemy && ReferenceEquals(enemy.CombatState,combat) &&
        enemy.CombatId==id;

    internal static object Product(MerchantEntry entry)=>entry switch {
        MerchantCardEntry card=>card.CreationResult?.Card,
        MerchantRelicEntry relic=>relic.Model,
        MerchantPotionEntry potion=>potion.Model,
        MerchantCardRemovalEntry or BlitzMerchantEntry=>entry,
        _=>null
    };

    internal static bool Available(MerchantEntry entry,MerchantInventory inventory,object item)
    {
        if(item==null || entry==null || !entry.IsStocked || !ReferenceEquals(entry.Player,inventory.Player)
           || !ReferenceEquals(Product(entry),item))return false;
        if(entry is BlitzMerchantEntry)return inventory.IsBlitzShop && inventory.BlitzChoicesRemaining>0;
        return !inventory.IsBlitzShop && (entry is not MerchantPotionEntry ||
            inventory.Player.HasOpenPotionSlots && !ItemRules.NoPotions(inventory.Player));
    }

    internal static NMerchantSlot FindSlot(NMerchantInventory screen,object item)
    {
        if(item==null||!screen.IsOpen)return null;
        NMerchantSlot match=null;
        foreach(var slot in screen.GetAllSlots())
        {
            if(!slot.IsVisibleInTree()||!Available(slot.Entry,screen.Inventory,item))continue;
            if(match!=null)return null;
            match=slot;
        }
        return match;
    }

    // Cost can invoke pricing hooks. Read it on a decision refresh only.
    internal static bool PriceMatches(Choice action,MerchantEntry entry,int gold)
    {
        if(action?.Kind!=ActionKind.Buy || entry is BlitzMerchantEntry ||
           !ReferenceEquals(Product(entry),action.A))return false;
        int price=entry.Cost;
        return price>=0 && price<=gold && price==action.F0;
    }
}
