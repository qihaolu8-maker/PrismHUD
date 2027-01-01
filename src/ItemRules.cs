using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using Sts2Headless;

namespace PrismHUD;

// Only remove physically impossible actions or pure healing with a known
// permanent block. Do not infer usability from the translated name.
internal static class ItemRules
{
    internal static bool NoPotions(Player p)=>ModFacts.Has(p,"SOZU");
    internal static bool Pickup(Choice c)=>c is {Kind:ActionKind.Buy,A:PotionModel} or
        {Kind:ActionKind.TakeReward,A:PotionReward};

    // The shop/reward reader offers to discard an owned bottle to free a
    // slot. This is not a reason to discard when acquisition itself is blocked.
    internal static bool MakeSpace(Choice c,DecisionKind? kind)=>
        c?.Kind==ActionKind.DiscardPotion && kind is DecisionKind.Shop or DecisionKind.Rewards;

    internal static string Conflict(Player player,Choice c,DecisionKind? kind=null)
    {
        if(player==null || c==null)return null;
        if(c.Kind is ActionKind.UsePotion or ActionKind.Buy && c.A is BloodPotion or RegenPotion && BloomGuard.Active(player))
            return "绽放印记 · 恢复类药水无法回血";
        if(MakeSpace(c,kind) && NoPotions(player))return "添水 · 无需丢弃已有药水";
        if(Pickup(c)){
            if(NoPotions(player))return "添水 · 无法获得新药水";
            if(!player.HasOpenPotionSlots)return "药水槽已满";
            var item=c.A is PotionReward reward?reward.Potion:(PotionModel)c.A;
            if(item==null || player.RunState==null)return "无法核对这瓶药水";
            // The same read-only eligibility predicate as PotionCmd.TryToProcure.
            // Never attempt a purchase or a pickup to test eligibility.
            if(!Hook.ShouldProcurePotion(player.RunState,player.Creature.CombatState,item,player))
                return "当前效果禁止获取这瓶药水";
        }
        if(c.Kind!=ActionKind.RestOption || c.A is not RestSiteOption option)return null;
        if(!option.IsEnabled)return "营火选项已不可用";
        if(option is HealRestSiteOption && ModFacts.Has(player,"COFFEE_DRIPPER"))
            return "咖啡滤杯 · 无法休息";
        if(option is SmithRestSiteOption && ModFacts.Has(player,"FUSION_HAMMER"))
            return "熔融之锤 · 无法锻造";
        return null;
    }

    // Filter the fresh list only, before inference. Never turn an unusable
    // item into automatic consent to discard or walk past a reward.
    internal static string Filter(Player player,Decision d)
    {
        string reason=null,selfHit=null;
        for(int i=d.Choices.Count-1;i>=0;i--){
            string problem=Conflict(player,d.Choices[i],d.Kind)??FoulGuard.Block(player,d,d.Choices[i]);
            if(problem==null)continue;
            if(d.Kind==DecisionKind.Combat && d.Choices[i] is {Kind:ActionKind.UsePotion,A:FoulPotion})
                selfHit=problem;
            reason=problem;
            d.Choices.RemoveAt(i);
        }
        if(reason==null)return null;
        // Removing a dangerous potion is not permission for the adapter
        // to take its only remaining option (notably EndTurn) automatically.
        if(selfHit!=null && CandleGuard.NeedsReview(d))return selfHit;
        return d.Choices.All(c=>c.Kind is ActionKind.DiscardPotion or ActionKind.Leave)?reason:null;
    }
}
