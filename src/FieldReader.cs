using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using RoomType=MegaCrit.Sts2.Core.Rooms.RoomType;
using Sts2Headless;

namespace PrismHUD;
internal sealed partial class Bridge
{
    Decision reading;
    ReadPoint observed;
    ulong fieldAt;
    ulong floorReadAt;
    object historyOwner;

    internal void ResetField()
    {
        historyOwner=null;reading=null;observed=default;Turn=null;Routes=null;BattleOptions=null;Enemies=null;
        fieldAt=floorReadAt=0;Book.Clear();
    }
    static string RoomTitle(MapPointHistoryEntry entry)
    {
        if(entry.MapPointType==MapPointType.Ancient)return "先祖";
        // DamageTaken belongs to the entire floor. A fight launched by an
        // event cannot be separated from HP paid for the event itself.
        if(entry.Rooms.Any(r=>r.RoomType==RoomType.Event))return "事件";
        return entry.MapPointType switch{
            MapPointType.Monster=>"战斗",MapPointType.Elite=>"精英",MapPointType.RestSite=>"营火",
            MapPointType.Boss=>"首领",MapPointType.Treasure=>"宝箱",MapPointType.Shop=>"商店",
            _=>entry.Rooms.LastOrDefault()?.RoomType switch{
                RoomType.Monster=>"战斗",RoomType.Elite=>"精英",RoomType.Boss=>"首领",
                RoomType.Shop=>"商店",RoomType.Treasure=>"宝箱",RoomType.RestSite=>"营火",_=>"未知"}};
    }
    static MapPointHistoryEntry OpenFloor(Player player)
    {
        var current=player.RunState.CurrentMapPointHistoryEntry;
        if(current==null)return null;
        var combat=CombatManager.Instance;
        if(combat.IsStarting || combat.IsInProgress || combat.IsEnding)return current;
        // A normal, travel-ready map can still point to the previous fight.
        return PilotGuard.Sample(player).Screen is NMapScreen
            {IsOpen:true,IsTravelEnabled:true,IsTraveling:false,IsDebugTravelEnabled:false}?null:current;
    }
    void ReadHistory(ulong now)
    {
        if(now<floorReadAt)return;
        floorReadAt=now+650;
        try{
            var player=RunSession.TryAdvicePlayer(RunSession.State);
            if(player==null){Book.Import(Array.Empty<FloorLine>());return;}
            var run=player.RunState;
            if(historyOwner!=null && !ReferenceEquals(historyOwner,run))Book.Clear();
            historyOwner=run;
            var output=new List<FloorLine>();
            var open=OpenFloor(player);
            int floor=0,act=0;
            foreach(var chapter in run.MapPointHistory){
                act++;
                foreach(var entry in chapter){
                    floor++;
                    var row=entry.PlayerStats.FirstOrDefault(s=>s.PlayerId==player.NetId);
                    if(row==null)continue;
                    var kind=RoomTitle(entry);
                    bool current=ReferenceEquals(entry,run.CurrentMapPointHistoryEntry);
                    output.Add(new FloorLine(floor,act,kind,current?player.Creature.CurrentHp:row.CurrentHp,
                        current?player.Creature.MaxHp:row.MaxHp,current?player.Gold:row.CurrentGold,row.DamageTaken,
                        row.HpHealed,row.GoldSpent,row.CardsGained.Count,row.CardsRemoved.Count,row.UpgradedCards.Count,
                        row.PotionUsed.Count,entry.Rooms.Sum(r=>r.TurnsTaken),ReferenceEquals(entry,open)));
                }
            }
            Book.Import(output.ToArray());
        }catch(Exception ex){
            floorReadAt=now+5000;Book.Import(Array.Empty<FloorLine>());Stats.Issue("楼层复盘暂不可用",ex);
        }
    }
    internal void ObserveField(ReadPoint point,Decision d)
    {
        if(!observed.Same(point)||reading?.Kind!=d?.Kind)fieldAt=0;
        reading=d?.Kind is DecisionKind.Combat or DecisionKind.Map?d:null;
        observed=reading==null?default:point;
    }
    static Stop ReadBranch(MapPoint n,int depth,ref int budget,int choiceIndex=-1)
    {
        var kind=n.PointType switch{
            MapPointType.Monster=>StopKind.Battle,MapPointType.Elite=>StopKind.Elite,
            MapPointType.Shop=>StopKind.Shop,MapPointType.Treasure=>StopKind.Treasure,
            MapPointType.RestSite=>StopKind.Camp,MapPointType.Boss=>StopKind.Boss,
            MapPointType.Ancient=>StopKind.Ancient,_=>StopKind.Unknown};
        var step=new Stop(n.coord.row,n.coord.col,kind,choiceIndex);
        budget--;
        if(depth<3 && kind!=StopKind.Boss){
            foreach(var child in n.Children.OrderBy(c=>c.coord.col).ThenBy(c=>c.coord.row)){
                if(budget<=0 || child.coord.row<=n.coord.row)return null;
                var next=ReadBranch(child,depth+1,ref budget);
                if(next==null)return null;
                step.Next.Add(next);
            }
        }
        return step;
    }
    static int RecentDamage(Player p)
    {
        // HP already lost in completed fights, not a prediction of the next
        // monster. Ignore events, shops and other players' histories.
        var history=p.RunState.MapPointHistory;
        var open=OpenFloor(p);
        int samples=0;
        long damage=0;
        for(int act=history.Count-1;act>=0 && samples<3;act--){
            var floors=history[act];
            for(int i=floors.Count-1;i>=0 && samples<3;i--){
                var entry=floors[i];
                if(ReferenceEquals(entry,open) || !FloorLine.IsFight(RoomTitle(entry)))continue;
                var stats=entry.PlayerStats.FirstOrDefault(row=>row.PlayerId==p.NetId);
                if(stats==null)continue;
                damage+=Math.Max(0,stats.DamageTaken);
                samples++;
            }
        }
        return samples<2?0:(int)(damage/samples);
    }

    static RouteStudy RouteFor(Player p,Decision d,int original)
    {
        if(d?.Kind!=DecisionKind.Map || p?.RunState?.Map is not ActMap map || p.Creature.CurrentHp<=0)return null;
        var choices=d.Choices.Select((c,i)=>(entry:c,index:i)).Where(t=>t.entry.Kind==ActionKind.MapMove)
            .Select(t=>(point:t.entry.A as MapPoint,index:t.index)).ToArray();
        if(choices.Length==0 || choices.Length>24 || choices.Any(x=>x.point==null))return null;
        Array.Sort(choices,(l,r)=>{
            int dx=l.point.coord.col.CompareTo(r.point.coord.col);
            return dx!=0?dx:l.point.coord.row.CompareTo(r.point.coord.row);
        });
        var starts=new List<Stop>();
        var seen=new HashSet<(int,int)>();
        foreach(var (n,index) in choices){
            if(!seen.Add((n.coord.col,n.coord.row)) ||
                !(ReferenceEquals(map.StartingMapPoint,n) || ReferenceEquals(map.BossMapPoint,n) ||
                  ReferenceEquals(map.SecondBossMapPoint,n) ||
                  map.HasPoint(n.coord) && ReferenceEquals(map.GetPoint(n.coord),n)))return null;
            int budget=320;
            var stop=ReadBranch(n,0,ref budget,index);
            if(stop==null)return null;
            starts.Add(stop);
        }
        int model=Array.FindIndex(choices,x=>x.index==original);
        var mod=ModFacts.For(p);
        var facts=new RouteFacts(mod.NoSmith,!p.Deck.Cards.Any(c=>c.IsUpgradable),
            mod.Has("BLACK_STAR"),mod.Has("SLING_OF_COURAGE"),mod.Has("MEMBERSHIP_CARD"),
            mod.Has("CURSED_KEY"),p.RunState.GameMode==GameMode.Blitz,
            mod.NoPotions,mod.HiddenIntent,RecentDamage(p));
        return new RouteStudy(p.Creature.CurrentHp,p.Creature.MaxHp,p.Gold,!mod.NoHeal && !mod.NoRest,model,starts,facts);
    }

    void ReadRoute(Player p)
    {
        var shown=CurrentAdvice();
        var action=shown==null?null:OriginalRoute(shown);
        int model=action?.Kind==ActionKind.MapMove?
            reading.Choices.FindIndex(c=>c.Kind==ActionKind.MapMove&&ReferenceEquals(c.A,action.A)):-1;
        Routes=RouteFor(p,reading,model);
    }

    // Only a currently offered, enabled and visible map node may replace the
    // model selection. Neither display order nor a coordinate is its identity.
    internal RoutePick RecommendRoute(Player p,Decision d,int modelIndex)
    {
        if(!Solo || PilotGuard.Moving || p==null || d?.Kind!=DecisionKind.Map ||
           (uint)modelIndex>=d.Choices.Count || d.Choices[modelIndex].Kind!=ActionKind.MapMove ||
           !ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)))return null;
        var now=PilotGuard.Sample(p);
        if(!ReferenceEquals(PilotGuard.Watch.Peek(now),d) ||
           now.Screen is not NMapScreen {IsOpen:true,IsTravelEnabled:true,IsTraveling:false,IsDebugTravelEnabled:false} map)return null;
        var plan=RouteFor(p,d,modelIndex);
        var pick=plan?.Recommend(RouteStyle);
        if(pick==null || pick.Index==modelIndex)return pick;
        NMapPoint found=null;
        foreach(var child in map.FindChildren("*","",true,false)){
            if(child is not NMapPoint node || !ReferenceEquals(node.Point,d.Choices[pick.Index].A) ||
               !Live(node) || node.IsQueuedForDeletion() || !node.IsEnabled ||
               node.State!=MapPointState.Travelable || !map.IsNodeOnScreen(node))continue;
            if(found!=null)return null;
            found=node;
        }
        return found==null?null:pick;
    }
    internal void UpdateField(ulong now,bool open)
    {
        if(open && Solo && !PilotGuard.Moving)ReadHistory(now);
        else if(!open)floorReadAt=0;
        if(!Solo || PilotGuard.Moving || reading==null || (!open&&reading.Kind!=DecisionKind.Map)){
            Turn=null;Routes=null;BattleOptions=null;fieldAt=0;return;
        }
        if(now<fieldAt)return;
        fieldAt=now+250;
        Turn=null;Routes=null;BattleOptions=null;
        try{
            var p=RunSession.TryAdvicePlayer(RunSession.State);
            if(p==null || !observed.Same(PilotGuard.Sample(p)))return;
            if(reading.Kind==DecisionKind.Map && observed.Screen is NMapScreen {IsOpen:true,IsTravelEnabled:true,IsTraveling:false})
                ReadRoute(p);
            if(reading.Kind==DecisionKind.Combat && observed.Screen is NCombatRoom room){
                if(Thinking || AwaitingScreen || PulseRefreshing ||
                   !ReferenceEquals(PilotGuard.Watch.Peek(observed),reading))return;
                Turn=PlanTurn(p,room,reading,CurrentThreat(p,true),true);
                if(Turn!=null)
                    BattleOptions=RouteCompare.Build(Turn,RouteEvidence.Read(p,room,reading,Turn));
            }
        }catch(Exception e){
            fieldAt=now+2500;Stats.Issue("战术推演暂不可用",e);
        }
    }
}
