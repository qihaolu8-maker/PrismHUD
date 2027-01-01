using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// A conditional second turn, not an action queue. The only possible spend is
// one currently visible bottle. Verified refers to today's base values only.
internal sealed record HorizonReply(HandStep? Bottle,int Restored,int Block,int Loss,int Remaining)
{
    internal bool Verified=>Bottle?.Verified??true;
}

internal sealed record HorizonLine(string Style,TurnLine First,HorizonReply[] Choices,int EquivalentTo,string Note)
{
    // Never spend for no gain. Equal bottles give a display example, not a
    // reason to single out a slot for the player.
    internal HorizonReply Best {get;}=Choices.MaxBy(r=>(r.Remaining,!r.Bottle.HasValue,r.Verified));
    internal bool Verified=>First.Verified && Best is {Verified:true};
    internal int Spent=>First.Potions+(Best?.Bottle!=null?1:0);
    internal bool Tied=>Best?.Bottle!=null &&
        Choices.Any(r=>r!=Best && r.Remaining==Best.Remaining && r.Verified==Best.Verified);
}

internal sealed record HorizonScenario(int? Incoming,string Status,HorizonLine[] Rows,
    int Preferred=-1,string Reason="");

// One bounded search of the visible menu. Pressure changes only replay the
// surviving snapshots; no SDK, deck order, enemy AI or future effects.
internal sealed class Horizon
{
    readonly StyleComparison options;
    readonly HandStep[] bottles;
    readonly bool incomplete;
    internal StyleComparison Options=>options;
    internal bool Incomplete=>incomplete;
    internal Threat Hit {get;}
    internal int Seen=>options.Seen;
    internal int Checks=>options.Checks;
    internal int Depth=>options.Depth;
    internal bool Truncated=>options.Truncated;
    internal string Status=>options.Status;

    internal Horizon(Threat hit,StyleComparison options,int offered=0)
    {
        Hit=hit;this.options=options;
        var openings=options.Openings;
        incomplete=openings.Length<offered || openings.Any(s=>!s.Verified);
        // ReadTurn supplies only native basic guard / blood potions here.
        // Don't infer effects from a localized name or merge two slots.
        bottles=openings.Where(s=>s.Potion).GroupBy(s=>s.Slot)
            .Where(g=>g.Count()==1).Select(g=>g.Single())
            .Where(s=>s is {Cost:0,Stars:0,Target:-1,HpCost:0,Damage:0,Hits:1} &&
                (s.Heal>0)!=(s.Block>0)).ToArray();
    }

    internal static Horizon Build(Threat hit,int stars,IReadOnlyList<HandStep> offers,int cardLimit)=>
        new(hit,BranchSearch.Compare(hit,stars,offers,cardLimit));

    internal HorizonLine Simulate(string style,TurnLine first,int incoming,int equivalent=-1)
    {
        var replies=new List<HorizonReply>(bottles.Length+1);
        void Reply(HandStep? bottle){
            int heal=Math.Min(Hit.MaxHP-first.Remaining,bottle?.Heal??0);
            int guard=bottle?.Block??0;
            int loss=Math.Max(0,incoming-guard);
            replies.Add(new(bottle,heal,guard,loss,Math.Max(0,first.Remaining+heal-loss)));
        }
        if(first.Remaining>0){
            Reply(null);
            ulong spent=0;
            foreach(var s in first.Steps)if(s.Potion)spent|=1UL<<s.Slot;
            foreach(var s in bottles)if((spent&(1UL<<s.Slot))==0)Reply(s);
        }
        string note=first.Verified?"基础值已核":"仅为估算";
        if(first.Reached>0)note+=$" · 达线 {first.Reached}/{Hit.EnemyCount}，未扣来袭";
        if(first.Remaining==0)note+=" · 本轮致命风险，不续算";
        else if(style=="留药" && first.Potions>0)note+=$" · 本轮仍耗 {first.Potions} 瓶";
        if(replies.Any(r=>!r.Verified))note+=" · 药效待核";
        return new(style,first,replies.ToArray(),equivalent,note);
    }

    // Only reward a possible full clear among lines that survive the same
    // number of turns. Reaching an HP threshold never cancels either attack.
    (int,bool,int,int,int,int) Rank(HorizonLine row)=>(
        row.Best==null?0:row.Best.Remaining>0?2:1,
        row.First.Verified && row.First.Reached==Hit.EnemyCount,
        row.Best?.Remaining??0,-row.Spent,row.First.Damage,row.First.Remaining);

    internal HorizonScenario Project(int extra)
    {
        if(extra is not (0 or 5 or 10) || Hit.Incoming>int.MaxValue-extra)
            return new(null,"压力超出范围",[],Reason:"仅比较原来袭、+5 或 +10");
        if(Hit.DreadLimit<0 || Hit.EndDamage<0 || Hit.EndLoss<0)
            return new(null,"回合结算未核实",[],Reason:"暂不比较");
        if(options.Count==0)return new(null,Status,[],Reason:"没有可比较的路线");
        int incoming=Hit.Incoming+extra;
        int direct=Hit.DirectLoss(),forecast=Hit.Loss.Value;
        bool hidden=Hit.Details?.Lethal==true && direct<Hit.HP;
        int loss=Math.Max(direct,forecast);
        var idle=new TurnLine([],0,0,0,0,loss,0){
            Remaining=hidden?0:Math.Max(0,Hit.HP-loss),Verified=!hidden && direct==forecast};
        var rows=new List<HorizonLine>(5){Simulate("直接结束",idle,incoming)};
        foreach(var route in options.Lines())rows.Add(Simulate(route.Style,route.Line,incoming,
            route.EquivalentTo<0?-1:route.EquivalentTo+1));

        // Compare the three existing continuations of every potion opening,
        // not just the first bottle or the current HP winner.
        HorizonLine potion=null;
        bool potionTie=false;
        foreach(var bottle in bottles)
            foreach(var route in options.Lines(bottle.ChoiceIndex)){
                if(route.EquivalentTo>=0)continue;
                var candidate=Simulate("先用药",route.Line,incoming);
                int order=potion==null?1:Rank(candidate).CompareTo(Rank(potion));
                if(order>0){potion=candidate;potionTie=false;}
                else if(order==0)potionTie=true;
            }
        if(potion!=null){
            int match=rows.FindIndex(r=>r.First.Steps.AsSpan().SequenceEqual(potion.First.Steps));
            rows.Add(potion with{EquivalentTo=match});
        }

        string scope=Truncated?"搜索已截断 · 仅作试算":Hit.InDread?
            "下轮不外推恐惧结算":"下轮只试来袭与一瓶药";
        var result=new HorizonScenario(incoming,scope,rows.ToArray());
        if(Truncated)return result with{Reason="未比较完，不推举"};
        int winner=0;
        bool tied=false;
        for(int i=1;i<rows.Count;i++){
            if(rows[i].EquivalentTo>=0)continue;
            int order=Rank(rows[i]).CompareTo(Rank(rows[winner]));
            if(order>0){winner=i;tied=false;}
            else if(order==0)tied=true;
        }
        var top=rows[winner];
        if(top.Best==null)return result with{Reason="本轮仍有致命风险，不续算"};
        if(top.Best.Remaining==0)return result with{Reason="未找到两轮都能存活的路线"};
        if(!top.Verified)return result with{Reason="领先路线含未核实效果，仅作条件试算"};
        if(incomplete)return result with{Reason="部分行动未建模或待核实，不推举"};
        if(tied || top.Tied || potionTie && Rank(top)==Rank(potion))
            return result with{Reason="多种打法或药水并列，不推举"};
        string reason=top.First.Reached==Hit.EnemyCount?"本轮可能斩杀 · 未扣来袭":
            $"同压两轮约余 {top.Best.Remaining} 血 · 耗 {top.Spent} 瓶";
        return result with{Preferred=winner,Reason=reason};
    }
}
