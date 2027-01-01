using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// One fixed sequence for this turn. The second turn may spend one
// remaining bottle after its pressure is known, never another hand.
internal sealed record RobustRow(int ChoiceIndex,string Style,TurnLine First,HorizonReply[] Replies)
{
    internal int Survived {get;}=Replies.Count(r=>r is {Remaining:>0});
    internal int Worst {get;}=Replies.Min(r=>r?.Remaining??0);
    internal int Spent {get;}=First.Potions+(Replies.Any(r=>r?.Bottle!=null)?1:0);
    internal int Damage=>First.Damage;
    internal bool Verified {get;}=First.Verified && Replies.All(r=>r==null || r.Verified);
    internal bool Tied {get;init;}
    // If no scenario survives, still show the line surviving turn one
    // ahead of a loss this turn. Neither can become a preferred opening.
    internal (int,int,bool,int,int) Score=>(Survived,Worst,First.Remaining>0,-Spent,Damage);
}

internal sealed record Robust(Threat Hit,bool Truncated,bool NoPotions,int Reserve,
    RobustRow[] Rows,int Routes,RobustRow Model,int Preferred,string Status,string Reason)
{
    static RobustRow Replay(Horizon source,StyleRoute route)
    {
        var replies=new HorizonReply[3];
        bool tied=false;
        for(int i=0;i<replies.Length;i++){
            var line=source.Simulate(route.Style,route.Line,source.Hit.Incoming+5*i);
            replies[i]=line.Best;
            tied|=line.Tied;
        }
        return new(route.Line.Steps[0].ChoiceIndex,route.Style,route.Line,replies){Tied=tied};
    }

    // The caller has already applied the budget to StyleComparison. Do not
    // drop steps after the fact, refetch offers or start another search.
    internal static Robust Compare(Horizon source,int? modelChoice=null,bool noPotions=false,int reserve=0)
    {
        var hit=source?.Hit??Threat.Waiting;
        bool cut=source?.Truncated==true;
        Robust Empty(string status)=>new(hit,cut,noPotions,reserve,[],0,null,-1,status,"没有可核实的首步");
        if(source==null || !hit.Complete || hit.UpdatingIntent || hit.RespawnFading || hit.PracticeTurns!=0 ||
           hit.EndDamage<0 || hit.EndLoss<0 || hit.DreadLimit<0)return Empty("战况或结算待核实");
        if(hit.Incoming<0 || hit.Incoming>int.MaxValue-10)return Empty("压力超出范围");
        if(reserve is <0 or >2)return Empty("预留能量超出范围");
        var options=source.Options;
        if(options.Count==0)return Empty(source.Status);
        int spendable=Math.Max(0,hit.Energy-reserve);
        var rows=new List<RobustRow>(options.Count);
        int routes=0;
        bool uncertain=source.Incomplete;
        foreach(var root in options.Openings){
            RobustRow best=null;
            foreach(var route in options.Lines(root.ChoiceIndex)){
                if(route.EquivalentTo>=0)continue;
                if(route.Line.Cost>spendable || noPotions && route.Line.Potions!=0)
                    return Empty("预算与路线不一致");
                var current=Replay(source,route);
                routes++;
                uncertain|=!current.Verified;
                int order=best==null?1:current.Score.CompareTo(best.Score);
                if(order>0)best=current;
                else if(order==0)best=best with{Tied=true};
            }
            if(best==null)return Empty("首步已变化");
            rows.Add(best);
        }

        // A stable display order never breaks a decision tie. The model
        // row is looked up by the menu index, not by slot or sorted rank.
        var sorted=rows.OrderByDescending(r=>r.Score).ThenBy(r=>r.ChoiceIndex).ToArray();
        var model=Array.Find(sorted,r=>r.ChoiceIndex==modelChoice);
        var top=sorted[0];
        Robust Result(string reason,int preferred=-1)=>new(hit,cut,noPotions,reserve,sorted,routes,
            model,preferred,cut?"搜索已截断":uncertain?"仅作条件试算":"同一牌序 · 三档压力",reason);
        if(cut)return Result("搜索未完成，不推举");
        if(uncertain)return Result("部分行动缺失或效果未核实，不推举");
        if(modelChoice.HasValue && model==null)return Result("模型首步不在当前候选，不推举");
        if(reserve>hit.Energy)return Result("当前能量不足预留，不推举");
        if(hit.InDread && hit.HasEndCost)return Result("下轮恐惧结算未外推，不推举");
        if(top.Survived<3)return Result("未找到三档均存活的路线");
        if(sorted.Length==1)return Result("仅一种可比较的首步");
        if(top.Score==sorted[1].Score)return Result("多种首步并列，不推举");
        if(top.Tied)return Result("后续牌序或药水并列，不推举");
        return Result($"三档均存活 · 最差余 {top.Worst} 血 · 至多耗 {top.Spent} 瓶",0);
    }
}
