#pragma warning disable CS0649
using System;
using System.Collections;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace MegaCrit.Sts2.Core.Multiplayer.Game {internal enum NetGameType {Singleplayer,Network}}
namespace MegaCrit.Sts2.Core.Runs {
    internal class RunManager {
        internal static RunManager Instance=new();
        internal RunManager NetService=>this;
        internal NetGameType Type;
    }
    internal class RunState {
        internal object CurrentRoom;
        internal int TotalFloor;
        internal List<Player> Players=new();
    }
}
namespace Sts2Headless {internal static class RunSession {internal static RunState State;}}
namespace MegaCrit.Sts2.Core.Rooms {internal record CombatRoom(CombatState CombatState);}
namespace MegaCrit.Sts2.Core.Combat {
    internal readonly record struct CombatId(int Value);
    internal enum CombatSide {None,Player,Enemy}
    internal enum PlayerTurnPhase {None,Play}
    internal interface ICombatState {
        bool IsLiveCombat();
        int RoundNumber {get;}
        CombatSide CurrentSide {get;}
    }
    internal class CombatState(RunState run):ICombatState {
        internal RunState RunState=>run;
        internal List<Player> Players=new(run.Players);
        public bool IsLiveCombat()=>true;
        public int RoundNumber=>1;
        public CombatSide CurrentSide=>CombatSide.Player;
    }
    internal class CombatManager {
        internal static CombatManager Instance=new();
        internal bool IsInProgress,IsEnding,IsStarting,IsEnemyTurnStarted,EndingPlayerTurnPhaseOne,EndingPlayerTurnPhaseTwo;
        internal CombatId? CurrentCombatId;
        internal CombatHistory History=new();
        internal event Action<CombatState> CombatSetUp;
        internal event Action<CombatRoom> CombatWon,CombatEnded;
        internal void Setup(CombatState state)=>CombatSetUp?.Invoke(state);
        internal void Win(CombatRoom room)=>CombatWon?.Invoke(room);
        internal void End(CombatRoom room)=>CombatEnded?.Invoke(room);
        internal int Subscribers=>(CombatSetUp?.GetInvocationList().Length??0)+(CombatWon?.GetInvocationList().Length??0)+
            (CombatEnded?.GetInvocationList().Length??0)+History.Subscribers;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    internal class Creature {
        internal ICombatState CombatState;
        internal bool IsEnemy;
        internal Player PetOwner;
    }
    internal record DamageResult(int UnblockedDamage,int BlockedDamage,int OverkillDamage);
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Player {
        internal Creature Creature=new();
        internal int TurnNumber;
        internal PlayerTurnPhase Phase;
        internal Player PlayerCombatState;
    }
}
namespace MegaCrit.Sts2.Core.Combat.History {
    internal class CombatHistoryEntry {internal bool HappenedThisTurn(ICombatState state)=>throw new Exception("live turn queried");}
    internal class CombatHistory:IReadOnlyList<CombatHistoryEntry> {
        internal event Action Changed;
        internal int Subscribers=>Changed?.GetInvocationList().Length??0;
        internal IEnumerable<CombatHistoryEntry> Entries=>this;
        internal List<CombatHistoryEntry> Rows=new();
        internal int Reads;
        public int Count=>Rows.Count;
        public CombatHistoryEntry this[int i]{get{Reads++;return Rows[i];}}
        public IEnumerator<CombatHistoryEntry> GetEnumerator()=>throw new Exception("unexpected scan");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
        internal void Add(CombatHistoryEntry e){Rows.Add(e);Changed?.Invoke();}
        internal void Clear(){Rows.Clear();Changed?.Invoke();}
    }
}
namespace MegaCrit.Sts2.Core.Combat.History.Entries {
    internal class DamageReceivedEntry(Creature dealer,Creature receiver,DamageResult result):CombatHistoryEntry {
        internal Creature Dealer=>dealer;
        internal Creature Receiver=>receiver;
        internal DamageResult Result=>result;
    }
}
