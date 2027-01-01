using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace Godot {
    public class GodotObject {public static bool IsInstanceValid(GodotObject node)=>node!=null;}
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    public class Node(Creature unit):GodotObject {
        public Creature Entity=unit;
        public bool Visible=true;
        public bool IsVisibleInTree()=>Visible;
        public bool IsQueuedForDeletion()=>false;
    }
    public class NCombatRoom {
        public Dictionary<Creature,Node> Nodes=[];
        public Node GetCreatureNode(Creature c)=>Nodes.GetValueOrDefault(c);
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    public enum NetGameType {Singleplayer,Coop}
    public class Service {public NetGameType Type;public bool IsGameLoading;}
}
namespace MegaCrit.Sts2.Core.Runs {
    public enum GameMode {Dread,Standard}
    public class RunManager {
        public static RunManager Instance=new();
        public bool IsInProgress=true,HasRunEnded,IsCleaningUp,IsChangingRooms,IsPotionUseLocked;
        public Service NetService=new();
    }
    public class RunState {
        public GameMode GameMode;
        public List<Player> Players=[];
        public object CurrentRoom;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {public class CombatRoom {public CombatState CombatState;}}
namespace MegaCrit.Sts2.Core.Combat {
    public enum PlayerTurnPhase {Play,Ending}
    public enum CombatSide {Player,Enemy}
    public class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsStarting,IsAboutToLose,IsEnemyTurnStarted;
        public CombatState State;
        public CombatState DebugOnlyGetState()=>State;
    }
    public class CombatState {
        public List<Player> Players=[];
        public List<Creature> Enemies=[];
        public CombatSide CurrentSide;
        public RunState RunState;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    public enum TargetType {AnyEnemy,AllEnemies,RandomEnemy,Self,TargetedNoCreature}
    public enum CardType {Attack,Skill}
    public class Pile {public List<CardModel> Cards=[];}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public class PlayerState {public int TurnNumber=1;public PlayerTurnPhase Phase;public Pile Hand=new();}
    public class Player {
        public Creature Creature=new();
        public RunState RunState;
        public PlayerState PlayerCombatState=new();
        public List<PotionModel> PotionSlots=[];
        public List<RelicModel> Relics=[];
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    public class Creature {
        public bool IsEnemy,IsPet,Hittable=true;
        public int CurrentHp=10,Block,Checks;
        public bool IsAlive=>CurrentHp>0;
        public Action Checking;
        public bool IsHittable {get{Checks++;Checking?.Invoke();return Hittable;}}
        public uint? CombatId;
        public string Name="foe";
        public MonsterModel Monster;
        public Player Player;
        public CombatState CombatState;
        public List<PowerModel> Powers=[];
    }
}
namespace MegaCrit.Sts2.Core.ValueProps {public enum ValueProp {Move,Unpowered}}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    public class DynamicVar(decimal n) {public decimal BaseValue=n;}
    public class DamageVar(decimal n,ValueProp props):DynamicVar(n) {public ValueProp Props=props;}
    public class HitCountVar(decimal n):DynamicVar(n);
    public class HpLossVar(decimal n):DynamicVar(n);
    public class DynamicVarSet:Dictionary<string,DynamicVar> {public DamageVar Damage=>(DamageVar)this["Damage"];}
}
namespace MegaCrit.Sts2.Core.Models {
    public class MonsterModel {public Creature Creature;public bool IsCanonical;}
    public class RelicModel {public bool IsMelted;}
    public class PenNib:RelicModel;
    public class ModelId {public string Entry;}
    public class PowerModel {
        public ModelId Id=new();
        public int Amount=1;
        public Creature Owner;
        public bool IsCanonical,IsVisible=true;
    }
    public class Effect {public CardModel Card;public int Damage;public bool IsCanonical;}
    public class ActionModel {
        public Player Owner;
        public bool IsCanonical,HasBeenRemovedFromState;
        public TargetType TargetType;
        public static int LazyReads;
        public DynamicVarSet DynamicVars {get{LazyReads++;throw new InvalidOperationException("lazy init");}}
    }
    public class PotionModel:ActionModel {
        DynamicVarSet _dynamicVars;
        public DynamicVarSet Vars {get=>_dynamicVars;set=>_dynamicVars=value;}
        public bool IsQueued;
    }
    public class CardModel:ActionModel {
        DynamicVarSet _dynamicVars;
        public DynamicVarSet Vars {get=>_dynamicVars;set=>_dynamicVars=value;}
        public CardType Type;
        public object Affliction;
        public Effect Enchantment;
        public int BaseReplayCount,ExtraReplayThisTurn;
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    public class StrengthPower:PowerModel;
    public class DexterityPower:PowerModel;
    public class WeakPower:PowerModel;
    public class FrailPower:PowerModel;
    public class ArtifactPower:PowerModel;
    public class VulnerablePower:PowerModel;
    public class ExplosivePower:PowerModel;
    public class SlipperyPower:PowerModel;
    public class HardToKillPower:PowerModel;
    public class IntangiblePower:PowerModel;
    public class BufferPower:PowerModel;
    public class ThornsPower:PowerModel;
    public class FlameBarrierPower:PowerModel;
    public class ReflectPower:PowerModel;
    public class FocusPower:PowerModel;
    public class TemporaryStrengthPower:PowerModel;
    public class TemporaryDexterityPower:PowerModel;
    public class TemporaryFocusPower:PowerModel;
    public class RitualPower:PowerModel;
    public class PoisonPower:PowerModel;
    public class NoBlockPower:PowerModel;
    public class SlothPower:PowerModel;
    public class InsatiableDominionPower:PowerModel;
    public class AeonglassDominionPower:PowerModel;
    public class LagavulinMatriarchDominionPower:PowerModel;
}
namespace MegaCrit.Sts2.Core.Models.Cards {
    public class StrikeDefect:CardModel;
    public class StrikeFool:CardModel;
    public class StrikeIronclad:CardModel;
    public class StrikeNecrobinder:CardModel;
    public class StrikeRegent:CardModel;
    public class StrikeSilent:CardModel;
    public class Hemokinesis:CardModel;
    public class TwinStrike:CardModel;
    public class Bludgeon:CardModel;
    public class Bash:CardModel;
    public class DaggerSpray:CardModel;
    public class SevenStars:CardModel;
    public class Exterminate:CardModel;
    public class AstralPulse:CardModel;
    public class Conflagration:CardModel;
    public class Hyperbeam:CardModel;
    public class Thunderclap:CardModel;
    public class SweepingBeam:CardModel;
    public class DramaticEntrance:CardModel;
    public class GrandFinale:CardModel;
    public class HowlFromBeyond:CardModel;
    public class Sow:CardModel;
    public class Shatter:CardModel;
    public class Breakthrough:CardModel;
    public class CaptureSpirit:CardModel;
}
namespace MegaCrit.Sts2.Core.Models.Potions {
    public class ExplosiveAmpoule:PotionModel;
    public class FoulPotion:PotionModel;
    public class FirePotion:PotionModel;
    public class PotionShapedRock:PotionModel;
}
namespace Sts2Headless {
    public enum DecisionKind {Combat,Other}
    public enum ActionKind {PlayCard,UsePotion,DiscardPotion,SelectCard}
    public record Choice(ActionKind Kind,object A,object B);
    public class Decision {public DecisionKind Kind;public List<Choice> Choices=[];}
    public static class RunSession {
        public static RunState State;
        public static Player Local;
        public static Player TrySoloPlayer(RunState run)=>run==State?Local:null;
    }
}
namespace PrismHUD {
    static class Bridge {public static string Clean(string s)=>s;}
    static class PilotGuard {
        public static NCombatRoom Screen;
        public static readonly PilotWatch Watch=new();
        public static ReadPoint Sample(Player p)=>new(Screen,p.RunState.CurrentRoom,p,p.PlayerCombatState.TurnNumber,false);
    }
    static class PotionFocus {
        public static int Slot(Player p,PotionModel b)=>b.Owner==p&&!b.IsQueued&&!b.HasBeenRemovedFromState &&
            p.PotionSlots.IndexOf(b)==p.PotionSlots.LastIndexOf(b)?p.PotionSlots.IndexOf(b):-1;
    }
    static class ModFacts {
        public static (bool Complete,bool Unknown,int Count,int Damage) Enchantments(CardModel card)=>
            (true,false,card.Enchantment==null?0:1,card.Enchantment?.Damage??0);
    }
}
