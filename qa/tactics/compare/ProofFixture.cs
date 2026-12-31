#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

// Only for the read-only evidence adapter. No gameplay methods are available.
namespace Godot {
    static class GodotObject {public static bool IsInstanceValid(Node o)=>o!=null;}
    class Node {
        public bool Queued,Visible=true;
        public bool IsQueuedForDeletion()=>Queued;
        public bool IsVisibleInTree()=>Visible;
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    enum CombatSide { Player,Enemy }
    enum PlayerTurnPhase { Play,End }
    class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsOverOrEnding,IsEnemyTurnStarted,PlayerActionsDisabled;
    }
    class Battle {public List<Creature> Enemies=new();public CombatSide CurrentSide;}
}
namespace MegaCrit.Sts2.Core.Entities.Cards {enum TargetType {AnyEnemy,Self}}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    class Creature {
        public Battle CombatState;
        public int CurrentHp,MaxHp,Block;
        public uint? CombatId;
        public bool IsEnemy=true,IsAlive=true,IsHittable=true;
        public List<object> Powers=new();
        public Creature Monster=>this;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        public PlayerTurnPhase Phase;
        public int TurnNumber=4,Stars,Energy=2;
        public Creature Creature=new(){CurrentHp=40,MaxHp=70,IsEnemy=false};
        public Player Hand=>this;
        public List<CardModel> Cards=new();
        public List<Relic> Relics=new();
        public Player PlayerCombatState=>this;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    class Relic {public bool IsMelted;}
    class CardModel {
        public Player Owner;
        public TargetType TargetType;
        public object Affliction,Enchantment;
        public int BaseReplayCount,ExtraReplayThisTurn,Canonical=1;
        public bool HasLocalModifiers,Unknown;
        public decimal BaseValue=6;
        public CardModel EnergyCost=>this;
        public CardModel DynamicVars=>this;
        public CardModel Damage=>this;
    }
}
namespace MegaCrit.Sts2.Core.Models.Cards {
    sealed class StrikeDefect:CardModel{} sealed class StrikeFool:CardModel{}
    sealed class StrikeIronclad:CardModel{} sealed class StrikeNecrobinder:CardModel{}
    sealed class StrikeRegent:CardModel{} sealed class StrikeSilent:CardModel{}
}
namespace MegaCrit.Sts2.Core.Models.Relics {
    sealed class BurningBlood:Relic{} sealed class BlackBlood:Relic{}
    sealed class RingOfTheSnake:Relic{} sealed class CrackedCore:Relic{} sealed class Circlet:Relic{}
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {enum NetGameType {Singleplayer,Network}}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NCombatRoom:Godot.Node {
        public static NCombatRoom Instance=new();
        public NCombatRoom Ui=>this;
        public NCombatRoom Hand=>this;
        public bool InCardPlay,IsInCardSelection,QueuedCard;
        public List<Holder> ActiveHolders=new();
        public bool IsAwaitingPlay(Holder holder)=>QueuedCard;
        public Enemy Body=new();
        public Enemy GetCreatureNode(Creature foe)=>Body;
    }
    class Holder(CardModel c):Godot.Node {public CardModel CardModel=c;}
    class Enemy:Godot.Node {public Creature Entity;}
}
namespace MegaCrit.Sts2.Core.Rooms {
    enum RoomType {Monster,Elite}
    class CombatRoom {public Battle CombatState=new();public RoomType RoomType;}
}
namespace MegaCrit.Sts2.Core.Runs {
    enum GameMode {Standard,Dread}
    class Run {public List<Player> Players=new();public GameMode GameMode;public List<object> Modifiers=new();public object CurrentRoom;}
    class RunManager {public static RunManager Instance=new();public RunManager NetService=>this;public NetGameType Type;}
}
namespace Sts2Headless {
    static class RunSession {public static Run State;}
    enum DecisionKind {Combat,Other}
    enum ActionKind {PlayCard,EndTurn}
    record Choice(ActionKind Kind,CardModel A,Creature B);
    class Decision {public DecisionKind Kind;public List<Choice> Choices=new();}
}
namespace PrismHUD {
    static class PilotGuard {
        public static Decision Current;
        public static (NCombatRoom Screen,int Turn) Sample(Player p)=>(NCombatRoom.Instance,p.TurnNumber);
        public static Gate Watch=new();
        public class Gate {public Decision Peek(object state)=>Current;}
    }
    static class ModFacts {
        public static (bool Complete,bool Unknown,int Count) Enchantments(CardModel card)=>(true,card.Unknown,0);
        public static int CardPlaysLeft(Player player)=>3;
    }
    static class ActionCue {
        public static int FindSlot(List<Holder> holders,CardModel card,Func<Holder,CardModel> read){
            int slot=-1;
            for(int i=0;i<holders.Count;i++)if(ReferenceEquals(card,read(holders[i]))){
                if(slot>=0)return -1;
                slot=i;
            }
            return slot;
        }
    }
}
