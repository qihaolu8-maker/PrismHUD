using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Only the pure, display-time search is reusable. ReadTurn, adapter checks,
// the actual choice objects, permissions and final submission stay live.
internal sealed class TempoMemo
{
    sealed record Input(Threat Hit,int Stars,HandStep[] Cards,int Limit,double[] Scores,
        int Model,int End,TacticalChoice Original,int[] Excluded);
    Input snapshot;
    TacticalChoice cached;
    internal bool Reused {get;private set;}

    internal void Clear(){snapshot=null;cached=null;Reused=false;}

    static bool Same(TacticalChoice a,TacticalChoice b){
        if(a==null || b==null)return a==b;
        return a.Line.Steps.AsSpan().SequenceEqual(b.Line.Steps) &&
            (a.Line with{Steps=b.Line.Steps})==b.Line && (a with{Line=b.Line})==b;
    }

    internal TacticalChoice Choose(Threat hit,int stars,List<HandStep> cards,int limit,double[] scores,
        int model,int end,TacticalChoice original,int[] excluded,bool submitting)
    {
        Reused=false;
        if(submitting){
            Clear();
            return RobustPilot.Choose(hit,stars,cards,limit,scores,model,end,original,excluded);
        }
        var old=snapshot;
        if(old!=null && old.Hit==hit && old.Stars==stars && old.Limit==limit &&
           old.Model==model && old.End==end && old.Cards.Length==cards.Count &&
           old.Scores.AsSpan().SequenceEqual(scores) && old.Excluded.AsSpan().SequenceEqual(excluded) &&
           Same(old.Original,original) && cards.SequenceEqual(old.Cards)){
            Reused=true;
            return cached;
        }
        var pick=RobustPilot.Choose(hit,stars,cards,limit,scores,model,end,original,excluded);
        snapshot=new(hit,stars,cards.ToArray(),limit,scores.ToArray(),model,end,original,excluded?.ToArray());
        return cached=pick;
    }
}
