using System;
using System.Linq;

namespace PrismHUD;

public static class BlastCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);n++;}
        var a=new BlastTarget(1,"A",8,0,0,3);
        var b=new BlastTarget(2,"B",6,2,0,4);
        var c=new BlastTarget(3,"C",20,3,0,11);
        var sample=new BlastInput(5,2,0,0,true,false,false,8,1,[a,b,c]);
        var lethal=BlastRisk.Evaluate(sample);
        Check(lethal is {Count:2,Explosion:7,Spent:2,Remaining:0,Review:true,Uncertain:false},"combined exact lethal");
        Check(lethal.Caution.Contains("7 点") && lethal.Caution.Contains("×2"),"warn aggregate, not maximum foe");
        Check(BlastRisk.Evaluate(sample with{Block=3}) is {Remaining:1,Review:false,Caution:null},"one HP survives");
        Check(BlastRisk.Evaluate(sample with{Damage=7})==null,"no forecast explosion without a kill");
        var capped=new BlastTarget(4,"甲虫",24,0,0,3,Cap:9);
        var single=sample with{Damage=30,Targets=[capped]};
        Check(BlastRisk.Evaluate(single)==null,"per-hit cap prevents assumed one-shot");
        Check(BlastRisk.Evaluate(single with{Hits=3}) is {Count:1,Explosion:3},"third hit can kill");
        Check(BlastRisk.Evaluate(single with{Hits=3,Targets=[capped with{Slippery=1}]})==null,
            "separate slip layer on capped foe");
        Check(BlastRisk.Evaluate(sample with{Targets=[a with{Slippery=1}]})==null,"one hit spent on slip");
        Check(BlastRisk.Evaluate(sample with{Targets=[b with{Slippery=1}],Hits=2}) is {Count:1,Remaining:3},"second hit after slip");
        Check(BlastRisk.Evaluate(sample with{Targets=[c with{Vulnerable=true}],Hits=2})?.Review==true,"vulnerable multihit");
        Check(BlastRisk.Evaluate(sample with{Targets=[c with{Vulnerable=true}],Hits=2,Potion=true})==null,"potion ignores vulnerable");
        var foul=sample with{Potion=true,SelfDamage=8,Hp=8,Block=7};
        Check(BlastRisk.Evaluate(foul) is {Review:true,Loss:8,Spent:7,Remaining:0},"Foul self hit plus two blasts spend one shield once");
        Check(BlastRisk.Evaluate(foul with{HpCost=2,Block=99}) is {Review:false,Remaining:6},"HP payment bypasses block");
        var unknown=BlastRisk.Evaluate(sample with{Uncertain=true});
        Check(unknown is {Uncertain:true,Review:true,Remaining:null} && !unknown.Summary.Contains("必死"),"only upper bound");
        Check(BlastRisk.Evaluate(sample with{Uncertain=true,Hp=30}) is {Uncertain:true,Review:false,Remaining:null},
            "upper bound below health");
        Check(BlastRisk.Evaluate(sample with{Targets=[a,b],All=false}) is {Uncertain:true,Remaining:null},"ambiguous target");
        Check(BlastRisk.Evaluate(sample with{Targets=[a,a]}) is {Stale:true},"no double counting");
        Check(BlastRisk.Evaluate(sample with{Targets=[]}) is {Stale:true},"missing current menu");
        Check(BlastRisk.Evaluate(sample with{Targets=[a with{Hp=0}]}) is {Stale:true},"dead stale target");
        Check(BlastRisk.Evaluate(null)==null,"no applicable danger");
        Check(BlastRisk.Evaluate(sample with{Targets=[a with{Explosive=int.MaxValue},b with{Explosive=int.MaxValue}]})
            is {Explosion:4294967294L,Remaining:0},"wide arithmetic");
        string key=BlastRisk.Signature(sample);
        Check(BlastRisk.Signature(sample with{Targets=sample.Targets.Select(x=>x with{}).ToArray()})==key,"fresh wrappers");
        foreach(var t in new[]{a with{Id=4},a with{Hp=7},a with{Block=1},a with{Vulnerable=true},
            a with{Explosive=4},a with{Slippery=2},a with{Uncertain=true},a with{Cap=3}})
            Check(BlastRisk.Signature(sample with{Targets=[t,b,c]})!=key,"changes bind a new confirmation");
        foreach(int energy in new[]{1,2,9,40})
        foreach(int shield in new[]{0,3,15,44})
        foreach(int hits in new[]{1,2,4})
        foreach(int damage in new[]{1,3,8,12})
        foreach(bool potion in new[]{false,true})
        foreach(int slip in new[]{0,1,3})
        foreach(int cap in new[]{0,1,3,9}){
            var attack=sample with{Hp=energy,Block=shield,Damage=damage,Hits=hits,SelfDamage=potion?damage:0,Potion=potion,
                Targets=[a with{Slippery=slip,Cap=cap},b with{Vulnerable=true,Cap=cap,Slippery=slip},c]};
            int hp=energy,block=shield,detonations=0;
            void Pay(int amount){
                int absorb=Math.Min(block,amount);block-=absorb;hp-=amount-absorb;
            }
            Pay(attack.SelfDamage);
            foreach(var t in attack.Targets){
                int health=t.Hp,armor=t.Block,layers=t.Slippery;
                for(int i=0;i<hits && health>0;i++){
                    int hit=damage+(t.Vulnerable&&!potion?damage/2:0);
                    int absorbed=Math.Min(armor,hit);armor-=absorbed;hit-=absorbed;
                    if(t.Cap>0)hit=Math.Min(hit,t.Cap);
                    if(hit>0 && layers>0){hit=1;layers--;}
                    health-=hit;
                }
                if(health<=0){detonations++;Pay(t.Explosive);}
            }
            var report=BlastRisk.Evaluate(attack);
            Check(detonations==0?report==null:report.Count==detonations && report.Remaining==Math.Max(0,hp) &&
                report.Review==(hp<=0) && report.Spent==shield-block,"sequential damage oracle");
        }
        return n;
    }
}
