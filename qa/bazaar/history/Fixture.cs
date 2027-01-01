#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    internal enum NetGameType {Singleplayer,Host,Client,Fake}
    internal sealed class Net {internal NetGameType Type;}
}
namespace MegaCrit.Sts2.Core.Map {
    internal enum MapPointType {Shop,Unknown,Monster,RestSite,Ancient}
}
namespace MegaCrit.Sts2.Core.Rooms {
    internal enum RoomType {Shop,Event,Monster,RestSite}
    internal sealed class MerchantRoom {}
    internal sealed record RoomRow(RoomType RoomType);
}
namespace MegaCrit.Sts2.Core.Models {
    internal sealed record ModelId(string Category,string Entry);
    internal abstract class AbstractModel {
        public string Title=>throw new Exception("no live model title getters");
    }
    internal sealed class CardModel:AbstractModel {}
    internal sealed class PotionModel:AbstractModel {}
    internal sealed class RelicModel:AbstractModel {}
    internal static class ModelDb {
        internal static T GetByIdOrNull<T>(ModelId id) where T:AbstractModel {
            AbstractModel model=id.Category switch {
                "CARD"=>new CardModel(),"POTION"=>new PotionModel(),"RELIC"=>new RelicModel(),
                "MISSING"=>throw new InvalidOperationException("not registered"),_=>null};
            return model as T;
        }
    }
}
namespace MegaCrit.Sts2.Core.Localization {
    internal sealed class LocString(string title) {
        internal static LocString GetIfExists(string table,string key)=>(table,key) switch {
            ("relics","KUNAI.title")=>new("苦无"),
            ("cards","IMPATIENCE.title")=>new("心神不宁"),
            ("potions","FIRE_POTION.title")=>new("火焰药水"),
            ("potions","BAD.title")=>new(null),_=>null};
        internal string GetFormattedText()=>title??throw new InvalidOperationException("bad title");
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    internal sealed class RunManager {
        internal static RunManager Instance;
        internal Net NetService=new();
        internal bool IsInProgress=true,IsChangingRooms,IsCleaningUp,HasRunEnded;
    }
    internal sealed class Player {
        internal ulong NetId=11;
        internal RunState RunState;
    }
    internal sealed class RunState {
        internal List<Player> Players=[];
        internal object CurrentRoom=new MerchantRoom();
        internal int TotalFloor;
        internal Point CurrentMapPointHistoryEntry;
        internal List<List<Point>> MapPointHistory=[];
    }
    internal sealed class Point {
        internal MapPointType MapPointType=MapPointType.Shop;
        internal List<RoomRow> Rooms=[new(RoomType.Shop)];
        internal List<PlayerMapPointHistoryEntry> Stats=[];
        internal int Reads;
        internal List<PlayerMapPointHistoryEntry> PlayerStats{get{Reads++;return Stats;}}
    }
    internal sealed class PlayerMapPointHistoryEntry {
        internal ulong PlayerId=11;
        internal int Spent,Gained,Lost,Stolen,Balance;
        internal List<object> Added=[],Removed=[];
        internal List<ModelId> Gear=[],Bottles=[],Cards=[];
        internal int Reads,BalanceReads;
        internal bool Forbidden;
        internal Action During;
        T Read<T>(T value){
            if(Forbidden)throw new Exception("another player's stats");
            Reads++;
            var action=During;During=null;action?.Invoke();
            return value;
        }
        internal int GoldSpent=>Read(Spent);
        internal int GoldGained=>Read(Gained);
        internal int GoldLost=>Read(Lost);
        internal int GoldStolen=>Read(Stolen);
        internal int CurrentGold{get{BalanceReads++;return Read(Balance);}}
        internal int StolenLoot=>throw new Exception("never charged twice");
        internal List<object> CardsGained=>Read(Added);
        internal List<object> CardsRemoved=>Read(Removed);
        internal List<ModelId> BoughtRelics=>Read(Gear);
        internal List<ModelId> BoughtPotions=>Read(Bottles);
        internal List<ModelId> BoughtColorless=>Read(Cards);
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
        Bridge Stats=>this;
        void Issue(string message,Exception error){Errors++;}
        static string Clean(string name)=>name;
    }
}
