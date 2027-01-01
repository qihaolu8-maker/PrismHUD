using System;
using System.Linq;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class BudgetCases
{
    static int n;
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        n++;
    }
    public static int Run(){
        n=0;
        var hit=new Threat(9,55,0,3,12,2,2,0,true){Turn=4};
        var heavy=new HandStep(2,"重刃",2,1,17,0,1,"A",30,Verified:true,ChoiceIndex:11);
        var heal=new HandStep(2,"回复",0,0,0,0,-1,"",0,Potion:true,Heal:15,Verified:true,ChoiceIndex:37);
        HandStep[] all=[
            heavy,heavy with{Target=2,Enemy="B",ChoiceIndex=19},heal,
            new(1,"防御",1,0,0,6,-1,"",0,Verified:true,ChoiceIndex:24),
            new(3,"沉重打击",1,0,4,0,1,"A",30,AppliesVulnerable:true,ChoiceIndex:32),
            new(4,"偏折",0,0,0,3,-1,"",0,ChoiceIndex:41),
            new(5,"代价",0,0,7,0,2,"B",30,HpCost:2,ChoiceIndex:64)
        ];
        var old=all.ToArray();
        var unconstrained=BranchSearch.Build(hit,1,all,4);
        foreach(int energy in new[]{0,1,2,3})
        foreach(int limit in new[]{0,1,3})
        foreach(int reserve in new[]{0,1,2})
        foreach(bool noPotions in new[]{false,true}){
            var live=hit with{Energy=energy};
            var menu=all.Where(s=>s.Cost<=energy).ToArray();
            int canSpend=Math.Max(0,energy-reserve);
            var expected=BranchSearch.Compare(live with{Energy=canSpend},1,
                menu.Where(s=>s.Cost<=canSpend && (!noPotions || !s.Potion)).ToArray(),limit);
            var preview=BranchSearch.Compare(live,1,menu,limit,reserve:reserve,noPotions:noPotions);
            Check(preview.Openings.SequenceEqual(expected.Openings),"preserve sparse indices and targets");
            Check(preview.Seen==expected.Seen && preview.Checks==expected.Checks &&
                preview.Checks<=BranchSearch.MaxChecks && preview.Seen<=BranchSearch.MaxSeen,"same work bounds");
            foreach(int key in all.Select(s=>s.ChoiceIndex).Append(-1)){
                var result=key<0?preview.Lines():preview.Lines(key);
                var reference=key<0?expected.Lines():expected.Lines(key);
                Check(result.Length==reference.Length,"removed openings cannot show stale paths");
                for(int i=0;i<result.Length;i++){
                    var path=result[i].Line;
                    Check(path.Steps.SequenceEqual(reference[i].Line.Steps) &&
                        path.Remaining==reference[i].Line.Remaining,"replan rather than trim a complete line");
                    Check(path.Steps.Sum(s=>s.Cost)<=canSpend && path.Stars<=1 && path.Steps.Count(s=>!s.Potion)<=limit,
                        "cumulative limits on every style");
                    Check(!noPotions || path.Potions==0 && path.Steps.All(s=>!s.Potion),"no bottle at any depth");
                }
            }
        }
        var after=BranchSearch.Build(hit,1,all,4);
        Check(old.SequenceEqual(all) && hit.Energy==3,"no menu or health edits");
        Check(unconstrained.Seen==after.Seen && unconstrained.Checks==after.Checks &&
            unconstrained.Lines.Select(x=>x.Route).SequenceEqual(after.Lines.Select(x=>x.Route)),"no policy side effect");
        var forced=BranchSearch.Compare(hit,1,[heavy,heal],4,reserve:2,noPotions:true);
        Check(forced.Count==0 && forced.Status.Contains("预算") && forced.Lines().Length==0,"cannot meet constraints");
        Check(BranchSearch.Compare(hit,1,[heal],4,reserve:-1).Count==0,"bad reserve");
        Check(BranchSearch.Compare(hit,1,[heal],4,reserve:3).Count==0,"bad reserve high");
        Check(BranchSearch.Compare(hit,1,[heavy,heal with{ChoiceIndex=11}],4,noPotions:true).Count==0,
            "no hiding conflicts with a filter");
        Check(BranchSearch.Compare(hit with{Unreadable=1},1,all,4,noPotions:true).Count==0,"unknown remains unknown");
        Check(BranchSearch.Compare(hit,1,Enumerable.Repeat(heal,49).ToArray(),4,noPotions:true).Truncated,"input bound before filter");
        var lethal=BranchSearch.Compare(hit,1,[heavy,heal],4,noPotions:true);
        Check(lethal.Lines().All(x=>!x.Survives) && lethal.Count==1,"no silently re-enabling a life-saving potion");

        RunManager.Instance=new();RunSession.State=new();PilotGuard.Moving=false;PilotGuard.Watch.Reset();
        PilotGuard.Screen=NCombatRoom.Instance=new();
        var b=new Bridge();
        var potion=new Choice(ActionKind.UsePotion,new Item("格挡药水",0,0,12,0));
        var guard=new Choice(ActionKind.PlayCard,new Item("防御",0,0,5,2));
        b.Bind(new(DecisionKind.Combat,[potion,guard,new(ActionKind.EndTurn)]));
        b.Advice=potion;b.ReadComparison(100);
        var initial=b.Plans;
        Check(initial.Lead==0 && initial.Options.Count==2,"default includes the potion");
        b.ReadComparison(101,1,true);
        Check(b.Plans is {NoPotions:true,Reserve:1,Lead:null,Options.Count:1} &&
            b.Plans.Hit.Energy==3 && b.Plans.Options.Openings.Single().ChoiceIndex==1,"invalidate cached lead without changing real energy");
        b.Advice=guard;b.ReadComparison(102,1,true);
        Check(b.Plans.Lead==1 && b.Reads==2,"same budget reuses search");
        b.ReadComparison(103,2,true);
        Check(b.Plans.Options.Count==0 && b.Plans.Lead==null && b.Reads==3,"reserve changes inside the throttle");
        b.ReadComparison(104,2,false);
        Check(b.Plans.Options.Openings.Single().Potion && b.Plans.Lead==null,"allow only potion");
        b.ReadComparison(105);
        Check(b.Plans.Lead==1 && b.Plans.Options.Count==2,"restore both resources");
        b.Thinking=true;b.ReadComparison(106,2,true);
        Check(b.Plans is {Options:null,Lead:null,NoPotions:true,Reserve:2},"no stale details across inference");
        b.Thinking=false;b.DuringRead=()=>RunManager.Instance.ActionQueueSet.NextActionId++;
        b.ReadComparison(107,1,true);
        Check(b.Plans.Options==null && b.Plans.Lead==null,"changed queue while reading");
        return n;
    }
}
