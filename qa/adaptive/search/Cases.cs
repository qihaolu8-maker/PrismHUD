using System;
using System.Diagnostics;
using System.Linq;

namespace PrismHUD;

public static class BranchCases
{
    public static int Run()
    {
        int checks=0;
        void Check(bool value,string reason){
            if(!value)throw new InvalidOperationException(reason);checks++;
        }
        var hit=new Threat(35,75,2,6,14,1,1,0,true){Turn=4};
        HandStep Attack(int i,int damage=6,int cost=1,int hp=200)=>
            new(i,"同名牌",cost,0,damage,0,8,"同名目标",hp,Verified:true,ChoiceIndex:i);
        HandStep Guard(int i,int block=5,int cost=1)=>
            new(i,"防御",cost,0,0,block,-1,"",0,Verified:true,ChoiceIndex:i);
        BranchSearch Search(params HandStep[] moves)=>BranchSearch.Build(hit,0,moves,6);

        // Compare the full three-ply frontier with the existing implementation,
        // not a restatement of the new ranking in the assertions.
        var actions=new[]{Attack(3),Guard(1),Attack(7,11,2),Guard(4,9,2),Attack(15,4,0)};
        foreach(int gap in new[]{0,6,13,17})
        foreach(int energy in new[]{2,3,4}){
            var situation=hit with{Incoming=gap,Energy=energy};
            var original=new TurnStudy(situation,4,0,actions,3);
            var preview=BranchSearch.Build(situation,0,actions,3,3);
            Check(!preview.Truncated && preview.Count==original.Frontiers.Count,"same three-ply roots");
            foreach(var pair in original.Frontiers){
                var a=pair.Value;var b=preview.ForChoice(pair.Key);
                Check(b!=null && a.Remaining==b.Remaining && a.Loss==b.Loss && a.Damage==b.Damage &&
                    a.Cost==b.Cost && a.Potions==b.Potions && a.Stars==b.Stars,"short search agreement");
            }
        }
        var six=new[]{Guard(1),Attack(3),Guard(2),Attack(7,9),Attack(4,8),Guard(6)};
        var longPlan=Search(six);
        Check(longPlan.Depth==6 && !longPlan.Truncated && longPlan.Seen==6*32,"six-step subset exploration");
        Check(longPlan.Lines.All(l=>l is {Remaining:35,Damage:23,Loss:0,Cost:6,Block:15,Verified:true}
            && l.Steps.Length==6 && l.Steps.Select(s=>s.Slot).Distinct().Count()==6),"six steps and exact entities");
        Check(new TurnStudy(hit,4,0,six,6).Results[0].Damage<23,"longer search finds additional damage");
        Check(longPlan.Recommend([1,3,6])==null,"equivalent continuations let AI decide");
        Check(Search(six.Reverse().ToArray()).Lines.Select(l=>l.Route).SequenceEqual(longPlan.Lines.Select(l=>l.Route)),
            "input order independent");
        six[0]=default;
        longPlan.Lines[0].Steps[0]=default;
        longPlan.ForChoice(1).Steps[0]=default;
        Check(longPlan.ForChoice(1).Steps[0].Block==5,"defensive snapshots");

        var strong=Attack(3,15,6);var weak=Attack(9,6,6);var defend=Guard(2,12,6);
        var retry=Search(weak,strong,defend);
        Check(retry.Recommend([9,3])==3 && retry.Recommend([3,9,2])==2,"ranking restricted to allowed alternatives");
        Check(retry.Recommend([3])==null && retry.Recommend([3,3])==null && retry.Recommend([3,88])==null &&
            retry.ForChoice(88)==null,"no forced or missing indices");
        Check(Search(strong with{Verified=false},weak).Recommend([3,9])==null,"unknown effect blocks comparison");
        Check(Search(strong with{Endurance=13},weak with{Endurance=13}).Recommend([3,9])==null,"no kill promotion");
        Check(Search(strong,weak,strong).Count==2,"identical records deduplicated");
        Check(Search(strong,strong with{ChoiceIndex=4}).Count==0,"ambiguous indices on same entity");
        Check(Search(strong,weak with{ChoiceIndex=3}).Count==0,"conflicting choice index");
        Check(Search(strong,weak with{Endurance=10}).Count==0,"conflicting target HP");
        Check(Search(strong,weak with{Vulnerable=true}).Count==0,"conflicting target vulnerability");
        var one=Attack(0,7,1,6);
        Check(Search(one,Guard(1)).ForChoice(0) is {Steps.Length:1,Reached:1,Damage:6,Loss:12},
            "all targets gone: no subsequent cards or fake mitigation");
        var other=one with{ChoiceIndex=1,Target=11};
        var two=hit with{EnemyCount=2};
        var pairPlan=BranchSearch.Build(two,0,[one,other,one with{Slot=2,ChoiceIndex=2}],6);
        Check(pairPlan.ForChoice(0).Steps.Length==1 && pairPlan.ForChoice(1) is {Reached:2,Damage:12},"one physical card, two targets");
        Check(BranchSearch.Build(two,0,[one,other with{Cost=2}],6).Count==0,"price conflict");
        var cost=Attack(1) with{Stars=2};
        var bottle=Guard(1,13,0) with{ChoiceIndex=2,Potion=true};
        var effects=BranchSearch.Build(hit,2,[cost,bottle,Attack(63) with{Stars=1}],6);
        Check(effects.ForChoice(1) is {Stars:2,Potions:1,Damage:6,Steps.Length:2},"star budget, slot 63, same slot potion");
        Check(effects.Recommend([1,2])==null,"no potion approval");
        Check(BranchSearch.Build(hit,2,[cost,bottle],0).Lines.Single() is {Potions:1,Steps.Length:1},"zero card cap");
        var heal=bottle with{Heal=10,Block=0};
        var hpCost=Attack(1) with{HpCost=35};
        var restored=Search(hpCost,heal);
        Check(restored.Count==1 && restored.Seen==2 && restored.ForChoice(2) is {Steps.Length:1,Remaining:33},
            "HP-cost move legal only after healing; preserve the safer stopping point");
        Check(Search(heal with{Heal=99}).Lines.Single().Remaining==63,"heal cap");
        var setup=Attack(2,1) with{AppliesVulnerable=true};var strike=Attack(4,5) with{Hits=2};
        Check(Search(strike,setup).ForChoice(2) is {Damage:15,Verified:false} &&
            Search(strike,setup).ForChoice(4).Damage==11,"per-hit rounding and effect order");
        var branch=Search(Guard(0,3),strike,setup);
        Check(branch.ForChoice(0).Damage==15 && branch.Seen==15,"ordered continuations retained");
        var danger=hit with{Incoming=40};
        Check(BranchSearch.Build(danger,0,[defend,weak],6).Recommend([2,9])==null,"lethal never promoted");
        var extra=hit with{Details=new(12,0,0,0,0,true)};
        Check(BranchSearch.Build(extra,0,[defend,weak],6).Lines.All(x=>x.Remaining==0&&!x.Verified),"extra lethal preserved");
        var modifier=hit with{Details=new(21,0,0,0,0,false)};
        Check(BranchSearch.Build(modifier,0,[defend,weak],6).ForChoice(2) is {Loss:21,Verified:false},"unknown modifier retained");
        foreach(var unsafeHit in new[]{hit with{Unreadable=1},hit with{UpdatingIntent=true},hit with{RespawnFading=true},
            hit with{PracticeTurns=1},hit with{PlayerTurn=false},hit with{HP=80},hit with{Incoming=-1},hit with{Block=-1}})
            Check(BranchSearch.Build(unsafeHit,0,actions,6).Count==0,"invalid threat");
        foreach(var s in new[]{strong with{Slot=-1},strong with{Slot=64},strong with{Hits=101},strong with{Cost=7},
            strong with{Stars=-1},strong with{Damage=int.MaxValue},strong with{Endurance=0},strong with{ChoiceIndex=-1}})
            Check(Search(s).Seen==0,"invalid action");

        var crowded=Enumerable.Range(0,48).Select(i=>Attack(i,1,0)).ToArray();
        Check(Search(crowded[..7]).Truncated==false,"card cap prevents seventh play");
        var deep=BranchSearch.Build(hit,0,crowded[..7],7,500);
        Check(deep.Truncated && deep.Depth==6 && deep.Recommend([0,1])==null,"depth truncation visible");
        var overflow=Search(crowded.Append(Attack(48)).ToArray());
        Check(overflow.Truncated && overflow.Seen==0 && overflow.Checks==0,"row cap rejects excess");
        var max=hit with{HP=int.MaxValue,MaxHP=int.MaxValue,Energy=int.MaxValue,Block=int.MaxValue};
        var huge=BranchSearch.Build(max,int.MaxValue,[Attack(1,100000,int.MaxValue,int.MaxValue) with{Hits=100,Stars=int.MaxValue},
            Attack(2,1,1,int.MaxValue) with{Stars=1}],int.MaxValue);
        Check(huge.Lines.All(x=>x.Steps.Length==1) && huge.ForChoice(1).Damage==10000000,"large resource values do not wrap");
        var stress=Search(crowded);
        Check(stress.Count==48 && stress.ForChoice(47)!=null && stress.Truncated &&
            stress.Checks<=BranchSearch.MaxChecks && stress.Seen<=BranchSearch.MaxSeen,"budget covers all first steps");
        var timer=Stopwatch.StartNew();
        for(int i=0;i<4;i++)Search(crowded);
        Console.WriteLine($"Bounded 48-choice probe: {stress.Checks} checks / {stress.Seen} states, 4 runs {timer.Elapsed.TotalMilliseconds:0.00} ms");
        return checks;
    }
}
