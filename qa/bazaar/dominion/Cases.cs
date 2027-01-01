using System;
using System.Linq;
namespace PrismHUD;

public static class DominionCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var basic=new Threat(14,60,4,3,9,2,2,0,true){Turn=2};
        var facts=new DreadFacts("InsatiableDominion",2,false,false,4,0,0,null,[]);
        Check(DreadRules.All.Select(x=>x.Key).Distinct().Count()==12,"12 unique dominions");
        foreach(var r in DreadRules.All){
            Check(DreadRules.Find(r.Key)==r && DreadRules.Find("MOD."+r.Key)==null,"no loose match");
            var hit=DreadRules.Apply(basic,facts with{Dominion=r.Key,Hunger=0});
            Check(hit.InDread && hit.Loss==basic.Loss && hit.Complete,"never synthesize damage from id");
        }
        Check(DreadRules.Apply(basic,null)==basic,"standard mode unchanged");
        Check(DreadRules.Apply(Threat.Waiting,facts)==Threat.Waiting,"no old combat");
        Check(DreadRules.Apply(basic,facts with{Boss=true,Dominion="",Hunger=0}).Complete,"boss clears dominion");
        Check(DreadRules.Apply(basic,facts with{Boss=true}).Level==Danger.Unknown,"stale boss does not inherit effects");
        foreach(var bad in new[]{facts with{Dominion="foreign"},facts with{Sloth=-1},facts with{Beckon=-1},
            facts with{Uncertain=true},facts with{Hunger=int.MaxValue,Wither=1}}){
            var hit=DreadRules.Apply(basic,bad);
            Check(!hit.Complete && hit.Loss==null && hit.Level==Danger.Unknown,"missing evidence not zero");
        }
        foreach(int block in new[]{0,1,4,20,100,int.MaxValue})
        foreach(int incoming in new[]{0,2,13,21})
        foreach(int wither in new[]{0,3,6})
        foreach(int beckon in new[]{0,6,12}){
            var hit=DreadRules.Apply(basic with{Block=block,Incoming=incoming},facts with{Wither=wither,Beckon=beckon});
            int expected=Math.Max(0,incoming+4+wither-block)+beckon;
            Check(hit.Loss==expected && hit.Incoming==incoming && hit.Remaining==Math.Max(0,hit.HP-expected),
                "enemy + turn damage spend block once; HP loss ignores it");
            Check(hit.DirectLoss(5)==Math.Max(0,incoming+4+wither-block-5)+beckon,"extra block");
            Check((hit.Level==Danger.Lethal)==(expected>=basic.HP),"lethal threshold");
            var duplicate=hit with{Details=new(expected,0,0,0,0,false)};
            Check(duplicate.Loss==expected && (duplicate with{Details=new(expected+3,0,0,0,0,false)}).Loss==expected+3,
                "do not stack an opaque model loss twice");
            Check((hit with{Unreadable=1}).Loss==null,"unknown intent not safe");
        }
        var visible=DreadRules.Apply(basic,facts with{Wither=3,Beckon=6,Enemies=[new("A",7,2),new("B",8,0)]});
        Check(visible.MaxBlast==8 && visible.Slippery && visible.Loss==18 && visible.Level==Danger.Lethal,
            "enemy-triggered blast not charged merely for ending");
        var defend=new HandStep(0,"防御",1,0,0,10,-1,"",0,Verified:true,ChoiceIndex:0);
        var attack=new HandStep(1,"打击",1,0,8,0,1,"A",8,ChoiceIndex:1);
        var potion=new HandStep(0,"药水",0,0,0,12,-1,"",0,Potion:true,ChoiceIndex:2);
        var risk=attack with{Explosive=18};
        Check(DreadRules.ReviewKill(visible,risk),"equal lethal blast");
        Check(!DreadRules.ReviewKill(basic,risk) && !DreadRules.ReviewKill(visible,risk with{Slippery=1}) &&
              !DreadRules.ReviewKill(visible,risk with{Explosive=17}) &&
              !DreadRules.ReviewKill(visible,risk with{Endurance=9}),"not a dangerous kill");
        var bank=BranchSearch.Compare(visible,0,[defend,potion],3);
        Check(bank.Lines()[0].Line.Remaining==8 && bank.Lines()[0].Line.Loss==6,
            "no amount of guard erases a retained Beckon");
        foreach(int cap in new[]{0,1,2,3})
        foreach(int relic in new[]{0,1,4}){
            var hit=visible with{DreadLimit=cap};
            HandStep[] choices=[defend,attack,potion,defend with{ChoiceIndex=3,Slot=2,Cost=0}];
            var shortPlan=new TurnStudy(hit,2,0,choices,relic);
            var compare=BranchSearch.Compare(hit,0,choices,relic);
            var full=BranchSearch.Build(hit,0,choices,relic);
            int max=Math.Min(cap,relic);
            Check(compare.Count==(max==0?1:4) && full.Count==compare.Count,"zero limit still permits potion");
            foreach(var line in full.Lines.Concat(shortPlan.Frontiers.Values).Concat(compare.Lines().Select(x=>x.Line)))
                Check(line.Steps.Count(s=>!s.Potion)<=max,"Sloth and choker constrain even zero-cost cards");
            if(max==0)Check(BranchSearch.Compare(hit,0,choices,relic,noPotions:true).Count==0,"limits combine");
        }
        return n;
    }
}
