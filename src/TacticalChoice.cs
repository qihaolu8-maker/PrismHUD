using System;
using System.Linq;

namespace PrismHUD;

// Original model scores and candidate order are never changed. A pick is a
// separate decision with its own rationale, not a new probability.
internal sealed record TacticalChoice(int Index,bool Rescue,TurnLine Line,string Reason)
{
    internal bool Robust {get;init;}
    internal bool Finish {get;init;}
    internal bool Dread {get;init;}
    internal int WorstGain {get;init;}

    internal static TacticalChoice Choose(int mode,TurnStudy plan,double[] scores,int model,bool ending)
    {
        if(mode is <1 or >2 || plan==null || !plan.Hit.Complete || plan.Truncated ||
           (uint)model>=scores.Length || scores.Length<2 ||
           scores.Any(v=>!double.IsFinite(v)||v<0||v>1||v>scores[model]))return null;
        plan.VerifiedFrontiers.TryGetValue(model,out var baseline);
        if(plan.Hit.Level==Danger.Lethal){
            var safe=plan.Rescue;
            if(safe==null || !safe.Verified || safe.Remaining<=0 ||
               !ending && (baseline==null || baseline.Remaining>0 || baseline.Reached>0 ||
                           plan.Hit.Details?.KillCount>0))return null;
            var i=safe.Steps[0].ChoiceIndex;
            if(i==model || (uint)i>=scores.Length)return null;
            return new(i,true,safe,$"自救复核 · {safe.Steps.Length} 步预计余 {safe.Remaining} 血 · 先确认首步");
        }
        if(mode!=2 || ending || baseline==null || baseline.Potions!=0 || baseline.Reached>0)return null;
        int pick=model;
        TurnLine best=baseline;
        foreach(var (i,line) in plan.VerifiedFrontiers){
            if((uint)i>=scores.Length || i==model || scores[i]<.025 || scores[model]-scores[i]>.10000001 ||
               line.Potions!=0 || line.Remaining<=0 || line.Reached>0 ||
               line.Remaining<baseline.Remaining || line.Damage<baseline.Damage || line.Cost>baseline.Cost ||
               line.Stars>baseline.Stars ||
               line.Remaining-baseline.Remaining<3 && line.Damage-baseline.Damage<5)continue;
            if(line.Remaining<best.Remaining || line.Remaining==best.Remaining &&
               (line.Damage<best.Damage || line.Damage==best.Damage && scores[i]<=scores[pick]))continue;
            pick=i;best=line;
        }
        if(pick==model)return null;
        string gain=best.Remaining>baseline.Remaining?$"预计少损 {best.Remaining-baseline.Remaining} 血":
            $"预计多打 {best.Damage-baseline.Damage} 伤害";
        return new(pick,false,best,$"近分择优 · {gain} · 每步重算");
    }

}
