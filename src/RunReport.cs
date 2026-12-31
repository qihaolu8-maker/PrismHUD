using System;
using System.Collections.Generic;

namespace PrismHUD;

// A local summary, not another model evaluation. Keep no model, input
// frame, run reference, player ID, save path or executable action.
internal sealed record RunReport(FloorLine Last,int Floors,int Fights,long FightDamage,int Heavy,
    FloorLine? Peak,long OtherDamage,long Recovered,long Spent,long Used,int Manual,int Automatic,
    int Different,ReviewPick? Gap,int? Bottles)
{
    internal static RunReport Read(FloorLine[] floors,ReviewPick[] picks,int? bottles=null)
    {
        var closed=new HashSet<int>();
        FloorLine last=default;
        FloorLine? peak=null;
        int fights=0,heavy=0,manual=0,auto=0,different=0;
        long fightDamage=0,other=0,healed=0,spent=0,used=0;
        foreach(var row in floors){
            if(row.Current)continue;
            if(row.Floor<=last.Floor || row.MaxHP<=0 || row.HP<0 || row.Hurt<0 || row.Heal<0 ||
               row.Potions<0 || row.Spent<0 || row.Gold<0)return null;
            closed.Add(row.Floor);
            if(FloorLine.IsFight(row.Kind)){
                fights++;fightDamage+=row.Hurt;
                if(row.HighLoss)heavy++;
                if(row.Hurt>(peak?.Hurt??0))peak=row;
            }else other+=row.Hurt;
            healed+=row.Recovered;spent+=row.Spent;used+=row.Potions;
            last=row;
        }
        if(closed.Count==0)return null;
        ReviewPick? gap=null;
        foreach(var pick in picks){
            if(!closed.Contains(pick.Floor))continue;
            if(pick.Auto)auto++;else manual++;
            if(pick.Match)continue; // Ties are not evidence of a worse move.
            different++;
            if(gap is not ReviewPick old || pick.Top-pick.Selected>old.Top-old.Selected)gap=pick;
        }
        return new(last,closed.Count,fights,fightDamage,heavy,peak,other,healed,spent,used,
            manual,auto,different,gap,bottles);
    }

    internal string Next(bool defeat)
    {
        if(defeat && Last.Kind=="事件")return "先复核事件代价；该层可能含战斗，无法拆分损失。";
        if(defeat && !FloorLine.IsFight(Last.Kind))return "结局已确认，楼层记录不足以定位最后一次伤害。";
        if(defeat && Last.Potions==0 && Bottles>0)
            return $"结束时余 {Bottles} 瓶药 · 下次遇险先核对药效与使用条件。";
        if(Heavy>=2)return $"已有 {Heavy} 战受伤至少 10 点 · 下一段优先比较营火路线。";
        if(Peak is {Kind:"首领"})return "首领战损最高 · 回看攻防节奏，提前留出防守资源。";
        if(Peak is {Kind:"精英"})return "精英战损最高 · 下次挑战前先评估血量与补给。";
        if(OtherDamage>FightDamage)return "非战斗分类的楼层受伤更多 · 复核事件代价。";
        if(Peak is { } focus)return $"回看第 {focus.Floor} 层的防守与用药时机，再决定补强方向。";
        return "可用战损证据不足，暂不判断策略优劣。";
    }
}
