#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    internal enum NetGameType{Singleplayer,Fake,Client}
    internal class Network {public NetGameType Type;public bool IsGameLoading;}
}
namespace MegaCrit.Sts2.Core.Runs {
    internal enum GameMode {Standard,Dread}
    internal class RunManager {
        public static RunManager Instance;
        public Network NetService=new();
        public bool IsInProgress=true,HasRunEnded,IsCleaningUp,IsChangingRooms;
    }
    internal class RunState {
        public GameMode GameMode=GameMode.Dread;
        public List<Player> Players=[];
        public int CurrentActIndex=1;
        public object CurrentRoom;
        public DominionModel Dominion;
        public object Act=>throw new Exception("future rooms are not inputs");
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    internal class CombatManager {
        public static CombatManager Instance;
        public bool IsInProgress=true,IsStarting,IsAboutToLose;
        public CombatState State;
        public CombatState DebugOnlyGetState()=>State;
        public bool IsOverOrEnding=>throw new Exception("combat ending can invoke hooks");
    }
    internal class CombatState {
        public List<Player> Players=[];
        public List<Creature> Enemies=[];
        public RunState RunState;
        public DominionModel Dominion;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    internal enum RoomType{Monster,Boss}
    internal class CombatRoom {public RoomType RoomType;public CombatState CombatState;}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Player {
        public RunState RunState;
        public Creature Creature=new();
        public HandState PlayerCombatState=new();
    }
    internal class HandState{
        public int TurnNumber=1;
        public HandState Hand=>this;
        public List<CardModel> Cards=[];
        public object DrawPile=>throw new Exception("hidden pile");
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    internal class Creature {
        public bool IsAlive=true,IsEnemy=true;
        public int CurrentHp=8,Block=3;
        public T GetPower<T>() where T:PowerModel=>Powers.Find(x=>x is T) as T;
        public CombatState CombatState;
        public uint? CombatId;
        public Player Player;
        public List<PowerModel> Powers=[];
        public MonsterModel Monster=new();
        public Action WhileReading;
        public string Name{get{WhileReading?.Invoke();return "守卫";}}
    }
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    internal class DynamicVar {public decimal BaseValue;}
    internal class DamageVar:DynamicVar {}
    internal class HpLossVar:DynamicVar {}
    internal class DynamicVarSet:Dictionary<string,DynamicVar> {}
}
namespace MegaCrit.Sts2.Core.Models {
    internal class MonsterModel {}
    internal abstract class Model {
        public bool IsCanonical;
        public static int LazyReads;
        public DynamicVarSet DynamicVars{get{LazyReads++;throw new Exception("must not create dynamic state");}}
    }
    internal class CardModel:Model {
        public Player Owner;
        DynamicVarSet _dynamicVars;
        internal void Set(DynamicVarSet values)=>_dynamicVars=values;
        internal DynamicVarSet Vars=>_dynamicVars;
    }
    internal class PowerModel:Model {
        public Creature Owner;
        public int Amount,DisplayAmount;
        DynamicVarSet _dynamicVars;
        internal void Set(DynamicVarSet values)=>_dynamicVars=values;
        internal DynamicVarSet Vars=>_dynamicVars;
    }
}
namespace MegaCrit.Sts2.Core.Models.Cards {
    internal sealed class Wither:CardModel {}
    internal sealed class Beckon:CardModel {}
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    internal sealed class SlothPower:PowerModel {}
    internal sealed class InsatiableDominionPower:PowerModel {}
    internal sealed class ExplosivePower:PowerModel {}
    internal sealed class SlipperyPower:PowerModel {}
}
namespace MegaCrit.Sts2.Core.Models.Dread {
    internal class DominionModel:Model {public RunState RunState;}
}
namespace MegaCrit.Sts2.Core.Models.Dread.Dominions {
    internal class AeonglassDominion:DominionModel {}
    internal class CeremonialBeastDominion:DominionModel {}
    internal class InsatiableDominion:DominionModel {}
    internal class KaiserCrabDominion:DominionModel {}
    internal class KinDominion:DominionModel {}
    internal class KnowledgeDemonDominion:DominionModel {}
    internal class LagavulinMatriarchDominion:DominionModel {}
    internal class QueenDominion:DominionModel {}
    internal class SoulFyshDominion:DominionModel {}
    internal class TestSubjectDominion:DominionModel {}
    internal class VantomDominion:DominionModel {}
    internal class WaterfallGiantDominion:DominionModel {}
}
namespace OtherMod {
    internal class Wither:CardModel {}
    internal class Beckon:CardModel {}
    internal class ExplosivePower:PowerModel {}
    internal class SlothPower:PowerModel {}
    internal class InsatiableDominionPower:PowerModel {}
    internal class InsatiableDominion:MegaCrit.Sts2.Core.Models.Dread.Dominions.InsatiableDominion {}
}
namespace Sts2Headless {
    internal enum ActionKind {PlayCard,UsePotion}
    internal enum DecisionKind {Combat,Shop}
    internal record Choice(ActionKind Kind,object B);
    internal record Decision(DecisionKind Kind,List<Choice> Choices);
    internal static class RunSession {
        internal static RunState State;
        internal static Player Local;
        internal static Player TrySoloPlayer(RunState run)=>run?.Players.Count==1?Local:null;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {internal class NCombatRoom {}}
namespace PrismHUD {
    internal static class PilotGuard {
        internal static bool Moving;
        internal record Sampled(object Screen);
        internal static Sampled Sample(Player p)=>new(new MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom());
    }
    internal sealed partial class Bridge {
        internal static string Clean(string name)=>name;
        internal bool Solo=true;
        internal Threat Sample=new Threat(8,60,3,2,0,1,0,0,true){Turn=1};
        internal Threat CurrentThreat(Player p)=>WithDread(p,Sample);
        internal HandStep? Aim {get=>BlastReader.Step;set=>BlastReader.Step=value;}
        internal string BlastCaution(Player p,Sts2Headless.Decision menu,int index)=>BlastCaution(p,menu,index,out _);
    }
    // The SDK capture is independently covered by qa/blast/reader.
    internal static class BlastReader {
        internal static HandStep? Step;
        internal static BlastInput Read(Player p,Sts2Headless.Choice pick){
            if(pick.B is not Creature foe || foe.CombatState!=p.Creature.CombatState ||
               foe.GetPower<MegaCrit.Sts2.Core.Models.Powers.ExplosivePower>() is not { } blast)return null;
            return new(p.Creature.CurrentHp,p.Creature.Block,0,0,false,false,Step==null,Step?.Damage??0,1,
                [new(foe.CombatId.Value,foe.Name,Step?.Endurance??5,0,Step?.Slippery??0,blast.Amount)]);
        }
    }
}
