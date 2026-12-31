using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Display evidence only: no game objects, callbacks, action indices or RNG.
internal sealed record ExpeditionPath(int Column,string Line,string Benefit,string Risk,string Shop,
    int Score,int? ShopIn,bool Model)
{
    // May be earlier than ShopIn when a *different* branch reaches a store.
    internal int? Nearest {get;init;}
}

internal sealed record ExpeditionRoutes(bool Shopping,ExpeditionPath[] Paths,string Headline,
    string Budget,int Gold,int Reserve,int? Price,bool Truncated)
{
    internal const int Horizon=8;
    internal int Balance=>Gold-(Price??0);
    internal string Compare {get;init;}="";

    internal static ExpeditionRoutes Build(IReadOnlyList<Stop> starts,int model,int style,
        int hp,int maxHp,bool restores,RouteFacts facts,int gold,int reserve,bool shopping=false,
        int? price=null,bool truncated=false)
    {
        if(starts==null || starts.Count>24 || starts.Count==0&&!shopping || (uint)style>=3 ||
           hp<=0 || maxHp<=0 || gold<0 || reserve<0 || price<0 || price>gold ||
           !shopping&&price.HasValue || shopping&&facts.Blitz)return null;
        bool pressure=hp*100L<=maxHp*40L || hp*100L<=maxHp*60L && hp<=2L*facts.RecentDamage;
        int balance=gold-(price??0);
        var paths=new List<ExpeditionPath>();
        var columns=new HashSet<int>();
        foreach(var first in starts){
            if(first==null || first.Col<0 || first.Col==int.MaxValue || !columns.Add(first.Col))return null;
            var route=Best(first,!shopping&&model>=0&&first.ChoiceIndex==model,
                style,pressure,restores,facts,balance,ref truncated);
            if(route==null)return null;
            paths.Add(route);
        }
        var sorted=paths.OrderByDescending(p=>p.Score).ThenByDescending(p=>p.Model).ThenBy(p=>p.Column).ToArray();
        var nearest=sorted.Where(p=>p.Nearest.HasValue).OrderBy(p=>p.Nearest).FirstOrDefault();
        string limit=truncated?"前 8 站内":"可见范围内";
        string headline=nearest==null?$"{limit}未见商店":$"第 {nearest.Column} 列可在第 {nearest.Nearest} 站到店";
        string money=price.HasValue?$"买后余 {balance} 金":$"现有 {gold} 金";
        // A savings reference, not a forecast of prices or gold drops. Explicit
        // user reserves take precedence and are never changed by this preview.
        int goal=reserve>0?reserve:nearest?.Nearest is <=3?(pressure||facts.Discount?50:100):0;
        string basis=reserve>0?"设定预留":"近店参考留";
        string budget=facts.Blitz?"极速商店 · 不按金币估算":goal==0?money+" · 不预支后续收入":
            money+$" · {basis} {goal} 金"+(balance<goal?$" · 差 {goal-balance} 金":$" · 可动用 {balance-goal} 金");
        string compare=sorted.Length==0?"未见后续可比路线":
            sorted.Length==1?"单入口 · "+sorted[0].Shop:
            sorted[0].Score==sorted[1].Score?$"第 {sorted[0].Column} 列与第 {sorted[1].Column} 列同分":
            $"第 {sorted[0].Column} 列比第 {sorted[1].Column} 列高 {sorted[0].Score-sorted[1].Score} 分";
        return new(shopping,sorted,headline,budget,gold,reserve,price,truncated){Compare=compare};
    }

    static ExpeditionPath Best(Stop first,bool model,int style,bool pressure,bool restores,
        RouteFacts facts,int gold,ref bool truncated)
    {
        const int bound=4096;
        var path=new Stop[Horizon];
        var best=new Stop[Horizon];
        int seen=0,bestScore=int.MinValue,length=0,near=0;
        bool cut=false,invalid=false;
        bool forge=!facts.NoSmith&&!facts.NoUpgrade;
        int shop=facts.Blitz?14:gold>=150?17:gold>=75?8:gold>=50&&facts.Discount?5:-2;
        int loot=(facts.EliteLoot?9:0)+(facts.ElitePower?5:0);
        void Walk(Stop node,int depth,int score,int chain,bool passedCamp,bool passedShop){
            if(invalid||++seen>bound){cut=true;return;}
            path[depth]=node;
            bool exposed=pressure && !passedCamp;
            bool fight=node.Kind is StopKind.Battle or StopKind.Elite;
            int value=node.Kind switch{
                StopKind.Camp=>exposed&&restores?32:forge?11:restores?6:0,
                StopKind.Shop=>passedShop&&!facts.Blitz?0:shop,
                StopKind.Elite=>exposed?-36+loot/3:(style==0?-19:style==1?1:19)+loot,
                StopKind.Battle=>exposed?-11:style==0?-6:2,
                StopKind.Treasure=>facts.CursedChest?4:15,
                StopKind.Ancient=>7,StopKind.Unknown=>exposed?-6:-2,_=>0
            };
            if(fight)value-=(facts.HiddenIntent?5:0)+chain*(style==2?2:6);
            // A camp is only an opportunity. Never add HP or turn off risk
            // after a non-healing stop. A question mark is not a safe break.
            score+=value*(depth<3?2:1);
            if(node.Kind==StopKind.Shop && (near==0||depth+1<near))near=depth+1;
            if(node.Kind!=StopKind.Boss && node.Next.Count>0){
                if(depth+1<Horizon){
                    foreach(var child in node.Next){
                        if(child==null||child.Row<=node.Row){invalid=true;return;}
                        if(seen>=bound){cut=true;break;}
                        Walk(child,depth+1,score,fight?chain+1:node.Kind==StopKind.Unknown?chain:0,
                            passedCamp||restores&&node.Kind==StopKind.Camp,passedShop||node.Kind==StopKind.Shop);
                    }
                    return;
                }
                cut=true;
            }
            if(score<=bestScore)return;
            bestScore=score;length=depth+1;
            Array.Copy(path,best,length);
        }
        Walk(first,0,0,0,false,false);
        if(length==0||invalid)return null;
        truncated|=cut;
        var chosen=best.Take(length).ToArray();
        int Count(StopKind kind)=>chosen.Count(s=>s.Kind==kind);
        int camps=Count(StopKind.Camp),elites=Count(StopKind.Elite);
        int? store=Array.FindIndex(chosen,s=>s.Kind==StopKind.Shop)+1;
        if(store==0)store=null;
        string benefit=$"宝箱 {Count(StopKind.Treasure)} · 营火 {camps} · 店 {Count(StopKind.Shop)}";
        if(camps>0&&!restores)benefit+=forge?" · 仅升级":" · 不能休整";
        if(elites>0&&facts.EliteLoot)benefit+=" · 黑星";
        string risk=$"战斗 {Count(StopKind.Battle)} · 精英 {elites} · 未知 {Count(StopKind.Unknown)}";
        if(pressure)risk+=" · 血线低";
        string shopHint=store.HasValue?$"第 {store} 站到店":"沿线未见商店";
        if(near>0&&near!=store)shopHint+=$" · 另线 {near} 站可达";
        string line=string.Join(" › ",chosen.Select(n=>n.Label));
        return new ExpeditionPath(first.Col+1,line,benefit,risk,shopHint,bestScore,store,model)
            {Nearest=near==0?null:near};
    }
}
