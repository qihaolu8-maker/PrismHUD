using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using Sts2Headless;

namespace PrismHUD;

// FoulPotion uses the same target enum as ExplosiveAmpoule, but the effect
// hits every non-pet creature. Outside combat it targets a merchant instead.
internal static class FoulGuard
{
    internal const string Duplicate="药槽已满，剩下的污浊药水与已有药水重复";
    const string NoGold="无法获得金币，不建议向商人投掷污浊药水";
    internal const string Stop="污浊药水 · 按基础伤害可能致命，已排除";

    static bool AtRisk(Player p,decimal damage)=>damage>=p.Creature.CurrentHp+(decimal)p.Creature.Block;

    // Rendering must not re-run the potion's custom usability hook.
    internal static bool Fatal(Player p,Choice action)=>
        action is {Kind:ActionKind.UsePotion,A:FoulPotion {TargetType:TargetType.AllEnemies} item} &&
        p?.Creature is {CurrentHp:>0} && ReferenceEquals(item.Owner,p) && AtRisk(p,item.DynamicVars.Damage.BaseValue);

    // At capacity the adapter moves the pending bottles out of Choices into
    // Shown. Never trade away another bottle just to avoid a same-kind swap.
    internal static bool RedundantSwap(Player player,Decision menu)
    {
        if(menu?.Kind!=DecisionKind.Rewards || player.HasOpenPotionSlots ||
           !player.PotionSlots.Any(x=>x is FoulPotion && !x.IsQueued && !x.HasBeenRemovedFromState &&
               ReferenceEquals(x.Owner,player)))return false;
        bool found=false;
        foreach(var (obj,zone,_) in menu.Shown){
            if(zone!=Zone.Offer || obj is not PotionReward {SuccessfullySelected:false} reward)continue;
            if(reward.Potion is not FoulPotion)return false;
            found=true;
        }
        return found;
    }

    internal static string Block(Player player,Decision menu,Choice choice)
    {
        if(choice.Kind==ActionKind.DiscardPotion)return RedundantSwap(player,menu)?Duplicate:null;
        if(choice is not {Kind:ActionKind.UsePotion,A:FoulPotion item})return null;
        if(choice.B!=null || !ReferenceEquals(item.Owner,player) || item.IsQueued ||
           item.HasBeenRemovedFromState || !item.PassesCustomUsabilityCheck)
            return "污浊药水或使用场景已改变";
        if(menu.Kind==DecisionKind.Combat && item.TargetType==TargetType.AllEnemies &&
           player.Creature.CombatState!=null){
            decimal damage=item.DynamicVars.Damage.BaseValue;
            if(damage<=0)return "无法核实污浊药水的自伤";
            if(AtRisk(player,damage))
                return "污浊药水会波及自己，按基础伤害可能致命";
            return null;
        }
        if(menu.Kind!=DecisionKind.Combat && item.TargetType==TargetType.TargetedNoCreature){
            if(player.RunState?.CurrentRoom is MerchantRoom)
                return ModFacts.Has(player,"ECTOPLASM")?NoGold:null;
            if(player.RunState?.CurrentRoom is EventRoom {CanonicalEvent:FakeMerchant})return null;
        }
        return "当前不能向商人投掷污浊药水";
    }

    internal static string Caution(Player player,Choice action)
    {
        if(action is not {Kind:ActionKind.UsePotion,A:FoulPotion item})return null;
        if(item.TargetType==TargetType.AllEnemies)
            return $"也会伤到自己 · 基础伤害 {item.DynamicVars.Damage.BaseValue:0.##} · 格挡 {player.Creature.Block}";
        return MerchantEffect(player,item)??"污浊药水 · 当前没有可核实的商人";
    }

    static string MerchantEffect(Player player,FoulPotion item,bool browsing=false)=>player.RunState?.CurrentRoom switch{
        EventRoom {CanonicalEvent:FakeMerchant}=>"向假商人投掷会触发战斗，不是换金币",
        MerchantRoom when ModFacts.Has(player,"ECTOPLASM")=>NoGold,
        MerchantRoom=>(browsing?"污浊药水 · 收起货架后投给商人":"投给商人")+$" · 基础收益 {item.DynamicVars.Gold.BaseValue:0.##} 金",
        _=>null
    };

    internal static string ShopHint(Player player)
    {
        foreach(var slot in player.PotionSlots)
            if(slot is FoulPotion item && !item.IsQueued && !item.HasBeenRemovedFromState &&
               ReferenceEquals(item.Owner,player) && MerchantEffect(player,item,true) is string effect)
                return effect;
        return "";
    }
}
