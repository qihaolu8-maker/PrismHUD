using System;
using System.Collections.Generic;
using System.Text;

namespace PrismHUD;

// One action's immediate costs only. The current end-turn forecast describes
// a different decision, and must not be charged for these explosions.
internal sealed record BlastReport(int Count,long Explosion,long Spent,long Loss,int? Remaining,
    bool Uncertain,bool Review,bool Stale,string Summary)
{
    internal string Caution=>Review?Summary:null;
    internal string Short=>Remaining is int hp?$"行动后约 {hp} 血":"爆炸待核";
}

internal static class BlastRisk
{
    static readonly BlastReport Changed=new(0,0,0,0,null,true,true,true,"爆炸目标或动作已改变，请重新核对");
    // Consent is bound to the actual configuration, not just the summed
    // explosion value: a second foe can have the same amount as the first.
    internal static string Signature(BlastInput state)
    {
        var s=new StringBuilder();
        s.Append(state.Hp).Append(':').Append(state.Block).Append(':').Append(state.SelfDamage)
            .Append(':').Append(state.HpCost).Append(':').Append(state.All).Append(':').Append(state.Potion)
            .Append(':').Append(state.Uncertain).Append(':').Append(state.Damage).Append(':').Append(state.Hits);
        foreach(var t in state.Targets)
            s.Append('|').Append(t.Id).Append(':').Append(t.Hp).Append(':').Append(t.Block)
                .Append(':').Append(t.Slippery).Append(':').Append(t.Explosive).Append(':').Append(t.Vulnerable)
                .Append(':').Append(t.Uncertain).Append(':').Append(t.Cap);
        return s.ToString();
    }

    internal static BlastReport Evaluate(BlastInput state)
    {
        if(state==null)return null;
        if(state.Hp<=0 || state.Block<0 || state.HpCost<0 || state.SelfDamage<0 ||
           state.Targets is not {Length:>0 and <=64})return Changed;
        bool unsafeDamage=state.Uncertain || state.Damage is <=0 or >100000 || state.Hits is <1 or >100 ||
            !state.All && state.Targets.Length!=1;
        var seen=new HashSet<uint>();
        long sum=0;
        int count=0;
        bool uncertain=false;
        foreach(var t in state.Targets){
            if(t==null || !seen.Add(t.Id) || t.Hp<=0 || t.Block<0 || t.Hp>int.MaxValue-t.Block ||
               t.Slippery<0 || t.Explosive<0 || t.Cap<0)return Changed;
            if(t.Explosive==0)continue;
            if(unsafeDamage || t.Uncertain){
                // Upper bound only. Do not turn a random, modified or
                // unidentified hit into a certain kill or a safe result.
                uncertain=true;
            }else{
                var step=new HandStep(0,t.Name,0,0,state.Damage,0,0,t.Name,t.Hp+t.Block,
                    Hits:state.Hits,TargetBlock:t.Block,Slippery:t.Slippery,Cap:t.Cap);
                if(step.HitTarget(true,step.Endurance,!state.Potion && t.Vulnerable,out _)!=step.Endurance)continue;
            }
            count++;sum+=t.Explosive;
        }
        if(count==0)return null;
        long impact=sum+state.SelfDamage;
        long spent=Math.Min(state.Block,impact);
        long loss=impact-spent+state.HpCost;
        bool review=loss>=state.Hp;
        int? left=uncertain?null:(int)Math.Max(0,state.Hp-loss);
        string cost=state.SelfDamage!=0 || state.HpCost!=0?$" + 自伤 {(long)state.SelfDamage+state.HpCost}":"";
        string detail=uncertain?$"爆炸待核 · 最多 {sum} 点{cost}":$"爆炸 ×{count} · 共 {sum} 点{cost}";
        return new(count,sum,spent,loss,left,uncertain,review,false,
            detail+(review?" · 可能致命，先核对":uncertain?" · 按上限估计":$" · 耗盾 {spent}"));
    }
}
