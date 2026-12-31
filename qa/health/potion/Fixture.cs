#pragma warning disable CS0649
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace Sts2Headless {
    internal enum ActionKind {UsePotion,DiscardPotion,PlayCard,Buy,TakeReward}
    internal record Choice(ActionKind Kind,object A,object B=null);
}
namespace MegaCrit.Sts2.Core.Combat {
    internal enum CombatSide {Player,Enemy}
    internal enum PlayerTurnPhase {Play,End}
    internal class CombatState {
        internal CombatSide CurrentSide;
        internal List<Player> Players=new();
        internal List<Creature> Enemies=new();
        internal List<Creature> HittableEnemies=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    internal record Power(int Amount);
    internal class Creature {
        internal int CurrentHp=70,MaxHp=70,Block;
        internal bool IsEnemy,IsAlive=true,IsHittable=true;
        internal CombatState CombatState;
        internal List<Power> Powers=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Run {
        internal object CurrentRoom;
        internal object Map=new();
        internal bool MapChanging;
        readonly MapPoint point=new(MapPointType.Monster);
        internal MapPoint CurrentMapPoint=>MapChanging?throw new System.InvalidOperationException("no current point"):point;
    }
    internal class Player {
        internal Player PlayerCombatState=>this;
        internal Player Hand=>this;
        internal PlayerTurnPhase Phase;
        internal int TurnNumber=4,Energy=1;
        internal Creature Creature=new();
        internal Run RunState=new();
        internal List<CardModel> Cards=new();
        internal List<Relic> Relics=new();
        internal List<PotionModel> PotionSlots=new();
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    internal enum RoomType {Monster,Elite,Boss,Event}
    internal record CombatRoom(CombatState CombatState,RoomType RoomType=RoomType.Monster);
}
namespace MegaCrit.Sts2.Core.Map {
    internal enum MapPointType {Monster,Elite,Boss,Unknown}
    internal record MapPoint(MapPointType PointType) {internal HashSet<MapPoint> Children=new();}
}
namespace MegaCrit.Sts2.Core.Models {
    internal record Relic(string Key,bool IsMelted=false);
    internal record Amount(decimal BaseValue);
    internal class Vars:Dictionary<string,Amount>{
        internal Amount Damage=new(20),Guard=new(12);
        internal Amount Block=>Guard??throw new KeyNotFoundException("Block");
    }
    internal class PotionModel {internal Vars DynamicVars=new();}
    internal class CardModel {}
}
namespace MegaCrit.Sts2.Core.Models.Cards {internal sealed class BodySlam:CardModel {}}
namespace MegaCrit.Sts2.Core.Models.Potions {
    internal sealed class BloodPotion:PotionModel {}
    internal sealed class BlockPotion:PotionModel {}
    internal sealed class FoulPotion:PotionModel {}
    internal sealed class FirePotion:PotionModel {}
    internal sealed class EntropicBrew:PotionModel {}
    internal sealed class ExplosiveAmpoule:PotionModel {}
}
namespace PrismHUD {
    internal static class ModFacts {
        internal static RelicFacts For(Player p)=>new(p);
    }
    internal class RelicFacts(Player p){
        internal bool Has(string id)=>p.Relics.Exists(r=>r.Key==id && !r.IsMelted);
        internal bool NoPotions=>Has("SOZU");
        internal bool NoHeal=>Has("MARK_OF_THE_BLOOM");
        internal bool HiddenIntent=>Has("RUNIC_DOME");
    }
}
