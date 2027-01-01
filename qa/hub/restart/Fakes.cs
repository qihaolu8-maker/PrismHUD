#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using PrismHUD;
using Sts2Headless;

// The production resolver sees only this synthetic assembly list. Its
// MethodInfo and FieldInfo results are actual members of the stubs below.
namespace PrismHUD {
    static class AppDomain {
        public static class CurrentDomain {
            internal static Assembly[] Loaded;
            public static Assembly[] GetAssemblies()=>Loaded;
        }
    }
    sealed class FixtureAssembly(bool supported=true):Assembly {
        sealed class Manifest(bool valid):Module {
            public override Guid ModuleVersionId=>valid?new("726d9381-e101-4663-82cf-2131b6ec3fdb"):Guid.Empty;
        }
        public override AssemblyName GetName()=>new("QuickRestart");
        public override Module ManifestModule=>new Manifest(supported);
        public override Type GetType(string name,bool required,bool ignoreCase)=>
            typeof(FixtureAssembly).Assembly.GetType(name,required,ignoreCase);
    }
    internal class Bridge {
        public bool Driving,UnsafeSave,SaveProblem,NativeRequired,AwaitingScreen,Thinking,ModelLoading;
        public bool PulseRefreshing;
        public Window Layer=new();
        public bool Solo=true,InCombat=true;
        public Bridge Stats=>this;
        public int Faults;
        public void Issue(string message,Exception e)=>Faults++;
    }
    static class AdvisorCompat {public static bool Ready=true;}
    static class PilotGuard {
        public static bool InSettings=true,Installed=true,Failed,Moving,KeepingPotions;
        public static class Confirmation {public static bool Waiting;}
        public static PilotWatch Watch=new();
        public static object Screen;
        public static ReadPoint Sample(Player p)=>new(Screen,RunSession.State.CurrentRoom,p,p.PlayerCombatState.TurnNumber,Moving);
    }
}
namespace QuickRestart.QuickRestartCode {
    static class Config {
        public static int HoldDur {get;set;}=2000;
        public static Key RestartKey {get;set;}=Key.R;
    }
    static class Keybind {public static bool IsHolding,Triggered;}
    static class Restarter {
        static bool _isRestarting;
        public static bool Busy {get=>_isRestarting;set=>_isRestarting=value;}
        public static bool Available=true;
        public static int Calls,Probes;
        public static Func<Task> Reply;
        public static Action Probing;
        public static bool CanRestart(){Probes++;Probing?.Invoke();return Available;}
        public static Task RestartRoomAsync(){Calls++;return Reply();}
    }
}
namespace Godot {
    class Window {
        public bool Focused=true,Visible=true;
        public object Editor;
        public Window GetWindow()=>this;
        public bool HasFocus()=>Focused;
        public object GuiGetFocusOwner()=>Editor;
    }
    class TextEdit {}
    class LineEdit {}
    enum Key {None,R,F3}
    static class OS {public static string GetKeycodeString(Key k)=>k.ToString();}
    static class Time {public static ulong Now=20;public static ulong GetTicksMsec()=>Now;}
    static class GodotObject {public static bool IsInstanceValid(object v)=>v!=null;}
}
namespace MegaCrit.Sts2.Core.Nodes.Debug {
    static class NDevConsole {public static bool IsConsoleVisible;}
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    enum NetGameType {Singleplayer,Fake,Host,Client}
}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public RunManager NetService=>this;
        public NetGameType Type;
        public bool IsInProgress=true,IsGameOver,IsCleaningUp,HasRunEnded,IsChangingRooms,IsPaused;
        public bool IsAbandoned,IsGameLoading;
        public RunManager ActionExecutor=>this;
        public RunManager ActionQueueSet=>this;
        public bool IsRunning,IsEmpty=true;
        public uint NextActionId;
    }
    class RunState {
        public object CurrentRoom;
        public List<Player> Players=new();
    }
    class Player {
        public Player PlayerCombatState=>this;
        public PlayerTurnPhase Phase=PlayerTurnPhase.Play;
        public int TurnNumber=1,Energy=3,CurrentHp=27,Block,Stars;
        public Player Creature=>this;
        public bool IsAlive=true;
        public CombatState CombatState;
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    enum PlayerTurnPhase {Play,Wait}
    enum CombatSide {Player,Enemy}
    class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsOverOrEnding,IsStarting,IsPaused,IsAboutToLose,
            IsEnemyTurnStarted,PlayerActionsDisabled,EndingPlayerTurnPhaseOne,EndingPlayerTurnPhaseTwo;
    }
    class CombatState {
        public CombatSide CurrentSide;
        public RunState RunState;
        public List<Player> Players=new();
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NCombatRoom {
        public static NCombatRoom Instance=new();
        public bool Hidden,Deleting;
        public bool IsVisibleInTree()=>!Hidden;
        public bool IsQueuedForDeletion()=>Deleting;
        public NCombatRoom Ui=>this;
        public NCombatRoom Hand=>this;
        public NCombatRoom PeekButton=>this;
        public bool InCardPlay,IsInCardSelection,IsPeeking;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    class NTargetManager {
        public static NTargetManager Instance=new();
        public bool IsInSelection;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    class NModalContainer {
        public static NModalContainer Instance=new();
        public object OpenModal;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    class CombatRoom {public CombatState CombatState=new();}
}
namespace MegaCrit.Sts2.Core.Saves {
    class SaveManager {
        public static SaveManager Instance=new();
        public Task CurrentRunSaveTask;
        public bool IsProfileInitialized=true;
        public int CurrentProfileId=2;
    }
}
namespace Sts2Headless {
    static class RunSession {
        public static RunState State;
        public static Player TryAdvicePlayer(RunState run)=>run.Players[0];
        public static Player TrySoloPlayer(RunState run)=>run.Players.Count==1?run.Players[0]:null;
    }
}
