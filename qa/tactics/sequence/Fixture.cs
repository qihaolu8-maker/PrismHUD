#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace Godot {
    record struct Vector2(float X,float Y);
    record struct Pose(float X,float Y,float Cos,float Sin){
        public static Vector2 operator *(Pose t,Vector2 p)=>new(t.X+t.Cos*p.X-t.Sin*p.Y,t.Y+t.Sin*p.X+t.Cos*p.Y);
    }
    static class GodotObject {public static bool IsInstanceValid(object obj)=>obj!=null;}
    class Control{
        public bool Hidden,Deleted,Fail,Focused=true;
        public Control GetWindow()=>this;
        public bool HasFocus()=>Focused;
        public bool IsQueuedForDeletion()=>Deleted;
        public Vector2 Size=new(100,150);
        public Pose Matrix;
        public Pose GetGlobalTransformWithCanvas()=>Fail?throw new ObjectDisposedException("body"):Matrix;
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    enum PlayerTurnPhase {Play,Waiting}
    class Battle {
        public List<Player> Players=new();
        public List<Creature> Enemies=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    class Creature {
        public bool IsEnemy=true,IsHittable=true,IsAlive=true;
        public int CurrentHp=60,MaxHp=80,Block;
        public uint? CombatId=1;
        public string Name="同名";
        public Battle CombatState;
        public List<Stat> Powers=new();
        public object Monster=new Stat("monster");
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        public Player PlayerCombatState=>this;
        public Player RunState=>this;
        public List<Player> Players=>Creature.CombatState.Players;
        public Player Hand=>this;
        public PlayerTurnPhase Phase;
        public Creature Creature=new(){IsEnemy=false,CombatState=new()};
        public int TurnNumber=2,Energy=3,Stars,Limit=3;
        public bool HiddenIntent,NoHeal;
        public bool Has(string key)=>false;
        public List<CardModel> Cards=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    enum CardType {Attack,Skill,Power}
    enum TargetType {Self,AnyEnemy}
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    internal sealed record SlipperyPower(int Layers):Stat("SLIPPERY_POWER",Layers);
    internal sealed record ExplosivePower(int Damage):Stat("EXPLOSIVE_POWER",Damage);
    internal sealed record HardToKillPower(int Damage):Stat("HARD_TO_KILL_POWER",Damage);
}
namespace MegaCrit.Sts2.Core.Models {
    record Stat(string Entry,int Amount=0){
        public Creature Owner;
        public bool IsVisible=true;
        public Stat Id=>this;
        public decimal BaseValue=>Amount;
        public string GetFormattedText()=>Entry;
    }
    class Vars:Dictionary<string,Stat>{public Stat Block=>this["Block"];}
    class CardModel {
        public Player Owner=RunSession.State;
        public bool IsBasicStrikeOrDefend=true,CostsX,HasStarCostX,GainsBlock;
        public Stat Id=new("STRIKE");
        public string Title=>"同名";
        public TargetType TargetType=TargetType.AnyEnemy;
        public CardType Type;
        public CardModel EnergyCost=>this;
        public int BaseReplayCount,ExtraReplayThisTurn,Canonical=1;
        public int GetAmountToSpend()=>Canonical;
        public int GetStarCostWithModifiers()=>0;
        public object Affliction;
        public Vars DynamicVars=new(){{"Damage",new Stat("Damage",6)}};
    }
    class PotionModel {
        public Stat Id=new("BLOCK_POTION");
        public Stat Title=>Id;
        public Vars DynamicVars=new(){{"Block",new Stat("Block",20)}};
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    class NCreature:Control {public Creature Entity;}
    class NTargetManager {public static NTargetManager Instance=new();public bool IsInSelection;}
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    class NModalContainer {public static NModalContainer Instance=new();public object OpenModal;}
}
namespace MegaCrit.Sts2.Core.Nodes.Cards.Holders {
    class NHandCardHolder:Control {
        public NHandCardHolder CardNode=>this;
        public Control Body=new();
        public CardModel CardModel;
        public bool Awaiting;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NCombatRoom:Control{
        public static NCombatRoom Instance;
        public NCombatRoom Hand=>this;
        public NCombatRoom Ui=>this;
        public NCombatRoom PeekButton=>this;
        public bool IsPeeking,InCardPlay,IsInCardSelection;
        public int Searches;
        public NCreature Enemy=new();
        public List<NHandCardHolder> Holders=new();
        public List<NHandCardHolder> ActiveHolders{get{Searches++;return Holders;}}
        public bool IsAwaitingPlay(NHandCardHolder holder)=>holder.Awaiting;
        public NCreature GetCreatureNode(Creature target){Searches++;return Enemy;}
    }
}
namespace Sts2Headless {
    enum ActionKind {PlayCard,UsePotion,EndTurn}
    enum DecisionKind {Combat,Other}
    record Choice(ActionKind Kind,object A=null,object B=null,string Key="",float F0=0,float F1=0,float F2=0);
    record Decision(DecisionKind Kind,List<Choice> Choices);
    static class RunSession {public static Player State;}
}
namespace PrismHUD {
    static class PilotGuard {
        public static bool Moving,InSettings;
        public static PilotWatch Watch=new();
        public static ReadPoint Sample(Player p)=>new(NCombatRoom.Instance,NCombatRoom.Instance,p,p.TurnNumber,Moving);
    }
    static class ActionCue{
        public static int FindSlot(List<NHandCardHolder> items,CardModel card,Func<NHandCardHolder,CardModel> read)=>
            items.FindIndex(i=>ReferenceEquals(read(i),card));
    }
    static class ModFacts {
        internal static int Searches;
        public static Player For(Player p){Searches++;return p;}
        public static int CardPlaysLeft(Player p)=>p.Limit;
        public static (bool Complete,bool Unknown,int Block,int Damage) Enchantments(CardModel c)=>(true,false,0,0);
    }
    static class PotionFocus {
        public static bool CanAct(Player p,Choice c,out int slot)=>throw new InvalidOperationException("potion branch");
    }
    class Position {
        public Player Run=RunSession.State;
        public DecisionKind Kind;
        public byte[] Frame={1,2,3};
        public List<Choice> Targets;
    }
    internal readonly record struct FollowPins(Vector2? Second,Vector2? Third);
    internal sealed partial class Bridge {
        public bool Solo=true,InCombat=true,Thinking,AwaitingScreen,PulseRefreshing;
        public Policy Policy=new();
        public Control Layer=new();
        public Threat Forecast=new(60,80,0,3,0,1,0,0,true){Turn=2};
        public Bridge controller=>this;
        public object pending,preparing;
        public Position lastKey;
        public double[] lastScores={.09,.01,.8,.09,.01};
        public int lastBestIndex=2,Errors;
        public Choice Advice,Override;
        public Bridge Stats=>this;
        public void Issue(string message,Exception e)=>Errors++;
        static object Value(object obj,string name)=>obj.GetType().GetField(name).GetValue(obj);
        static bool Live(Control node)=>node!=null&&!node.Hidden;
        static string Clean(string label)=>label;
        static PulseMove PulseChoice(Choice c)=>new((int)c.Kind,c.A,c.B,c.Key,c.F0,c.F1,c.F2);
        Choice TacticalVisual(Choice original)=>Override??original;
        Choice CurrentAdvice()=>Advice;
    }
}
