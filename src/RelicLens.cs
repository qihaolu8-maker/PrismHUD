using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// An unrecognised assembly never supplies a trusted key, even for an ID
// identical to a built-in relic. Shop prices are snapshots, not offers to buy.
internal readonly record struct RelicInput(string Key,string Name,int? Price=null);
internal enum Pairing { Unknown, Context, Link, Conflict }
internal sealed record RelicNote(RelicInput Item,Pairing Kind,string Summary,string Detail);
internal sealed record RelicSheet(RelicNote[] Offers,RelicNote[] Owned,int Gold);

internal sealed partial class DeckProfile
{
    internal RelicSheet InspectRelics(RelicInput[] owned,RelicInput[] offers,int gold,int potions,int capacity)
    {
        var keys=new HashSet<string>(owned.Select(x=>x.Key),StringComparer.Ordinal);
        RelicNote Read(RelicInput item,bool candidate)
        {
            RelicNote Conflict(string reason,string effect)=>new(item,Pairing.Conflict,reason,effect);
            RelicNote Context(string reason,string effect)=>new(item,Pairing.Context,reason,effect);
            RelicNote Unknown()=>new(item,Pairing.Unknown,"效果未核实","请查看游戏说明，不据此调整购买或领取。");
            string key=item.Key;
            if(string.IsNullOrEmpty(key))return Unknown();
            if(candidate && keys.Contains(key))return Context("已经持有同类遗物","重复获得是否叠加未核实。");
            switch(key){
                case "SOZU" when keys.Contains("SACRED_BARK"):
                case "SACRED_BARK" when keys.Contains("SOZU"):
                    return Conflict("添水 × 神圣树皮",$"药水 {potions}/{capacity} · 已有药仍可用，但无法补充新药。");
                case "SOZU":
                    return Context("不能再获得药水",$"现有 {potions} 瓶 · {Math.Max(0,capacity-potions)} 个空槽无法补充。");
                case "SACRED_BARK":
                    return Context("药效联动",$"现有 {potions} 瓶药水 · 需逐瓶核对实际增益。");
                case "COFFEE_DRIPPER" when keys.Contains("FUSION_HAMMER"):
                case "FUSION_HAMMER" when keys.Contains("COFFEE_DRIPPER"):
                    return Conflict("营火两项受限","无法休息和锻造 · 留意其他营火选项与回复来源。");
                case "FUSION_HAMMER":
                    return Context("营火不能锻造",$"目前有 {deck.Count(c=>c.Known && !c.Basic && c.Upgradable)} 张可升级的非基础牌可核对。");
                case "COFFEE_DRIPPER":
                    return Context("营火不能休息","需要依靠营火以外的回复来源。");
                case "RUNIC_DOME":
                    return Conflict("隐藏敌方意图","无法核实来袭，自动结束回合可能暂停。");
                case "RUNIC_PYRAMID" when keys.Contains("SNECKO_EYE"):
                case "SNECKO_EYE" when keys.Contains("RUNIC_PYRAMID"):
                    return Conflict("保留手牌 × 随机费用","高费牌可能滞留手中，留意出牌和腾空手牌的能力。");
                case "SNECKO_EYE":
                    return Context("费用随机化",$"基础 0–1 费 {Axes[3]} 张 · 原费曲线不再代表实战费用。");
                case "RUNIC_PYRAMID":
                    return Context("保留手牌",$"牌组有 {deck.Count(c=>c.Kind==DeckKind.Curse)} 张诅咒，留意手牌空间。");
                case "VELVET_CHOKER":
                    return paths.Any(p=>p.Path.Chain && p.Linked)
                        ?Conflict("连打受限","每回合最多出 6 张牌 · 核对小刀与零费循环。")
                        :Context("每回合最多出 6 张牌",$"基础 0–1 费 {Axes[3]} 张 · 留意生成牌占用次数。");
            }
            // Use the same exact-ID component sets as the build radar. Do
            // not give a synergy bonus merely for the character or card type.
            var role=paths.FirstOrDefault(p=>p.Path.Gear.Contains(key));
            if(role==null)return Unknown();
            if(Limited)return Context("证据不足","至少半数牌效果未核实，暂不推断构筑联动。");
            if(role.Sources==0)return Context(role.Path.Name+" · 缺启动牌","未识别到对应的启动牌，不预估触发次数。");
            string basis=role.Sources==1?$"{role.SourceName}启动 · {role.Payoffs} 张联动牌":
                $"{role.SourceName}等 {role.Sources} 张启动牌 · {role.Payoffs} 张联动牌";
            if(role.Path.Chain && keys.Contains("VELVET_CHOKER"))
                return Conflict(role.Path.Name+" · 项圈限次",basis+"，注意单回合出牌上限。");
            return new(item,Pairing.Link,role.Path.Name+(candidate&&!role.Linked?" · 新联动":" · 可联动"),basis);
        }
        // Keep the identity and order of the choices. Sort only owned items.
        return new(offers.Select(x=>Read(x,true)).ToArray(),
            owned.Select(x=>Read(x,false)).OrderByDescending(x=>x.Kind).ToArray(),gold);
    }
}
