using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class RobustCases
{
    // The original input becomes unreadable after the initial search.
    sealed class Menu(HandStep[] steps):IReadOnlyList<HandStep>
    {
        public int Reads;
        public int Count=>steps.Length;
        public HandStep this[int i]=>Reads++==i?steps[i]:throw new Exception("menu read twice");
        public IEnumerator<HandStep> GetEnumerator()=>throw new Exception("unexpected enumeration");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    public static int Run()
    {
        int tests=0;
        void Check(bool ok,string reason){
            if(!ok)throw new Exception(reason);
            tests++;
        }
        var hit=new Threat(40,50,2,1,10,1,1,0,true){Turn=1};
        var guard=new HandStep(0,"guard",1,0,0,8,-1,"",0,Verified:true,ChoiceIndex:17);
        var hitCard=new HandStep(1,"attack",1,0,6,0,7,"enemy",30,Verified:true,ChoiceIndex:3);
        var shield=new HandStep(0,"shield",0,0,0,20,-1,"",0,Potion:true,Verified:true,ChoiceIndex:31);
        var blood=new HandStep(63,"heal",0,0,0,0,-1,"",0,Potion:true,Heal:8,Verified:true,ChoiceIndex:22);
        Horizon Source(Threat h,params HandStep[] steps)=>Horizon.Build(h,0,steps,6);
        Robust Read(Threat h,params HandStep[] steps)=>Robust.Compare(Source(h,steps));
        int[] Hp(RobustRow row)=>row.Replies.Select(r=>r.Remaining).ToArray();

        var plain=Robust.Compare(Source(hit,guard,hitCard with{Endurance=4}),3);
        Check(plain is {Preferred:0,Routes:2,Rows.Length:2,Truncated:false} &&
            plain.Rows[0] is {ChoiceIndex:17,Survived:3,Worst:20,Spent:0,Damage:0,Verified:true,Tied:false} &&
            Hp(plain.Rows[0]).SequenceEqual([30,25,20]),"three pressures over one guard");
        Check(ReferenceEquals(plain.Rows[1],plain.Model) &&
            plain.Model is {ChoiceIndex:3,Damage:4,Worst:12,First:{Reached:1,Remaining:32}} &&
            Hp(plain.Model).SequenceEqual([22,17,12]),"exact model index; lethal hit never waives incoming");
        Check(Robust.Compare(Source(hit,guard,hitCard),99) is {Preferred:-1,Model:null,Rows.Length:2},
            "missing model row does not alias a sorted offset or choice");
        Check(Read(hit,guard,hitCard) is {Model:null,Preferred:0},"model not required for independent comparison");
        Check(Read(hit,guard) is {Rows.Length:1,Routes:1,Preferred:-1},"single opening, not a contest");
        var damageFirst=Read(hit with{Block=10},hitCard,guard);
        Check(damageFirst.Rows[0] is {ChoiceIndex:3,Damage:6} && damageFirst.Preferred==0,
            "output breaks a genuine tie after safety and resources");
        var targetTie=Read(hit with{EnemyCount=2},hitCard with{Target=99,ChoiceIndex=9},hitCard);
        Check(targetTie.Preferred<0 && targetTie.Rows.Length==2 && targetTie.Routes==2 &&
            targetTie.Rows[0].ChoiceIndex==3 && targetTie.Rows.All(r=>r.First.Steps.Length==1),
            "different targets are not duplicates; a stable display order cannot break a tie");
        var permutations=Read(hit with{Energy=2},guard,hitCard);
        Check(permutations is {Preferred:-1,Routes:2} && permutations.Rows.All(r=>r.First.Steps.Length==2),
            "same totals, two physical orders");

        // Under low pressure using both bottles now looks best. Under +10,
        // saving the shield for later is better. Never splice the three
        // independent winning HP values [26,21,18] into an impossible line.
        var variable=hit with{HP=30,MaxHP=40,Incoming=12};
        var menu=new Menu([hitCard,shield,blood]);
        var source=Horizon.Build(variable,0,menu,6);
        var options=source.Options;
        int checks=options.Checks,seen=options.Seen;
        var comparison=Robust.Compare(source,3);
        var model=comparison.Model;
        var steady=options.Lines(3)[0].Line;
        Check(steady is {Potions:2,Remaining:38} &&
            source.Simulate("guard",steady,12).Best.Remaining==26 &&
            source.Simulate("guard",steady,22).Best.Remaining==16,"control: one aggressive potion sequence");
        Check(model is {Style:"留药",Spent:1,Survived:3,Worst:18,First:{Potions:0,Remaining:20}} &&
            Hp(model).SequenceEqual([20,20,18]) && model.Replies.All(r=>r.Bottle==shield),
            "one complete first-turn sequence for every pressure");
        Check(comparison.Routes==options.Openings.Sum(o=>options.Lines(o.ChoiceIndex).Count(l=>l.EquivalentTo<0)) &&
            comparison.Routes>comparison.Rows.Length,"count unique lines per actual opening");
        foreach(var row in comparison.Rows){
            Check(options.Lines(row.ChoiceIndex).Any(l=>l.Line.Steps.SequenceEqual(row.First.Steps)),
                "not a synthetic first-turn sequence");
            for(int i=0;i<3;i++){
                var answer=row.Replies[i];
                Check(answer==source.Simulate(row.Style,row.First,variable.Incoming+i*5).Best &&
                    (answer?.Bottle is not HandStep used || !row.First.Steps.Any(s=>s.Potion && s.Slot==used.Slot)),
                    "reuse production pressure math; do not reuse a bottle");
            }
        }
        model.First.Steps[0]=default;
        model.Replies[0]=null;
        comparison.Rows[0]=null;
        var copy=Robust.Compare(source,3);
        Check(copy.Model.First.Steps[0]==hitCard && copy.Model.Replies[0].Remaining==20 &&
            menu.Reads==3 && options.Checks==checks && options.Seen==seen,"no live reread; output isolated from source");

        var small=shield with{Block=5};
        var tiedRoutes=Robust.Compare(Source(hit,hitCard,small),3);
        Check(tiedRoutes.Model.Tied && tiedRoutes.Preferred<0 && tiedRoutes.Model.Spent==1,
            "two different continuations spend the same shield now or later");
        var tiedBottles=Robust.Compare(Source(hit with{Block=10},hitCard,small,
            small with{Slot=1,ChoiceIndex=32}),3);
        Check(tiedBottles.Model.Tied && tiedBottles.Preferred<0 && tiedBottles.Model.Spent==1 &&
            tiedBottles.Model.First.Potions==0,"interchangeable bottles do not grant a recommendation");
        var none=Read(hit with{HP=5,Block=0,Incoming=14},guard,hitCard);
        Check(none.Preferred<0 && none.Rows.All(r=>r.Survived==0 && r.Worst==0 && r.Replies.Length==3 &&
            r.Replies.All(answer=>answer==null)),"no resurrection on the second turn");
        for(int i=1;i<=2;i++){
            var partial=Read(hit with{HP=8+i*5},guard,hitCard);
            Check(partial.Preferred<0 && partial.Rows[0].Survived==i && partial.Rows[0].Worst==0,
                "partial coverage shown but never preferred");
        }

        Horizon Budget(Threat h,HandStep[] steps,int reserve,bool noPotions,int offered)=>
            new(h,BranchSearch.Compare(h,0,steps,6,reserve:reserve,noPotions:noPotions),offered);
        var two=hit with{Energy=2};
        var heavy=hitCard with{Slot=2,ChoiceIndex=11,Cost=2,Damage=30};
        var filtered=Budget(two,[guard,hitCard,heavy,shield],1,true,2);
        var strict=Robust.Compare(filtered,3,true,1);
        Check(strict is {Reserve:1,NoPotions:true,Hit.Energy:2,Rows.Length:2,Preferred:0} &&
            strict.Rows.All(r=>r.Spent==0 && r.First.Cost==1 && r.Replies.All(a=>a.Bottle==null)),
            "independent budgets cover both turns, without reducing live energy");
        var spare=Robust.Compare(Budget(two,[guard with{Cost=0},hitCard,shield],2,true,1),null,true,2);
        Check(spare.Rows.Length==1 && spare.Rows[0].First.Cost==0 && spare.Reserve==2,"leave two energy");
        var onlyDrink=Robust.Compare(Budget(hit,[guard,shield],1,false,1),31,false,1);
        Check(onlyDrink.Model is {First.Potions:1,Spent:1} && onlyDrink.Model.Replies.All(a=>a.Bottle==null),
            "a spent slot is gone next turn");
        Check(Robust.Compare(Source(hit,guard,shield),null,true).Rows.Length==0 &&
            Robust.Compare(Source(hit,guard,hitCard),null,false,1).Rows.Length==0,"reject mismatched budgets");
        Check(Robust.Compare(filtered,null,true,-1).Rows.Length==0 &&
            Robust.Compare(filtered,null,true,3).Rows.Length==0,"invalid budget");
        Check(Robust.Compare(Budget(hit,[guard,shield],1,true,0),null,true,1)
            is {Rows.Length:0,Preferred:-1},"no legal opening in this budget");
        var zeroCost=new[]{guard with{Cost=0},hitCard with{Cost=0}};
        Check(Robust.Compare(Budget(hit,zeroCost,2,true,2),3,true,2)
            is {Rows.Length:2,Preferred:-1},"can't claim to have reserved more than is available");
        Check(Robust.Compare(new Horizon(hit,Source(hit,guard,hitCard).Options,3))
            is {Rows.Length:2,Preferred:-1},"actual modelling gap, not deliberate filtering");
        Check(Read(hit,guard,hitCard with{Verified=false}).Preferred==-1 &&
            Read(hit,guard,hitCard,shield with{Verified=false}).Preferred==-1,"unverified effects stay conditional");
        Check(Read(hit with{Details=new Projection(12,0,9,0,0,false)},hitCard,guard)
            is {Preferred:-1,Rows.Length:2},"forecast discrepancy");
        var hidden=Read(hit with{Details=new Projection(8,0,9,0,0,true)},hitCard,guard);
        Check(hidden.Preferred<0 && hidden.Rows.All(row=>row.First.Remaining==0),"opaque lethal flag");
        var dread=Robust.Compare(Source(hit with{InDread=true,EndDamage=3,EndLoss=4},guard,hitCard),17);
        Check(dread.Preferred<0 && dread.Model.First.Remaining==33 && dread.Model.Worst==13,
            "end costs apply this turn and are not predicted for the next");
        foreach(var h in new[]{Threat.Waiting,hit with{UpdatingIntent=true},hit with{Unreadable=1},
            hit with{RespawnFading=true},hit with{PracticeTurns=1},hit with{UnclearDread=true},hit with{EndLoss=-1},
            hit with{EndDamage=-1},hit with{DreadLimit=-1},hit with{Incoming=int.MaxValue-9}}){
            Check(Read(h,guard,hitCard) is {Preferred:-1,Rows.Length:0},"unavailable pressure or stale read");
        }
        Check(Robust.Compare(null) is {Preferred:-1,Rows.Length:0} &&
            Read(hit) is {Preferred:-1,Rows.Length:0},"missing or empty comparison");
        var wide=Enumerable.Range(0,49).Select(i=>guard with{Slot=i,Cost=0,ChoiceIndex=i}).ToArray();
        var full=Robust.Compare(Horizon.Build(hit,0,wide[..48],1),47);
        Check(full is {Truncated:false,Rows.Length:48,Routes:48,Model.ChoiceIndex:47,Preferred:-1},
            "last legal index present exactly once, even with identical titles");
        Check(Read(hit,wide) is {Truncated:true,Rows.Length:0,Preferred:-1},"never truncate silently at input");
        var capped=Horizon.Build(hit,0,wide[..8],8);
        var preview=Robust.Compare(capped);
        Check(preview is {Truncated:true,Rows.Length:8,Preferred:-1} &&
            preview.Routes<=8*3 && capped.Checks<=BranchSearch.MaxChecks && capped.Seen<=BranchSearch.MaxSeen,
            "at most three retained continuations per opening on the same bounded search");
        var boundary=Read(hit with{Incoming=int.MaxValue-10,Block=int.MaxValue-10},hitCard,guard);
        Check(boundary.Rows[0].Replies[^1] is {Loss:int.MaxValue,Remaining:0} && boundary.Preferred==-1,
            "largest representable pressure remains a loss, never wraps to healing");
        var fatal=Robust.Compare(Source(hit with{HP=3,Incoming=0,InDread=true},
            hitCard with{Explosive=5,Endurance=5},shield),3);
        Check(fatal.Model.First.BlastLoss==3 && fatal.Model.Replies.All(r=>r==null) && fatal.Preferred==-1,
            "a fatal first-step explosion cannot be paid with a later potion");
        return tests;
    }
}
