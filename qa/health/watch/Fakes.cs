#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace Godot {
    class LineEdit {}
    class TextEdit {}
    class Hud {
        public bool Visible=true,Focused=true;
        public Hud GetWindow()=>this;
        public bool HasFocus()=>Focused;
        public object GuiGetFocusOwner()=>null;
    }
    static class Time {public static ulong Now; public static ulong GetTicksMsec()=>Now;}
    static class GodotObject {public static bool IsInstanceValid(object v)=>v!=null;}
}
namespace MegaCrit.Sts2.Core.Entities.Actions {enum GameActionState {Executing,Finished,Canceled}}
namespace MegaCrit.Sts2.Core.GameActions {class GameAction {public GameActionState State;}}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {enum NetGameType {Singleplayer,Client}}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public RunManager ActionExecutor=>this;
        public RunManager ActionQueueSet=>this;
        public RunManager NetService=>this;
        public NetGameType Type;
        public bool IsGameLoading,IsGameOver,HasRunEnded,IsChangingRooms,IsPaused,IsCleaningUp,IsRunning;
        public bool IsInProgress=true,IsEmpty=true;
        public uint NextActionId=123;
    }
    class RunState {
        public object CurrentRoom;
        public List<Player> Players=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        public RunState RunState=>RunSession.State;
        public Player Creature=>this;
        public Player PlayerCombatState=>this;
        public int CurrentHp=43,Energy=2,Block,TurnNumber=3;
        public CombatState CombatState;
        public bool IsAlive=true;
        public PlayerTurnPhase Phase=PlayerTurnPhase.Play;
    }
}
namespace MegaCrit.Sts2.Core.Combat.History {class CombatHistoryEntry {}}
namespace MegaCrit.Sts2.Core.Combat {
    enum CombatSide {Player,Enemy}
    enum PlayerTurnPhase {Play,Wait}
    class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsStarting,IsOverOrEnding,IsPaused,IsAboutToLose,PlayerActionsDisabled,
            IsEnemyTurnStarted,EndingPlayerTurnPhaseOne,EndingPlayerTurnPhaseTwo;
        public CombatManager History=>this;
        public List<History.CombatHistoryEntry> Entries=new();
    }
    class CombatState {
        public CombatSide CurrentSide;
        public RunState RunState=>RunSession.State;
        public List<Player> Players=>RunState.Players;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NCombatRoom {
        public static NCombatRoom Instance=new();
        public NCombatRoom Ui=>this;
        public NCombatRoom Hand=>this;
        public NCombatRoom PeekButton=>this;
        public bool InCardPlay,IsInCardSelection,IsPeeking;
        public bool IsQueuedForDeletion()=>false;
        public bool IsVisibleInTree()=>true;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    class NTargetManager {public static NTargetManager Instance=new();public bool IsInSelection;}
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    class NModalContainer {public static NModalContainer Instance=new();public object OpenModal;}
}
namespace MegaCrit.Sts2.Core.Rooms {class CombatRoom {public CombatState CombatState=new();}}
namespace MegaCrit.Sts2.Core.Saves {
    class SaveManager {public static SaveManager Instance=new();public Task CurrentRunSaveTask;}
}
namespace Sts2Headless {
    enum DecisionKind {Combat,Other}
    record Choice(int Kind,object A,object B,string Key,float F0=0,float F1=0,float F2=0);
    record Decision(DecisionKind Kind,List<Choice> Choices);
    static class RunSession {
        public static RunState State;
        public static Player TrySoloPlayer(RunState state)=>state.Players[0];
    }
}
namespace PrismHUD {
    static class PilotGuard {
        internal static bool KeepingPotions,Locked;
        internal static class Confirmation {internal static bool Waiting;}
        internal static PilotWatch Watch=new();
        internal static Bridge Owner;
        internal static ReadPoint Sample(Player p)=>new(NCombatRoom.Instance,p.RunState.CurrentRoom,p,p.TurnNumber,false);
        internal static void Halt(string why){Owner.Halts++;Owner.Driving=false;Owner.ResetPulse();}
    }
    class Pilot {
        public object awaiting;
        public GameAction submitted;
        public ulong Actions;
    }
    class Position {
        public RunState Run=RunSession.State;
        public DecisionKind Kind;
        public byte[] Frame={17,26};
        public List<Choice> Targets;
    }
    class Controller {
        sealed class MockModule(bool match):Module {
            public override Guid ModuleVersionId=>match?new("94549245-72d1-4266-9a06-84e5ac784ddf"):Guid.Empty;
        }
        sealed class Metadata(bool match):TypeDelegator(typeof(Controller)){
            public override Module Module=>new MockModule(match);
        }
        public bool Supported=true;
        public new Type GetType()=>new Metadata(Supported);
        public Position lastKey;
        public double[] lastScores={.8,.2};
        public object pendingKey=new(),pending,preparing;
        public ulong retryAt;
        public string lastError="";
    }
    record Row(string Text,double? Score);
    internal sealed partial class Bridge {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        internal Controller controller=new();
        internal Pilot pilot=new();
        internal Godot.Hud Layer=new();
        internal Bridge Policy=>this;
        internal Bridge Stats=>this;
        internal bool Guard=true,AnalysisEnabled=true,Driving=true,Solo=true,InCombat=true,FullActive;
        internal bool SaveProblem,NativeRequired,AwaitingScreen,Thinking,CheckingIntent,ShowWin=true;
        internal string Manual="",Paused="",previous,previousOthers;
        internal object Shop,Lead,RunnerUp,Win,scoresSeen;
        internal List<Row> Rows=new();
        internal int Halts,Logs,Clears;
        internal object Value(object obj,string field)=>obj.GetType().GetField(field,Flags).GetValue(obj);
        internal void ClearTactic()=>Clears++;
        internal void Log(string message)=>Logs++;
        internal bool Draw()=>ShowPulse();
    }
}
