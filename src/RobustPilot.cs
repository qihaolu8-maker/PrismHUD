using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Return a separate first-card choice or abstain. The SDK boundary owns
// permissions, current identities, and the recheck immediately before play.
internal static class RobustPilot
{
    internal static TacticalChoice Choose(Threat hit,int stars,IReadOnlyList<HandStep> cards,int cardLimit,
        double[] scores,int model,int endIndex,TacticalChoice original=null,int[] excludedPotions=null)
    {
        if(original is {Rescue:true} || !hit.Complete || hit.Turn<=0 || hit.Attacks<=0 ||
           hit.UpdatingIntent || hit.RespawnFading || hit.PracticeTurns!=0 || hit.InDread ||
           hit.DreadLimit.HasValue || hit.EndDamage!=0 || hit.EndLoss!=0 || hit.Slippery || hit.MaxBlast!=0 ||
           hit.Details is not {Lethal:false,KillCount:0} projection || projection.Loss!=hit.DirectLoss() ||
           projection.Loss<=0 || projection.Loss>=hit.HP || projection.MinLoss<0 || projection.MinLoss>projection.Loss ||
           projection.BlockReach<0 || projection.DamageReach<0 || stars<0 || cardLimit<=0 ||
           cards is not {Count:>=2 and <=18} || scores is not {Length:>=2 and <=64} ||
           (uint)model>=scores.Length || endIndex< -1 || endIndex>=scores.Length || model==endIndex ||
           scores.Length!=cards.Count+(endIndex>=0?1:0)+(excludedPotions?.Length??0) ||
           scores.Any(v=>!double.IsFinite(v) || v<0 || v>1 || v>scores[model]))return null;

        // Keep actual decision indices. Never close a gap by assigning it
        // to a neighbouring card, or by treating an unknown action as zero.
        var used=new bool[scores.Length];
        if(endIndex>=0)used[endIndex]=true;
        if(excludedPotions!=null)foreach(int i in excludedPotions){
            if((uint)i>=used.Length || i==model || used[i])return null;
            used[i]=true;
        }
        bool Near(int i)=>i!=model && scores[i]>=.025 && scores[model]-scores[i]<=.10000001;
        bool alternative=false;
        var moves=new HandStep[cards.Count];
        for(int n=0;n<moves.Length;n++){
            var card=moves[n]=cards[n];
            int i=card.ChoiceIndex;
            if((uint)i>=used.Length || used[i] || !card.Verified || card.Potion ||
               !card.Valid(hit.Energy,stars) || card.Reactive || card.HpCost!=0 || card.Heal!=0 ||
               card.AppliesVulnerable || card.Vulnerable ||
               card.Target>=0 && card.Damage*card.Hits>=card.Endurance)return null;
            used[i]=true;
            alternative|=Near(i);
        }
        if(!alternative)return null;

        // Exactly one bounded search. Compare the same physical sequence
        // under each of the three pressures, with no bottle on either turn.
        var options=BranchSearch.Compare(hit,stars,moves,cardLimit,noPotions:true);
        if(options.Truncated || options.Count!=moves.Length)return null;
        var result=Robust.Compare(new Horizon(hit,options,moves.Length),model,noPotions:true);
        if(result.Preferred<0 || result.Model is not {Verified:true,Tied:false} prior ||
           result.Rows.Any(row=>row.First.Reached!=0 || row.Spent!=0))return null;
        var pick=result.Rows[result.Preferred];
        var line=pick.First;
        var baseline=prior.First;
        if(!Near(pick.ChoiceIndex) || line.Remaining<=baseline.Remaining || line.Damage<baseline.Damage ||
           line.Cost>baseline.Cost || line.Stars>baseline.Stars || line.Loss<projection.MinLoss)return null;

        // Nothing later in the preview is queued. Even this first action
        // alone must not trade away output, block, energy or stars.
        var first=line.Steps[0];var before=baseline.Steps[0];
        if(first.Cost>before.Cost || first.Stars>before.Stars || first.Block<before.Block ||
           first.Damage*first.Hits<before.Damage*before.Hits)return null;
        for(int i=0;i<3;i++)
            if(pick.Replies[i] is not {Remaining:>0} next || prior.Replies[i] is not { } old ||
               next.Remaining<=old.Remaining)return null;

        // Respect an existing recommendation. The sole relaxation to the
        // normal 3 HP / 5 damage threshold is crossing zero in a pressure
        // scenario, not an excuse to replace a rescue or ignore a lethal turn.
        if(original!=null && (original.Index!=pick.ChoiceIndex || original.Line is not { } accepted ||
            !line.Steps.AsSpan().SequenceEqual(accepted.Steps) || (accepted with{Steps=line.Steps})!=line))return null;
        if(line.Remaining-baseline.Remaining<3 && line.Damage-baseline.Damage<5 && prior.Worst!=0)return null;
        return new(pick.ChoiceIndex,false,line,$"稳健首步 · 三档均占优 · 最差 {prior.Worst} → {pick.Worst} 血"){
            WorstGain=pick.Worst-prior.Worst};
    }
}
