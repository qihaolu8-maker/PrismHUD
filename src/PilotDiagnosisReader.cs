using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Opening the desk itself suspends the pilot and sets InSettings. Do
    // not call Locked, CanUse or RailPermit to explain that self-imposed
    // lock. These observations do not authorize or simulate a button press.
    internal PilotDiagnosis ReadPilotDiagnosis()
    {
        try{
            var run=RunSession.State;
            var manager=RunManager.Instance;
            var player=run?.Players.Count==1?RunSession.TrySoloPlayer(run):null;
            var session=run==null || manager==null?PilotSession.Missing:
                !Solo || manager.NetService?.Type!=NetGameType.Singleplayer || player==null ||
                !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(player.RunState,run)?PilotSession.Network:
                manager.IsGameOver || manager.HasRunEnded || manager.IsAbandoned ||
                manager.IsCleaningUp || !player.Creature.IsAlive?PilotSession.Finished:
                !manager.IsInProgress || manager.IsPaused || manager.IsChangingRooms || manager.NetService.IsGameLoading ||
                PilotGuard.Moving || run.CurrentRoom==null || !GodotObject.IsInstanceValid(NRun.Instance)?
                    PilotSession.Transition:PilotSession.Ready;

            // In-memory state only: no save path lookups, checkpoint tests
            // or file reads, even while the game is actively saving.
            var saves=SaveManager.Instance;
            var storage=UnsafeSave || Stats.SaveProblem?PilotStorage.Conflict:
                saves is not {IsProfileInitialized:true}?PilotStorage.Unavailable:
                saves.CurrentRunSaveTask is {IsCompletedSuccessfully:false} task?
                    task.IsCompleted?PilotStorage.Failed:PilotStorage.Saving:PilotStorage.Clear;

            var window=Layer.GetWindow();
            var screen=ActiveScreenContext.Instance?.GetCurrentScreen();
            var battle=screen as NCombatRoom;
            bool ready=session==PilotSession.Ready;
            var combat=CombatManager.Instance;
            bool fighting=ready && combat is {IsInProgress:true} && run.CurrentRoom is CombatRoom;
            var turn=player?.PlayerCombatState;
            bool acting=fighting && InCombat && !combat.IsStarting && !combat.IsEnemyTurnStarted &&
                !combat.IsOverOrEnding && !combat.IsPaused && !combat.PlayerActionsDisabled &&
                !combat.EndingPlayerTurnPhaseOne && !combat.EndingPlayerTurnPhaseTwo &&
                turn is {Phase:PlayerTurnPhase.Play,TurnNumber:>0} &&
                player.Creature.CombatState is {CurrentSide:CombatSide.Player} state &&
                ReferenceEquals(state,((CombatRoom)run.CurrentRoom).CombatState);
            var hit=acting && Forecast.Turn==turn.TurnNumber && Forecast.HP==player.Creature.CurrentHp &&
                Forecast.Block==player.Creature.Block && Forecast.Energy==turn.Energy?Forecast:Threat.Waiting;
            PilotInput Input(){
                if(NDevConsole.IsConsoleVisible)return PilotInput.Console;
                if(!GodotObject.IsInstanceValid(window) || !window.HasFocus())return PilotInput.Unfocused;
                if(window.GuiGetFocusOwner() is LineEdit or TextEdit)return PilotInput.Editing;
                if(NModalContainer.Instance?.OpenModal!=null)return PilotInput.Modal;
                if(!ready)return PilotInput.Clear;
                if(!Layer.Visible || screen is not CanvasItem visible || !GodotObject.IsInstanceValid(visible) ||
                   visible.IsQueuedForDeletion() || !visible.IsVisibleInTree())return PilotInput.Screen;
                if(NTargetManager.Instance?.IsInSelection==true ||
                   battle?.Ui?.Hand is { } hand && (hand.IsInCardSelection || hand.InCardPlay || hand.PeekButton?.IsPeeking==true))
                    return PilotInput.Selecting;
                if(manager.ActionExecutor is not {IsRunning:false} || manager.ActionQueueSet is not {IsEmpty:true})
                    return PilotInput.Busy;
                if(fighting)return battle!=null && ReferenceEquals(NCombatRoom.Instance,battle) &&
                    battle.Ui?.Hand!=null?PilotInput.Clear:PilotInput.Screen;
                return screen is NMapScreen {IsOpen:true,IsTravelEnabled:true,IsDebugTravelEnabled:false} or
                    NMerchantInventory {IsOpen:true} or NRewardsScreen {IsComplete:false} or NMerchantRoom or
                    NEventRoom or NRestSiteRoom or NTreasureRoom?PilotInput.Clear:PilotInput.Screen;
            }

            // Never infer button identity from a localized title. A stale
            // recommendation is not evidence of the current action category.
            Channel? category=fighting?Channel.Battle:null;
            bool end=false;
            if(ready && !Thinking && !AwaitingScreen && !PulseRefreshing &&
               PilotGuard.Watch.Peek(PilotGuard.Sample(player)) is Decision menu &&
               Value(controller,"visuals") is object visuals && Value(visuals,"previous") is Choice shown &&
               menu.Choices.Any(c=>ReferenceEquals(c,shown))){
                category=PilotGuard.Classify(menu,shown);
                end=shown.Kind==ActionKind.EndTurn;
            }
            string KeyAt(int i)=>ValidRailChord(chords[i])?Keys[i]?.Trim()??"":"";
            string first=KeyAt(0),second=KeyAt(1);
            var links=LinkHealth.Inspect(first,second);
            bool Match(string text,string key)=>key.Length!=0 && text.StartsWith(key+"：",StringComparison.OrdinalIgnoreCase);
            string conflict=links.Conflicts.FirstOrDefault(x=>Match(x,first)||Match(x,second))??"";
            bool unknown=links.Rows.Any(x=>x.Problem && x.Status!="按键冲突");
            bool fullOn=FullActive;
            return PilotDiagnosis.From(new PilotFacts{
                Session=session,Storage=storage,Input=Input(),Desk=PilotGuard.InSettings,
                Full=fullOn,Combat=!fullOn && Driving,FullKey=first,BattleKey=second,
                Collision=conflict,KeysUnknown=unknown,
                Ready=PilotGuard.Installed && !PilotGuard.Failed && AdvisorCompat.Ready,
                Analysis=AnalysisEnabled,Manual=Manual.Length>0 || Shop!=null || AdvisorCompat.BloomPaused,
                NativeAlert=NativeRequired,Consent=PilotGuard.Confirmation.Waiting,Mode=Policy.Mode,
                Action=category,ActionRule=category.HasValue?Policy[category.Value]:Rule.Auto,
                Loading=ModelLoading,Thinking=Thinking,WaitMs=ModelLoading?ModelWaitMs:InferenceMs,
                Reading=PulseRefreshing || PilotGuard.Watch.Recovering || PilotGuard.Watch.Waiting,
                Worker=Stats.Worker,Loaded=Stats.Loaded,ModelCheckFailed=Stats.BadModels,
                InCombat=fighting,Acting=acting,Guard=Policy.Guard,CheckingIntent=Policy.CheckingIntent,
                SelfHit=CandleReviewing?Paused:"",Forecast=hit,End=end,
                Stopped=StoppedMode,Previous=PilotGuard.LastPause
            });
        }catch(Exception){
            // A disposed node or incompatible optional interface must not
            // bring down a working HUD or be interpreted as "ready".
            return PilotDiagnosis.Unavailable();
        }
    }
}
