#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace Godot {static class Time {public static ulong GetTicksMsec()=>42;}}
namespace SpireHost.Obs.Encoding {
    class FrameWriter {
        public int Count(int index)=>0;
        public int Get(int index,int row,int col)=>throw new Exception("unexpected encoding");
        public void Set(int index,int row,int col,int value)=>throw new Exception("unexpected edit");
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    enum CardType {Attack,Skill,Curse,Status}
    class Energy {
        public bool CostsX;
        public int Canonical=-1;
        public int GetAmountToSpend()=>0;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    partial class Player {
        public Player Creature=>this;
        public int CurrentHp=1,Block=3;
        public Player PlayerCombatState=>this;
        public Player Hand=>this;
        public List<CardModel> Cards=[];
        public List<RelicModel> Relics=[];
    }
}
namespace MegaCrit.Sts2.Core.Models {
    class RelicModel {public bool IsMelted;}
    class CardModel(Player player,CardType type) {
        public Player Owner=player;
        public CardType Type=type;
        public Energy EnergyCost=new();
        public bool IsCanonical;
    }
}
namespace OtherMod {class BlueCandle:RelicModel {}}
namespace BetterExperience {class BlueCandle:RelicModel {} class MedicalKit:RelicModel {}}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public bool IsSingleplayerOrFakeMultiplayer=true;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {class NCombatRoom {}}
namespace Sts2Headless {
    enum ActionKind {PlayCard,SelectCard,DiscardPotion,UsePotion,EndTurn,Leave,RestOption,Buy,TakeReward}
    enum DecisionKind {Combat,CardSelect,Rewards,Shop}
    record Choice(ActionKind Kind,object A,string Label,object B=null);
    record Decision(List<Choice> Choices,DecisionKind Kind=DecisionKind.Combat){
        internal List<(object,Zone,int)> Shown=[];
    }
    static class RunSession {
        internal static readonly Player State=new();
        internal static Player TryAdvicePlayer(Player p)=>p;
    }
}
namespace PrismHUD {
    internal static class PilotGuard {
        public static readonly PilotWatch Watch=new();
        public static readonly Consent Confirmation=new();
        public static object Scene=new NCombatRoom();
        public static int Turn=3;
        public static ReadPoint Sample(Player p)=>new(Scene,p,p,Turn,false);
    }
    internal record Row(string Text,double? Probability);
    internal sealed class Visuals {
        internal Choice previous;
        internal int Clears;
        public void ClearAdvice(){Clears++;previous=null;}
    }
    internal sealed partial class Bridge {
        internal PilotSignal Signal;
        internal bool Solo=true,InCombat=true,Thinking,AwaitingScreen,PulseRefreshing,ShowWin=true;
        internal double? Win=.93;
        internal object scoresSeen=new();
        internal string previous="bad",previousOthers="bad",Paused="",PlanHint="old";
        internal List<Row> Rows=[new("进阶之灾",.809)];
        internal Choice Lead,RunnerUp;
        internal readonly Visuals Visual=new();
        internal List<Choice> OldTargets;
        object controller=new();
        internal int SequenceClears;
        void ClearSequence()=>SequenceClears++;
        void ReadBottleWarning(ulong now){}
        Choice CurrentAdvice()=>Visual.previous;
        static string Clean(string s)=>s;
        Bridge Stats=>this;
        void Issue(string where,Exception ex)=>throw new Exception(where,ex);
        object Value(object obj,string name)=>name switch{
            "visuals"=>Visual,"previous"=>Visual.previous,
            "lastKey"=>OldTargets,"Kind"=>DecisionKind.Combat,"Run"=>RunSession.State,
            "Targets"=>OldTargets,_=>throw new Exception(name)};
        internal bool Paint(){
            Paused="";CandleCost=CandleReviewing=false;
            return ShowCandleReview();
        }
    }
}
