using System;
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
    // Full control may also activate the combat pilot. Treat it as a single mode.
    int LiveRailMode()=>FullActive?0:Driving?1:-1;

    // Toggle can only represent these four modifier bits and an actual key.
    static bool ValidRailChord(int chord)
    {
        const int supported=(int)(KeyModifierMask.CodeMask|KeyModifierMask.MaskCtrl|
            KeyModifierMask.MaskShift|KeyModifierMask.MaskAlt|KeyModifierMask.MaskMeta);
        var key=(Key)(chord & (int)KeyModifierMask.CodeMask);
        return (chord & ~supported)==0 && key is not (Key.None or Key.Unknown or Key.Ctrl or
            Key.Shift or Key.Alt or Key.Meta) && Enum.IsDefined(key);
    }

    internal RailTicket? RailPermit(int index)
    {
        if((uint)index>1 || !Layer.Visible || !Solo || PilotGuard.InSettings || PilotGuard.Moving ||
           PilotGuard.Confirmation.Waiting || NModalContainer.Instance?.OpenModal!=null ||
           NDevConsole.IsConsoleVisible)return null;
        int mode=LiveRailMode();
        if(mode!=(Full?0:Combat?1:-1) || (mode>=0 && mode!=index))return null;
        var window=Layer.GetWindow();
        if(!GodotObject.IsInstanceValid(window) || !window.HasFocus() ||
           window.GuiGetFocusOwner() is LineEdit or TextEdit)return null;
        var run=RunSession.State;
        var manager=RunManager.Instance;
        if(run?.Players.Count!=1 || run.CurrentRoom is not { } room ||
           manager?.NetService?.Type!=NetGameType.Singleplayer ||
           RunSession.TrySoloPlayer(run) is not { } player || !ReferenceEquals(run.Players[0],player) ||
           ActiveScreenContext.Instance?.GetCurrentScreen() is not CanvasItem screen ||
           !GodotObject.IsInstanceValid(screen) || screen.IsQueuedForDeletion() || !screen.IsVisibleInTree())return null;

        int chord=chords[index],turn=player.PlayerCombatState?.TurnNumber??0;
        if((int)Value(settings,"FullRunHotkey")!=chords[0] || (int)Value(settings,"CombatHotkey")!=chords[1])return null;
        // A stop is not a start. Allow stopping during inference, an enemy
        // turn or a safety warning; never convert it into the opposite action.
        if(mode==index)return new(index,true,chord,run,room,player,turn);

        if(!CanStartFromDesk(index) || !CanUse(index) || !AnalysisEnabled || !ValidRailChord(chord) ||
           chords[0]==chords[1] || !player.Creature.IsAlive || !GodotObject.IsInstanceValid(NRun.Instance) ||
           Stats.SaveProblem || Thinking || ModelLoading || AwaitingScreen || PilotGuard.Watch.Waiting ||
           SaveManager.Instance is not { } saves || saves.CurrentRunSaveTask is {IsCompletedSuccessfully:false} ||
           !manager.IsInProgress || manager.IsGameOver || manager.IsPaused || manager.HasRunEnded ||
           manager.IsCleaningUp || manager.IsChangingRooms || manager.NetService.IsGameLoading ||
           manager.ActionExecutor is not {IsRunning:false} || manager.ActionQueueSet is not {IsEmpty:true} ||
           NTargetManager.Instance?.IsInSelection==true)return null;

        var combat=CombatManager.Instance;
        if(InCombat || combat.IsInProgress || index==1 || screen is NCombatRoom){
            if(!InCombat || !combat.IsInProgress || combat.IsStarting || combat.IsPaused ||
               combat.IsOverOrEnding || combat.IsEnemyTurnStarted || combat.PlayerActionsDisabled ||
               combat.EndingPlayerTurnPhaseOne || combat.EndingPlayerTurnPhaseTwo ||
               screen is not NCombatRoom battle || !ReferenceEquals(battle,NCombatRoom.Instance) ||
               battle.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} ||
               room is not CombatRoom {CombatState:{CurrentSide:CombatSide.Player} state} ||
               !ReferenceEquals(player.Creature.CombatState,state) || turn<=0 ||
               player.PlayerCombatState.Phase!=PlayerTurnPhase.Play)return null;
        }else if(screen is not (NMapScreen {IsOpen:true,IsTravelEnabled:true,IsDebugTravelEnabled:false} or
                 NMerchantInventory {IsOpen:true} or NRewardsScreen {IsComplete:false} or
                 NMerchantRoom or NEventRoom or NRestSiteRoom or NTreasureRoom))return null;
        return new(index,false,chord,run,room,player,turn);
    }

    internal bool RailAct(RailTicket seen)
    {
        if(RailPermit(seen.Index) is not { } live || !seen.Same(live))return false;
        if(live.Stop){
            PilotGuard.Halt("");
            return !Driving;
        }
        // The advisor's delegate only. No global key event for other mods.
        Toggle(live.Index);
        return LiveRailMode()==live.Index;
    }
}
