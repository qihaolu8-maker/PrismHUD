using System.Collections;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace MegaCrit.Sts2.Core.Combat {
    internal readonly record struct CombatId(int Value);
    internal interface ICombatState { bool IsLiveCombat(); }
    internal class Battle:ICombatState {
        internal bool Live=true;
        public bool IsLiveCombat()=>Live;
    }
    internal class CombatManager {
        internal static CombatManager Instance=new();
        internal bool IsInProgress=true,IsEnding;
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
        internal Player PlayerCombatState;
        internal Player(){PlayerCombatState=this;}
    }
}
namespace MegaCrit.Sts2.Core.Combat.History {
    internal record CombatHistoryEntry;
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
