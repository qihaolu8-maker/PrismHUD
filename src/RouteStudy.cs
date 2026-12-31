using System;
using System.Linq;
using System.Collections.Generic;

namespace PrismHUD;

// Four visible map nodes at most. Unknown rooms stay unknown, even when
// the save or the random generator could determine their hidden encounter.
internal enum StopKind { Unknown, Battle, Elite, Shop, Treasure, Camp, Boss, Ancient }
internal sealed record Stop(int Row,int Col,StopKind Kind,int ChoiceIndex=-1)
{
    internal readonly List<Stop> Next=new();
    internal string Label=>Kind switch{
        StopKind.Battle=>"战斗",StopKind.Elite=>"精英",StopKind.Shop=>"商店",StopKind.Treasure=>"宝箱",
        StopKind.Camp=>"营火",StopKind.Boss=>"首领",StopKind.Ancient=>"先祖",_=>"未知"};
}
internal sealed record Trail(int First,Stop[] Stops,int Value,string Reason)
{
    public string Line=>string.Join("  ›  ",Stops.Select(n=>n.Label));
    // First is left-to-right for display. ChoiceIndex is the adapter's
    // unchanged position, which may be interspersed with non-map actions.
    internal int ChoiceIndex=>Stops[0].ChoiceIndex<0?First:Stops[0].ChoiceIndex;
}

internal readonly record struct RouteFacts(bool NoSmith=false,bool NoUpgrade=false,
    bool EliteLoot=false,bool ElitePower=false,bool Discount=false,bool CursedChest=false,
    bool Blitz=false,bool NoPotions=false,bool HiddenIntent=false,int RecentDamage=0);
internal sealed record RoutePick(int Index,int Model,int Margin,string Reason,string Line,bool Urgent);

internal sealed class RouteStudy
{
    internal readonly int HP,MaxHP,Gold,Model;
    internal readonly bool Restores,Pressure;
    internal readonly RouteFacts Facts;
    internal readonly Trail[][] Routes;
    internal static readonly string[] Styles={"稳健","均衡","争精英"};
    internal RouteStudy(int hp,int max,int gold,bool heals,int model,IReadOnlyList<Stop> legal,RouteFacts facts=default)
    {
        HP=hp;MaxHP=max;Gold=gold;Model=model;Restores=heals;Facts=facts;
        Pressure=HP*100L<=MaxHP*40L || HP*100L<=MaxHP*60L && HP<=2L*facts.RecentDamage;
        Routes=new Trail[3][];
        for(int i=0;i<3;i++){
            Routes[i]=legal.Select((n,index)=>Best(n,index,i)).Where(r=>r!=null)
                .OrderByDescending(r=>r.Value).ThenByDescending(r=>r.First==Model).ThenBy(r=>r.First).ToArray();
        }
    }
    // An unverified model index is normal during a transition. Show route
    // scores in the desk but don't attach them to an unknown HUD action.
    internal Trail Preferred(int style)=>(uint)style<Routes.Length && Model>=0 &&
        Routes[style].Any(r=>r.First==Model)?Routes[style][0]:null;

    internal RoutePick Recommend(int style)
    {
        var lead=Preferred(style);
        if(lead==null)return null;
        var list=Routes[style];
        if(list.Select(r=>r.ChoiceIndex).Distinct().Count()!=list.Length)return null;
        var original=list.First(r=>r.First==Model);
        int margin=lead.Value-original.Value;
        // Unknown rooms can neither guarantee a safe detour nor be assumed
        // to contain supplies. Risk here only describes visible encounters.
        int Risk(Trail line,bool alternative){
            int fights=0;
            foreach(var stop in line.Stops){
                if(stop.Kind==StopKind.Camp && Restores)break;
                if(stop.Kind==StopKind.Unknown && alternative)return int.MaxValue;
                if(stop.Kind==StopKind.Battle)fights++;
                if(stop.Kind==StopKind.Elite)fights+=3;
            }
            return fights;
        }
        int risk=Risk(original,false);
        bool urgent=Pressure && margin>0 && risk>=2 && Risk(lead,true)<risk;
        return new(lead.ChoiceIndex,original.ChoiceIndex,margin,lead.Reason,lead.Line,urgent);
    }

    Trail Best(Stop first,int lane,int style)
    {
        if(first==null || HP<=0 || MaxHP<=0)return null;
        bool forge=!Facts.NoSmith&&!Facts.NoUpgrade;
        int eliteBonus=(Facts.EliteLoot?15:0)+(Facts.ElitePower?8:0);
        int shopValue=Facts.Blitz?21:Gold>=150?23:Gold>=75?8:-5;
        if(!Facts.Blitz && Facts.Discount && Gold>=50)shopValue+=6;
        if(!Facts.Blitz && Facts.NoPotions && Gold<75)shopValue-=3;
        var path=new Stop[4];
        int visited=0;
        int bestValue=int.MinValue;
        Stop[] winner=null;
        void Walk(Stop node,int depth,int total,int fights,bool seenCamp,bool seenShop){
            if(++visited>320)return;
            path[depth]=node;
            // Passing a non-healing camp does not remove the low HP penalty.
            // A prior usable camp is only an opportunity, not a guaranteed heal.
            bool exposed=Pressure && !(Restores&&seenCamp);
            int point=node.Kind switch{
                StopKind.Camp=>Restores&&exposed?38:seenCamp?3:forge?13:Restores&&HP<MaxHP?8:1,
                StopKind.Shop=>seenShop&&!Facts.Blitz?-2:shopValue,
                StopKind.Elite=>exposed?-38+eliteBonus/3:
                    (style==0?-16:style==1?8:29)+eliteBonus-(Pressure?12:0),
                StopKind.Treasure=>Facts.CursedChest?7:25,
                StopKind.Battle=>exposed?-12:style==0?-5:4,
                StopKind.Ancient=>10,StopKind.Boss=>0,_=>0};
            bool combat=node.Kind is StopKind.Elite or StopKind.Battle;
            if(combat && Facts.HiddenIntent)point-=6;
            if(combat&&fights>0)point-=style==2?3:8*fights;
            total+=point*(4-depth);
            if(depth<3 && node.Kind!=StopKind.Boss && node.Next.Count>0){
                bool any=false;
                foreach(var child in node.Next){
                    if(child==null||child.Row<=node.Row)continue;
                    any=true;
                    Walk(child,depth+1,total,combat?fights+1:node.Kind==StopKind.Unknown?fights:0,seenCamp||node.Kind==StopKind.Camp,
                        seenShop||node.Kind==StopKind.Shop);
                }
                if(any)return;
            }
            if(total<=bestValue)return;
            bestValue=total;winner=path[..(depth+1)];
        }
        Walk(first,0,0,0,false,false);
        if(winner==null)return null;
        int camp=Array.FindIndex(winner,x=>x.Kind==StopKind.Camp);
        int elite=Array.FindIndex(winner,x=>x.Kind==StopKind.Elite);
        int shop=Array.FindIndex(winner,x=>x.Kind==StopKind.Shop);
        string reason=elite>=0 && Pressure && (!Restores||camp<0||elite<camp)?"血线承压，休整前遇精英":
            camp>=0 && Pressure && Restores?$"第 {camp+1} 站可休息，优先保血":
            winner[0].Kind==StopKind.Elite && Facts.EliteLoot?"黑星提高精英奖励价值":
            winner[0].Kind==StopKind.Elite && Facts.ElitePower?"勇气投石索有利于精英战":
            winner[0].Kind==StopKind.Shop && Facts.Blitz?"极速商店按次数选择，不计金币":
            winner[0].Kind==StopKind.Shop && Facts.Discount && Gold>=50?$"商店有折扣 · 当前 {Gold} 金":
            winner[0].Kind==StopKind.Treasure && Facts.CursedChest?"诅咒钥匙 · 开箱有额外代价":
            winner[0].Kind==StopKind.Camp && !Restores && !forge?"营火不计回血，亦无可用升级":
            winner[0].Kind==StopKind.Camp && !Restores?"营火仅计升级，不计回血":
            winner[0].Kind==StopKind.Camp && Facts.NoSmith?"无法锻造，本次仅计休息":
            shop>=0 && Facts.Blitz?$"第 {shop+1} 站可选极速货物":
            shop>=0 && Gold>=150?$"第 {shop+1} 站有商店，现有 {Gold} 金":
            camp>=0&&!Restores?"营火不计回血收益":
            elite>=0?$"第 {elite+1} 站精英 · 注意血线":
            winner.Any(x=>x.Kind==StopKind.Treasure)?Facts.CursedChest?"诅咒钥匙 · 开箱有额外代价":"可到宝箱，留意后续战斗":
            winner.Any(x=>x.Kind==StopKind.Unknown)?"未知节点未推测具体事件":"按战斗密度及补给比较";
        return new(lane,winner,bestValue,reason);
    }
}
