#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Runs;

namespace Godot {
    enum Key:long { None,Shift,Ctrl,Alt,Meta,F7=4194338,F8,F9,Unknown=8388607 }
    [Flags] enum KeyModifierMask:long {
        CodeMask=8388607,MaskShift=33554432,MaskAlt=67108864,MaskMeta=134217728,MaskCtrl=268435456
    }
    static class GodotObject {public static bool IsInstanceValid(object o)=>o!=null;}
    class CanvasItem {
        public bool Hidden,Queued;
        public bool IsQueuedForDeletion()=>Queued;
        public bool IsVisibleInTree()=>!Hidden;
    }
    class LineEdit {}
    class TextEdit {}
    class CanvasLayer {
        public bool Visible=true,Focused=true;
        public object FocusOwner;
        public CanvasLayer GetWindow()=>this;
        public bool HasFocus()=>Focused;
        public object GuiGetFocusOwner()=>FocusOwner;
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    enum NetGameType { Singleplayer,Multiplayer }
}
namespace MegaCrit.Sts2.Core.Nodes {
    class NRun {public static NRun Instance=new();}
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    class NTargetManager {public static NTargetManager Instance=new();public bool IsInSelection;}
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    class NModalContainer {public static NModalContainer Instance=new();public object OpenModal;}
}
namespace MegaCrit.Sts2.Core.Nodes.Debug {
    static class NDevConsole {public static bool IsConsoleVisible;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {
    class ActiveScreenContext {
        public static ActiveScreenContext Instance=new();
        public object Current;
        public object GetCurrentScreen()=>Current;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Map {
    class NMapScreen:Godot.CanvasItem {public bool IsOpen=true,IsTravelEnabled=true,IsDebugTravelEnabled;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class NMerchantInventory:Godot.CanvasItem {public bool IsOpen=true;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens {
    class NRewardsScreen:Godot.CanvasItem {public bool IsComplete;}
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NMerchantRoom:Godot.CanvasItem {}
    class NRestSiteRoom:Godot.CanvasItem {}
    class NEventRoom:Godot.CanvasItem {}
    class NTreasureRoom:Godot.CanvasItem {}
    class NCombatRoom:Godot.CanvasItem {
        public static NCombatRoom Instance=new();
        public NCombatRoom Ui=>this;
        public NCombatRoom Hand=>this;
        public bool InCardPlay,IsInCardSelection;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    class CombatRoom {public CombatState CombatState=new();}
}
namespace MegaCrit.Sts2.Core.Saves {
    class SaveManager {public static SaveManager Instance=new();public System.Threading.Tasks.Task CurrentRunSaveTask;}
}
namespace MegaCrit.Sts2.Core.Combat {
    enum PlayerTurnPhase {Play,Other}
    enum CombatSide {Player,Enemy}
    class CombatState {public CombatSide CurrentSide;}
    class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsStarting,IsPaused,IsOverOrEnding,IsEnemyTurnStarted,
            PlayerActionsDisabled,EndingPlayerTurnPhaseOne,EndingPlayerTurnPhaseTwo;
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public RunManager NetService=>this;
        public Multiplayer.Game.NetGameType Type;
        public bool IsInProgress=true,IsGameOver,IsPaused,HasRunEnded,IsCleaningUp,IsChangingRooms,IsGameLoading;
        public RunManager ActionExecutor=>this;
        public RunManager ActionQueueSet=>this;
        public bool IsRunning,IsEmpty=true;
    }
    class Player {
        public Player Creature=>this;
        public Player PlayerCombatState=>this;
        public bool IsAlive=true;
        public int TurnNumber=1;
        public PlayerTurnPhase Phase;
        public CombatState CombatState;
    }
    class RunState {public List<Player> Players=new();public object CurrentRoom;}
}
namespace Sts2Headless {
    static class RunSession {
        public static RunState State;
        public static Player TrySoloPlayer(RunState run)=>run.Players.Count==1?run.Players[0]:null;
    }
}
namespace PrismHUD {
    class WaitState {public bool Waiting;}
    static class PilotGuard {
        public static bool Moving,InSettings;
        public static WaitState Confirmation=new(),Watch=new();
        public static Bridge Active;
        public static void Halt(string text){
            Active.Stops++;
            if(!Active.Refuse)Active.Combat=Active.Full=Active.FullActive=Active.Driving=false;
        }
    }
    internal sealed partial class Bridge {
        public Godot.CanvasLayer Layer=new();
        public bool Solo=true,InCombat=true,AnalysisEnabled=true,Ready=true,Usable=true;
        public bool FullActive,Driving,Full,Combat,Thinking,ModelLoading,AwaitingScreen,SaveProblem,Refuse;
        public int Starts,Stops;
        public int[] chords=[(int)Godot.Key.F7,(int)Godot.Key.F8];
        public int[] settings=[(int)Godot.Key.F7,(int)Godot.Key.F8];
        public Bridge Stats=>this;
        public object Value(int[] o,string key)=>key switch{
            "FullRunHotkey"=>o[0],"CombatHotkey"=>o[1],_=>throw new Exception("unexpected key")};
        public bool CanStartFromDesk(int i)=>Ready&&!Driving;
        public bool CanUse(int i)=>Usable;
        public void Toggle(int i){
            Starts++;
            if(Refuse)return;
            if(Driving)throw new Exception("cannot toggle off");
            Driving=true;FullActive=Full=i==0;Combat=i==1;
        }
    }
}
