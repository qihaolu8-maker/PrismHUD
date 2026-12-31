using System;
using System.Linq;

namespace PrismHUD;
public static class CompareCases
{
    public static int Run()
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
        var hit=new Threat(40,70,0,2,10,1,1,0,true){Turn=4};
        HandStep Attack(int slot,int value,int life=20,int enemy=11,int cost=1)=>
            new(slot,"打击",cost,0,value,0,enemy,"同名敌人",life,Verified:true,ChoiceIndex:slot);
        var guard=new HandStep(1,"防御",2,0,0,10,-1,"",0,Verified:true,ChoiceIndex:1);
        TurnStudy Study(params HandStep[] options)=>new(hit,hit.Turn,0,options);
        var a=Attack(2,8,cost:2);var b=Attack(3,5);
        var plan=Study(a,guard,b);
        var originals=plan.Results.ToArray();
        var front=plan.Frontiers.ToArray();
        var before=plan.Seen;
        var compare=RouteCompare.Build(plan);
        Check(compare.Routes.Length==3,"distinct choices");
        Check(compare.Routes[0] is {Style:"稳防",Line.Remaining:40},"guard first");
        Check(compare.Routes[1] is {Style:"强攻",Line.Damage:8},"strong attack");
        Check(compare.Routes[2] is {Style:"省资源",Line.Cost:1,Line.Damage:5},"lower cost");
        Check(compare.Finish==FinishState.Unknown && compare.FinishLine==null,"no proof != no solution");
        Check(RouteCompare.ForChoice(plan,3)?.Steps[0].Slot==3 &&
            RouteCompare.ForChoice(plan,-1)==null && RouteCompare.ForChoice(plan,10000)==null,"exact choice link");
        Check(compare.Routes.Select(x=>x.Line.Route).SequenceEqual(RouteCompare.Build(Study(guard,b,a)).Routes
            .Select(x=>x.Line.Route)),"offer order invariant");
        Check(plan.Seen==before && plan.Results.SequenceEqual(originals) && plan.Frontiers.SequenceEqual(front),
            "does not change search or auto results");
        Check(RouteCompare.Build(null).Finish==FinishState.Unknown &&
            RouteCompare.Build(Study()).Routes.Length==0,"empty data");
        Check(RouteCompare.Build(Study(a)).Routes is [{Style:"稳防 / 强攻 / 省资源"}],"one route merged");
        var clone=b with{Slot=4,ChoiceIndex=4};
        Check(RouteCompare.Build(Study(b,clone)).Routes.Length==2,"spare energy alternative");
        var single=Attack(0,6,6);
        var known=Study(single);
        var proof=new FinisherCheck(known,1,[new(11,5,1)],[single]);
        Check(RouteCompare.Build(known) is {Finish:FinishState.Estimate,FinishLine.Damage:6},"unverified board");
        Check(RouteCompare.Build(known,proof) is {Finish:FinishState.BaseCovered,FinishLine:{Damage:6,Reached:1}},"exact base amount includes shield");
        Check(RouteCompare.Build(Study(single),proof).Finish==FinishState.Unknown,"separate identical study");
        void Unverified(FinisherCheck invalid,string test)=>Check(
            RouteCompare.Build(known,invalid).Finish!=FinishState.BaseCovered,test);
        Unverified(proof with{Targets=[new(11,6,1)]},"mismatched current HP and block");
        Unverified(proof with{Targets=[new(11,0,6)]},"dead target");
        Unverified(proof with{Targets=[new(11,int.MaxValue,7)]},"overflow");
        Unverified(proof with{Targets=[new(10,6,0)]},"different target identity");
        Unverified(proof with{RemainingCards=0},"no remaining play");
        Unverified(proof with{Direct=[]},"no certified steps");
        Unverified(proof with{Direct=[single,single]},"duplicate action index");
        Unverified(proof with{Direct=[single with{Damage=7}]},"unmatched proof row");
        foreach(var changed in new[]{
            single with{Vulnerable=true},single with{AppliesVulnerable=true},single with{Verified=false},
            single with{HpCost=1},single with{Heal=1},single with{Potion=true},single with{Block=1},
            single with{ChoiceIndex=-1},single with{Stars=1},single with{Cost=3}}){
            var preview=Study(changed);
            Check(RouteCompare.Build(preview,proof with{Study=preview,Direct=[changed]}).Finish!=FinishState.BaseCovered,
                "unsafe modifier or missing offer "+changed);
        }
        var vuln=Attack(2,4,6) with{Vulnerable=true};
        Check(RouteCompare.Build(Study(vuln)).Finish==FinishState.Estimate,"1.5x is not a proof");
        var x=Attack(0,6,12);var y=Attack(1,6,12);
        var one=new TurnStudy(hit,4,0,[x,y],1);
        var exact=new FinisherCheck(one,3,[new(11,12,0)],[x,y]);
        Check(RouteCompare.Build(one,exact).Finish==FinishState.NotFound,"no exceeding planner card cap");
        var two=Study(x,y);
        Check(RouteCompare.Build(two,exact with{Study=two,RemainingCards=1}).Finish==FinishState.NotFound,
            "honor updated play limit");
        Check(RouteCompare.Build(two,exact with{Study=two}).Finish==FinishState.BaseCovered,"two legal hits");
        hit=hit with{EnemyCount=2};
        var other=Attack(0,6,6,12) with{ChoiceIndex=1};
        var alias=Study(single,other);
        var both=new FinisherCheck(alias,3,[new(11,5,1),new(12,4,2)],[single,other]);
        Check(RouteCompare.Build(alias,both).Finish==FinishState.NotFound,"one physical card, two target options");
        other=other with{Slot=1};
        var pair=Study(other,single);
        var pairProof=both with{Study=pair,Direct=[other,single]};
        var cleared=RouteCompare.Build(pair,pairProof);
        Check(cleared is {Finish:FinishState.BaseCovered,FinishLine:{Damage:12,Reached:2,Cost:2}},
            "same-name enemies both covered");
        Check(cleared.FinishLine.Steps[0].ChoiceIndex==0 && pairProof.Direct[0]==other,
            "stable order without mutating evidence");
        Check(RouteCompare.Build(pair,pairProof with{Targets=[new(11,6,0),new(11,6,0)]}).Finish!=FinishState.BaseCovered,
            "duplicate combat IDs");
        var expensive=other with{Cost=2};
        var poor=Study(single,expensive);
        Check(RouteCompare.Build(poor,pairProof with{Study=poor,Direct=[single,expensive]}).Finish==FinishState.NotFound,
            "energy cap");
        var starOne=single with{Stars=1};var starTwo=other with{Stars=1};
        var starved=new TurnStudy(hit,4,1,[starOne,starTwo]);
        Check(RouteCompare.Build(starved,pairProof with{Study=starved,Direct=[starOne,starTwo]}).Finish==FinishState.NotFound,
            "star cap");
        hit=hit with{EnemyCount=1,HP=8};
        var forced=Study(x,y,guard with{Slot=2,Cost=1,ChoiceIndex=2});
        var fin=RouteCompare.Build(forced,exact with{Study=forced});
        Check(forced.Results[1].Damage==6 && fin is {Finish:FinishState.BaseCovered,FinishLine:{Reached:1,Loss:10,Remaining:0}},
            "find printed coverage even if survival-frontiers exclude it; never erase pending damage");
        Check(fin.Routes.All(o=>o.Line.Remaining>0) && fin.Caption.Contains("不保证"),"no suicidal promotion or promise");
        var lethal=Study(single);
        Check(RouteCompare.Build(lethal,proof with{Study=lethal}).FinishLine.Remaining==0,"pending lethal stays lethal");
        hit=hit with{HP=40};
        foreach(var bad in new[]{hit with{UpdatingIntent=true},hit with{Unreadable=1},hit with{PlayerTurn=false},
            hit with{RespawnFading=true},hit with{PracticeTurns=1},hit with{Turn=0},
            hit with{Details=new Projection(17,0,0,0,1,false)},hit with{Details=new Projection(10,0,0,0,1,true)}}){
            var incomplete=new TurnStudy(bad,4,0,[single]);
            Check(RouteCompare.Build(incomplete,proof with{Study=incomplete}).Finish!=FinishState.BaseCovered,
                "unsupported forecast "+bad.Level);
        }
        var many=Enumerable.Range(0,49).Select(i=>Attack(i,1,4,cost:0)).ToArray();
        var truncated=Study(many);
        Check(RouteCompare.Build(truncated) is {Finish:FinishState.Unknown,FinishLine:null} &&
            RouteCompare.ForChoice(truncated,0)==null,"truncation");
        var stress=Study(many[..48]);
        var bounded=new TurnStudy(hit,4,0,many[..48],firstOnly:21);
        Check(bounded.Seen==1+47+47*46 && bounded.Frontiers.Count==1 &&
            bounded.Frontiers[21].Steps.SequenceEqual(stress.Frontiers[21].Steps),
            "fixed root does not explore alternative first moves or change its result");
        Check(new TurnStudy(hit,4,0,[single],firstOnly:100).Seen==0,
            "no continuation is inferred for an absent choice");
        var missing=RouteCompare.Build(stress,new FinisherCheck(stress,48,[new(11,4,0)],many[..48]));
        Check(missing.Finish==FinishState.NotFound && missing.Caption.Contains("不代表无解") &&
            missing.Routes.Length<=3 && stress.Seen==48+48*47+48*47*46,"bounded depth, no automatic changes");
        return checks+ProofCases.Run();
    }
}
