using System;
using System.Linq;

namespace PrismHUD;

public static class DreadPlanCases
{
    const string Blast="WaterfallGiantDominion",Slip="VantomDominion",
        Limit="KnowledgeDemonDominion",Hunger="InsatiableDominion",
        Wither="AeonglassDominion",Beckon="SoulFyshDominion";

    static FinishInput Input(string key,FinishEnemy[] foes,params FinishCard[] cards)
    {
        var hit=new Threat(45,75,0,4,foes.Sum(f=>f.Incoming),foes.Length,
            foes.Count(f=>f.Incoming>0),0,true){
            Turn=2,InDread=true,MaxBlast=foes.Max(f=>f.Explosive),Slippery=foes.Any(f=>f.Slippery>0),
            DreadLimit=key==Limit?1:null,EndDamage=key is Hunger or Wither?6:0,EndLoss=key==Beckon?6:0};
        return new(hit,0,6,0,foes,cards,Dominion:key);
    }

    static DreadPlan Plan(FinishInput input,int? model=8)=>
        DreadPlan.Build(input,FinishSearch.Build(input),model);

    public static int Run()
    {
        int n=0;
        void Check(bool ok,string reason){if(!ok)throw new Exception(reason);n++;}
        var danger=new FinishEnemy(9,"toad",21,0,7,Explosive:3);
        var idle=danger with{Id=12,HP=25,Incoming=0};
        var attack=new FinishCard(8,2,"hammer",3,0,9,32);
        var other=attack with{Target=12,ChoiceIndex=17};
        var shield=new FinishCard(13,0,"defend+",1,0,-1,0,Block:8);
        var weak=shield with{Slot=1,ChoiceIndex=8,Block=5};
        var poke=new FinishCard(24,4,"strike",1,0,9,6);
        var doubleHit=poke with{Damage=5,Hits=2};
        var scene=Input(Blast,[idle,danger],attack,other,shield);
        var search=FinishSearch.Build(scene);
        var checks=search.Checks;var seen=search.Seen;
        var actual=DreadPlan.Build(scene,search,8);
        Check(actual is {Complete:true,Tied:false,Truncated:false,Rows.Length:3} &&
            actual.Model is {Index:8,ThreatRemoved:7,Line:{BlastLoss:3,BlastSpent:0,Loss:3,Remaining:42}},
            "the late guard cannot undo the first blast");
        Check(actual.Pick is {Index:13,ThreatRemoved:7,Line:{Steps:[{Block:8},{Target:9}],BlastLoss:0,
            BlastSpent:3,Loss:2,Remaining:43,Cost:4,Damage:21}} && ReferenceEquals(actual.Best,actual.Pick) &&
            actual.Reason.Contains("3 → 0") && actual.Reason.Contains("3 → 2"),
            "pad 8 first; pay 3 shield, then all 7 incoming, never waive defeated intent");
        Check(search.Recommend(8)==null && search.Checks==checks && search.Seen==seen &&
            scene.Cards.SequenceEqual([attack,other,shield]),"Dread uses one search and never mutates the menu");
        var tiedLoss=Plan(Input(Blast,[idle,danger with{Incoming=8}],attack,other,shield));
        Check(tiedLoss.Model.Line.Loss==3 && tiedLoss.Pick is {Index:13,Line:{Loss:3,BlastLoss:0}},
            "same final HP, different immediate HP; not a tie");
        var alone=Input(Blast,[danger],attack,shield);
        var one=Plan(alone);
        Check(one.Model.Line.Cost==3 && one.Pick is {Full:true,Index:13,Line.Cost:4},
            "one extra fee only for a prepended shield over the same definite kill");
        var expensive=Input(Blast,[danger],attack with{Cost=2},shield with{Cost=2});
        Check(Plan(expensive).Pick==null,"not two extra energy");
        var stars=Input(Blast,[danger],attack,shield with{Stars=1}) with{Stars=1};
        Check(Plan(stars).Pick==null,"never add star cost");
        var safe=scene with{Hit=scene.Hit with{Block=3}};
        Check(Plan(safe).Pick==null,"already covered explosion does not justify an override");
        Check(Plan(scene,13).Pick==null && Plan(scene,99) is {Pick:null,Model:null} &&
            Plan(scene,null) is {Best:not null,Pick:null,Model:null},"same or absent actual model choice");
        var anchor=Input(Blast,[idle,danger],attack,other);
        anchor=anchor with{Hit=anchor.Hit with{Energy=3,Block=10}};
        var swap=Plan(anchor,17);
        Check(swap.Pick is {Index:8,ThreatRemoved:7,Line:{Reached:1,Damage:21,BlastLoss:0,Remaining:45}} &&
            swap.Model.Line.Damage==25 && swap.Reason.Contains("换目标"),
            "one physical hammer retargeted to the attacker, even with more overkill");
        Check(Plan(anchor,8).Pick==null,"no downgrade to a less dangerous victim");
        Check(swap.CanPrioritizeBlast(anchor),"eligible same-hit, same-price pair");
        Check(!one.CanPrioritizeBlast(alone) && !actual.CanPrioritizeBlast(scene),
            "the optional exception must never promote a shield or another card");
        var dearer=anchor with{Hit=anchor.Hit with{Block=20,MaxBlast=5},
            Enemies=[idle,danger with{Explosive=5}]};
        var dearerPlan=Plan(dearer,17);
        Check(dearerPlan.Pick is {Line:{Loss:0,BlastSpent:5}} && !dearerPlan.CanPrioritizeBlast(dearer),
            "even if overblocked, the optional exception cannot spend extra shield");
        var miss=anchor with{Enemies=[idle with{HP=36},danger]};
        Check(!Plan(miss,17).CanPrioritizeBlast(miss),"both targets must be in lethal range");
        Check(!Plan(anchor with{Dominion=Slip},17).CanPrioritizeBlast(anchor),
            "an eligibility mismatch cannot be converted into a high-margin change");
        Check(Plan(anchor with{Cards=[attack with{Slot=3},other]},17).Pick==null,
            "not a different card with the same damage");
        var hotter=Input(Blast,[idle,danger with{Explosive=6}],attack,other);
        Check(Plan(hotter,17).Pick==null,"do not retarget to a more damaging explosion");
        var same=Input(Blast,[idle,danger with{Incoming=0,HP=25}],attack,other);
        Check(Plan(same) is {Tied:true,Pick:null},"do not break equal opening scores by slot");
        var chain=new FinishCard(41,3,"all",1,0,-1,32,All:true);
        var multi=Plan(Input(Blast,[idle,danger],chain,shield),41);
        Check(multi.Pick is {Index:13,Full:true,Line:{Reached:2,BlastSpent:6,BlastLoss:0,Loss:5}} &&
            multi.Model.Line.BlastLoss==6,"both explosions paid once, avoid immediate loss");

        var slick=danger with{HP=80,Slippery=1,Explosive=0};
        var slippery=Input(Slip,[slick],attack,poke);
        var light=Plan(slippery);
        Check(light.Pick is {Index:24,Line:{Steps.Length:2,Damage:33,Slipped:1,Cost:4}} &&
            light.Model.Line.Damage==7 && light.Reason.Contains("破滑溜"),
            "light first even for a non-lethal combination; 1+32 vs 1+6");
        Check(Plan(Input(Slip,[slick with{HP=30}],attack,poke)).Pick is {Full:true,Line.Damage:30},
            "same target crosses the threshold");
        Check(Plan(Input(Slip,[slick with{Slippery=2}],attack,doubleHit)).Pick is
            {Index:24,Line:{Slipped:2,Damage:34}},"both layers consumed by smaller hits");
        Check(Plan(Input(Slip,[slick with{Block=6}],attack,poke)).Pick==null,
            "a fully blocked strike does not spend slippery");
        Check(Plan(Input(Slip,[slick with{Slippery=0}],attack,poke)) is {Complete:false,Pick:null},
            "no claim based on an inactive dominion name");

        var plain=danger with{HP=80,Incoming=0,Explosive=0};
        var small=poke with{ChoiceIndex=8,Slot=3};
        var limited=Input(Limit,[plain],small,doubleHit);
        Check(Plan(limited).Pick is {Index:24,Line:{Steps.Length:1,Damage:10}} &&
            Plan(limited).Model.Line.Damage==6,"maximize the remaining single play");
        Check(Plan(limited with{Cards=[small,doubleHit with{Cost=2}]}).Pick==null,"not at greater cost");
        var costlyStar=limited with{Cards=[small,doubleHit with{Stars=1}],Stars=1};
        Check(Plan(costlyStar).Pick==null,"star pressure protected");
        Check(Plan(limited with{Hit=limited.Hit with{DreadLimit=0}}) is {Pick:null,Rows.Length:0} &&
            Plan(limited with{Hit=limited.Hit with{DreadLimit=null}}).Pick==null,
            "no action under zero or unknown Sloth allowance");
        foreach(string domain in new[]{Hunger,Wither}){
            var cost=Input(domain,[plain],weak,shield);
            cost=cost with{Hit=cost.Hit with{Energy=1}};
            var cover=Plan(cost);
            Check(cover.Pick is {Index:13,Line:{Loss:0,Remaining:45}} && cover.Model.Line.Loss==1,
                "visible blockable end cost even without attacks");
            Check(Plan(cost with{Hit=cost.Hit with{Block=7}}).Pick==null,"already covered end cost");
            Check(Plan(cost with{Cards=[small,shield]}).Pick==null,"do not replace attack output with passive block");
            Check(Plan(cost with{Hit=cost.Hit with{EndDamage=0}}).Pick==null,"zero end charge");
        }
        var piercing=Input(Beckon,[plain with{HP=25},plain with{Id=12,HP=21,Incoming=5}],attack,other);
        var readOnly=Plan(piercing);
        Check(readOnly is {Pick:null,Complete:true} && readOnly.Best.ThreatRemoved==5 &&
            readOnly.Status.Contains("穿盾失血 6"),"never retarget under unavoidable end loss");
        foreach(string domain in new[]{Slip,Limit,Hunger,Wither,Beckon,"TestSubjectDominion","",null})
            Check(Plan(scene with{Dominion=domain}) is {Complete:false,Pick:null},"do not mix dominion keys");
        foreach(var incomplete in new[]{scene with{Complete=false},scene with{Enemies=[idle,danger with{Verified=false}]},
            scene with{Enemies=[idle with{Explosive=0},danger]},
            scene with{Enemies=[idle,danger with{Revives=true}]},scene with{Cards=[attack,other,shield with{Verified=false}]},
            scene with{Hit=scene.Hit with{MaxBlast=9}},scene with{Hit=scene.Hit with{Slippery=true}},
            scene with{Hit=scene.Hit with{EndLoss=3}},scene with{Hit=scene.Hit with{DreadLimit=2}},
            scene with{Hit=scene.Hit with{EndDamage=4}},scene with{Hit=scene.Hit with{UnclearDread=true}},
            scene with{Hit=scene.Hit with{Unreadable=1}},scene with{Hit=scene.Hit with{InDread=false}},
            scene with{Hit=scene.Hit with{HP=28}},scene with{Hit=scene.Hit with{HP=7}},
            scene with{Hit=scene.Hit with{Details=new Projection(7,0,8,32,1,true)}}})
            Check(Plan(incomplete).Pick==null,"stale, untrusted, lethal or heavy pressure");

        foreach(var stale in new[]{scene with{Strength=1},scene with{Weak=true},scene with{Stars=2},
            scene with{CardLimit=3},scene with{Hit=scene.Hit with{Block=1}},scene with{Dominion=Slip},
            scene with{Enemies=[idle,danger with{HP=20}]},scene with{Cards=[attack,shield,other]},
            scene with{Complete=false}})
            Check(DreadPlan.Build(stale,search,8) is {Rows.Length:0,Pick:null},"a different snapshot cannot use this search");
        Check(DreadPlan.Build(null,search).Pick==null && DreadPlan.Build(scene,null).Pick==null,"no stale fallback");
        actual.Pick.Line.Steps[0]=default;
        Check(DreadPlan.Build(scene,search,8).Pick.Line.Steps[0].ChoiceIndex==13,"UI receives independent copies");
        var many=Enumerable.Range(0,8).Select(i=>shield with{ChoiceIndex=i,Slot=i,Cost=0}).ToArray();
        var broad=Input(Hunger,[plain],many) with{CardLimit=8};
        Check(Plan(broad,0) is {Truncated:true,Pick:null},"incomplete search may be viewed, not acted on");
        return n;
    }
}
