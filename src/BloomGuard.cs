using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// The adapter understands ENJOY_TEA and HEAL, but SpireNet 2.2 has no
// MarkOfTheBloom token. This affects the advisor's actions, not game buttons.
internal sealed record BloomNote(string Site,string Reason,string Advice,string Detail,bool Manual=true);

internal static class BloomGuard
{
    internal const string Drink="ROUND_TEA_PARTY.pages.INITIAL.options.ENJOY_TEA";
    internal const string Fight="ROUND_TEA_PARTY.pages.INITIAL.options.PICK_FIGHT";
    internal const string Continue="ROUND_TEA_PARTY.pages.PICK_FIGHT.options.CONTINUE_FIGHT";

    // BetterExperience is optional. Match the actual runtime relic, not the
    // localized name, character HP, or whether Rest is visually enabled.
    internal static bool Active(Player p)=>ModFacts.Has(p,"MARK_OF_THE_BLOOM");

    static bool Rest(Choice c)=>c.Kind==ActionKind.RestOption && c.A is HealRestSiteOption;
    static string EventKey(Choice c)=>c.Kind==ActionKind.EventOption && c.A is EventOption o?o.TextKey:null;

    internal static bool Reject(Player p,Choice action)=>
        (Rest(action)||EventKey(action) is Drink or Fight or Continue) && Active(p);

    // Never convert an invalid heal into consent to lose HP, skip the camp,
    // discard a potion or buy something. Stop on ambiguous choices.
    internal static BloomNote Filter(Player p,ref Decision decision)
    {
        if(decision?.Kind is not (DecisionKind.Event or DecisionKind.RestSite) || !Active(p))return null;
        var choices=decision.Choices;
        if(decision.Kind==DecisionKind.RestSite)
        {
            if(!choices.Exists(c=>Rest(c)))return null;
            string extra="有其他休息效果时可手动选择。";
            var poison=p.Relics.OfType<RoyalPoison>().FirstOrDefault(r=>!r.IsMelted);
            if(poison!=null)
            {
                int damage=poison.DynamicVars.Damage.IntValue;
                if(damage>0 && p.Creature.CurrentHp<=damage)
                {
                    decision=null;
                    return new("营火","休息回血 0 · 无法靠休息脱险",
                        $"王室猛毒首回合伤害 {damage} · 可能致命","请先核对保命效果，再决定是否前进。");
                }
            }
            if(!choices.Exists(c=>c.Kind==ActionKind.RestOption &&
                c.A is RestSiteOption {IsEnabled:true} and not HealRestSiteOption))
            {
                decision=null;
                return new("营火","休息回血 0 · 未发现其他营火操作","不会自动跳过营火",extra);
            }
            // SpireNet maps each remaining object back to its original option.
            // Only trim the fresh adapter list before observation / inference.
            choices.RemoveAll(Rest);
            return new("营火","绽放印记 · 休息回血 0，已排除","",extra,false);
        }
        if(!choices.Exists(c=>EventKey(c) is Drink or Fight or Continue))return null;
        bool initial=choices.Exists(c=>EventKey(c)==Drink);
        var costOption=choices.FirstOrDefault(c=>EventKey(c) is Fight or Continue)?.A as EventOption;
        decision=null;
        int? cost=null;
        if(costOption is {IsLocked:false,WasChosen:false} &&
           RunManager.Instance?.EventSynchronizer?.GetEventForPlayer(p) is RoundTeaParty tea &&
           ReferenceEquals(tea.Owner,p) && !tea.IsFinished &&
           tea.CurrentOptions.Any(o=>ReferenceEquals(o,costOption)))
        {
            // Use the same damage variable as RoundTeaParty.ContinueFight.
            var damage=tea.DynamicVars.Damage.BaseValue;
            if(damage>=0 && damage<=int.MaxValue)cost=(int)Math.Ceiling(damage);
        }
        return Tea(p.Creature.CurrentHp,cost,initial);
    }

    internal static BloomNote Tea(int hp,int? cost,bool initial)
    {
        string reason=initial?"喝茶回血 0 · 仍会获得王室猛毒":"斗殴会扣血 · 无法再恢复生命";
        if(cost is not int n || hp<=0)return new("圆桌茶会",reason,"请核对斗殴代价","无法确认当前选项，不自动代选。");
        if(hp<=n)return new("圆桌茶会",reason,$"斗殴可能致命 · 生命 {hp} / 代价 {n}","请手动权衡，接管已暂停。");
        return new("圆桌茶会",reason,initial?"可考虑挑事斗殴":"继续斗殴前请确认",
            $"按界面扣 {n} 点：{hp} → {hp-n} 生命 · 需手选");
    }
}
