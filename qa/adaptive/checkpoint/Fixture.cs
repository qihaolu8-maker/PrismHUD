#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
    internal enum NetGameType {Singleplayer,Client}
    internal class Net {internal NetGameType Type;internal bool IsGameLoading;}
}
namespace MegaCrit.Sts2.Core.Saves
{
    internal class SaveManager
    {
        internal static SaveManager Instance=new();
        internal Task CurrentRunSaveTask;
        internal bool IsProfileInitialized=true;
        internal int CurrentProfileId=1;
        internal bool HasRunSave=>throw new Exception("must not touch saves");
        internal void LoadRunSave()=>throw new Exception("must not touch saves");
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    internal record Model(string Entry){internal Model Id=>this;}
    internal partial class Player
    {
        internal RunState RunState;
        internal Model Character=new("hero");
        internal Player Creature=>this;
        internal CombatState CombatState;
        internal bool IsAlive=true;
        internal ulong NetId=7;
    }
}
namespace MegaCrit.Sts2.Core.Rooms
{
    internal class CombatRoom {internal Model Encounter=new("room");internal CombatState CombatState=new();}
}
namespace MegaCrit.Sts2.Core.Runs
{
    internal partial class RunManager
    {
        internal static RunManager Instance=new();
        internal Net NetService=new();
        internal long Started=123;
        internal bool IsInProgress=true,IsGameOver,HasRunEnded,IsAbandoned,IsChangingRooms,IsCleaningUp;
    }
    internal class RunState
    {
        internal List<Player> Players=[];
        internal RunState Rng=>this;
        internal ulong Seed=99;
        internal int CurrentActIndex=1,TotalFloor=24;
        internal (int row,int col)? CurrentMapCoord=(3,5);
        internal object CurrentRoom=new CombatRoom();
        internal RunState(){
            var state=((CombatRoom)CurrentRoom).CombatState;
            var player=new Player{RunState=this,CombatState=state};
            Players.Add(player);state.RunState=this;state.Players.Add(player);
        }
    }
}
namespace MegaCrit.Sts2.Core.Combat
{
    internal partial class CombatManager
    {
        internal static CombatManager Instance=new();
        internal bool IsInProgress=true,IsOverOrEnding;
    }
    internal class CombatState {internal RunState RunState;internal List<Player> Players=[];}
}
namespace Sts2Headless
{
    internal static class RunSession {
        internal static RunState State;
        internal static Player TrySoloPlayer(RunState run)=>run?.Players.Count==1?run.Players[0]:null;
    }
}
namespace PrismHUD
{
    internal static partial class PilotGuard {internal static bool Moving;}
    internal sealed partial class Bridge
    {
        internal static FieldInfo RunStarted=typeof(RunManager).GetField("Started",BindingFlags.NonPublic|BindingFlags.Instance);
        internal bool Solo=true,UnsafeSave,SaveProblem;
        internal Bridge Stats=>this;
        internal void Issue(string label,Exception e)=>throw new InvalidOperationException(label,e);
        internal WeakReference<CombatState> battle;
        internal RematchPlan rematch=new();
        internal static FightKey Key=>new(123,99,1,24,5,3,"hero","room","opening");
        internal Player Start(){
            PilotGuard.Moving=false;
            SaveManager.Instance=new();CombatManager.Instance=new();RunManager.Instance=new();
            var player=(RunSession.State=new()).Players[0];
            battle=new(player.CombatState);
            rematch.Enter(Key,1);
            return player;
        }
    }
}
