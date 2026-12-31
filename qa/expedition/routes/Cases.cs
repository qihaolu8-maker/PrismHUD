using System;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;
using static PrismHUD.StopKind;

namespace PrismHUD;
public static class ExpeditionCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool condition,string why){if(!condition)throw new Exception(why);count++;}
        Stop Route(int col,params StopKind[] types){
            var start=new Stop(1,col,types[0],col+10);var prev=start;
            for(int i=1;i<types.Length;i++){
                var next=new Stop(i+1,col,types[i]);
                prev.Next.Add(next);prev=next;
            }
            return start;
        }
        ExpeditionRoutes Eval(Stop[] routes,int style=1,int hp=65,int cash=200,bool heal=true,RouteFacts facts=default)=>
            ExpeditionRoutes.Build(routes,11,style,hp,80,heal,facts,cash,0);
        var a=Route(0,Battle,Unknown,Unknown,Unknown,Shop,Camp,Boss);
        var b=Route(1,Battle,Unknown,Unknown,Unknown,Elite,Battle,Boss);
        var plan=Eval([a,b],0,20);
        Check(plan.Paths[0].Column==1 && plan.Paths[0].ShopIn==5 && plan.Paths[1].Model,"visible difference beyond four");
        Check(plan.Paths[0].Line.EndsWith("首领") && plan.Paths[1].ShopIn==null,"boss and unknown");
        Check(plan.Paths[0].Risk.Contains("未知 3") && plan.Headline.Contains("第 5 站"),"count unknown; never infer store");
        Check(plan.Paths[0].Score>plan.Paths[1].Score&&plan.Compare.Contains("高"),"score comparison");
        var split=Route(2,Battle,Camp,Treasure);
        split.Next.Add(new Stop(2,5,Shop));
        plan=Eval([split],0,10);
        Check(plan.Paths[0] is {ShopIn:null,Nearest:2} && plan.Paths[0].Shop.Contains("另线"),"near shop on unchosen fork");
        Check(plan.Budget.Contains("留 50"),"pressure leaves money available now");
        Check(Eval([split]).Budget.Contains("留 100"),"close shop without pressure");
        Check(Eval([split],facts:new(Discount:true)).Budget.Contains("留 50"),"discount");
        Check(Eval([split],hp:42,facts:new(RecentDamage:24)).Budget.Contains("留 50"),"recent losses");
        Check(Eval([split],hp:10,heal:false,cash:0).Paths[0].Benefit.Contains("仅升级"),"nonhealing camp");
        var elite=Route(2,Elite);var chest=Route(3,Treasure);
        Check(Eval([elite,chest],2).Paths[0].Column==3 && Eval([elite,chest],0).Paths[0].Column==4,"style matters");
        Check(Eval([elite,chest],2,10).Paths[0].Column==4,"protect low HP");
        Check(Eval([a,Route(1,Battle,Unknown,Unknown,Unknown,Shop,Camp,Boss)]).Paths[0].Model,"model tie");
        Check(Eval([Route(1,Unknown,Unknown)]).Headline.Contains("未见商店"),"no shop revealed");
        Check(Eval([Route(0,Unknown,Unknown,Unknown,Unknown,Unknown,Unknown,Unknown,Shop,Shop)]).Paths[0].ShopIn==8,"eight visible");
        var cut=Eval([Route(1,Unknown,Unknown,Unknown,Unknown,Unknown,Unknown,Unknown,Unknown,Shop)]);
        Check(cut.Truncated && cut.Paths[0].ShopIn==null,"never peek at ninth");
        Check(Eval([Route(0,Boss,Shop)]).Paths[0].ShopIn==null,"no look-through boss");
        Check(Eval([Route(0,Shop)],facts:new(Blitz:true)).Budget.Contains("极速"),"blitz does not spend gold");
        var cycle=Route(3,Unknown);cycle.Next.Add(cycle);
        Check(Eval([cycle])==null && Eval([a,a])==null && Eval([a],-1)==null,"invalid graph or style");
        var p=RunSession.Me;var run=p.RunState;var bridge=new Bridge();
        MapPoint Add(int row,int col,MapPointType type){
            var node=new MapPoint(row,col,type);run.Map.Nodes.Add(node.coord,node);return node;
        }
        var origin=run.CurrentMapPoint=Add(1,1,MapPointType.Shop);
        var left=Add(2,0,MapPointType.Unknown);
        var right=Add(2,2,MapPointType.Elite);
        var store=Add(3,2,MapPointType.Shop);
        var camp=Add(3,0,MapPointType.RestSite);
        var boss=run.Map.BossMapPoint=new MapPoint(4,1,MapPointType.Boss);
        camp.Children.Add(boss);store.Children.Add(boss);
        origin.Children.UnionWith([right,left]);left.Children.Add(camp);right.Children.Add(store);
        void Show(object screen,Decision d){
            PilotGuard.Screen=screen;
            var point=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(point,point,d);
        }
        var map=new NMapScreen();
        var entries=new Decision(DecisionKind.Map,[new(ActionKind.Other,null),new(ActionKind.MapMove,right),new(ActionKind.MapMove,left)]);
        Show(map,entries);bridge.Visible=entries.Choices[2];bridge.Original=entries.Choices[1];
        var before=entries.Choices.ToArray();p.CurrentHp=10;
        plan=bridge.ReadExpedition();
        Check(plan is {Shopping:false,Gold:107,Reserve:50,Paths.Length:2} && plan.Paths.Single(r=>r.Model).Column==3,"raw index not visual order");
        Check(plan.Paths[0].Column==1&&plan.Paths[1].ShopIn==2,"shop on alternate");
        Check(entries.Choices.SequenceEqual(before)&&origin.Children.Count==2,"no mutation");
        map.IsDebugTravelEnabled=true;Check(bridge.ReadExpedition()==null,"debug map");map.IsDebugTravelEnabled=false;
        PilotGuard.Watch.Reset();Check(bridge.ReadExpedition()==null,"stale map");
        Show(map,entries);run.Map.Nodes[camp.coord]=new MapPoint(3,0,camp.PointType);
        Check(bridge.ReadExpedition()==null,"detached descendant");run.Map.Nodes[camp.coord]=camp;
        run.CurrentRoom=new MerchantRoom();
        var inventory=new NMerchantInventory();
        var offer=bridge.Visible=new Choice(ActionKind.Buy,inventory.Item,73);
        var buys=new Decision(DecisionKind.Shop,[offer]);
        Show(inventory,buys);
        plan=bridge.ReadExpedition();
        Check(plan is {Shopping:true,Price:73,Balance:34}&&plan.Budget.Contains("差 16"),"107 - 73 = 34, reserve 50");
        Check(plan.Paths.All(x=>x.ShopIn!=1&&!x.Model),"current store is not a future store");
        Check(p.Gold==107 && bridge.Reserve==50 && inventory.Cost==73,"budget read only");
        inventory.Cost=72;Check(bridge.ReadExpedition()?.Price==null,"repriced");inventory.Cost=73;
        bridge.Visible=offer with{};Check(bridge.ReadExpedition()?.Price==null,"unrelated wrapper");bridge.Visible=offer;
        bridge.Thinking=true;Check(bridge.ReadExpedition()?.Price==null,"no stale quote");bridge.Thinking=false;
        inventory.Player=new Player();Check(bridge.ReadExpedition()==null,"wrong owner");inventory.Player=p;
        inventory.IsBlitzShop=true;Check(bridge.ReadExpedition()==null,"blitz");inventory.IsBlitzShop=false;
        inventory.IsOpen=false;Check(bridge.ReadExpedition()==null,"closed");inventory.IsOpen=true;
        PilotGuard.Moving=true;Check(bridge.ReadExpedition()==null,"moving");PilotGuard.Moving=false;
        bridge.Solo=false;Check(bridge.ReadExpedition()==null,"not solo");
        return count;
    }
}
