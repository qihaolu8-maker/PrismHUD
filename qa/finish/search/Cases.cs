using System;
using System.Linq;

namespace PrismHUD;

public static class FinishCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var subject=new FinishEnemy(7,"enemy",59,0,12);
        var bash=new FinishCard(8,0,"bash+",2,0,7,10,ApplyVulnerable:true);
        var hammer=new FinishCard(3,1,"hammer+",3,0,7,42);
        var strike=new FinishCard(1,2,"strike",1,0,7,6);
        var power=new FinishCard(5,3,"strength",1,0,-1,0,Strength:2);
        var twin=new FinishCard(12,4,"twin",1,0,7,5,Hits:2);
        var guard=new FinishCard(16,5,"guard",1,0,-1,0,Block:8);
        FinishInput Table(FinishEnemy[] foes,params FinishCard[] cards)=>new(
            new Threat(50,80,0,5,foes.Sum(f=>f.Incoming),foes.Length,1,0,true){Turn=2},
            0,6,0,foes,cards);
        FinishSearch Single(FinishEnemy target,params FinishCard[] cards)=>FinishSearch.Build(Table([target],cards));
        var initial=Table([subject],hammer,bash);
        var engine=FinishSearch.Build(initial);
        Check(engine is {Complete:true,Truncated:false,Tied:false,Rows.Length:2,Depth:2} &&
            engine.Best is {Index:8,Verified:true,Full:true,ThreatRemoved:12,
                Line:{Damage:59,Remaining:38,Loss:12,Cost:5,Reached:1}},"10 then 63 reaches 59, never waive 12");
        Check(engine.ForChoice(3) is {Full:false,ThreatRemoved:0} &&
            engine.Recommend(3)?.Line.Steps is [{ChoiceIndex:8,Vulnerable:false},{ChoiceIndex:3,Vulnerable:true}],
            "42 then 10 is insufficient; real skill order and IDs retained");
        Check(engine.Recommend(8)==null && engine.ForChoice(1)==null && engine.Recommend(-1)==null,
            "not a request to replay the same or an absent model action");
        Check(initial.Cards.SequenceEqual([hammer,bash]),"input order intact");
        engine.Best.Line.Steps[0]=default;
        engine.Rows[0].Line.Steps[1]=default;
        engine.Recommend(3).Line.Steps[0]=default;
        initial.Cards[1]=strike;initial.Enemies[0]=subject with{HP=999};
        Check(engine.ForChoice(8).Line.Steps is [{ChoiceIndex:8},{ChoiceIndex:3}],
            "live menu and UI arrays cannot mutate the retained line");

        var tight=subject with{HP=15,Block=2};
        var baseBash=bash with{Damage=8};
        var exact=Single(tight,baseBash,strike);
        Check(exact.Recommend(1) is {Line.Damage:17,Full:true},"enemy block before HP; exact threshold");
        Check(!Single(tight with{Block=3},baseBash,strike).Best.Full,"one point short");
        Check(!Single(tight with{Artifact=1},baseBash,strike).Best.Full,"artifact prevents vulnerability");
        var debuff=baseBash with{Damage=0,Cost=0,ChoiceIndex=9,Slot=6};
        var removed=Single(tight with{Artifact=1},debuff,baseBash,strike);
        Check(removed.Best.Full && removed.Best.Line.Steps.Length==3,"one artifact consumes one application");
        var setup=Single(subject with{HP=14},power,twin);
        Check(setup.Recommend(12) is {Index:5,Full:true,Line.Damage:14} &&
            setup.Best.Line.Steps[1] is {Damage:7,Hits:2},"strength applies once to each later packet");
        var plus=FinishSearch.Build(Table([subject with{HP=16}],power,twin) with{Strength=1});
        Check(plus.Best.Full && plus.Best.Line.Damage==16,"starting and acquired strength stack");
        Check(!FinishSearch.Build(Table([subject with{HP=1}],strike) with{Strength=-7}).Best.Full,
            "negative strength cannot heal or injure");
        var weak=FinishSearch.Build(Table([subject with{HP=4}],strike) with{Weak=true});
        Check(weak.Best is {Verified:true,Full:true,Line.Damage:4},"weak rounds per packet");
        var rounding=FinishSearch.Build(Table([subject with{HP=12,Vulnerable=true}],strike with{Damage=5},guard)
            with{Weak=true});
        Check(!rounding.Complete && rounding.Recommend(16)==null,"ambiguous mixed rounding is not authorization");

        var hitThree=twin with{Hits=3,Damage=10};
        var barrier=subject with{HP=5,Block=10,Slippery=1,Cap=4};
        var capped=Single(barrier,hitThree);
        Check(capped.Best is {Full:true,Line:{Damage:15,Slipped:1}},
            "first packet pays block only, then slippery 1, then capped 4");
        Check(!Single(barrier with{HP=6},hitThree).Best.Full,"cannot hit past cap");
        Check(Single(subject with{HP=3,Block=8,Cap=4},strike with{Damage=10}).Best.Line.Damage==10,
            "apply the cap only to what penetrates");
        Check(!Single(subject with{HP=10,Cap=9},hammer).Best.Full,"one heavy hit cannot pass a nine-point cap");
        Check(Single(subject with{HP=10,Cap=9},twin).Best.Full,"cap resets each hit");
        Check(!Single(subject with{HP=3,Slippery=2},twin).Best.Full,"two slippery charges limit both hits");
        var revive=Single(subject with{Revives=true,HP=10},hammer,strike);
        Check(revive.Best is {Full:false,ThreatRemoved:0,Line.Reached:0} &&
            revive.Recommend(1)==null && !revive.Complete,"revival is not a kill");

        var other=subject with{Id=21,HP=6,Incoming=0};
        var foe=subject with{HP=6,Incoming=10};
        var second=strike with{ChoiceIndex=20,Target=21};
        var two=Table([other,foe],second,strike);
        var aim=FinishSearch.Build(two);
        Check(aim.Recommend(20) is {Index:1,Full:false,ThreatRemoved:10,
            Line:{Remaining:40,Reached:1,Steps:[{Target:7}]}},"one physical card, prioritize the attacker");
        Check(aim.ForChoice(20).Line.Steps.Length==1 && aim.Recommend(1)==null,
            "do not play another target row of the same physical card");
        var tied=FinishSearch.Build(Table([other with{Incoming=10},foe],second,strike));
        Check(tied.Tied && tied.Recommend(20)==null,"equal target benefit is not broken by ID");
        var stronger=FinishSearch.Build(Table([other with{Incoming=4},foe],second,strike));
        Check(stronger.Recommend(20)?.ThreatRemoved==10 && stronger.Recommend(1)==null,
            "strictly better threat removal, not mere kill count");
        var fork=FinishSearch.Build(Table([other with{Incoming=4},foe],second,strike,
            strike with{Slot=3,ChoiceIndex=22}));
        Check(fork.ForChoice(20).Full && fork.Recommend(20)==null,
            "compare against the model's whole continuation, not just its first victim");
        var costly=FinishSearch.Build(Table([other with{Incoming=4},foe with{Explosive=1}],second,strike));
        Check(costly.Best.ThreatRemoved==10 && costly.Recommend(20)==null,
            "do not spend extra health for a more dangerous kill");
        var harmless=Single(other,second,guard with{Cost=5});
        Check(harmless.Recommend(16) is {Full:true,ThreatRemoved:0},"complete clear beats no kill even with idle intent");
        var last=Single(subject with{HP=6},strike,guard with{Cost=5});
        Check(last.Recommend(16) is {Full:true,Line:{Steps.Length:1,Loss:12,Remaining:38}},
            "take an exact clean one-card finish over unnecessary guard but never discount the forecast");
        Check(Single(subject with{HP=6,Explosive=1},strike,guard with{Cost=5}).Recommend(16)==null,
            "no damage trade for reactive kills");
        var both=FinishSearch.Build(Table([other,foe],second with{Slot=0},strike));
        Check(both.Tied && both.Best.Full && both.Recommend(20)==null,"equivalent full-clear orders tie");
        var group=new FinishCard(23,8,"all",1,0,-1,4,Hits:2,All:true);
        var now=FinishSearch.Build(Table([other,foe],second with{Slot=0},strike,group));
        Check(!now.Tied && now.Best is {Index:23,Full:true,Line:{Reached:2,Steps.Length:1}} &&
            now.Recommend(20)==null,"fewest actions first, but do not override another full clear");
        var spray=FinishSearch.Build(Table([other with{Block=1},foe with{HP=5,Slippery=1}],group));
        Check(spray.Best is {Full:true,Line:{Damage:12,Slipped:1}},"separate shields and layers in multi-target packets");
        var clap=new FinishCard(33,9,"all then vulnerable",1,0,-1,4,ApplyVulnerable:true,All:true);
        var combo=FinishSearch.Build(Table([other with{HP=16},foe with{HP=16}],clap,group));
        Check(combo.Recommend(23) is {Index:33,Full:true,Line.Damage:32},
            "all-target vulnerability applies only after the entire attack");
        var unique=FinishSearch.Build(Table([other,foe],strike,hammer));
        Check(unique.Rows.All(r=>r.Line.Steps.Length==1),"no more actions against a dead target");
        var closer=Single(subject with{HP=6},strike,hammer);
        Check(!closer.Tied && closer.Best is {Index:1,Line.Cost:1},"prefer the cheaper equivalent single hit");

        var blast=Single(foe with{Explosive=7},guard,strike);
        Check(blast.Best is {Index:16,Full:true,Line:{BlastSpent:7,BlastLoss:0,Loss:9,Remaining:41}} &&
            blast.ForChoice(1).Line is {BlastSpent:0,BlastLoss:7,Loss:17,Remaining:33},
            "later block cannot pay an earlier explosion");
        var combined=Table([other with{Explosive=5},foe with{Explosive=9}],group);
        var blasts=FinishSearch.Build(combined with{Hit=combined.Hit with{Block=8}});
        Check(blasts.Best.Line is {BlastSpent:8,BlastLoss:6,Loss:16,Remaining:34},
            "spend initial shield once across both explosions and still charge incoming");
        var fatal=Table([foe with{Explosive=20}],strike,guard);
        var interrupted=FinishSearch.Build(fatal with{Hit=fatal.Hit with{HP=15}});
        Check(interrupted.ForChoice(1) is {Full:false,Line:{Remaining:0,Steps.Length:1}} &&
            interrupted.Recommend(1)==null,"self-lethal explosion is not a full clear or an automatic rescue");
        Check(interrupted.ForChoice(1).Line.BlastLoss==20,"do not clip an impending explosion at current HP");
        var blocked=Table([subject],hammer,bash);
        var lethal=FinishSearch.Build(blocked with{Hit=blocked.Hit with{HP=12}});
        Check(lethal.Best.Full && lethal.Best.Line.Remaining==0 && lethal.Recommend(3)==null,
            "even a complete clear does not waive lethal intent");
        var hidden=FinishSearch.Build(blocked with{Hit=blocked.Hit with{Details=new Projection(12,0,0,0,1,true)}});
        Check(hidden.Best.Line.Remaining==0 && hidden.Recommend(3)==null,"opaque lethal signal retained");
        var mismatch=FinishSearch.Build(blocked with{Hit=blocked.Hit with{Details=new Projection(20,0,0,0,0,false)}});
        Check(mismatch.Best.Line.Remaining==30 && !mismatch.Complete && mismatch.Recommend(3)==null,
            "do not replace the model's unaccounted loss");
        Check(FinishSearch.Build(blocked with{Complete=false}).Recommend(3)==null &&
            Single(subject,bash,hammer with{Verified=false}).Recommend(3)==null &&
            Single(subject with{Verified=false},bash,hammer).Recommend(3)==null,"incomplete or uncertain evidence");
        Check(!FinishSearch.Build(blocked with{CardLimit=1}).Best.Full &&
            !FinishSearch.Build(blocked with{Hit=blocked.Hit with{DreadLimit=1}}).Best.Full &&
            !FinishSearch.Build(blocked with{Hit=blocked.Hit with{Energy=4}}).Best.Full,
            "card, Dread and energy limits are independent");
        var stars=FinishSearch.Build(blocked with{Cards=[hammer with{Stars=1},bash with{Stars=1}],Stars=1});
        Check(!stars.Best.Full,"stars are paid per action");
        var dread=FinishSearch.Build(blocked with{Hit=blocked.Hit with{InDread=true,EndDamage=5,EndLoss=3}});
        Check(dread.Best.Line is {Remaining:30,Loss:20},"do not waive visible end-turn costs for projected kills");
        var exactBudget=Single(subject with{HP=4},strike with{Slot=63,Cost=0});
        Check(exactBudget.Best is {Full:true,Line.Cost:0},"zero cost in the last physical slot");

        void Reject(FinishInput s){
            var result=FinishSearch.Build(s);
            Check(result is {Best:null,Rows.Length:0,Complete:false} && result.Recommend(3)==null,"invalid input");
        }
        Reject(null);Reject(blocked with{Cards=[]});Reject(blocked with{CardLimit=0});
        Reject(blocked with{Hit=blocked.Hit with{Unreadable=1}});
        Reject(blocked with{Hit=blocked.Hit with{UpdatingIntent=true}});
        Reject(blocked with{Hit=blocked.Hit with{Incoming=11}});
        Reject(blocked with{Hit=blocked.Hit with{EnemyCount=2}});
        Reject(blocked with{Cards=[bash,bash]});
        Reject(blocked with{Cards=[bash,hammer with{Slot=0}]});
        Reject(blocked with{Cards=[bash with{Target=9}]});
        Reject(blocked with{Cards=[bash with{Block=1}]});
        Reject(blocked with{Cards=[bash with{Stars=1}]});
        Reject(blocked with{Cards=[bash with{Cost=-1}]});
        Reject(blocked with{Cards=[bash with{Hits=101}]});
        Reject(blocked with{Cards=[bash with{Slot=64}]});
        Reject(blocked with{Enemies=[subject with{HP=int.MaxValue,Block=1}]});
        Reject(blocked with{Enemies=[subject with{Slippery=-1}]});
        Reject(Table([subject,subject],bash));
        var free=Enumerable.Range(0,49).Select(i=>guard with{Slot=i,ChoiceIndex=i,Cost=0,Block=i+1}).ToArray();
        var tooMany=Single(subject,free);
        Check(tooMany.Truncated && tooMany.Best==null,"reject over-wide menus, don't cut off the tail");
        var deep=FinishSearch.Build(Table([subject],free[..7]) with{CardLimit=7});
        Check(deep.Truncated && deep.Depth==6 && deep.Rows.Length==7 && deep.Recommend(0)==null,
            "unseen seventh action revokes preference");
        var wide=Single(subject,free[..48]);
        Check(wide.Truncated && wide.Rows.Length==48 && wide.ForChoice(47)!=null &&
            wide.Checks<=FinishSearch.MaxChecks && wide.Seen<=FinishSearch.MaxSeen && wide.Recommend(0)==null,
            "every legal opening receives a bounded share");
        return n;
    }
}
