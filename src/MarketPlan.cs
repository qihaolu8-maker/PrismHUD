using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

internal enum MarketKind { Card,Relic,Potion,Removal }

// Index is the original decision index, not the shop's visual order.
internal sealed record MarketOffer(int Index,MarketKind Kind,string Id,string Name,int Price,
    double? Probability,int Fit=0,bool Available=true,string Why="");

// A short shopping list, not an instruction to the controller. Use only the
// current quoted prices. Re-read after every purchase, discount or restock.
internal sealed record MarketPlan(MarketOffer[] Picks,int Spent,int Balance,int Value,string Reason)
{
    internal int FirstIndex=>Picks.Length==0?-1:Picks[0].Index;
    internal string Line=>Picks.Length==0?$"建议留金 · {Balance} 金":
        string.Join(" → ",Picks.Select(p=>p.Name))+$" · 共 {Spent} 金 · 余 {Balance} 金";

    // Points are a marginal preference, not win probability. Model scores
    // are for one purchase only: don't multiply them into a fictitious policy.
    static int Merit(MarketOffer p,bool bark,bool owned)
    {
        int prior=p.Probability is double x?(int)Math.Round(48*Math.Sqrt(x)):0;
        int weight=p.Kind switch{
            MarketKind.Card=>-7,
            MarketKind.Relic=>owned?-5:5,
            MarketKind.Potion=>bark?3:-6,
            _=>-2
        };
        return prior+weight+Math.Clamp(p.Fit,-1,3)*11-(int)Math.Ceiling(p.Price/10d);
    }

    internal static MarketPlan Build(IReadOnlyList<MarketOffer> offers,int gold,int emptyPotions,
        bool noPotions,bool canRemove,string[] owned,int reserve=0,Func<int,int,int> pair=null)
    {
        MarketPlan Hold(string why)=>new(Array.Empty<MarketOffer>(),0,Math.Max(gold,0),0,why);
        if(offers==null || gold<0 || reserve<0 || reserve>gold || offers.Count>24)
            return Hold("库存或预算未核实，请手动比较");
        int budget=gold-reserve;
        var gear=new HashSet<string>(owned??Array.Empty<string>(),StringComparer.Ordinal);
        noPotions|=gear.Contains("SOZU");
        var ids=new HashSet<int>();
        var pool=new List<(MarketOffer Pick,int Points)>();
        foreach(var p in offers){
            if(p==null || p.Index<0 || !ids.Add(p.Index))return Hold("货位标识不唯一，请核对库存");
            if(!p.Available || !Enum.IsDefined(p.Kind) || p.Price<0 || p.Price>budget ||
               string.IsNullOrWhiteSpace(p.Name) || (p.Kind!=MarketKind.Removal && string.IsNullOrWhiteSpace(p.Id)) ||
               (p.Probability is double x && (!double.IsFinite(x)||x<0||x>1)) ||
               (p.Kind==MarketKind.Potion && (noPotions||emptyPotions<=0)) ||
               (p.Kind==MarketKind.Removal && !canRemove))continue;
            int points=Merit(p,gear.Contains("SACRED_BARK"),gear.Contains(p.Id));
            // Allow a weak card only if another card can pay for its shortfall.
            if(points>0 || (p.Kind==MarketKind.Card && pair!=null && points>-6))pool.Add((p,points));
        }
        if(pool.Count==0)return Hold("无满足预算、槽位和收益条件的商品");
        pool.Sort((a,b)=>a.Pick.Index.CompareTo(b.Pick.Index));
        int n=pool.Count;
        var link=new int[n,n];
        for(int i=0;i<n;i++)for(int j=0;j<i;j++){
            var a=pool[j].Pick;var b=pool[i].Pick;
            if(a.Kind==MarketKind.Card && b.Kind==MarketKind.Card){
                int bonus=pair==null?0:3*Math.Clamp(pair(a.Index,b.Index),0,2);
                link[j,i]=a.Id==b.Id?-11:bonus-3;
            }else if(a.Kind==MarketKind.Potion && b.Kind==MarketKind.Potion)link[j,i]=-6;
            else if(a.Kind==MarketKind.Potion || b.Kind==MarketKind.Potion){
                var relic=a.Kind==MarketKind.Potion?b:a;
                if(relic.Kind==MarketKind.Relic && relic.Id=="SACRED_BARK")link[j,i]=7;
            }
        }

        // At most 24 + C(24,2) + C(24,3) subsets. No money is reserved for
        // hypothetical drops and there is always a zero-cost skip alternative.
        int best=0,spent=0,count=0;
        int[] stack=new int[3],winner=new int[3];
        void Visit(int start,int len,int cost,int value,int bottles,bool removal,bool sozu){
            for(int i=start;i<n;i++){
                var (p,points)=pool[i];
                bool flask=p.Kind==MarketKind.Potion,delete=p.Kind==MarketKind.Removal;
                bool stops=p.Kind==MarketKind.Relic && p.Id=="SOZU";
                if(p.Price>budget-cost || (flask&&(sozu||bottles>=emptyPotions)) ||
                   (stops&&bottles!=0) || (delete&&removal))continue;
                int score=value+points,total=cost+p.Price;
                for(int j=0;j<len;j++)score+=link[stack[j],i];
                stack[len]=i;
                if(score>best || score==best && (total<spent || total==spent && len+1<count)){
                    best=score;spent=total;count=len+1;
                    Array.Copy(stack,winner,count);
                }
                if(len+1<stack.Length)Visit(i+1,len+1,total,score,bottles+(flask?1:0),removal||delete,sozu||stops);
            }
        }
        Visit(0,0,0,0,0,false,false);
        if(count==0)return Hold("当前组合没有明确收益");

        // A discount changes downstream quotes. Buy it first when selected,
        // but never use an unobserved discount to justify an unaffordable plan.
        static bool Reprice(MarketOffer p)=>p.Kind==MarketKind.Relic &&
            p.Id is "MEMBERSHIP_CARD" or "THE_COURIER";
        var result=winner.Take(count).Select(i=>pool[i])
            .OrderByDescending(x=>Reprice(x.Pick)).ThenByDescending(x=>x.Points)
            .ThenBy(x=>x.Pick.Price).ThenBy(x=>x.Pick.Index).Select(x=>x.Pick).ToArray();
        var first=result[0];
        string why=Reprice(first)?"先买折扣遗物，按新价格重算":
            !string.IsNullOrWhiteSpace(first.Why)?first.Why:
            first.Kind==MarketKind.Removal?"可移除冗余牌":
            first.Kind==MarketKind.Potion && gear.Contains("SACRED_BARK")?"已有神圣树皮，优先考虑药水收益":
            first.Fit>0?"补足构筑短板或联动":"按动作倾向与标价比较";
        return new(result,spent,gold-spent,best,why);
    }
}
