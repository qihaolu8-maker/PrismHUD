#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using Sts2Headless;

namespace Godot {
    internal class InputEvent {}
    internal class InputEventKey:InputEvent {public bool Pressed,Echo;}
    internal static class Time {public static ulong Now=100;public static ulong GetTicksMsec()=>Now;}
    internal static class Engine {public static ulong GetProcessFrames()=>Time.Now;}
}
namespace HarmonyLib {
    internal record HarmonyMethod(Type Owner,string Name);
    internal class Harmony {
        public void Patch(MethodInfo target,HarmonyMethod prefix=null,HarmonyMethod postfix=null){}
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {
    internal interface IScreenContext {}
    internal class ActiveScreenContext:IScreenContext {
        internal static ActiveScreenContext Instance=new();
        public IScreenContext GetCurrentScreen()=>this;
    }
}
namespace MegaCrit.Sts2.Core.Nodes {
    internal class NGame {public static NGame Instance;public NGame Transition;public bool InTransition;}
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    internal class NEventRoom:Screens.ScreenContext.IScreenContext {}
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    internal class NModalContainer {public static NModalContainer Instance;public object OpenModal;}
    internal class NAbandonRunConfirmPopup {}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Map {
    internal class NMapScreen {public static NMapScreen Instance;public bool IsTraveling;}
}
namespace MegaCrit.Sts2.Core.Rewards {
    internal class RelicReward{} internal class CardReward{} internal class GoldReward{}
    internal class PotionReward(PotionModel potion) {
        public PotionModel Potion=potion;
        public bool SuccessfullySelected;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    internal class MerchantRoom {}
    internal class EventRoom {public object CanonicalEvent;}
}
namespace MegaCrit.Sts2.Core.Models.Events {
    internal class FakeMerchant {}
}
namespace MegaCrit.Sts2.Core.Models.Potions {
    internal class FoulPotion: PotionModel {
        public FoulPotion():base(TargetType.TargetedNoCreature){Usage=PotionUsage.AnyTime;}
        public (Variable Damage,Variable Gold) DynamicVars=(new(12),new(100));
        public class Variable(decimal initial){public decimal BaseValue=initial;}
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    internal class RunManager {internal static RunManager Instance=new(); internal bool IsPotionUseLocked;}
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    internal enum CardType {Attack,Skill,Power,Status,Curse}
    internal enum TargetType {None,Self,AnyEnemy,AllEnemies,RandomEnemy,AnyPlayer,AnyAlly,AllAllies,TargetedNoCreature,Osty}
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    public partial class Creature {public bool IsEnemy,IsHittable;}
}
namespace MegaCrit.Sts2.Core.Combat {
    public partial class CombatManager {
        internal History.Log History=new();
    }
}
namespace MegaCrit.Sts2.Core.Combat.History {
    internal class CombatHistoryEntry {
        internal bool Current=true;
        internal bool HappenedThisTurn(CombatManager state)=>Current && ReferenceEquals(state,CombatManager.Instance);
    }
    internal class Log:IReadOnlyList<CombatHistoryEntry> {
        internal readonly List<CombatHistoryEntry> Items=new();
        internal int Reads;
        internal bool Missing;
        internal IEnumerable<CombatHistoryEntry> Entries=>Missing?null:this;
        public int Count=>Items.Count;
        public CombatHistoryEntry this[int i]{get{Reads++;return Items[i];}}
        public IEnumerator<CombatHistoryEntry> GetEnumerator()=>throw new Exception("do not enumerate old history");
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
    }
}
namespace MegaCrit.Sts2.Core.Combat.History.Entries {
    internal record Played(Player Player,object Card,object Target,bool IsAutoPlay=false,bool IsFirstInSeries=true);
    internal class CardPlayStartedEntry(Played play):CombatHistoryEntry {
        internal Played CardPlay=>play;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Potions {
    internal enum PotionUsage {None,CombatOnly,AnyTime,Automatic}
}
namespace MegaCrit.Sts2.Core.Models {
    internal record CardModel(int Cost,CardType Type=CardType.Attack){
        public Player Owner=RunSession.Me;
    }
    internal class PotionModel(TargetType type) {
        public Player Owner=RunSession.Me;
        public bool IsQueued,HasBeenRemovedFromState,PassesCustomUsabilityCheck=true;
        public PotionUsage Usage=PotionUsage.CombatOnly;
        public TargetType TargetType=type;
        public Creature LastTarget;
        public int Validations;
        public bool IsValidTarget(Creature target){
            LastTarget=target;Validations++;
            return TargetType switch{
                TargetType.AllEnemies or TargetType.TargetedNoCreature=>target==null,
                TargetType.AnyEnemy=>target is {IsEnemy:true,IsAlive:true,IsHittable:true},
                TargetType.Self=>ReferenceEquals(target,Owner.Creature),
                _=>throw new NotSupportedException("unexpected potion fixture")
            };
        }
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public partial class Player {
        internal Run RunState=>RunSession.State;
        internal bool Candle;
        internal int Gold;
        internal bool CanUseOrRemovePotions=true;
        internal List<PotionModel> PotionSlots=new();
        internal bool HasOpenPotionSlots=>PotionSlots.Contains(null);
    }
}
namespace Sts2Headless {
    internal enum ActionKind {UsePotion,DiscardPotion,PlayCard,EndTurn,MapMove,EventOption,MinigameCell,
        Buy,RestOption,OpenChest,PickRelic,SkipRelic,TakeReward,SelectCard,ConfirmSelection,PickCardReward,CardRewardAlt,PickBundle,Leave}
    internal enum DecisionKind {Combat,CardSelect,Bundle,CardReward,Shop,Rewards,Event,Minigame,Treasure,RestSite}
    internal record Choice(ActionKind Kind,string Label,object A=null,object B=null,string Key="",int F0=0);
    internal enum Zone {Offer}
    internal record Decision(List<Choice> Choices,DecisionKind Kind=DecisionKind.Combat,int Selected=0){
        public List<(object Obj,Zone Zone,float Price)> Shown=new();
    }
    internal class Run {public object CurrentRoom=new();public int TotalFloor=37;}
    internal static class RunSession {
        public static Run State=new();
        public static Player Me=new();
        public static Player TryAdvicePlayer(Run state)=>Me;
    }
}
namespace PrismHUD {
    internal static class Plugin { public static bool EscapeHub(object e)=>false; }
    internal static partial class ModFacts {public static int CardPlaysLeft(Player p)=>1;}
    internal static class PlayableEnergy {
        public static bool Candle(CardModel card)=>card?.Type==CardType.Curse && card.Owner?.Candle==true;
    }
    internal static class ItemRules {public static string Conflict(Player p,Choice a,DecisionKind? k=null)=>null;}
    internal class EventSafety {
        public static bool Reject(Player p,Choice a)=>false;
        public bool Blocks(Choice a)=>false;
        public Rule Protect(Rule r)=>r;
    }
    internal class NeowGuard:EventSafety {public static bool Skip(Choice a)=>false;}
    internal class BloomGuard:EventSafety {}
    internal static class AdvisorCompat {public static EventSafety Events;public static bool NeowFiltered,BloomPaused;}
    internal static class PotionEconomy {
        internal static PotionOpinion? Next;
        internal static PotionOpinion? Evaluate(Player p,Choice c,Threat t)=>Next;
    }
    internal partial class Bridge {
        internal int GatePasses;
        internal int? Remap;
        internal bool PulsePermit(Player p,Decision d,Choice a){GatePasses++;return !Stalled;}
        internal bool Stalled;
        internal void ResetPulse(){Stalled=false;}
        public bool Driving=true,FullActive,UnsafeSave,NativeRequired,Visible=true;
        public bool Solo=true,InCombat=true,Thinking,SaveProblem,AwaitingScreen,Rescue;
        public int TacticClears;
        public int StoppedMode;
        public string[] Keys=["F7","F8"];
        public Policy Policy=new();
        public Threat Forecast;
        public Bridge Layer=>this;
        public Bridge Stats=>this;
        public Bridge Journal=>this;
        public Bridge Audit=>this;
        public void Cancel(){}
        public void ResetAudit(){}
        public void StagePilot(Player p,Decision menu,int chosen,DecisionBrief brief){}
        public List<string> Results=new();
        public void Note(string result,DecisionBrief brief,string why="")=>Results.Add(result);
        public void Clear()=>Results.Clear();
        public void ResetRun(){}
        public void ClearTactic()=>TacticClears++;
        public void ClearCampaign(){}
        public void ResetField(){}
        public void Log(string s){}
        public void Issue(string s,Exception e)=>throw new Exception(s,e);
        public void StopForManual()=>Driving=false;
        public bool RememberLethal(Player p,Threat f)=>false;
        public object FrameIdentity(Decision d)=>d.Choices.Count>1?d:null;
        public Threat? DreadHit {get;set;}
        public bool SlothSpent {get;set;}
        public string Explosion {get;set;}
        public Threat CurrentThreat(Player p)=>DreadHit??CombatReadout.Read(p);
        public bool SlothLimitReached(Player p)=>SlothSpent;
        public string ExplosionKey="";
        public string BlastCaution(Player p,Decision menu,int index,out string key){
            key=ExplosionKey;return Explosion;
        }
        public bool ValidateTactic(Player p,Decision d,ref int i,out bool rescue){
            if(Remap.HasValue)i=Remap.Value;
            rescue=Rescue;return true;
        }
        public bool ValidateCampaign(Player p,Decision d,ref int i,out string ask){ask=null;return true;}
        public DecisionBrief DescribeGate(Player p,Decision d,int original,int i,string kind,Threat t)
            =>new(37,p.TurnNumber,kind,"",d.Choices[i].Label,t.Sources);
    }
}
