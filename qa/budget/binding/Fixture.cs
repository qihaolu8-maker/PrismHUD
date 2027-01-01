using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;

namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    internal enum NetGameType { Singleplayer, Fake, Host, Client }
    internal class Connection {internal NetGameType Type=NetGameType.Singleplayer;}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Player {
        internal ulong NetId=7;
        internal RunState RunState;
    }
}
namespace MegaCrit.Sts2.Core.Map {
    internal enum MapPointType { Unknown, RestSite, Monster, Shop, Treasure, Elite, Ancient, Boss }
}
namespace MegaCrit.Sts2.Core.Rooms {
    internal enum RoomType { RestSite, Monster, Event, Shop, Treasure, Elite, Boss }
    internal class RestSiteRoom {}
}
namespace MegaCrit.Sts2.Core.Runs.History {
    internal record MapPointRoomHistoryEntry(RoomType RoomType);
    internal class MapPointHistoryEntry {
        internal MapPointType MapPointType;
        internal List<MapPointRoomHistoryEntry> Rooms=[];
        internal int StatsAccesses;
        List<PlayerMapPointHistoryEntry> stats=[];
        internal List<PlayerMapPointHistoryEntry> PlayerStats{
            get{StatsAccesses++;return stats;}
            set{stats=value;}
        }
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    internal class RunManager {
        internal static RunManager Instance=new();
        internal Connection NetService=new();
        internal bool IsInProgress=true,IsCleaningUp,IsChangingRooms,HasRunEnded;
    }
    internal class RunState {
        internal List<Player> Players=[];
        internal object CurrentRoom=new RestSiteRoom();
        internal int TotalFloor;
        internal MapPointHistoryEntry CurrentMapPointHistoryEntry;
        internal IReadOnlyList<IReadOnlyList<MapPointHistoryEntry>> MapPointHistory;
    }
    internal class PlayerMapPointHistoryEntry {
        internal ulong PlayerId=7;
        internal List<string> Recorded=[];
        internal List<object> Upgrades=[],Removals=[];
        internal int Healing;
        internal int Reads;
        internal bool Forbidden;
        internal Action DuringRead;
        T Read<T>(T value){
            Reads++;
            if(Forbidden)throw new InvalidOperationException("unrelated player's data was read");
            var hook=DuringRead;DuringRead=null;hook?.Invoke();
            return value;
        }
        internal List<string> RestSiteChoices=>Read(Recorded);
        internal int HpHealed=>Read(Healing);
        internal List<object> UpgradedCards=>Read(Upgrades);
        internal List<object> CardsRemoved=>Read(Removals);
    }
}
namespace Sts2Headless {
    internal static class RunSession {
        internal static RunState State;
        internal static Player Local;
        internal static Player TrySoloPlayer(RunState run)=>run?.Players.Count==1?Local:null;
    }
}
namespace PrismHUD {
    internal static class PilotGuard {internal static bool Moving;}
    internal sealed partial class Bridge {
        internal bool Solo=true;
        internal int Errors;
        internal Bridge Stats=>this;
        internal void Issue(string label,Exception e)=>Errors++;
    }
}
