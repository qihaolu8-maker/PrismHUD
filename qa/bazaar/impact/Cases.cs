using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using Sts2Headless;

namespace PrismHUD;

public static class ImpactCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);n++;}
        var hit=new Threat(30,70,3,4,0,2,0,0,true){Turn=4,InDread=true};
        HandStep Hit(int slot=0,int value=6,int hp=50,int block=0,int slip=0,int blast=0,int hits=1,int victim=8)=>
            new(slot,"打击",1,0,value,0,victim,"敌人",hp+block,Hits:hits,Verified:true,ChoiceIndex:slot,
                TargetBlock:block,Slippery:slip,Explosive:blast);
        HandStep Guard(int slot,int amount)=>new(slot,"防御",1,0,0,amount,-1,"",0,Verified:true,ChoiceIndex:slot);
        TurnLine[] Open(params HandStep[] a){
            var shortPlan=new TurnStudy(hit,hit.Turn,0,a,6);
            var deep=BranchSearch.Build(hit,0,a,6);
            int index=a[0].ChoiceIndex;
            return [shortPlan.Frontiers[index],deep.ForChoice(index),BranchSearch.Compare(hit,0,a,6).Lines(index)[0].Line];
        }

        // Compare the closed-form accounting with independent one-hit steps,
        // including partially depleted shields, overkill and boosted damage.
        int vectors=0;
        foreach(int hp in new[]{1,4,18})
        foreach(int shield in new[]{0,1,5,6,8,18})
        foreach(int layers in new[]{0,1,3,10})
        foreach(int power in new[]{1,3,6,12})
        foreach(int strikes in new[]{1,2,3,8,100})
        foreach(bool boost in new[]{false,true}){
            var step=Hit(value:power,hp:hp,block:shield,slip:layers,hits:strikes);
            for(int lost=0;lost<step.Endurance;lost++){
                int left=step.Endurance-lost,guard=Math.Max(0,shield-lost),life=left-guard;
                int prior=Math.Max(0,lost-shield),used=0;
                for(int i=0;i<strikes && life>0;i++){
                    int incoming=power+(boost?power/2:0),absorbed=Math.Min(incoming,guard);
                    guard-=absorbed;incoming-=absorbed;
                    if(incoming>0 && used+prior<layers){incoming=1;used++;}
                    life=Math.Max(0,life-incoming);
                }
                int result=step.HitTarget(true,left,boost,out int slipped);
                if(result!=left-guard-life || slipped!=used)throw new Exception("hit oracle "+vectors);
                vectors++;
            }
        }
        Console.WriteLine($"Multi-hit oracle: {vectors} states matched");
        var a=Hit(block:6,slip:2,hits:2);var b=a with{Slot=1,ChoiceIndex=1};
        Check(Open(a).All(x=>x is {Damage:7,Slipped:1,Verified:false}),"fully shielded hit spends no layer");
        Check(Open(a,b).All(x=>x is {Damage:14,Slipped:2}),"carry layers and block across cards");
        Check(Open(Hit(block:9,slip:1,hits:3)).All(x=>x is {Damage:16,Slipped:1}),"partial shield");
        Check(Open(Hit(block:9,slip:1,hits:2) with{Vulnerable=true}).All(x=>x.Damage==10),"boost first then cap");
        Check(Open(Hit(0,3,block:5,slip:1) with{AppliesVulnerable=true},Hit(1,6,block:5,slip:1,hits:2))
            .All(x=>x is {Damage:15,Slipped:1}),"boost applies only to later hits");
        Check(Open(Hit(0,5,block:2,slip:2,hits:2),Hit(1,5,slip:1,hits:2,victim:9))
            .All(x=>x is {Damage:10,Slipped:3,Reached:0}),"two enemies retain distinct layers");
        var ordered=Open(Guard(0,1),Hit(1,12,slip:1),Hit(2,1,slip:1));
        Check(ordered.All(x=>x.Damage==13 && x.Steps[1].Slot==2),"spend the layer on the weaker hit after the same first card");
        Check(Open(Hit(hp:1,block:4,slip:3,hits:100)).All(x=>x is {Damage:5,Slipped:1,Reached:1}),"overkill");
        Check(Open(Hit(value:8,hp:9,slip:1,blast:99)).All(x=>x is {Damage:1,BlastLoss:0,Reached:0}),"no premature explosion");
        Check(BranchSearch.Build(hit,0,[a,b],6).Recommend([0,1])==null &&
            new TurnStudy(hit,4,0,[a,b]).VerifiedFrontiers.Count==0,"not eligible for automatic comparison");

        var kill=Hit(value:20,hp:8,blast:11);
        Check(Open(Guard(1,1),kill,Guard(2,7)).All(x=>x is {Damage:8,BlastSpent:11,BlastLoss:0,Remaining:30}),
            "do not deduplicate a safer order under the same first move");
        hit=hit with{Incoming=7};
        Check(Open(kill).All(x=>x is {Remaining:15,BlastSpent:3,BlastLoss:8,Loss:15,Damage:8,Verified:false}),
            "do not reuse original block at turn end");
        Check(Open(kill,Guard(1,10)).All(x=>x is {Remaining:22,BlastSpent:3,BlastLoss:8,Loss:8,Block:10}),
            "later block cannot undo immediate blast");
        var protect=new[]{Guard(1,10),kill};
        Check(new[]{new TurnStudy(hit,4,0,protect).Results[1],BranchSearch.Compare(hit,0,protect,6).Lines()[1].Line}
            .All(x=>x is {Remaining:25,BlastSpent:11,BlastLoss:0,Loss:5}),
            "only prior shield, not all turn block, absorbed");
        hit=hit with{HP=8,Incoming=0};
        var heal=Guard(1,0) with{Potion=true,Cost=0,Heal=40};
        Check(Open(kill,heal).All(x=>x is {Remaining:0,Steps.Length:1,BlastLoss:8}),"cannot heal from lethal impact");
        Check(Open(kill with{Block=20}).All(x=>x.Remaining==0),"uncertain same-card ordering is conservative");
        var potion=Guard(0,8) with{Potion=true,Cost=0,ChoiceIndex=7};
        Check(Open(Hit(value:5,hits:2,slip:1) with{Vulnerable=true,Potion=true,Cost=0})
            .All(x=>x is {Damage:6,Slipped:1}),"potions never get attack vulnerability");
        hit=hit with{DreadLimit=1};
        Check(Open(potion,kill).All(x=>x is {Damage:8,BlastSpent:11,BlastLoss:0,Remaining:8,Potions:1}),
            "potion before hit shares slot number but not card cap");
        hit=hit with{DreadLimit=0};
        Check(Open(potion,kill).All(x=>x is {Steps.Length:1,Potions:1}),"zero card allowance keeps bottle");
        Check(BranchSearch.Compare(hit,0,[potion,kill],6,noPotions:true).Count==0,"exclude potions");
        hit=hit with{DreadLimit=null,HP=30,Block=11,EndDamage=3,EndLoss=4,Incoming=6};
        Check(Open(kill with{Explosive=5}).All(x=>x is {Remaining:23,BlastSpent:5,BlastLoss:0,Loss:7}),
            "end loss is unblocked, remaining shield applies only once");
        hit=hit with{EndDamage=0,EndLoss=0,Incoming=0,Block=3};
        var two=new[]{kill with{Explosive=7},Hit(1,8,5,blast:4,victim:9)};
        Check(new[]{new TurnStudy(hit,4,0,two).Results[1],BranchSearch.Compare(hit,0,two,6).Lines()[1].Line}
            .All(x=>x is {BlastLoss:8,BlastSpent:3,Remaining:22,Reached:2,Damage:13}),"multiple explosions");
        var disagreement=a with{Slot=2,ChoiceIndex=2,Slippery=1};
        Check(BranchSearch.Build(hit,0,[a,disagreement],6).Count==0 &&
            new TurnStudy(hit,4,0,[a,disagreement]).Seen==0,"contradictory enemy snapshots");
        hit=hit with{InDread=false};
        Check(Open(a).All(x=>x is {Slipped:0,Damage:12,Verified:true}),"normal game unchanged");
        Check(Open(kill).All(x=>x is {BlastLoss:0,BlastSpent:0,Remaining:30}),"omit unbound blast");

        // Bind actual BattlePlanner to synthetic visible powers. IDs alone
        // must never identify a source, and duplicate reports are ambiguous.
        var hero=RunSession.State;
        var combat=hero.Creature.CombatState;combat.Players.Add(hero);
        var foe=new Creature{CurrentHp=10,Block=5,CombatState=combat};
        combat.Enemies.Add(foe);
        var room=PilotGuard.Scene;
        var strike=new CardModel{TargetType=TargetType.AnyEnemy,Type=CardType.Attack,
            DynamicVars=new(){{"Damage",new("Damage",8)},{"HitCount",new("HitCount",2)}}};
        hero.Cards.Add(strike);room.ActiveHolders.Add(new(strike));
        var menu=new Decision{Choices=[new(ActionKind.PlayCard,strike,foe)]};
        var bridge=new Bridge();
        BranchSearch Read()=>bridge.ExploreTurn(hero,room,menu,hit);
        var slip=new SlipperyPower(2){Owner=foe};foe.Powers.Add(slip);
        Check(Read().ForChoice(0).Damage==15,"native non-Dread");
        hit=hit with{InDread=true};
        Check(Read().ForChoice(0) is {Damage:7,Slipped:2,Reached:0,Verified:false},"visible slippery binding");
        slip.IsVisible=false;Check(Read()==null,"hidden effect");slip.IsVisible=true;
        slip.Owner=hero.Creature;Check(Read()==null,"foreign owner");slip.Owner=foe;
        foe.Powers.Add(slip);Check(Read()==null,"duplicate power");
        foe.Powers=[new("SLIPPERY_POWER",4)];Check(Read()==null,"lookalike ID");
        foe.Powers=[new ExplosivePower(9){Owner=foe}];
        Check(Read().ForChoice(0) is {Reached:1,BlastSpent:3,BlastLoss:6,Remaining:24},"visible explosive binding");
        hit=hit with{DreadLimit=0};Check(Read().Count==0,"live card limit");
        hit=hit with{DreadLimit=1};foe.Monster=new object();Check(Read()==null,"unknown source");
        return n;
    }
}
