#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace Godot
{
    internal static class Time {internal static ulong Now;internal static ulong GetTicksMsec()=>Now;}
    internal class InputEvent {internal bool Pressed;}
    internal class InputEventKey:InputEvent {}
    internal class InputEventMouseMotion:InputEvent {}
    internal class InputEventMouseButton:InputEvent {}
    internal class InputEventScreenTouch:InputEvent {}
    internal class InputEventAction:InputEvent {}
    internal class InputEventJoypadButton:InputEvent {}
    internal class InputEventJoypadMotion:InputEvent {internal float AxisValue;}
    internal class Window
    {
        internal bool Focused=true,Visible=true;
        internal bool HasFocus()=>Focused;
        internal Window GetWindow()=>this;
        internal event Action FocusExited;
        internal event Action<InputEvent> WindowInput;
        internal void Input(InputEvent e)=>WindowInput?.Invoke(e);
        internal void Lost()=>FocusExited?.Invoke();
        internal bool Detached=>FocusExited==null && WindowInput==null;
    }
    internal static class GodotObject {internal static bool IsInstanceValid(object o)=>o!=null;}
}
namespace MegaCrit.Sts2.Core.Combat.History {internal class CombatHistoryEntry {}}
namespace MegaCrit.Sts2.Core.Combat
{
    internal partial class CombatManager
    {
        internal CombatManager History=>this;
        internal List<CombatHistoryEntry> Entries=[];
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    internal partial class Player
    {
        internal int CurrentHp=80,Block,Energy=3,TurnNumber=1;
        internal Player PlayerCombatState=>this;
        internal Player Hand=>this;
        internal List<CardModel> Cards=[];
    }
}
namespace MegaCrit.Sts2.Core.Runs
{
    internal partial class RunManager {internal RunManager ActionQueueSet=>this;internal uint NextActionId=1;}
}
namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    internal class Creature
    {
        public bool IsAlive=true,IsHittable=true,IsEnemy=true;
        public int CurrentHp=20,Block;
        public uint? CombatId=4;
        public CombatState CombatState;
    }
}
namespace MegaCrit.Sts2.Core.Models {internal record CardModel(Player Owner);}
namespace Sts2Headless
{
    internal enum ActionKind{PlayCard,EndTurn}
    internal enum DecisionKind{Combat}
    internal record Choice(ActionKind Kind,object A,object B);
    internal record Decision(List<Choice> Choices,DecisionKind Kind=DecisionKind.Combat);
}
namespace PrismHUD
{
    internal static class AdvisorCompat {internal static bool Ready=true;}
    internal static partial class PilotGuard
    {
        internal static bool Installed=true,InSettings,Failed;
        internal static readonly Consent Confirmation=new();
        internal static readonly PilotWatch Watch=new();
        internal static ReadPoint Sample(Player p)=>new(p,p.RunState.CurrentRoom,p,p.TurnNumber,false);
        internal static Bridge Hud;
        internal static void Halt(string text){Hud.Driving=false;}
    }
    internal sealed partial class Bridge
    {
        internal Window Layer=new();
        internal Policy Policy=new();
        internal bool Driving,NativeRequired,Thinking,AwaitingScreen,ModelLoading;
        internal bool AnalysisEnabled=true,InCombat=true,CanRetry=true,CanCompare=true;
        internal int[] chords=[7,8];
        internal List<ReplayMove> played=[];
        internal StringBuilder battleKey=new(Key.Opening);
        readonly int historyIndex=0;
        WeakReference<CombatHistoryEntry> historyTail;
        internal Threat hit;
        internal Choice advice;
        internal Decision menu;
        internal bool Permit=true,Receive=true,Partial;
        internal int Calls;
        internal object controller=new(),position=new();
        internal Bridge ReadAdaptive(Player p)=>this;
        CheckpointProof CheckpointStatus(Player p)=>CanCompare?
            CheckpointProof.Compared(new("726d9381-e101-4663-82cf-2131b6ec3fdb"),false):default;
        internal Threat CurrentThreat(Player p)=>hit;
        internal Choice CurrentAdvice()=>advice;
        static PulseMove PulseChoice(Choice c)=>new((int)c.Kind,c.A,c.B,"",0,0,0);
        int SequenceRoot(Decision d,List<Choice> targets,double[] scores,PulseMove root,int index,PulseMove[] prior)=>
            d.Choices.Count==targets.Count && d.Choices.Count==scores.Length &&
            root.Same(PulseChoice(d.Choices[index])) &&
            (prior==null || prior.SequenceEqual(d.Choices.Select(PulseChoice)))?index:-1;
        object Value(object obj,string name)=>name switch {
            "lastKey"=>position,"Kind"=>DecisionKind.Combat,"Run"=>RunSession.State,
            "Targets"=>menu.Choices,"lastBestIndex"=>0,"lastScores"=>new double[]{.8,.2},
            _=>throw new Exception(name)};
        RailTicket? RailPermit(int index){
            var run=RunSession.State;
            return !Permit?null:new(index,Driving,chords[index],run,run.CurrentRoom,run.Players[0],1);
        }
        bool RailAct(RailTicket ticket){
            if(ticket.Index!=1 || ticket.Stop || !Layer.Detached)throw new Exception("unexpected dispatch");
            Calls++;Driving=Receive || Partial;
            return Receive;
        }
    }
}
