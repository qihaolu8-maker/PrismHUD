using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace PrismHUD;

// One classification rule for both live polling and completed fights.
// Add returns only the output attributable to this player's side of the HUD.
internal struct DamageTally
{
    long direct,pet,overkill,peak,taken,blocked;

    internal int Add(Player player,DamageReceivedEntry hit)
    {
        var actor=player.Creature;
        var result=hit.Result;
        // The receiver may already be dead or differ from OriginalTarget.
        if(ReferenceEquals(hit.Receiver,actor)){
            taken+=result.UnblockedDamage;
            blocked+=result.BlockedDamage;
            return 0;
        }
        if(!hit.Receiver.IsEnemy || hit.Dealer is not { } source)return 0;
        int loss=result.UnblockedDamage;
        if(ReferenceEquals(source,actor))direct+=loss;
        else if(ReferenceEquals(source.PetOwner,player))pet+=loss;
        else return 0;
        overkill+=result.OverkillDamage;
        peak=Math.Max(peak,loss);
        return loss;
    }

    internal readonly DamageSummary Summary(int turns)=>new(true,direct+pet,taken,blocked,turns){
        PlayerDealt=direct,PetDealt=pet,Overkill=overkill,PeakHit=peak
    };
}

// CombatHistory is an append-only list until Clear. Poll on the main thread;
// no hooks or copies of the combat history, and no strong references to a run.
internal sealed class CombatTotals
{
    internal const int Batch=2048;
    readonly WeakReference<ICombatState> battle=new(null);
    readonly WeakReference<Creature> hero=new(null);
    readonly WeakReference<CombatHistoryEntry> tail=new(null);
    readonly WeakReference<CombatHistoryEntry> turnAnchor=new(null);
    CombatId? id;
    int cursor,observed;
    DamageTally tally;
    long turnDealt;

    void ClearTotals()
    {
        tally=default;turnDealt=0;
        turnAnchor.SetTarget(null);
    }

    internal void Reset()
    {
        id=null;cursor=observed=0;ClearTotals();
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
            ClearTotals();
        }
        if(count!=observed || !continues){
            observed=count;
            tail.SetTarget(count>0?rows[count-1]:null);
        }
        bool playerSide=state.CurrentSide==CombatSide.Player && state.RoundNumber>0 && hand.TurnNumber>0;
        // The history predicate checks both side/round and player turn numbers.
        // Recheck one previous hit even on idle polls: extra turns need not
        // advance the round, and a turn change need not append any new entries.
        if(turnDealt>0 && (!playerSide || !turnAnchor.TryGetTarget(out var anchor) ||
            !anchor.HappenedThisTurn(state)))turnDealt=0;
        if(cursor<count){
            int end=cursor+Math.Min(Batch,count-cursor);
            for(;cursor<end;cursor++){
                if(rows[cursor] is not DamageReceivedEntry hit)continue;
                int loss=tally.Add(player,hit);
                if(loss>0 && playerSide && hit.HappenedThisTurn(state)){
                    if(turnDealt==0)turnAnchor.SetTarget(hit);
                    turnDealt+=loss;
                }
            }
            if(cursor<count)return default; // never display a partial sum
        }
        bool playing=playerSide && hand.Phase==PlayerTurnPhase.Play && !cm.IsStarting &&
            !cm.IsEnemyTurnStarted && !cm.EndingPlayerTurnPhaseOne && !cm.EndingPlayerTurnPhaseTwo;
        return tally.Summary(hand.TurnNumber) with {
            TurnReady=playing,TurnDealt=playing?turnDealt:0
        };
    }
}
