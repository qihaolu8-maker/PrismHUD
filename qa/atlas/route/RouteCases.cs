using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Combat;
using Sts2Headless;

namespace PrismHUD;

public static class RouteCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string detail){if(!ok)throw new Exception(detail);n++;}
        Stop Lane(int col,params StopKind[] kinds){
            var first=new Stop(8,col,kinds[0]);var tail=first;
            for(int i=1;i<kinds.Length;i++){
                var next=new Stop(i+8,col,kinds[i]);tail.Next.Add(next);tail=next;
            }
            return first;
        }
        var camp=Lane(1,StopKind.Camp);var elite=Lane(2,StopKind.Elite);
        var shop=Lane(3,StopKind.Shop);var chest=Lane(4,StopKind.Treasure);
        var fight=Lane(5,StopKind.Battle);
        var unknown=Lane(6,StopKind.Unknown);
        var forks=new[]{elite,camp};
        var critical=new RouteStudy(10,70,15,true,0,forks);
        for(int style=0;style<3;style++){
            var best=critical.Preferred(style);
            Check(best.First==1 && best.Line=="营火" && critical.Model==0,"camp vs elite discrepancy");
            Check(critical.Recommend(style) is {Index:1,Model:0,Urgent:true,Margin:>0},"critical detour");
        }
        Check(critical.Recommend(-1)==null && critical.Preferred(3)==null,"invalid style");
        var weak=new RouteStudy(35,70,15,true,0,forks,new RouteFacts(RecentDamage:20));
        Check(weak.Pressure && weak.Preferred(2).First==1,"recent visible losses");
        Check(!new RouteStudy(35,70,15,true,0,forks).Pressure,"no history assumption");
        var full=new RouteStudy(70,70,15,true,0,forks);
        Check(full.Preferred(0).First==1 && full.Preferred(2).First==0,"style affects order");
        var tied=new RouteStudy(70,70,15,true,1,new[]{camp,Lane(3,StopKind.Camp)});
        Check(tied.Recommend(1) is {Index:1,Model:1,Margin:0,Urgent:false},"model breaks exact tie");
        var unbound=new RouteStudy(10,70,15,true,-1,forks);
        Check(unbound.Preferred(0)==null && unbound.Routes[0][0].First==1,"desk works without granting a choice");
        Check(new RouteStudy(10,70,15,true,0,new[]{elite,unknown}).Recommend(0) is {Urgent:false},"unknown is not safe");
        var unsafeCamp=Lane(4,StopKind.Camp,StopKind.Elite);
        var restrictions=new RouteStudy(10,70,180,false,0,new[]{unsafeCamp,shop},new RouteFacts(NoSmith:true));
        Check(restrictions.Recommend(2) is {Index:1,Urgent:true},"camp cannot cancel danger when unable to rest");
        int Value(Stop node,RouteFacts flags=default,bool heals=true,int gold=70)=>new RouteStudy(70,70,gold,heals,0,new[]{node},flags).Preferred(1).Value;
        Check(Value(camp,new RouteFacts(NoSmith:true),false)<Value(camp,default,false),"hammer excludes upgrades");
        Check(Value(camp,new RouteFacts(NoUpgrade:true))<Value(camp),"nothing to upgrade");
        Check(Value(elite,new RouteFacts(EliteLoot:true))>Value(elite),"elite loot bonus");
        Check(Value(elite,new RouteFacts(ElitePower:true))>Value(elite),"elite strength bonus");
        Check(Value(shop,new RouteFacts(Discount:true))>Value(shop),"discount");
        Check(Value(shop,new RouteFacts(NoPotions:true))<Value(shop),"low-budget blocked pickups");
        Check(Value(chest,new RouteFacts(CursedChest:true))<Value(chest),"cursed chest");
        Check(Value(fight,new RouteFacts(HiddenIntent:true))<Value(fight),"hidden intent");
        Check(Value(shop,new RouteFacts(Blitz:true),gold:0)==Value(shop,new RouteFacts(Blitz:true),gold:999),"Blitz uses no gold");
        Check(Value(shop,gold:0)<Value(shop,gold:250),"shop budget");
        var deep=Lane(4,StopKind.Battle,StopKind.Unknown,StopKind.Camp,StopKind.Treasure,StopKind.Shop);
        Check(new RouteStudy(70,70,20,true,0,new[]{deep}).Preferred(1).Stops.Length==4,"only four visible nodes");
        Check(new RouteStudy(70,70,20,true,0,new[]{Lane(4,StopKind.Boss,StopKind.Shop)}).Preferred(1).Stops.Length==1,"stop at boss");
        var p=RunSession.State;
        var scene=PilotGuard.Scene;
        var b=new Bridge();
        var left=new MapPoint(2,0,MapPointType.Elite);
        var right=new MapPoint(2,3,MapPointType.RestSite);
        var leftUI=new NMapPoint(left);var rightUI=new NMapPoint(right);
        p.RunState.Map.Entries[left.coord]=left;p.RunState.Map.Entries[right.coord]=right;
        scene.Nodes.Add(rightUI);scene.Nodes.Add(leftUI);
        p.Cards.Add(p);
        var other=new Choice(ActionKind.Other,null);
        var a=new Choice(ActionKind.MapMove,left);var c=new Choice(ActionKind.MapMove,right);
        var d=new Decision{Choices=new(){other,c,a}};
        RoutePick Pick()=>b.RecommendRoute(p,d,2);
        Check(Pick()==null,"no ticket");
        var point=PilotGuard.Sample(p);
        PilotGuard.Watch.Observe(point,point,d);
        Check(Pick() is {Index:1,Model:2,Urgent:true},"non-map actions and rearranged slots preserve original indices");
        b.Active=c;b.Original=a;b.ObserveField(point,d);b.UpdateField(2000,false);
        Check(b.Routes.Model==0 && b.Routes.Preferred(1).First==1,"model comparison preserves original");
        Check(b.RecommendRoute(p,d,0)==null && b.RecommendRoute(p,d,-1)==null,"wrong model source");
        scene.IsDebugTravelEnabled=true;Check(Pick()==null,"no debug travel");scene.IsDebugTravelEnabled=false;
        scene.IsTraveling=true;Check(Pick()==null,"map already moving");scene.IsTraveling=false;
        b.Solo=false;Check(Pick()==null,"skip multiplayer");b.Solo=true;
        rightUI.Onscreen=false;Check(Pick()==null,"offscreen");rightUI.Onscreen=true;
        rightUI.IsEnabled=false;Check(Pick()==null,"disabled");rightUI.IsEnabled=true;
        rightUI.Queued=true;Check(Pick()==null,"queued");rightUI.Queued=false;
        rightUI.State=MapPointState.Traveled;Check(Pick()==null,"already visited");rightUI.State=MapPointState.Travelable;
        rightUI.Point=new MapPoint(2,3,MapPointType.RestSite);Check(Pick()==null,"not identical point");rightUI.Point=right;
        scene.Nodes.Add(new NMapPoint(right));Check(Pick()==null,"duplicate render target");scene.Nodes.RemoveAt(2);
        d.Choices.Add(c);Check(Pick()==null,"duplicate action");d.Choices.RemoveAt(3);
        right.Children.Add(right);Check(Pick()==null,"inconsistent map");right.Children.Clear();
        p.RunState.Map.Entries.Remove(right.coord);Check(Pick()==null,"missing from live map");p.RunState.Map.Entries[right.coord]=right;
        p.RunState.MapPointHistory.Add(new());
        for(int i=0;i<3;i++)p.RunState.MapPointHistory[0].Add(new MapPointHistoryEntry{MapPointType=MapPointType.Monster,
            PlayerStats=new(){new Stats{PlayerId=p.NetId,DamageTaken=19}}});
        p.CurrentHp=35;b.RouteStyle=2;
        Check(Pick() is {Index:1,Urgent:true},"live pressure from own fights");
        var past=p.RunState.MapPointHistory;
        past.Clear();past.Add(new());
        MapPointHistoryEntry Add(MapPointType kind,int hurt,params RoomType[] rooms){
            var entry=new MapPointHistoryEntry{MapPointType=kind,Rooms=rooms.Select(k=>new Room{RoomType=k}).ToList()};
            entry.PlayerStats.Add(new Stats{PlayerId=2,DamageTaken=80});
            if(hurt>=0)entry.PlayerStats.Add(new Stats{PlayerId=p.NetId,DamageTaken=hurt,CurrentHp=26,MaxHp=70});
            past[^1].Add(entry);
            return entry;
        }
        ulong tick=3000;
        void History(int loss,bool current,string reason){
            b.UpdateField(tick+=700,true);
            Check(b.Routes.Facts.RecentDamage==loss,reason+" / route");
            Check(b.Book.Floors[^1].Current==current,reason+" / review status");
            var recent=b.Book.Floors.Where(f=>!f.Current && FloorLine.IsFight(f.Kind)).TakeLast(3).ToArray();
            Check((recent.Length<2?0:recent.Sum(f=>f.Hurt)/recent.Length)==loss,reason+" / same samples");
        }
        Add(MapPointType.Boss,6);
        Add(MapPointType.Elite,-1);
        Add(MapPointType.Unknown,65,RoomType.Event,RoomType.Monster);
        History(0,false,"one sample; no opponent data or mixed event HP cost");
        Check(b.Book.Floors.Length==2 && b.Book.Floors[^1].Kind=="事件","event remains an event");
        past.Add(new());
        Add(MapPointType.Unknown,18,RoomType.Monster);
        History(12,false,"actual battle at an unknown node across acts");
        Add(MapPointType.Unknown,24,RoomType.Elite);
        Add(MapPointType.Shop,51,RoomType.Shop);
        Add(MapPointType.Unknown,66,RoomType.Event);
        p.RunState.CurrentMapPointHistoryEntry=Add(MapPointType.Unknown,30,RoomType.Boss);
        var combat=CombatManager.Instance;
        combat.IsStarting=true;History(16,true,"starting combat cannot contribute");combat.IsStarting=false;
        combat.IsInProgress=true;History(16,true,"map opened mid-combat");combat.IsInProgress=false;
        combat.IsEnding=true;History(16,true,"combat still settling");combat.IsEnding=false;
        History(24,false,"travel allowed even when current entry still references last fight");
        Check(b.Book.Floors[^1].HP==p.CurrentHp && b.Book.Floors[^1].Gold==p.Gold,
            "finished current floor still reports live HP and gold");
        Check(b.Book.Floors[^1].Kind=="首领" && b.Book.Floors[^4].Kind=="精英","actual encounter types");
        Check(Pick() is {Index:1,Urgent:true},"completed damage feeds current recommendation");
        scene.IsTravelEnabled=false;
        b.UpdateField(tick+=700,true);
        Check(b.Book.Floors[^1].Current && b.Routes==null,"opening a locked map alone does not mark completion");
        scene.IsTravelEnabled=true;
        p.RunState.CurrentMapPointHistoryEntry=Add(MapPointType.Monster,0);
        History(18,false,"a zero damage fight displaces the oldest sampled floor");
        Add(MapPointType.Monster,0);History(10,false,"recent losses lessen when older fights fall out");
        Check(!b.Routes.Pressure,"falling damage removes low-health pressure");
        p.NoHeal=true;p.NoSmith=true;p.Gold=0;p.RunState.GameMode=GameMode.Blitz;
        left.PointType=MapPointType.Shop;
        Check(Pick() is {Index:2,Line:"商店"},"updated restrictions and Blitz");
        PilotGuard.Watch.Invalidate();Check(Pick()==null,"expired action ticket");
        return n;
    }
}
