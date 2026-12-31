#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Map {
    internal enum MapPointType {Unknown,Monster,Elite,RestSite,Treasure,Shop,Boss,Ancient}
    internal enum MapPointState {Travelable,Traveled}
    internal record struct MapCoord(int row,int col);
    internal class MapPoint(int row,int col,MapPointType kind) {
        public MapCoord coord=new(row,col);public MapPointType PointType=kind;
        public HashSet<MapPoint> Children=new();
    }
    internal class ActMap {
        public MapPoint StartingMapPoint,BossMapPoint,SecondBossMapPoint;
        public Dictionary<MapCoord,MapPoint> Entries=new();
        public bool HasPoint(MapCoord c)=>Entries.ContainsKey(c);
        public MapPoint GetPoint(MapCoord c)=>Entries[c];
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Map {
    internal class NMapPoint(MapPoint point) {
        public MapPoint Point=point;public bool IsEnabled=true,Visible=true,Queued,Onscreen=true;
        public MapPointState State;public bool IsQueuedForDeletion()=>Queued;
    }
    internal class NMapScreen {
        public bool IsOpen=true,IsTravelEnabled=true,IsTraveling,IsDebugTravelEnabled;
        public List<object> Nodes=new();
        public IEnumerable<object> FindChildren(string name,string type,bool recursive,bool owned)=>Nodes;
        public bool IsNodeOnScreen(NMapPoint n)=>n.Onscreen;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {internal class NCombatRoom{}}
namespace MegaCrit.Sts2.Core.Rooms {internal enum RoomType {Event,Monster,Elite,Boss,Shop,Treasure,RestSite}}
namespace MegaCrit.Sts2.Core.Combat {
    internal class CombatManager {
        public static CombatManager Instance=new();
        public bool IsStarting,IsInProgress,IsEnding;
    }
}
namespace MegaCrit.Sts2.Core.Runs.History {
    internal class MapPointHistoryEntry {
        public MapPointType MapPointType;public List<Stats> PlayerStats=new();public List<Room> Rooms=new();
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    internal enum GameMode {Standard,Blitz}
    internal class Room {public Rooms.RoomType RoomType;public int TurnsTaken;}
    internal class Stats {
        public int PlayerId,CurrentHp,MaxHp,CurrentGold,DamageTaken,HpHealed,GoldSpent;
        public List<int> CardsGained=new(),CardsRemoved=new(),UpgradedCards=new(),PotionUsed=new();
    }
    internal class Run {
        public ActMap Map=new();public GameMode GameMode;
        public List<List<MapPointHistoryEntry>> MapPointHistory=new();public MapPointHistoryEntry CurrentMapPointHistoryEntry;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Player {
        public Run RunState=new();public int NetId=1,Gold=80,CurrentHp=10,MaxHp=70;
        public Player Creature=>this;public Player Deck=>this;public List<Player> Cards=new();
        public bool IsUpgradable=true,NoSmith,NoHeal,NoRest,NoPotions,HiddenIntent;
        public HashSet<string> Owned=new();public bool Has(string id)=>Owned.Contains(id);
    }
}
namespace Sts2Headless {
    internal enum DecisionKind {Map,Combat}
    internal enum ActionKind {MapMove,Other}
    internal record Choice(ActionKind Kind,object A);
    internal class Decision {public DecisionKind Kind;public List<Choice> Choices=new();}
    internal static class RunSession {public static Player State=new();public static Player TryAdvicePlayer(Player p)=>p;}
}
namespace PrismHUD {
    internal static class RouteEvidence {internal static object Read(params object[] args)=>null;}
    internal static class RouteCompare {internal static object Build(params object[] args)=>null;}
    internal static class ModFacts {internal static Player For(Player p)=>p;}
    internal static class PilotGuard {
        internal static NMapScreen Scene=new();
        internal static bool Moving;
        internal static PilotWatch Watch=new();
        internal static ReadPoint Sample(Player p)=>new(Scene,p.RunState,p,0,Moving);
    }
    internal sealed partial class Bridge {
        internal int RouteStyle=1;
        internal RouteStudy Routes;internal ReviewBook Book=new();
        internal bool Solo=true;
        internal Choice Active,Original;
        Choice CurrentAdvice()=>Active;
        Choice OriginalRoute(Choice current)=>Original??current;
        static bool Live(NMapPoint n)=>n.Visible;
        Bridge Stats=>this;
        void Issue(string s,Exception e)=>throw new Exception(s,e);
        internal object Turn,BattleOptions,Enemies;
        bool PulseRefreshing,Thinking,AwaitingScreen;
        int CurrentThreat(Player p,bool forDisplay=false)=>0;
        object PlanTurn(params object[] args)=>null;
    }
}
