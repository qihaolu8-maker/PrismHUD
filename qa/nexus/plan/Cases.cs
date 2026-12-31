using System;
using System.Diagnostics;
using System.Linq;

namespace PrismHUD;

public static class PlanProbe
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string title){if(!ok)throw new Exception(title);n++;}
        var weak=new HandStep(1,"setup",1,0,5,0,2,"same",50,AppliesVulnerable:true,Verified:true,ChoiceIndex:7);
        var swipe=new HandStep(0,"swipe",1,0,3,0,2,"same",50,Hits:3,Verified:true,ChoiceIndex:5);
        var block=new HandStep(2,"block",1,0,0,6,-1,"",0,Verified:true,ChoiceIndex:14);
        var hit=new Threat(37,80,0,3,11,2,2,0,true);
        TurnStudy Plan(params HandStep[] actions)=>new(hit,1,0,actions);
        var s=Plan(swipe,weak,block);
        Check(s.Seen==15,"3 steps enumerate 3 singles, 6 pairs and 6 triples");
        Check(s.Results[1].Damage==17 && s.Results[1].Steps[0].Slot==1,"debuff precedes attack; round each hit down");
        Check(Plan(block,weak,swipe).Results[1].Route==s.Results[1].Route,"offer order does not determine the winner");
        Check(s.Frontiers[5].Damage==14 && s.Frontiers[7].Damage==17,"unfavorable first move still represented");
        Check(!s.Frontiers[7].Verified && s.VerifiedFrontiers[7].Damage==5,"vulnerable estimate cannot reach verified ranking");
        Check(Plan(weak,swipe with{Target=1}).Results[1].Damage==14,"same-name target cannot inherit vulnerable");
        Check(Plan(swipe with{Vulnerable=true}).Results[1].Damage==12,"already vulnerable");
        Check(Plan(weak with{Vulnerable=true},swipe).Results[1].Damage==19,"debuff cannot stack its multiplier");
        Check(Plan(weak,swipe with{Potion=true}).Results[1].Damage==14,"bottle is not an attack card");
        Check(Plan(swipe,swipe with{Target=1,ChoiceIndex=8}).Seen==2,"one physical card, two alternatives");
        Check(Plan(swipe with{Endurance=7},weak with{Endurance=7}).Results[1].Damage==7,"do not overcount overkill");
        Check(Plan(swipe with{Stars=1},block with{Cost=4},weak with{Hits=0}).Seen==0,"invalid or unaffordable");

        hit=new Threat(30,91,0,2,56,1,1,0,true);
        var ward=block with{Block=14};
        var vial=new HandStep(2,"flask",0,0,0,13,-1,"",0,Potion:true,Verified:true,ChoiceIndex:16);
        var exact=Plan(ward,vial);
        Check(exact.Rescue is { Remaining:1, Verified:true, Potions:1 } &&
            exact.Rescue.Steps.Length==2,"30/91, incoming 56: same-number bottle and card combine");
        Check(Plan(ward,vial with{Block=12}).Rescue==null,"zero HP is not survival");
        Check(Plan(ward,vial with{Verified=false}).Rescue==null,"unknown potion effect");
        Check(Plan(ward,vial with{ChoiceIndex=-1}).Rescue==null,"no verified live bottle index");
        Check(Plan(ward,vial with{ChoiceIndex=14}).Frontiers.Count==0,"ambiguous live index");
        Check(Plan(ward,vial with{Block=0,Heal=13}).Rescue?.Remaining==1,"known immediate heal");
        Check(Plan(ward with{Block=28},vial).Rescue?.Potions==0,"avoid spending a potion when defense suffices");
        Check(Plan(ward with{Block=28,HpCost=1}).Rescue==null,"HP-cost cards require manual consideration");
        Check(Plan(ward with{Block=60,HpCost=30}).Seen==0,"paying lethal HP is not legal");
        Check(Plan(swipe with{Endurance=4}).Results[1].Loss==56 && Plan(swipe with{Endurance=4}).Rescue==null,
            "an estimated kill cannot remove pending damage");
        Check(Plan(ward with{Block=27,Cost=2},swipe with{Damage=100}).Results[1].Remaining==1,"all styles prioritize survival");
        Check(new TurnStudy(hit,1,0,new[]{ward,vial},0).Bottles==1 &&
            new TurnStudy(hit,1,0,new[]{ward,vial},0).Rescue==null,"no cards left does not block potions");
        Check(new TurnStudy(hit,1,0,new[]{ward,vial},1).Rescue!=null,"one card and one potion within limit");
        Check(new TurnStudy(hit,1,0,new[]{ward,ward with{Slot=3,ChoiceIndex=8}},1).Rescue==null,"respect remaining play limit");
        Check(new TurnStudy(hit with{MaxHP=31},1,0,new[]{ward,vial with{Heal=99,Block=0}}).Rescue==null,"cap healing");
        Check(new TurnStudy(hit with{Unreadable=1},1,0,new[]{ward,vial}).Seen==0,"hidden intent");
        Check(new TurnStudy(hit with{Details=new Projection(67,1,0,0,0,true)},1,0,new[]{ward,vial}).Rescue==null,
            "nonstandard projected damage cannot be cancelled");
        Check(new TurnStudy(hit with{Incoming=2,Details=new Projection(2,1,0,0,0,true)},1,0,new[]{ward,vial}).Rescue==null,
            "special lethal flag overrides visible arithmetic");
        Check(Plan(ward with{Slot=63},ward with{Slot=0,ChoiceIndex=8}).Rescue!=null,"slot 63 not aliased");

        var many=Enumerable.Range(0,49).Select(i=>ward with{Slot=i,Cost=0,ChoiceIndex=i}).ToArray();
        long alloc=GC.GetAllocatedBytesForCurrentThread();var watch=Stopwatch.StartNew();
        var stress=Plan(many[..48]);watch.Stop();
        Console.WriteLine($"Stress probe only: {stress.Seen} lines in {watch.Elapsed.TotalMilliseconds:F2} ms; {GC.GetAllocatedBytesForCurrentThread()-alloc} allocated bytes");
        Check(stress.Seen==48+48*47+48*47*46 && stress.Frontiers.Count==48,"bounded enumeration covers every root");
        var truncated=Plan(many);
        Check(truncated.Truncated && truncated.Seen==stress.Seen && truncated.Rescue==null && truncated.Frontiers.Count==0,
            "no automatic reranking on an incomplete search");
        return n;
    }
}
