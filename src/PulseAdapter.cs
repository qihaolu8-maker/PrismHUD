using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Only this SDK's Controller.Update is known to rebuild a missing lastKey
    // without replacing an in-flight request or changing the action queue.
    static readonly Guid PulseSdk=new("94549245-72d1-4266-9a06-84e5ac784ddf");
    readonly PilotPulse pulse=new();
    internal bool PulseRefreshing=>pulse.Refreshing;
    internal void ResetPulse()=>pulse.Reset();

    void ObserveProgress(Player player,ReadPoint at)
    {
        if(!pulse.Active)return;
        var board=pulse.Board;
        if(!board.At.Same(at) || board.Full!=FullActive || !ReferenceEquals(board.Encounter,player.Creature.CombatState) ||
           board.Hp!=player.Creature.CurrentHp || board.Block!=player.Creature.Block ||
           board.Energy!=player.PlayerCombatState?.Energy ||
           (RunManager.Instance?.ActionQueueSet?.NextActionId!=board.NextAction &&
            Value(pilot,"submitted") is GameAction {State:GameActionState.Finished}))
            ResetPulse();
    }

    // UI sampling cannot cause a refresh or drive an action. Only a repeat
    // through the live automatic gate below can advance the stall timer.
    internal void PulseStep(ulong now)
    {
        if(!pulse.Active)return;
        if(!Driving || !InCombat || !Solo || RunSession.State==null || !Policy.Guard ||
           PilotGuard.Confirmation.Waiting || PilotGuard.KeepingPotions ||
           RunSession.TrySoloPlayer(RunSession.State) is not { } actor){
            ResetPulse();return;
        }
        var at=PilotGuard.Sample(actor);
        ObserveProgress(actor,at);
        if(!pulse.Active)return;
        pulse.Tick(now);
        // A short busy phase may have no Apply calls at all. Break the
        // continuous-ready window on a UI sample too, preserving the ticket
        // and single refresh budget. UI sampling never advances the timer.
        if(AwaitingScreen || Thinking || Shop!=null || Manual.Length!=0 ||
           NativeWait(Value(pilot,"submitted") as GameAction) || !PulseReady(actor,at,now))
            pulse.Pause();
    }

    bool ShowPulse()
    {
        if(!pulse.Active || PilotGuard.Confirmation.Waiting || Policy.CheckingIntent ||
           PilotGuard.KeepingPotions || PilotGuard.Watch.Recovering)return false;
        if(!PulseRefreshing){
            if(pulse.Delayed && Paused.Length==0)
                Paused=pulse.Rechecked?"重算后仍无进展 · 即将交还控制":"动作未推进 · 等待重新核对";
            return false;
        }
        Paused="本次只重算 · 不重复提交";
        Rows.Clear();Rows.Add(new Row("局面未推进 · 重新计算中",null));
        Lead=RunnerUp=null;Win=null;ShowWin=false;
        scoresSeen=null;previous=previousOthers=null;
        return true;
    }

    static PulseMove PulseChoice(Choice c)=>new((int)c.Kind,c.A,c.B,c.Key,c.F0,c.F1,c.F2);

    bool NativeWait(GameAction submitted)=>Value(pilot,"awaiting")!=null ||
        submitted is {State:not (GameActionState.Finished or GameActionState.Canceled)};

    bool PulseReady(Player player,ReadPoint at,ulong now)
    {
        var manager=RunManager.Instance;
        var combat=CombatManager.Instance;
        var run=RunSession.State;
        if(!Policy.Guard || !AnalysisEnabled || PilotGuard.Locked || PilotGuard.KeepingPotions ||
           PilotGuard.Confirmation.Waiting || PilotGuard.Watch.Recovering || PilotGuard.Watch.Waiting ||
           Policy.CheckingIntent || NativeRequired || Stats.SaveProblem || !Layer.Visible ||
           NModalContainer.Instance?.OpenModal!=null || SaveManager.Instance is not { } saves ||
           saves.CurrentRunSaveTask is {IsCompletedSuccessfully:false} ||
           Value(controller,"pending")!=null || Value(controller,"preparing")!=null ||
           (ulong)Value(controller,"retryAt")>now || Value(controller,"lastError") is string {Length:>0} ||
           manager?.NetService?.Type!=NetGameType.Singleplayer || manager.NetService.IsGameLoading ||
           !manager.IsInProgress || manager.IsGameOver || manager.HasRunEnded || manager.IsChangingRooms ||
           manager.IsPaused || manager.IsCleaningUp || manager.ActionExecutor is not {IsRunning:false} ||
           manager.ActionQueueSet is not {IsEmpty:true} || NTargetManager.Instance?.IsInSelection==true)
            return false;
        if(run?.Players.Count!=1 || !ReferenceEquals(run.Players[0],player) ||
           run.CurrentRoom is not CombatRoom {CombatState:{ } state} || !ReferenceEquals(run,state.RunState) ||
           state.Players.Count!=1 || !ReferenceEquals(state.Players[0],player) ||
           !ReferenceEquals(player.Creature.CombatState,state) || !player.Creature.IsAlive ||
           state.CurrentSide!=CombatSide.Player || !combat.IsInProgress || combat.IsOverOrEnding ||
           combat.IsStarting || combat.IsPaused || combat.IsAboutToLose || combat.PlayerActionsDisabled ||
           combat.IsEnemyTurnStarted || combat.EndingPlayerTurnPhaseOne || combat.EndingPlayerTurnPhaseTwo ||
           player.PlayerCombatState is not {Phase:PlayerTurnPhase.Play,TurnNumber:>0} ||
           at.Moving || at.Screen is not NCombatRoom room || !ReferenceEquals(room,NCombatRoom.Instance) ||
           !GodotObject.IsInstanceValid(room) || room.IsQueuedForDeletion() || !room.IsVisibleInTree() ||
           room.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} hand ||
           hand.PeekButton?.IsPeeking!=false)return false;
        var window=Layer.GetWindow();
        return GodotObject.IsInstanceValid(window) && window.HasFocus() &&
            window.GuiGetFocusOwner() is not (LineEdit or TextEdit);
    }

    // Called after all existing safety checks, before Watch.Issued. False
    // declines just this proposal; no stored proposal can be executed here.
    internal bool PulsePermit(Player player,Decision menu,Choice action)
    {
        // Once control has been returned, a trailing proposal is not an
        // unmonitored first attempt. Do not take the readiness fallback.
        if(!Driving){ResetPulse();return false;}
        if(menu.Kind!=DecisionKind.Combat || menu.Choices.Count<2 || !Policy.Guard || PilotGuard.KeepingPotions ||
           controller.GetType().Module.ModuleVersionId!=PulseSdk){
            ResetPulse();return true;
        }
        var at=PilotGuard.Sample(player);
        ObserveProgress(player,at);
        // Preserve CombatPilot's own wait/timeout and queue settlement path.
        var submitted=Value(pilot,"submitted") as GameAction;
        if(NativeWait(submitted)){
            pulse.Pause();return true;
        }
        if(pulse.Active && submitted?.State==GameActionState.Canceled){
            PilotGuard.Halt("上个动作已取消，请手动核对");return false;
        }
        var now=Time.GetTicksMsec();
        var ready=PulseReady(player,at,now);
        if(!ready && !pulse.Active)return true;
        if(Value(controller,"pending")!=null || Value(controller,"preparing")!=null){
            pulse.Pause();return false;
        }
        if(RunManager.Instance?.ActionQueueSet is not { } queue ||
           CombatManager.Instance.History.Entries is not IReadOnlyList<CombatHistoryEntry> history ||
           Value(controller,"lastKey") is not object key || !ReferenceEquals(Value(key,"Run"),player.RunState) ||
           Value(key,"Kind") is not DecisionKind.Combat || Value(key,"Frame") is not byte[] {Length:>0} bytes ||
           Value(key,"Targets") is not List<Choice> targets || targets.Count!=menu.Choices.Count ||
           Value(controller,"lastScores") is not double[] scores || scores.Length!=targets.Count)
            return MissingPulseReceipt();
        for(int i=0;i<targets.Count;i++)
            if(!PulseChoice(targets[i]).Same(PulseChoice(menu.Choices[i])))return MissingPulseReceipt();
        var board=new PulseBoard(at,player.Creature.CombatState,FullActive,queue.NextActionId,
            history.Count,history.Count==0?null:history[^1],player.Creature.CurrentHp,player.Creature.Block,
            player.PlayerCombatState.Energy,bytes);
        if(!ready){
            // A new board must never be blocked by a prior board's ticket
            // merely because the watchdog itself is temporarily unavailable.
            if(!pulse.Board.Same(board)){ResetPulse();return true;}
            pulse.Pause();return false;
        }
        switch(pulse.Offer(board,PulseChoice(action),key,scores,(ulong)Value(pilot,"Actions"),now)){
            case PulseResult.Pass:return true;
            case PulseResult.Hold:return false;
            case PulseResult.Refresh:
                // The normal adapter loop re-reads and starts inference. Do not
                // invoke Update, Wait or Apply, or write pending/key/scores.
                var slot=controller.GetType().GetField("lastKey",Flags);
                if(slot is {IsStatic:false,IsInitOnly:false} && ReferenceEquals(slot.GetValue(controller),key) &&
                   ReferenceEquals(Value(controller,"lastScores"),scores) && Value(controller,"pending")==null &&
                   Value(controller,"preparing")==null){
                    slot.SetValue(controller,null);
                    PilotGuard.Watch.Invalidate();
                    ClearTactic();
                    Stats.Log("局面未推进 · 已请求重新计算一次");
                    return false;
                }
                break;
        }
        PilotGuard.Halt("战斗动作未推进，已交还控制");
        return false;
    }

    bool MissingPulseReceipt()
    {
        if(!pulse.Active)return true;
        PilotGuard.Halt("动作依据已变化，请手动核对");
        return false;
    }
}
