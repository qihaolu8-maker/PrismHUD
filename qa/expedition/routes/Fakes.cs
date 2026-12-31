#pragma warning disable CS0649
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Map {
    enum MapPointType {Unknown,Monster,Elite,Shop,Treasure,RestSite,Boss,Ancient,Unassigned}
    readonly record struct MapCoord(int row,int col);
    class MapPoint(int row,int col,MapPointType kind) {
        public MapCoord coord=new(row,col);
        public MapPointType PointType=kind;
        public HashSet<MapPoint> Children=new();
    }
    class ActMap {
        public MapPoint StartingMapPoint,BossMapPoint,SecondBossMapPoint;
        public Dictionary<MapCoord,MapPoint> Nodes=new();
        public bool HasPoint(MapCoord c)=>Nodes.ContainsKey(c);
        public MapPoint GetPoint(MapCoord c)=>Nodes[c];
    }
}
namespace MegaCrit.Sts2.Core.Rooms {class MerchantRoom{}}
namespace MegaCrit.Sts2.Core.Runs {
    enum GameMode {Standard,Blitz}
    class Run {
        public ActMap Map=new();
        public GameMode GameMode;
        public object CurrentRoom=new();
        public MapPoint CurrentMapPoint;
    }
    class Player {
        public Run RunState=RunSession.State;
        public Player Creature=>this;
        public Player Deck=>this;
        public int CurrentHp=45,MaxHp=70,Gold=107;
        public bool NoSmith,NoHeal,NoRest,NoPotions,HiddenIntent,IsUpgradable=true;
        public List<Player> Cards=new();
        public bool Has(string id)=>false;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Map {
    class NMapScreen {public bool IsOpen=true,IsTravelEnabled=true,IsTraveling,IsDebugTravelEnabled;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class NMerchantInventory {
        public bool IsOpen=true,IsBlitzShop,IsEnabled=true;
        public Player Player=RunSession.Me;
        public object Item=new();
        public int Cost=73;
        public NMerchantInventory Inventory=>this;
        public NMerchantInventory Hitbox=>this;
        public NMerchantInventory Entry=>this;
    }
}
namespace Sts2Headless {
    enum DecisionKind {Map,Shop,Combat}
    enum ActionKind {Buy,MapMove,Other}
    record Choice(ActionKind Kind,object A,float F0=0);
    record Decision(DecisionKind Kind,List<Choice> Choices);
    static class RunSession {
        public static Run State=new();
        public static Player Me=new();
        public static Player TryAdvicePlayer(Run run)=>Me;
    }
}
namespace PrismHUD {
    static class PilotGuard {
        public static object Screen;
        public static bool Moving;
        public static PilotWatch Watch=new();
        public static ReadPoint Sample(Player p)=>new(Screen,p.RunState.CurrentRoom,p,0,Moving);
    }
    static class ModFacts {public static Player For(Player p)=>p;}
    static class CueBindings {
        public static NMerchantInventory FindSlot(NMerchantInventory store,object item)=>
            ReferenceEquals(store.Item,item)?store:null;
        public static bool PriceMatches(Choice c,NMerchantInventory slot,int gold)=>
            c.F0==slot.Cost && slot.Cost>=0 && slot.Cost<=gold;
    }
    internal sealed partial class Bridge {
        public bool Solo=true,Thinking,AwaitingScreen;
        public Choice Visible,Original;
        public int RouteStyle=1,Reserve=50;
        public Bridge Policy=>this;
        Choice CurrentAdvice()=>Visible;
        Choice OriginalRoute(Choice shown)=>Original??shown;
        static int RecentDamage(Player p)=>0;
        static bool Live(object o)=>o!=null;
    }
}
