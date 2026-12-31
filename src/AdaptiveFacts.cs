using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

internal enum AdaptiveKind { Verified, Conflict, Unknown }
internal sealed record AdaptiveRow(string Title,string Detail,AdaptiveKind Kind);

// This is a veto for the optional 4.0 layers, never a permission to act.
// In particular, passing this check is not evidence of a safe turn end.
internal sealed record AdaptiveFacts(string Summary,AdaptiveRow[] Rows,bool CanDeepen,bool CanRetry)
{
    internal int UnknownCount=>Rows.Count(r=>r.Kind==AdaptiveKind.Unknown);
    internal int ConflictCount=>Rows.Count(r=>r.Kind==AdaptiveKind.Conflict);
    internal static readonly AdaptiveFacts Unavailable=new("尚未核实局面",
        [new("等待单人局面","本次不作深入改荐或自动重试。",AdaptiveKind.Unknown)],false,false);
}

// Build once per inspection. Keep no game objects or state between rooms.
internal sealed class AdaptiveScan
{
    readonly List<AdaptiveRow> rows=new();
    readonly HashSet<string> gear=new(StringComparer.Ordinal);
    bool uncertain,blocked,conflict;

    void Note(string title,string detail,AdaptiveKind kind=AdaptiveKind.Verified){
        var row=new AdaptiveRow(title,detail,kind);
        if(!rows.Contains(row))rows.Add(row);
    }
    internal void Unknown(string title,string detail){
        uncertain=true;
        Note(title,detail,AdaptiveKind.Unknown);
    }
    void Conflict(string title,string detail,bool affectsCombat=false){
        conflict=true;
        blocked|=affectsCombat;
        Note(title,detail,AdaptiveKind.Conflict);
    }

    internal void Relic(string key,string source,bool native){
        if(!native && key is not ("MARK_OF_THE_BLOOM" or "COFFEE_DRIPPER" or "FUSION_HAMMER"
            or "RUNIC_DOME" or "BUSTED_CROWN" or "CURSED_KEY" or "SACRED_BARK" or "BLUE_CANDLE" or "MEDICAL_KIT")){
            Unknown("模组遗物 · "+source,"未核实触发效果，按游戏说明判断。");
            return;
        }
        if(string.IsNullOrWhiteSpace(key)){Unknown("遗物标识缺失","不能核实该遗物的效果。");return;}
        gear.Add(key);
    }

    internal void Enchants(string card,bool complete,bool unknown,int count,int damage,int block){
        if(!complete || count is <0 or >3 || damage<0 || block<0){
            Unknown(card,"附魔列表不完整，不按无附魔计算。");return;
        }
        string title=card+(count>1?$" · 多重附魔 ×{count}":" · 附魔");
        if(unknown){
            Unknown(title,"包含动态或未量化效果，不把部分加成当作最终数值。");return;
        }
        if(count==0 && damage==0 && block==0)return;
        if(count==0 || damage==0 && block==0){
            Unknown(title,"未核实有效增量，请核对牌面。");return;
        }
        string gain=damage>0?$"伤害 +{damage}":"";
        if(block>0)gain+=(damage>0?" · ":"")+$"格挡 +{block}";
        Note(title,"基础增量 "+gain+"，未计目标状态。");
    }

    internal AdaptiveFacts Finish(bool battle,bool acting,int cards,int curses,int statuses,
        int playsLeft,int potions,int healing)
    {
        bool Has(string id)=>gear.Contains(id);
        if(Has("RUNIC_DOME"))
            Conflict("符文穹顶 · 意图隐藏","来袭不能按零计算，保留回合复核。",true);
        if(Has("VELVET_CHOKER")){
            if(!battle)Note("天鹅绒项圈","连打有次数上限，优先高单卡收益。");
            else if(playsLeft<0 || playsLeft==int.MaxValue)Unknown("天鹅绒项圈","剩余次数未核实。");
            else if(playsLeft==0)Conflict("项圈 · 本回合已达上限","不可继续出牌，先核对药水和来袭。",true);
            else Note("天鹅绒项圈",$"本回合最多再打 {playsLeft} 张，零费牌也占次数。");
        }
        if(Has("BLUE_CANDLE")){
            if(curses>0 && battle)Conflict("蓝蜡烛 · 诅咒在手",$"有 {curses} 张诅咒，打出时需核对自伤。",true);
            else Note("蓝蜡烛","打出诅咒会自伤，不等于无代价。");
        }
        if(Has("MEDICAL_KIT"))
            Note("医疗箱",$"当前{(battle?"手牌":"牌组")}有 {statuses} 张状态牌，以实际可用动作为准。");
        if(Has("SNECKO_EYE") && Has("RUNIC_PYRAMID"))
            Conflict("随机费用 × 保留手牌","高费牌可能滞留，优先腾出手牌空间。",true);
        if(Has("MARK_OF_THE_BLOOM")){
            if(healing>0)Conflict("禁疗 × 回复药水",$"不将 {healing} 瓶回复药水计作保命手段。",true);
            else Note("绽放印记","无法回血，不把治疗计作保命手段。");
        }
        if(Has("SOZU") && Has("SACRED_BARK"))
            Conflict("添水 × 神圣树皮",$"仅余 {potions} 瓶可供规划，不能再补药。");
        else if(Has("SOZU"))Note("添水",$"不能获得新药水，已有 {potions} 瓶。");
        else if(Has("SACRED_BARK"))Note("神圣树皮","药效需按瓶核实，不套用普通用量。");
        if(Has("COFFEE_DRIPPER") && Has("FUSION_HAMMER"))
            Conflict("营火双限制","不能休息或锻造，另找回复和升级机会。");
        else if(Has("COFFEE_DRIPPER"))Note("咖啡滤杯","无法休息，预留营火外的回复手段。");
        else if(Has("FUSION_HAMMER"))Note("熔融之锤","无法在营火升级，优先现成升级牌。");
        if(Has("BUSTED_CROWN"))Note("破碎王冠","卡牌奖励选项减少，留意当前补强机会。");
        if(Has("CURSED_KEY"))Note("诅咒钥匙","打开宝箱可能带来诅咒，提前考虑删牌。");

        bool deepen=battle && acting && !uncertain && !blocked;
        string scope=(battle?"手牌":"牌组")+" "+cards+" 张";
        string status=uncertain?"存在未核实效果":blocked?"需核对战斗限制":
            conflict?"存在联动限制":deepen?"未见适配冲突":"仅供查看";
        return new(scope+" · "+status,rows.OrderByDescending(r=>r.Kind).ToArray(),deepen,deepen&&!conflict);
    }
}
