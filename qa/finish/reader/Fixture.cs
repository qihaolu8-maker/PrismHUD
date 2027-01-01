#pragma warning disable CS0649,CS0414
using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Headless;

// Frozen adapter contracts. FINISH_SDK uses the real SDK and adapter metadata
// instead of these game doubles, without loading or instantiating the client.
#if !FINISH_SDK
namespace Godot {
    static class GodotObject { public static bool IsInstanceValid(object obj)=>obj!=null; }
}
namespace MegaCrit.Sts2.Core.ValueProps { enum ValueProp { Move,Unpowered } }
namespace MegaCrit.Sts2.Core.Entities.Cards {
    enum TargetType { Self,AnyEnemy,AllEnemies }
    sealed class CardEnergyCost(int fee) {
        public int Canonical=fee;
        private int _base=fee;
        public bool CostsX,HasLocalModifiers;
        internal void Reprice(int v)=>_base=v;
    }
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    class DynamicVar(decimal value){public decimal BaseValue=value;}
    class DamageVar(decimal value):DynamicVar(value){public ValueProp Props;}
    class BlockVar(decimal value):DynamicVar(value){public ValueProp Props;}
    sealed class HitCountVar(decimal value):DynamicVar(value);
    sealed class HpLossVar(decimal value):DynamicVar(value);
    sealed class PowerVar<T>(decimal value):DynamicVar(value);
    sealed class DynamicVarSet:Dictionary<string,DynamicVar> {
        internal DamageVar Damage=>(DamageVar)this["Damage"];
        internal BlockVar Block=>(BlockVar)this["Block"];
    }
}
namespace MegaCrit.Sts2.Core.Models {
    class RunModel {}
    sealed class MultiplayerScalingModel:RunModel;
    class MonsterModel {public bool IsCanonical;public Creature Creature;}
    class EncounterModel {}
    class PowerModel {
        internal Creature Owner;public bool IsVisible=true,IsCanonical;
        public int Amount,DisplayAmount;
        private DynamicVarSet _dynamicVars;
        internal void Ready(DynamicVarSet set)=>_dynamicVars=set;
    }
    class RelicModel {public bool IsMelted,IsCanonical;public Player Owner;}
    class CardModel {
        private CardEnergyCost _energyCost;
        private bool _starCostSet;
        private int _baseStarCost=-1;
        private DynamicVarSet _dynamicVars;
        public int CanonicalStarCost=-1,CurrentUpgradeLevel,BaseReplayCount,ExtraReplayThisTurn;
        public int? TemporaryStarCost;
        public bool IsCanonical,HasBeenRemovedFromState,HasTurnEndInHandEffect;
        public TargetType TargetType=TargetType.AnyEnemy;
        public object Affliction,Enchantment;
        internal string Extra="",Title="同名牌";
        public Player Owner;
        internal void Ready(int fee,DynamicVarSet vars){_energyCost=new(fee);_dynamicVars=vars;}
        internal CardEnergyCost Price=>_energyCost;
        internal DynamicVarSet Data=>_dynamicVars;
        internal void Stars(int n){_starCostSet=true;_baseStarCost=n;}
        // Do not allow preview hooks to run while observing a live ticket.
        public CardEnergyCost EnergyCost=>throw new Exception("re-read the cost");
        public DynamicVarSet DynamicVars=>throw new Exception("re-initialized card variables");
    }
}
namespace MegaCrit.Sts2.Core.Models.Cards {
    sealed class Wither:CardModel;
    sealed class Beckon:CardModel;
    sealed class StrikeIronclad:CardModel; sealed class StrikeSilent:CardModel; sealed class StrikeFool:CardModel;
    sealed class StrikeNecrobinder:CardModel; sealed class StrikeRegent:CardModel; sealed class StrikeDefect:CardModel;
    sealed class DefendIronclad:CardModel; sealed class DefendSilent:CardModel; sealed class DefendFool:CardModel;
    sealed class DefendNecrobinder:CardModel; sealed class DefendRegent:CardModel; sealed class DefendDefect:CardModel;
    sealed class Bludgeon:CardModel; sealed class Bash:CardModel; sealed class Deflect:CardModel;
    sealed class Leap:CardModel; sealed class TwinStrike:CardModel; sealed class DaggerSpray:CardModel;
    sealed class Thunderclap:CardModel; sealed class Inflame:CardModel;
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    sealed class InsatiableDominionPower:PowerModel;
    sealed class SlothPower:PowerModel;
    sealed class AeonglassDominionPower:PowerModel;
    sealed class AmnesiaPower:PowerModel;
    sealed class StrengthPower:PowerModel; sealed class DexterityPower:PowerModel;
    sealed class VulnerablePower:PowerModel; sealed class ArtifactPower:PowerModel;
    sealed class WeakPower:PowerModel; sealed class FrailPower:PowerModel; sealed class NoBlockPower:PowerModel;
    sealed class ExplosivePower:PowerModel; sealed class SlipperyPower:PowerModel; sealed class HardToKillPower:PowerModel;
    sealed class AdaptablePower:PowerModel; sealed class ThornsPower:PowerModel;
}
namespace MegaCrit.Sts2.Core.Models.Dread {
    class DominionModel {public bool IsCanonical;public RunState RunState;}
    sealed class DreadRunModel:RunModel;
}
namespace MegaCrit.Sts2.Core.Models.Dread.Dominions {
    sealed class AeonglassDominion:DominionModel; sealed class CeremonialBeastDominion:DominionModel;
    sealed class InsatiableDominion:DominionModel; sealed class KaiserCrabDominion:DominionModel;
    sealed class KinDominion:DominionModel; sealed class KnowledgeDemonDominion:DominionModel;
    sealed class LagavulinMatriarchDominion:DominionModel; sealed class QueenDominion:DominionModel;
    sealed class SoulFyshDominion:DominionModel; sealed class TestSubjectDominion:DominionModel;
    sealed class VantomDominion:DominionModel; sealed class WaterfallGiantDominion:DominionModel;
}
namespace MegaCrit.Sts2.Core.Models.Relics {
    sealed class BurningBlood:RelicModel; sealed class BlackBlood:RelicModel; sealed class BloodVial:RelicModel;
    sealed class RingOfTheSnake:RelicModel; sealed class BagOfPreparation:RelicModel; sealed class BagOfMarbles:RelicModel;
    sealed class Anchor:RelicModel; sealed class HornCleat:RelicModel; sealed class Lantern:RelicModel;
    sealed class Vajra:RelicModel; sealed class OddlySmoothStone:RelicModel; sealed class Strawberry:RelicModel;
    sealed class Pear:RelicModel; sealed class Mango:RelicModel; sealed class PotionBelt:RelicModel; sealed class OldCoin:RelicModel;
    sealed class MembershipCard:RelicModel; sealed class MawBank:RelicModel; sealed class VelvetChoker:RelicModel;
    sealed class MoltenEgg:RelicModel; sealed class ToxicEgg:RelicModel; sealed class FrozenEgg:RelicModel;
    sealed class PenNib:RelicModel;
}
namespace MegaCrit.Sts2.Core.Models.Monsters {
    sealed class TurretOperator:MonsterModel; sealed class Toadpole:MonsterModel; sealed class TestSubject:MonsterModel;
    sealed class FuzzyWurmCrawler:MonsterModel; sealed class ShrinkerBeetle:MonsterModel; sealed class HunterKiller:MonsterModel;
    sealed class SludgeSpinner:MonsterModel; sealed class Tunneler:MonsterModel; sealed class Nibbit:MonsterModel;
    sealed class Myte:MonsterModel; sealed class DevotedSculptor:MonsterModel; sealed class Exoskeleton:MonsterModel;
}
namespace MegaCrit.Sts2.Core.Models.Encounters {
    sealed class TurretOperatorWeak:EncounterModel; sealed class ToadpolesWeak:EncounterModel;
    sealed class FuzzyWurmCrawlerWeak:EncounterModel; sealed class ShrinkerBeetleWeak:EncounterModel;
    sealed class HunterKillerNormal:EncounterModel; sealed class SludgeSpinnerWeak:EncounterModel;
    sealed class TunnelerNormal:EncounterModel; sealed class TunnelerWeak:EncounterModel;
    sealed class NibbitsWeak:EncounterModel; sealed class NibbitsNormal:EncounterModel;
    sealed class MytesNormal:EncounterModel; sealed class DevotedSculptorWeak:EncounterModel;
    sealed class ExoskeletonsNormal:EncounterModel; sealed class ExoskeletonsWeak:EncounterModel;
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    sealed class Player {
        public Creature Creature;
        public RunState RunState;
        public PlayerCombatState PlayerCombatState=new();
        public List<RelicModel> Relics=new();
    }
    sealed class PlayerCombatState {
        public PlayerTurnPhase Phase=PlayerTurnPhase.Play;
        public int Energy=5,TurnNumber=1,Stars;
        public Pile Hand=new();
    }
    sealed class Pile {public List<CardModel> Cards=new();}
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    sealed class Creature {
        public string Name="test";
        public Player Player;
        public int CurrentHp,MaxHp,Block;
        public bool IsEnemy,IsAlive=true,IsHittable=true;
        public uint? CombatId;
        public CombatState CombatState;
        public MonsterModel Monster;
        public List<PowerModel> Powers=new();
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    enum PlayerTurnPhase { Play,End }
    enum CombatSide { Player,Enemy }
    sealed class CombatState {
        public DominionModel Dominion;
        public List<Creature> Enemies=new(),Allies=new();
        public List<Player> Players=new();
        public CombatSide CurrentSide=CombatSide.Player;
        public RunState RunState;
    }
    sealed class CombatManager {
        public static CombatManager Instance;
        public bool IsInProgress=true,IsStarting,IsOverOrEnding,IsEnemyTurnStarted,PlayerActionsDisabled,IsAboutToLose;
        public CombatState State;
        public CombatState DebugOnlyGetState()=>State;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    enum RoomType { Monster,Elite,Boss }
    sealed class CombatRoom {public CombatState CombatState;public RoomType RoomType;public EncounterModel Encounter;}
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    enum NetGameType { Singleplayer,Remote }
    sealed class Net {public NetGameType Type;public bool IsGameLoading;}
}
namespace MegaCrit.Sts2.Core.Runs {
    enum GameMode { Standard,Dread }
    sealed class RunState {
        public int CurrentActIndex=1;
        public DominionModel Dominion;
        public List<RunModel> RunModels=[];
        public List<Player> Players=new();public object CurrentRoom;
        public GameMode GameMode;public List<object> Modifiers=new();
    }
    sealed class Queue {public bool IsEmpty=true;public uint NextActionId;}
    sealed class RunManager {
        public static RunManager Instance;
        public bool IsInProgress=true,IsChangingRooms,IsCleaningUp,HasRunEnded;
        public Net NetService=new();
        public Queue ActionQueueSet=new();
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class Control {
        public bool Visible=true,Deleted;
        public bool IsVisibleInTree()=>Visible;
        public bool IsQueuedForDeletion()=>Deleted;
    }
    sealed class NCombatRoom:Control {
        public static NCombatRoom Instance;public UI Ui=new();
    }
    sealed class UI {public Hand Hand=new();}
    sealed class Holder:Control {public CardModel CardModel;public bool Waiting;}
    sealed class Hand {
        public List<Holder> ActiveHolders=new();
        public bool InCardPlay,IsInCardSelection;
        public bool IsAwaitingPlay(Holder h)=>h.Waiting;
    }
}
namespace Sts2Headless {
    enum DecisionKind { Combat,Map }
    enum ActionKind { EndTurn,PlayCard,UsePotion,DiscardPotion,Unsupported }
    sealed record Choice(ActionKind Kind,object A=null,object B=null);
    sealed class Decision {public List<Choice> Choices=new();public DecisionKind Kind;}
    static class RunSession {
        public static RunState State;
        public static Player TrySoloPlayer(RunState run)=>run.Players.SingleOrDefault();
    }
}
#endif

namespace PrismHUD {
    internal sealed record FinishEnemy(int Id,string Name,int HP,int Block,int Incoming,bool Vulnerable=false,
        int Slippery=0,int Cap=0,int Explosive=0,bool Revives=false,int Artifact=0,bool Verified=true);
    internal sealed record FinishCard(int ChoiceIndex,int Slot,string Name,int Cost,int Stars,int Target,int Damage,
        int Hits=1,int Block=0,int Strength=0,bool ApplyVulnerable=false,bool All=false,bool Verified=true);
    internal sealed record FinishInput(Threat Hit,int Stars,int CardLimit,int Strength,FinishEnemy[] Enemies,
        FinishCard[] Cards,bool Complete=true,bool Weak=false,string Dominion="");
    internal readonly record struct Threat(int HP,int MaxHP,int Block,int Energy,int Incoming,int EnemyCount,
        int Attacks,int Turn,bool Complete=true,bool RespawnFading=false,bool UpdatingIntent=false,int PracticeTurns=0,
        int? DreadLimit=null,bool InDread=false,bool UnclearDread=false,int EndDamage=0,int EndLoss=0,
        int MaxBlast=0,bool Slippery=false){
        public bool HasEndCost=>EndDamage>0 || EndLoss>0;
    }
    internal readonly record struct EnemyThreat(string Name,uint? Id,int Seen,bool Unknown=false);
    internal sealed record ThreatOrder(int Turn,int Incoming,EnemyThreat[] Rows){
        public int Unknown=>Rows.Count(r=>r.Unknown);
    }
    static class CombatReadout {
        public static ThreatOrder Sample;
        public static Threat Hit;
        public static Action During;
        public static Threat ReadWithOrder(Player p,out ThreatOrder order){During?.Invoke();order=Sample;return Hit;}
    }
    internal readonly record struct At(object Screen,object Owner){
        public bool Same(At other)=>this==other;
    }
    static class PilotGuard {
        public static bool Moving;
        public static At Sample(Player p)=>new(NCombatRoom.Instance,p);
        public static class Watch {
            public static object Ticket;
            public static object Peek(At at)=>Ticket;
        }
    }
    static class ActionCue {
        internal static int FindSlot<T>(IReadOnlyList<T> holders,object card,Func<T,object> model){
            int result=-1;
            for(int i=0;i<holders.Count;i++){
                if(!ReferenceEquals(model(holders[i]),card))continue;
                if(result!=-1)return -1;
                result=i;
            }
            return result;
        }
    }
    static class ModFacts {
        public static int Limit=int.MaxValue;
        public static bool Hidden;
        public static int CardPlaysLeft(Player p)=>Limit;
        public static bool Has(Player p,string name)=>Hidden;
#if FINISH_SDK
        public static string EnchantmentKey(CardModel card)=>"";
#else
        public static string EnchantmentKey(CardModel card)=>card.Extra;
#endif
    }
    internal sealed partial class Bridge {
        public bool Solo=true,CanDeepen=true;
        public static string Clean(string s)=>s;
        internal Bridge ReadAdaptive(Player p)=>p.RunState.GameMode==GameMode.Dread?new(){CanDeepen=false}:this;
        internal int DreadChecks;
        bool CanCheckFinishDread(Player p){DreadChecks++;return CanDeepen;}
    }
}
