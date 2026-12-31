using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // The graph contains only printed point types and public links in the
    // current act. Preserve merges without copying every possible path.
    static bool OnBoard(ActMap map,MapPoint point)=>point!=null &&
        (ReferenceEquals(map.StartingMapPoint,point)||ReferenceEquals(map.BossMapPoint,point)||
         ReferenceEquals(map.SecondBossMapPoint,point)||
         map.HasPoint(point.coord)&&ReferenceEquals(map.GetPoint(point.coord),point));

    static StopKind VisibleKind(MapPointType kind)=>kind switch{
        MapPointType.Monster=>StopKind.Battle,MapPointType.Elite=>StopKind.Elite,
        MapPointType.RestSite=>StopKind.Camp,MapPointType.Shop=>StopKind.Shop,
        MapPointType.Treasure=>StopKind.Treasure,MapPointType.Boss=>StopKind.Boss,
        MapPointType.Ancient=>StopKind.Ancient,_=>StopKind.Unknown};

    static List<Stop> ExpeditionGraph(ActMap map,List<(MapPoint Point,int Index)> starts,out bool cut)
    {
        cut=false;
        var nodes=new Dictionary<MapPoint,Stop>(ReferenceEqualityComparer.Instance);
        var queue=new Queue<(MapPoint Point,int Depth)>();
        var roots=new List<Stop>();
        Stop Copy(MapPoint source,int index,int depth){
            if(nodes.TryGetValue(source,out var existing))return existing;
            var stop=new Stop(source.coord.row,source.coord.col,VisibleKind(source.PointType),index);
            nodes.Add(source,stop);
            queue.Enqueue((source,depth));
            return stop;
        }
        foreach(var (point,index) in starts){
            if(!OnBoard(map,point) || nodes.ContainsKey(point))return null;
            roots.Add(Copy(point,index,1));
        }
        while(queue.TryDequeue(out var pair)){
            var (point,depth)=pair;
            if(point.PointType==MapPointType.Boss || point.Children.Count==0)continue;
            if(depth>=ExpeditionRoutes.Horizon){cut=true;continue;}
            if(point.Children.Count>24 || point.Children.Contains(null))return null;
            foreach(var child in point.Children.OrderBy(c=>c.coord.col).ThenBy(c=>c.coord.row)){
                if(child.coord.row<=point.coord.row || !OnBoard(map,child) || nodes.Count>=256)return null;
                nodes[point].Next.Add(Copy(child,-1,depth+1));
            }
        }
        return roots;
    }

    // Read on the planning panel's refresh cadence, not on each paint. No
    // controller writes, click simulation, fresh inference or purchase calls.
    internal ExpeditionRoutes ReadExpedition()
    {
        if(!Solo||PilotGuard.Moving||RunSession.State is not { } run)return null;
        var player=RunSession.TryAdvicePlayer(run);
        if(player==null || !ReferenceEquals(run,player.RunState) || run.Map is not ActMap map)return null;
        var point=PilotGuard.Sample(player);
        var menu=PilotGuard.Watch.Peek(point) as Decision;
        var advice=Thinking||AwaitingScreen?null:CurrentAdvice();
        var starts=new List<(MapPoint Point,int Index)>();
        bool shopping=false;
        int model=-1;
        int? price=null;
        if(point.Screen is NMapScreen {IsOpen:true,IsTravelEnabled:true,IsTraveling:false,IsDebugTravelEnabled:false}
           && menu?.Kind==DecisionKind.Map){
            var original=advice==null?null:OriginalRoute(advice);
            for(int i=0;i<menu.Choices.Count;i++){
                var option=menu.Choices[i];
                if(option.Kind!=ActionKind.MapMove)continue;
                if(option.A is not MapPoint node || starts.Count>=24)return null;
                starts.Add((node,i));
                if(original?.Kind==ActionKind.MapMove && ReferenceEquals(original.A,node))model=i;
            }
        }else if(point.Screen is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} store &&
            ReferenceEquals(store.Inventory.Player,player) && run.CurrentRoom is MerchantRoom &&
            run.CurrentMapPoint is { } shop && OnBoard(map,shop) && shop.Children.Count<=24){
            shopping=true;
            foreach(var next in shop.Children){
                if(next==null || next.coord.row<=shop.coord.row)return null;
                starts.Add((next,-1));
            }
            if(menu?.Kind==DecisionKind.Shop && advice?.Kind==ActionKind.Buy &&
               menu.Choices.Any(c=>ReferenceEquals(c,advice))){
                var slot=CueBindings.FindSlot(store,advice.A);
                if(Live(slot)&&Live(slot.Hitbox)&&slot.Hitbox.IsEnabled &&
                   CueBindings.PriceMatches(advice,slot.Entry,player.Gold))price=(int)advice.F0;
            }
        }else return null;
        var roots=ExpeditionGraph(map,starts,out bool cut);
        if(roots==null || !point.Same(PilotGuard.Sample(player)))return null;
        var mod=ModFacts.For(player);
        var facts=new RouteFacts(mod.NoSmith,!player.Deck.Cards.Any(c=>c.IsUpgradable),
            mod.Has("BLACK_STAR"),mod.Has("SLING_OF_COURAGE"),mod.Has("MEMBERSHIP_CARD"),
            mod.Has("CURSED_KEY"),run.GameMode==GameMode.Blitz,mod.NoPotions,mod.HiddenIntent,RecentDamage(player));
        return ExpeditionRoutes.Build(roots,model,RouteStyle,player.Creature.CurrentHp,player.Creature.MaxHp,
            !mod.NoHeal&&!mod.NoRest,facts,player.Gold,Policy.Reserve,shopping,price,cut);
    }
}
