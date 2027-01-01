#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using PrismHUD;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Nodes.Rooms
{
    internal sealed class NCombatRoom {internal static NCombatRoom Instance;}
}
namespace MegaCrit.Sts2.Core.Runs
{
    internal sealed class QueueSet {internal bool IsEmpty=true;internal uint NextActionId=42;}
    internal sealed class RunManager {
        internal static RunManager Instance=new();
        internal QueueSet ActionQueueSet=new();
    }
    internal sealed class RunState {
        internal readonly List<Player> Players=[];
        internal object CurrentRoom=new();
        internal RunState(){Players.Add(new Player{RunState=this});}
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    internal sealed class Player {
        internal RunState RunState;
        internal int TurnNumber=4;
        internal Player PlayerCombatState=>this;
    }
}
namespace Sts2Headless
{
    internal enum ActionKind {EndTurn,PlayCard,UsePotion,DiscardPotion}
    internal enum DecisionKind {Combat,Event}
    // Value-equal but physically distinct instances must not bind by record equality.
    internal sealed record Item(string Name,int Slot,int Damage,int Block,int Cost=1);
    internal sealed record Target(string Name,int Id,int Life);
    internal sealed record Choice(ActionKind Kind,object A=null,object B=null);
    internal sealed record Decision(DecisionKind Kind,List<Choice> Choices);
    internal static class RunSession {
        internal static RunState State;
        internal static Player TrySoloPlayer(RunState run)=>run?.Players.Count==1?run.Players[0]:null;
    }
}
namespace PrismHUD
{
    internal static class PilotGuard {
        internal static object Screen;
        internal static bool Moving;
        internal static PilotWatch Watch=new();
        internal static ReadPoint Sample(Player p)=>new(Screen,RunSession.State?.CurrentRoom,p,p.TurnNumber,Moving);
    }
    internal sealed record CompassTurn(Threat Hit,StyleComparison Options,int? Lead,string Message,int Reserve=0,bool NoPotions=false);
    internal sealed partial class Bridge
    {
        internal CompassTurn Plans;
        internal bool Solo=true,InCombat=true,Thinking,AwaitingScreen,PulseRefreshing,UnsafeSave,SaveProblem;
        internal bool CanDeepen=true,Selecting,FailRead;
        internal int Stars=2,Limit=3,Reads,Errors;
        internal Action DuringRead,DuringAdvice;
        internal Threat Forecast=new(35,70,0,3,14,2,2,0,true){Turn=4};
        internal Threat? Live;
        internal Decision reading;
        internal ReadPoint observed;
        internal Choice Advice;
        internal Bridge Stats=>this;
        internal void Issue(string area,Exception error){Errors++;}
        Threat CurrentThreat(Player p,bool display)=>Live??Forecast;
        Bridge ReadAdaptive(Player p)=>this;
        Choice CurrentAdvice(){DuringAdvice?.Invoke();return Advice;}
        sealed record TurnInput(int Stars,List<HandStep> Actions,int Limit);
        TurnInput ReadTurn(Player p,NCombatRoom room,Decision d,Threat hit,bool preview){
            Reads++;
            if(FailRead)throw new InvalidOperationException("simulated turn-read failure");
            if(!preview || Selecting || p.TurnNumber!=hit.Turn || !ReferenceEquals(room,NCombatRoom.Instance))return null;
            var actions=new List<HandStep>();
            for(int i=0;i<d.Choices.Count;i++){
                var c=d.Choices[i];
                if(c.Kind is not (ActionKind.PlayCard or ActionKind.UsePotion) || c.A is not Item item)continue;
                var target=c.B as Target;
                actions.Add(new(item.Slot,item.Name,item.Cost,0,item.Damage,item.Block,
                    target?.Id??-1,target?.Name??"",target?.Life??0,
                    Potion:c.Kind==ActionKind.UsePotion,Verified:true,ChoiceIndex:i));
            }
            DuringRead?.Invoke();
            return new(Stars,actions,Limit);
        }
        internal void Bind(Decision d){
            reading=d;
            observed=PilotGuard.Sample(RunSession.State.Players[0]);
            PilotGuard.Watch.Observe(observed,observed,d);
        }
    }
}
