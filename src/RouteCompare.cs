using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Preview-only, never a replacement for TacticalChoice or a permission to act.
// The SDK side must bind this evidence to the same study and live actors.
internal readonly record struct FinishTarget(int Id,int HP,int Block);
internal sealed record FinisherCheck(TurnStudy Study,int RemainingCards,FinishTarget[] Targets,HandStep[] Direct);
internal enum FinishState { Unknown,NotFound,Estimate,BaseCovered }
internal sealed record RouteOption(string Style,TurnLine Line);

internal sealed record RouteCompare(RouteOption[] Routes,FinishState Finish,TurnLine FinishLine)
{
    internal string Caption=>Finish switch{
        FinishState.BaseCovered=>"已核对基础伤害可覆盖全场血盾 · 不保证击杀",
        FinishState.Estimate=>"估算可达全场血盾 · 击杀条件未核实",
        FinishState.NotFound=>"已比较路线中未找到全场达线 · 不代表无解",
        _=>"信息不足 · 暂不判断斩杀"
    };

    // For a HUD that already has a study. No simulation and no slot/name lookup.
    internal static TurnLine ForChoice(TurnStudy study,int index)=>
        index>=0 && study is {Truncated:false} && study.Frontiers.TryGetValue(index,out var line) &&
        line.Steps[0].ChoiceIndex==index?line:null;

    internal static RouteCompare Build(TurnStudy study,FinisherCheck proof=null)
    {
        if(study==null || !study.Hit.Complete || study.Seen==0)return new([],FinishState.Unknown,null);
        // 3 style winners, at most 48 normal + 48 verified first actions and
        // one rescue. Never insert or reorder anything in the original menus.
        var pool=study.Results.Concat(study.Frontiers.Values).Concat(study.VerifiedFrontiers.Values)
            .Append(study.Rescue).Where(r=>r!=null).Distinct().ToArray();
        var options=new List<RouteOption>(3);
        void Choose(string style,TurnLine line){
            if(line==null)return;
            int i=options.FindIndex(o=>Equivalent(o.Line,line));
            if(i<0)options.Add(new(style,line));
            else options[i]=options[i] with{Style=options[i].Style+" / "+style};
        }
        Choose("稳防",study.Results[0]);
        Choose("强攻",study.Results[1]);
        // Saving resources must not select a lethal pass, nor prioritize a
        // zero-cost but useless defensive action over a useful attack.
        var economy=pool.Where(r=>r.Remaining>0 && (r.Damage>0 || r.Remaining>study.Hit.Remaining))
            .OrderBy(r=>r.Potions).ThenBy(r=>r.Cost).ThenBy(r=>r.Stars)
            .ThenByDescending(r=>r.Remaining).ThenByDescending(r=>r.Damage)
            .ThenByDescending(r=>r.Verified).ThenBy(r=>r.Steps.Length).FirstOrDefault();
        Choose("省资源",economy);
        var routes=options.ToArray();
        var hit=study.Hit;
        if(study.Truncated || hit.RespawnFading || hit.UpdatingIntent || hit.PracticeTurns>0 ||
           hit.Turn!=study.Turn || study.Turn<=0 || proof!=null&&!ReferenceEquals(proof.Study,study))
            return new(routes,FinishState.Unknown,null);

        var estimate=pool.Where(r=>r.Reached==hit.EnemyCount &&
                (proof==null || r.Steps.Length-r.Potions<=proof.RemainingCards) && CoversTargets(r,hit.EnemyCount))
            .OrderBy(r=>r.Potions).ThenBy(r=>r.Cost).ThenBy(r=>r.Steps.Length).FirstOrDefault();
        bool plain=hit.Loss==Math.Max(0,hit.Incoming-hit.Block) && hit.Details?.Lethal!=true;
        if(proof!=null && plain){
            if(!TryCheck(study,proof,pool,out var line))return new(routes,FinishState.Unknown,null);
            if(line!=null)return new(routes,FinishState.BaseCovered,line);
            if(estimate==null)return new(routes,FinishState.NotFound,null);
        }
        return estimate==null?new(routes,FinishState.Unknown,null):new(routes,FinishState.Estimate,estimate);
    }

    static bool Equivalent(TurnLine a,TurnLine b)=>
        ReferenceEquals(a,b) || a.Verified==b.Verified && a.Remaining==b.Remaining &&
        a.Loss==b.Loss && a.Damage==b.Damage && a.Reached==b.Reached &&
        a.Steps.Length==b.Steps.Length && a.Steps.All(s=>b.Steps.Contains(s));

    static bool CoversTargets(TurnLine line,int enemies)
    {
        // "Reached" alone can be misleading if stale rows for the same id
        // carry different endurance. Never add isolated per-foe maxima.
        var groups=line.Steps.Where(s=>s.Target>=0).GroupBy(s=>s.Target).ToArray();
        return groups.Length==enemies && groups.All(g=>g.All(s=>s.Endurance==g.First().Endurance)) &&
            groups.Sum(g=>(long)g.First().Endurance)==line.Damage;
    }

    // The existing planner deliberately does not remove predicted incoming
    // attacks after a kill. A defensive frontier can therefore hide an all-hit
    // sequence. Check just independently certified pure attacks here, for the
    // open preview only. No proc, draw, potion, HP payment or 1.5x assumption.
    static bool TryCheck(TurnStudy study,FinisherCheck proof,TurnLine[] pool,out TurnLine best)
    {
        best=null;
        if(proof.Targets is not {Length:>=1 and <=3} foes || foes.Length!=study.Hit.EnemyCount ||
           proof.Direct is not {Length:>=1 and <=48} steps || proof.RemainingCards<1)return false;
        var armor=new Dictionary<int,int>();
        foreach(var foe in foes)
            if(foe.Id<0 || foe.HP<=0 || foe.Block<0 || foe.Block>int.MaxValue-foe.HP ||
               !armor.TryAdd(foe.Id,foe.HP+foe.Block))return false;
        var seen=new HashSet<int>();
        foreach(var s in steps){
            if(!s.Verified || s.ChoiceIndex<0 || !seen.Add(s.ChoiceIndex) ||
               !s.Valid(study.Hit.Energy,study.Stars) || s.Potion || s.Vulnerable || s.AppliesVulnerable ||
               s.Block!=0 || s.Heal!=0 || s.HpCost!=0 || s.Damage==0 ||
               !armor.TryGetValue(s.Target,out var need) || s.Endurance!=need ||
               !study.VerifiedFrontiers.TryGetValue(s.ChoiceIndex,out var checkedLine) ||
               checkedLine.Steps[0]!=s || ForChoice(study,s.ChoiceIndex)?.Steps[0]!=s)return false;
        }
        // No new sequence can exceed the planner's observed card cap.
        int limit=Math.Min(3,Math.Min(proof.RemainingCards,pool.Max(r=>r.Steps.Length-r.Potions)));
        var source=steps.OrderBy(s=>s.ChoiceIndex).ToArray();
        var path=new HandStep[limit];
        TurnLine found=null;
        // Pure single-target damage commutes. At most C(48,1)+C(48,2)+C(48,3).
        void Visit(int start,int depth,ulong slots,int energy,int stars,int total,int cleared){
            if(depth==limit || foes.Length-cleared>limit-depth)return;
            for(int i=start;i<source.Length;i++){
                var step=source[i];
                ulong bit=1UL<<step.Slot;
                int left=armor[step.Target];
                if(left<=0 || (slots&bit)!=0 || step.Cost>study.Hit.Energy-energy ||
                   step.Stars>study.Stars-stars)continue;
                int damage=Math.Min(left,step.Damage*step.Hits);
                int cost=energy+step.Cost,starsUsed=stars+step.Stars;
                int count=cleared+(left==damage?1:0);
                path[depth]=step;
                if(count==foes.Length){
                    if(found==null || cost<found.Cost || cost==found.Cost &&
                       (starsUsed<found.Stars || starsUsed==found.Stars && depth+1<found.Steps.Length)){
                        found=new TurnLine(path[..(depth+1)],cost,starsUsed,0,total+damage,
                            study.Hit.Loss.Value,count){Verified=true,Remaining=study.Hit.Remaining.Value};
                    }
                    continue;
                }
                armor[step.Target]=left-damage;
                Visit(i+1,depth+1,slots|bit,cost,starsUsed,total+damage,count);
                armor[step.Target]=left;
            }
        }
        Visit(0,0,0,0,0,0,0);
        best=found;
        return true;
    }
}
