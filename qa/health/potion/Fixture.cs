#pragma warning disable CS0649
#pragma warning disable CS0414 // SDK backing fields accessed via reflection
using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace Sts2Headless {
    internal enum ActionKind {UsePotion,DiscardPotion,PlayCard,Buy,TakeReward}
    internal record Choice(ActionKind Kind,object A,object B=null);
    internal enum DecisionKind {Combat,Other}
    internal class Decision {internal DecisionKind Kind;internal List<Choice> Choices=[];}
    internal static class RunSession {internal static Run State;}
}
namespace Godot {
    internal class GodotObject {
        internal static bool IsInstanceValid(GodotObject obj)=>obj!=null;
        internal bool Visible=true,Queued;
        internal bool IsQueuedForDeletion()=>Queued;
        internal bool IsVisibleInTree()=>Visible;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    internal class Node:GodotObject {
        internal Creature Entity;
        internal CardModel CardModel;
        internal bool Awaiting;
    }
    internal class Table {
        internal Table Hand=>this;
        internal bool InCardPlay,IsInCardSelection;
        internal List<Node> ActiveHolders=[];
        internal bool IsAwaitingPlay(Node h)=>h.Awaiting;
    }
    internal class NCombatRoom:GodotObject {
        internal static NCombatRoom Instance=new();
        internal Table Ui=new();
        internal Node Target=new();
        internal Node GetCreatureNode(Creature foe)=>Target;
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    internal enum NetGameType {Singleplayer,Other}
    internal class Network {internal NetGameType Type;internal bool IsGameLoading;}
}
namespace MegaCrit.Sts2.Core.Runs {
    internal enum GameMode {Standard,Dread}
    internal class RunManager {
        internal static RunManager Instance=new();
        internal Network NetService=new();
        internal bool IsInProgress=true,IsChangingRooms,IsPotionUseLocked,IsCleaningUp,HasRunEnded;
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    internal enum CombatSide {Player,Enemy}
    internal enum PlayerTurnPhase {Play,End}
    internal class CombatManager {
        internal static CombatManager Instance=new();
        internal bool IsInProgress=true,IsEnemyTurnStarted,PlayerActionsDisabled,IsStarting,IsAboutToLose;
        internal CombatState State;
        internal CombatState DebugOnlyGetState()=>State;
    }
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
        internal MonsterModel Monster;
        internal bool IsEnemy,IsAlive=true,IsHittable=true;
        internal CombatState CombatState;
        internal List<Power> Powers=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Run {
        internal List<Player> Players=[];
        internal List<object> Modifiers=[];
        internal GameMode GameMode;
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
    internal class MonsterModel {internal Creature Creature;internal bool IsCanonical;}
    internal record Relic(string Key,bool IsMelted=false);
    internal record Amount(decimal BaseValue);
    internal class Vars:Dictionary<string,Amount>{
        internal Amount Damage=new(20),Guard=new(12);
        internal Amount Block=>Guard??throw new KeyNotFoundException("Block");
    }
    internal class PotionModel {internal Vars DynamicVars=new();internal Player Owner;internal bool Queued;}
    internal class CardModel {
        CardEnergyCost _energyCost=new();
        DynamicVarSet _dynamicVars=new();
        bool _starCostSet;
        int _baseStarCost;
        internal Player Owner;
        internal bool IsCanonical,HasBeenRemovedFromState;
        internal int BaseReplayCount,ExtraReplayThisTurn,CurrentUpgradeLevel,CanonicalStarCost=-1;
        internal TargetType TargetType;
        internal object Affliction,Enchantment,TemporaryStarCost;
        internal string Bonus="";
        internal void Stars(int n){_starCostSet=true;_baseStarCost=n;}
        internal DynamicVarSet Vars {get=>_dynamicVars;set=>_dynamicVars=value;}
        internal CardEnergyCost Cost {get=>_energyCost;set=>_energyCost=value;}
        internal DynamicVarSet DynamicVars=>throw new Exception("lazy card variables");
        internal CardEnergyCost EnergyCost=>throw new Exception("cost hook");
    }
}
namespace MegaCrit.Sts2.Core.ValueProps {internal enum ValueProp {Move,Unpowered}}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    internal class DynamicVar(decimal n){internal decimal BaseValue=n;}
    internal class DamageVar(decimal n):DynamicVar(n){internal ValueProp Props;}
    internal class HitCountVar(decimal n):DynamicVar(n);
    internal class DynamicVarSet:Dictionary<string,DynamicVar>{
        internal DamageVar Damage=>(DamageVar)this["Damage"];
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    internal enum TargetType {AnyEnemy,AllEnemies}
    internal class CardEnergyCost(int cost=1) {
        int _base=cost;
        internal int Canonical=cost;
        internal bool CostsX,HasLocalModifiers;
        internal void Change(int n)=>_base=n;
    }
}
namespace MegaCrit.Sts2.Core.Models.Cards {
    internal sealed class BodySlam:CardModel {}
    internal sealed class StrikeIronclad:CardModel {}
    internal sealed class StrikeDefect:CardModel {}
    internal sealed class StrikeSilent:CardModel {}
    internal sealed class StrikeFool:CardModel {}
    internal sealed class StrikeNecrobinder:CardModel {}
    internal sealed class StrikeRegent:CardModel {}
    internal sealed class TwinStrike:CardModel {}
    internal sealed class Bludgeon:CardModel {}
}
namespace MegaCrit.Sts2.Core.Models.Potions {
    internal sealed class BloodPotion:PotionModel {}
    internal sealed class BlockPotion:PotionModel {}
    internal sealed class FoulPotion:PotionModel {}
    internal sealed class FirePotion:PotionModel {}
    internal sealed class EntropicBrew:PotionModel {}
    internal sealed class ExplosiveAmpoule:PotionModel {}
}
namespace PrismHUD {
    internal static class PilotGuard {
        internal static readonly PilotWatch Watch=new();
        internal static ReadPoint Sample(Player p)=>new(NCombatRoom.Instance,p.RunState.CurrentRoom,p,p.TurnNumber,false);
    }
    internal static class PotionFocus {
        internal static int Slot(Player p,PotionModel b)=>b.Owner==p && !b.Queued &&
            p.PotionSlots.IndexOf(b)==p.PotionSlots.LastIndexOf(b)?p.PotionSlots.IndexOf(b):-1;
    }
    internal static class ActionCue {
        internal static int FindSlot<T>(IReadOnlyList<T> holders,object card,Func<T,object> model){
            int result=-1;
            for(int i=0;i<holders.Count;i++){
                if(!ReferenceEquals(model(holders[i]),card))continue;
                if(result>=0)return -1;
                result=i;
            }
            return result;
        }
    }
    internal static class ModFacts {
        internal static RelicFacts For(Player p)=>new(p);
        internal static string EnchantmentKey(CardModel c)=>c.Bonus;
    }
    internal class RelicFacts(Player p){
        internal bool Has(string id)=>p.Relics.Exists(r=>r.Key==id && !r.IsMelted);
        internal bool NoPotions=>Has("SOZU");
        internal bool NoHeal=>Has("MARK_OF_THE_BLOOM");
        internal bool HiddenIntent=>Has("RUNIC_DOME");
    }
}
