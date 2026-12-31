using System.Collections;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace MegaCrit.Sts2.Core.Combat {
    internal readonly record struct CombatId(int Value);
    internal enum CombatSide {None,Player,Enemy}
    internal enum PlayerTurnPhase {None,Start,AutoPrePlay,Play,AutoPostPlay,End}
    internal interface ICombatState {
        bool IsLiveCombat();
        int RoundNumber {get;}
        CombatSide CurrentSide {get;}
    }
    internal class Battle:ICombatState {
        internal bool Live=true;
        public bool IsLiveCombat()=>Live;
        public int RoundNumber {get;set;}=1;
        public CombatSide CurrentSide {get;set;}=CombatSide.Player;
    }
    internal class CombatManager {
        internal static CombatManager Instance=new();
        internal bool IsInProgress=true,IsEnding;
        internal bool IsStarting,IsEnemyTurnStarted,EndingPlayerTurnPhaseOne,EndingPlayerTurnPhaseTwo;
        internal CombatId? CurrentCombatId=new CombatId(1);
        internal CombatHistory History=new();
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
        internal int TurnNumber=1;
        internal PlayerTurnPhase Phase=PlayerTurnPhase.Play;
        internal Player PlayerCombatState;
        internal Player(){PlayerCombatState=this;}
    }
}
namespace MegaCrit.Sts2.Core.Combat.History {
    internal record CombatHistoryEntry {
        internal int Round;
        internal CombatSide Side;
        internal (Player Actor,int Number)[] Turns;
        internal static int PredicateCalls;
        // Mirror the SDK predicate (0x0600616C); do not equate round with turn.
        internal bool HappenedThisTurn(ICombatState state){
            PredicateCalls++;
            if(state.CurrentSide!=Side || state.RoundNumber!=Round)return false;
            foreach(var t in Turns)if(t.Actor.PlayerCombatState?.TurnNumber!=t.Number)return false;
            return true;
        }
    }
    internal class CombatHistory {
        internal IEnumerable<CombatHistoryEntry> Entries=new HistoryList();
    }
    // Fail if a render tick enumerates the full log instead of reading its suffix.
    internal class HistoryList:IReadOnlyList<CombatHistoryEntry> {
        internal List<CombatHistoryEntry> Data=new();
        internal int Reads;
        public int Count=>Data.Count;
        public CombatHistoryEntry this[int index]{get{Reads++;return Data[index];}}
        public IEnumerator<CombatHistoryEntry> GetEnumerator()=>throw new System.NotSupportedException();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
}
namespace MegaCrit.Sts2.Core.Combat.History.Entries {
    internal record DamageReceivedEntry(Creature Dealer,Creature Receiver,DamageResult Result):CombatHistoryEntry;
}
