using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PrismHUD;

// Only static facts reach the renderer. No model, delegates or gameplay
// commands; an absent field and an explicit zero are different observations.
internal sealed record EffectRow(string Group,string Name,string Source,string Detail,string Note,
    bool Unknown=false,bool Conflict=false);

internal readonly record struct LensCost(int? Energy,bool X,bool Modified,int? Stars,bool StarX);
internal readonly record struct LensBonus(int Count,int Damage,int Block,string Parts,bool Complete);

internal sealed record EffectLens(string Summary,EffectRow[] Rows)
{
    internal static readonly EffectLens Unavailable=new("等待可读取的单人局面",[]);
    internal static EffectLens Collect(string group,List<EffectRow> rows,bool extraRules)
    {
        int unknown=rows.Count(r=>r.Unknown),warnings=rows.Count(r=>r.Conflict);
        return new($"{group}与装备 · {rows.Count} 项 · 待核实 {unknown} · 冲突 {warnings}"+
            (extraRules?" · 额外规则未计入":""),rows.ToArray());
    }

    static string N(decimal number)=>number.ToString(CultureInfo.InvariantCulture);
    internal static EffectRow Card(string scope,string name,LensCost cost,decimal? damage,decimal? block,
        int? hits,LensBonus bonus,bool dynamic,bool candle)
    {
        bool complete=bonus.Complete && bonus.Count is >=0 and <=3 &&
            bonus.Damage is >=0 and <=300000 && bonus.Block is >=0 and <=300000 &&
            (bonus.Damage==0 || damage is >=0 and <=1000000) && (bonus.Block==0 || block is >=0 and <=1000000) &&
            (bonus.Count>0 || bonus.Damage==0 && bonus.Block==0);
        var tags=new List<string>();
        var hints=new List<string>();
        tags.Add(cost.X?"X 费":cost.Energy is >=0?$"原费 {cost.Energy}":"原费 —");
        if(cost.StarX)tags.Add("星辰 X");
        else if(cost.Stars is >=0)tags.Add($"星辰 {cost.Stars}");
        bool variable=cost.X || cost.StarX || cost.Modified;
        if(variable)hints.Add("费用动态，核对实付");
        void Add(string label,decimal? raw,int amount){
            if(raw is not (>=0 and <=1000000))return;
            string text=N(raw.Value);
            if(complete && amount>0)text+=$" + {amount} = {N(raw.Value+amount)}";
            tags.Add(label+" "+text);
        }
        Add("伤害",damage,bonus.Damage);
        Add("格挡",block,bonus.Block);
        if(hits is >1)tags.Add($"{hits} 段");
        if(bonus.Parts.Length>0)hints.Add(bonus.Parts);
        if(!complete)hints.Add("附魔未核实，不合计");
        if(dynamic)hints.Add("另有动态效果");
        if(candle)hints.Add("蓝蜡烛 · 打出诅咒会自伤");
        if(damage==null && block==null && !dynamic && !candle)hints.Add("未读取到固定伤害或格挡");
        string source=bonus.Count>1?$"原生 · 多重附魔 ×{bonus.Count}":bonus.Count==1?"原生 · 附魔":"原生";
        return new(scope,name,source,string.Join(" · ",tags),
            hints.Count==0?"仅基础字段，不计战斗状态":string.Join(" · ",hints),
            variable || cost.Energy is null or <0 || dynamic || !complete || damage==null && block==null,candle);
    }

    internal static EffectRow Potion(string name,string id,decimal? amount,HashSet<string> active)
    {
        bool healing=id is "BLOOD_POTION" or "REGEN_POTION";
        bool noHeal=healing && active.Contains("MARK_OF_THE_BLOOM");
        bool noFill=id=="ENTROPIC_BREW" && active.Contains("SOZU");
        bool bark=active.Contains("SACRED_BARK");
        string label=id switch{
            "BLOCK_POTION"=>"基础格挡","FIRE_POTION"=>"基础伤害","EXPLOSIVE_AMPOULE"=>"基础群伤",
            "BLOOD_POTION"=>"基础回复比例","ENERGY_POTION"=>"基础能量",_=>null
        };
        bool known=label!=null && amount is >0 and <=1000000 && (id!="BLOOD_POTION" || amount<=100);
        string text=known?label+" "+N(amount.Value)+(id=="BLOOD_POTION"?"%":""):
            id=="ENTROPIC_BREW"?"按空槽补药":"药效数值待核实";
        string note=noHeal?"禁疗生效 · 不计回复":noFill?"添水生效 · 无法补药":
            bark?"神圣树皮在场 · 不重复计算倍率":"未计入目标与使用触发";
        return new("药水",name,"原生",text,note,!known || bark,noHeal || noFill);
    }

    internal static EffectRow Relic(string name,string id,bool native,HashSet<string> active)
    {
        bool Pair(string a,string b)=>id==a && active.Contains(b) || id==b && active.Contains(a);
        string effect=id switch{
            "SOZU"=>"不能获得新药水","SACRED_BARK"=>"强化药水效果","VELVET_CHOKER"=>"限制每回合出牌次数",
            "MARK_OF_THE_BLOOM"=>"无法回复生命","COFFEE_DRIPPER"=>"营火不能休息","FUSION_HAMMER"=>"营火不能升级",
            "RUNIC_DOME"=>"隐藏敌方意图","BLUE_CANDLE"=>"打出诅咒会自伤","MEDICAL_KIT"=>"允许打出状态牌",
            "SNECKO_EYE"=>"随机费用","RUNIC_PYRAMID"=>"回合结束保留手牌",
            "BUSTED_CROWN"=>"卡牌奖励选项减少","CURSED_KEY"=>"开箱需留意诅咒",
            "BLACK_STAR"=>"精英战额外遗物","MEMBERSHIP_CARD"=>"商店折扣",_=>null
        };
        var issue=Pair("SOZU","SACRED_BARK")?"已有药可用，但不能补充":
            Pair("FUSION_HAMMER","COFFEE_DRIPPER")?"营火休息和升级均受限":
            Pair("SNECKO_EYE","RUNIC_PYRAMID")?"随机高费牌可能滞留":
            id=="RUNIC_DOME"?"意图不明，不能据此过回合":null;
        return new("遗物",name,native?"原生":"已适配 · BetterExperience",effect??"触发效果未量化",
            issue??"仅列静态规则，完整效果请看遗物说明",effect==null,issue!=null);
    }
}
