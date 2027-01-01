using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // A one-shot continuation of an explicitly confirmed, manual restart.
    // Never requests a restart, invokes a save API or queues a card.
    sealed class Handoff(Window window,ulong started,RunState old,object pending,FightKey key,
        int profile,ulong seat,int chord)
    {
        internal readonly Window Window=window;
        internal readonly ulong Started=started,Seat=seat;
        internal readonly int Profile=profile,Chord=chord;
        internal readonly FightKey Key=key;
        internal readonly object Pending=pending;
        internal readonly WeakReference<RunState> Old=new(old);
        internal RunState Next;
        internal Task Request;
        internal Admission Ready;
    }
    sealed record Admission(RailTicket Start,ulong At,uint Action,int History,object Position,
        PulseMove Pick,PulseMove[] Choices,Threat Hit,uint? TargetId,int? HP,int? Block);
    Handoff handoff;
    ulong handoffUntil;
    string handoffResult="";
    internal string HandoffStatus=>handoff?.Ready!=null?"即将续战 · 点击或按键取消":
        handoff!=null?"正在核对开场 · 点击或按键取消":
        Time.GetTicksMsec()<handoffUntil?handoffResult:"";

    bool ResumePolicy()=>!Driving && Policy.Guard && !Policy.NoDrive && Policy[Channel.Battle]==Rule.Auto &&
        AnalysisEnabled && !UnsafeSave && !Stats.SaveProblem && PilotGuard.Installed && !PilotGuard.Failed &&
        !PilotGuard.Confirmation.Waiting && AdvisorCompat.Ready;

    bool HistoryIntact()=>CombatManager.Instance.History.Entries is IReadOnlyList<CombatHistoryEntry> rows &&
        rows.Count==historyIndex && (historyIndex==0 || historyTail!=null && historyTail.TryGetTarget(out var last) &&
        ReferenceEquals(last,rows[^1]));

    internal bool CanOfferHandoff()
    {
        try{
            if(handoff!=null || !PilotGuard.InSettings || !rematch.CanRestart(Time.GetTicksMsec()) ||
               !rematch.CanExplore || !ResumePolicy() || NativeRequired || Thinking || AwaitingScreen ||
               RunSession.State is not {Players.Count:1} run ||
               RunSession.TrySoloPlayer(run) is not { } p || !HistoryIntact())return false;
            var window=Layer.GetWindow();
            return GodotObject.IsInstanceValid(window) && window.HasFocus() &&
                CheckpointStatus(p) is {CanCompare:true,QuickCompatible:true} &&
                CurrentThreat(p) is {Level:Danger.Lethal,UpdatingIntent:false,RespawnFading:false} &&
                ReadAdaptive(p).CanRetry;
        }catch(Exception e){Stats.Issue("续战预检不可用",e);return false;}
    }

    // The hub still requires its second click. The separate lethal-rail
    // gesture may only request continuation of a previously stopped pilot.
    internal bool PrepareHandoff()=>CanOfferHandoff() && AttachHandoff();

    bool AttachHandoff()
    {
        if(handoff!=null)return false;
        try{
            if(rematch.PendingTicket is not { } token || rematch.Opening is not FightKey opening ||
               RunSession.State is not {Players.Count:1} run)return false;
            var window=Layer.GetWindow();
            handoff=new(window,Time.GetTicksMsec(),run,token,opening,SaveManager.Instance.CurrentProfileId,
                run.Players[0].NetId,chords[1]);
            window.FocusExited+=CancelHandoff;
            window.WindowInput+=CancelOnInput;
            return true;
        }catch(Exception e){CancelHandoff();Stats.Issue("续战确认不可用",e);return false;}
    }

    internal void BeginHandoff(Task request)
    {
        if(handoff is not {Request:null} pending || request==null || request.IsFaulted || request.IsCanceled){
            CancelHandoff();return;
        }
        pending.Request=request;
    }

    void CancelOnInput(InputEvent e)
    {
        if(e is InputEventKey {Pressed:true} or InputEventMouseButton {Pressed:true} or
           InputEventScreenTouch {Pressed:true} or InputEventJoypadButton {Pressed:true} or
           InputEventAction {Pressed:true} or InputEventJoypadMotion {AxisValue: >.45f or < -.45f})
            CancelHandoff();
    }
    internal void CancelHandoff()=>FinishHandoff("续战已取消 · 请手动开启");

    void FinishHandoff(string text)
    {
        if(handoff is not { } prior)return;
        handoff=null;
        handoffResult=text;handoffUntil=Time.GetTicksMsec()+4500;
        if(!GodotObject.IsInstanceValid(prior.Window))return;
        prior.Window.WindowInput-=CancelOnInput;
        prior.Window.FocusExited-=CancelHandoff;
    }

    // Verify the same first-turn card and target against the current
    // controller output on both sides of the cancellation window.
    bool Admit(Handoff pending,Player p,ulong now)
    {
        if(RailPermit(1) is not {Index:1,Stop:false,Turn:1} ticket ||
           ticket.Chord!=pending.Chord || !ReferenceEquals(ticket.Player,p) ||
           !ReferenceEquals(ticket.Run,pending.Next) || !ReferenceEquals(ticket.Room,pending.Next.CurrentRoom) ||
           PilotGuard.Watch.Peek(PilotGuard.Sample(p)) is not Decision menu ||
           CurrentAdvice() is not {Kind:ActionKind.PlayCard,A:CardModel card} pick ||
           !ReferenceEquals(card.Owner,p) || !p.PlayerCombatState.Hand.Cards.Any(c=>ReferenceEquals(c,card)) ||
           pick.B!=null && !ReferenceEquals(pick.B,p.Creature) && (pick.B is not Creature
               {IsEnemy:true,IsAlive:true,IsHittable:true} foe || !ReferenceEquals(foe.CombatState,p.Creature.CombatState)) ||
           RunManager.Instance.ActionQueueSet is not { } queue ||
           Value(controller,"lastKey") is not object key || Value(key,"Kind") is not DecisionKind.Combat ||
           !ReferenceEquals(Value(key,"Run"),pending.Next) || Value(key,"Targets") is not List<Choice> targets ||
           Value(controller,"lastScores") is not double[] scores || Value(controller,"lastBestIndex") is not int model)
            return false;
        var move=PulseChoice(pick);
        var target=pick.B as Creature;
        var ready=pending.Ready;
        if(SequenceRoot(menu,targets,scores,move,model,ready?.Choices)<0 ||
           !HistoryIntact() || battleKey.ToString()!=pending.Key.Opening)return false;
        var live=CurrentThreat(p);
        if(!live.Complete || live.Turn!=1 || live.UpdatingIntent || live.RespawnFading ||
           live.Level==Danger.Lethal || live.HP!=p.Creature.CurrentHp || live.Block!=p.Creature.Block ||
           live.Energy!=p.PlayerCombatState.Energy)return false;
        if(ready==null){
            if(CheckpointStatus(p) is not {CanCompare:true,QuickCompatible:true} || !ReadAdaptive(p).CanRetry)
                return false;
            pending.Ready=new(ticket,now,queue.NextActionId,historyIndex,key,move,menu.Choices.Select(PulseChoice).ToArray(),
                live,target?.CombatId,target?.CurrentHp,target?.Block);
            return true;
        }
        return ready.Start.Same(ticket) && ready.Action==queue.NextActionId && ready.History==historyIndex &&
            ReferenceEquals(ready.Position,key) && ready.Pick.Same(move) && ready.Hit==live &&
            ready.TargetId==target?.CombatId && ready.HP==target?.CurrentHp && ready.Block==target?.Block;
    }

    internal void TickHandoff(ulong now)
    {
        if(handoff is not { } pending)return;
        try{
            if(now<pending.Started || now-pending.Started>=15000){FinishHandoff("续战核验超时 · 请手动开启");return;}
            if(pending.Request==null || pending.Request.IsFaulted || pending.Request.IsCanceled ||
               !GodotObject.IsInstanceValid(pending.Window) || !pending.Window.HasFocus() ||
               !ReferenceEquals(Layer.GetWindow(),pending.Window) || PilotGuard.InSettings || !ResumePolicy() ||
               chords[1]!=pending.Chord || SaveManager.Instance is not {IsProfileInitialized:true} saves ||
               saves.CurrentProfileId!=pending.Profile || saves.CurrentRunSaveTask is {IsCanceled:true} or {IsFaulted:true}){
                CancelHandoff();return;
            }
            var run=RunSession.State;
            if(run!=null && !(pending.Old.TryGetTarget(out var old) && ReferenceEquals(old,run)))pending.Next??=run;
            if(pending.Next!=null && !ReferenceEquals(pending.Next,run)){CancelHandoff();return;}
            if(!pending.Request.IsCompletedSuccessfully)return;
            if(run==null || !ReferenceEquals(pending.Next,run) || run.Players.Count!=1 ||
               RunManager.Instance?.NetService?.Type!=NetGameType.Singleplayer ||
               RunSession.TrySoloPlayer(run) is not { } p || p.NetId!=pending.Seat ||
               !ReferenceEquals(p,run.Players[0]) || run.CurrentRoom is not CombatRoom ||
               rematch.Opening!=pending.Key || !ReferenceEquals(rematch.MatchedTicket,pending.Pending) &&
                   !ReferenceEquals(rematch.PendingTicket,pending.Pending)){
                FinishHandoff("未核实同一房间 · 续战已取消");return;
            }
            bool matched=ReferenceEquals(rematch.MatchedTicket,pending.Pending);
            if(matched && (played.Count!=0 || p.PlayerCombatState?.TurnNumber!=1 || rematch.Armed)){
                CancelHandoff();return;
            }
            if(!matched || PilotGuard.Moving || !Layer.Visible || !InCombat || Thinking || ModelLoading ||
               AwaitingScreen || PilotGuard.Watch.Waiting || saves.CurrentRunSaveTask is {IsCompleted:false}){
                if(pending.Ready!=null)CancelHandoff();
                return;
            }
            if(NativeRequired || !Admit(pending,p,now)){CancelHandoff();return;}
            var ready=pending.Ready;
            if(now-ready.At<1500)return;
            if(now-ready.At>2500 || !ReadAdaptive(p).CanRetry ||
               CheckpointStatus(p) is not {CanCompare:true,QuickCompatible:true} ||
               !ReferenceEquals(handoff,pending)){CancelHandoff();return;}
            // Consume before dispatch: no second activation after re-entry,
            // failure or a late callback. RailAct revalidates the ticket.
            FinishHandoff("续战未启用 · 请手动操作");
            bool started=false;
            try{
                started=RailAct(ready.Start);
                if(started)handoffResult="同房核对通过 · 已恢复战斗接管";
            }finally{
                // A rejected or interrupted activation must not leave the
                // advisor driving, in particular not in full-run mode.
                if(!started && Driving)PilotGuard.Halt("续战未核实，已停止接管");
            }
        }catch(Exception e){CancelHandoff();Stats.Issue("续战核验不可用",e);}
    }
}
