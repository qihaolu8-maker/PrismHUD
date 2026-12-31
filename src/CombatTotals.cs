using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace PrismHUD;

// CombatHistory is an append-only list until Clear. Poll on the main thread;
// no hooks or copies of the combat history, and no strong references to a run.
internal sealed class CombatTotals
{
    internal const int Batch=2048;
    readonly WeakReference<ICombatState> battle=new(null);
    readonly WeakReference<Creature> hero=new(null);
    readonly WeakReference<CombatHistoryEntry> tail=new(null);
    CombatId? id;
    int cursor,observed;
    long dealt,taken,blocked;

    internal void Reset()
    {
        id=null;cursor=observed=0;dealt=taken=blocked=0;
        battle.SetTarget(null);hero.SetTarget(null);tail.SetTarget(null);
    }

    internal DamageSummary Read(Player player)
    {
        var cm=CombatManager.Instance;
        if(!cm.IsInProgress || cm.IsEnding || cm.CurrentCombatId is not CombatId active ||
           player?.Creature is not Creature actor || actor.CombatState is not ICombatState state ||
           !state.IsLiveCombat() || player.PlayerCombatState is not { } hand ||
           cm.History.Entries is not IReadOnlyList<CombatHistoryEntry> rows){
            Reset();return default;
        }
        int count=rows.Count;
        bool sameBattle=id==active && battle.TryGetTarget(out var last) && ReferenceEquals(last,state);
        bool continues=observed<=count && (observed==0 ||
            tail.TryGetTarget(out var prior) && ReferenceEquals(prior,rows[observed-1]));
        if(!sameBattle || !continues || !hero.TryGetTarget(out var owner) || !ReferenceEquals(actor,owner)){
            // A clear and refill can occur between polls, even to the same length.
            // Also skip any unprocessed prefix from a previous battle during backfill.
            cursor=!sameBattle && continues?observed:0;
            id=active;battle.SetTarget(state);hero.SetTarget(actor);
            dealt=taken=blocked=0;
        }
        if(count!=observed || !continues){
            observed=count;
            tail.SetTarget(count>0?rows[count-1]:null);
        }
        if(cursor<count){
            int end=cursor+Math.Min(Batch,count-cursor);
            for(;cursor<end;cursor++){
                if(rows[cursor] is not DamageReceivedEntry hit)continue;
                var result=hit.Result;
                // UnblockedDamage is actual HP lost; OverkillDamage is separate.
                // The receiver may already be dead or differ from OriginalTarget.
                if(ReferenceEquals(hit.Receiver,actor)){
                    taken+=result.UnblockedDamage;
                    blocked+=result.BlockedDamage;
                }else if(hit.Receiver.IsEnemy && hit.Dealer is { } source &&
                    (ReferenceEquals(source,actor) || ReferenceEquals(source.PetOwner,player))){
                    dealt+=result.UnblockedDamage;
                }
            }
            if(cursor<count)return default; // never display a partial sum
        }
        return new DamageSummary(true,dealt,taken,blocked,hand.TurnNumber);
    }
}
