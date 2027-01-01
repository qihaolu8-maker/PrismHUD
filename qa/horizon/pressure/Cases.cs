using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class HorizonCases
{
    sealed class Visible(HandStep[] menu):IReadOnlyList<HandStep>
    {
        public int Count=>menu.Length;
        public int Reads;
        public HandStep this[int i]=>Reads++==i?menu[i]:throw new Exception("menu re-read");
        public IEnumerator<HandStep> GetEnumerator()=>throw new Exception("unexpected menu scan");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    public static int Run()
    {
        int tests=0;
        void Check(bool ok,string label){
            if(!ok)throw new Exception(label);
            tests++;
        }
        var hit=new Threat(16,30,4,1,14,1,1,0,true);
        var guard=new HandStep(0,"防御",1,0,0,12,-1,"",0,Verified:true,ChoiceIndex:3);
        var attack=new HandStep(1,"打击",1,0,6,0,19,"敌人",30,Verified:true,ChoiceIndex:7);
        var shield=new HandStep(0,"格挡药水",0,0,0,18,-1,"",0,Potion:true,Verified:true,ChoiceIndex:11);
        var blood=new HandStep(63,"鲜血药水",0,0,0,0,-1,"",0,Potion:true,Heal:8,Verified:true,ChoiceIndex:17);
        Horizon Read(Threat h,params HandStep[] steps)=>Horizon.Build(h,0,steps,6);

        HandStep[] menu=[guard,attack,shield,blood];
        var visible=new Visible(menu);
        var study=Horizon.Build(hit,0,visible,6);
        var original=BranchSearch.Compare(hit,0,menu,6);
        var expected=original.Lines();
        Array.Clear(menu);
        Check(study.Seen==original.Seen && study.Checks==original.Checks && study.Depth==original.Depth &&
            !study.Truncated && study.Hit==hit,"single six-step budget");
        foreach(int extra in new[]{0,5,10,0}){
            var pass=study.Project(extra);
            Check(pass.Incoming==14+extra && pass.Rows.Select(r=>r.Style)
                .SequenceEqual(["直接结束","稳血","抢攻","留药","先用药"]),"constant styles and pressure");
            for(int i=0;i<3;i++)
                Check(pass.Rows[i+1].First.Steps.SequenceEqual(expected[i].Line.Steps),
                    "does not reroll the current turn");
            foreach(var row in pass.Rows){
                var unused=new[]{shield,blood}.Where(p=>!row.First.Steps.Any(s=>s.Potion && s.Slot==p.Slot));
                Check(row.Choices[0].Bottle==null &&
                    row.Choices.Skip(1).Select(c=>c.Bottle.Value).SequenceEqual(unused),
                    "each unused physical slot once; cards and bottles independent");
                Check(row.Spent==row.First.Potions+(row.Best.Bottle.HasValue?1:0),
                    "at most one additional spend");
            }
            pass.Rows[1].First.Steps[0]=default;
            pass.Rows[0].Choices[0]=null;
        }
        Check(visible.Reads==4,"switching pressure never reads the live menu");
        var plain=Read(hit,guard).Project(0);
        Check(plain.Rows[0].First is {Remaining:6,Loss:10,Steps.Length:0} &&
            plain.Rows[1].First is {Remaining:16,Block:12,Loss:0,Cost:1} &&
            plain.Rows[1].Best is {Block:0,Loss:14,Remaining:2,Bottle:null},
            "no old shield, old hand or new card on turn two");
        Check(plain.Preferred==1 && plain.Rows.Select(r=>r.EquivalentTo).SequenceEqual([-1,-1,1,1]),
            "physical equivalence is not a tie");
        Check(Read(hit,guard).Project(5).Preferred<0,"no two-turn survivor");
        var heal=Read(hit with{HP=18,MaxHP=20,Block=0,Incoming=8},blood).Project(0);
        Check(heal.Rows[0].Best is {Restored:8,Loss:8,Remaining:10,Bottle.Slot:63} &&
            heal.Rows[1] is {First.Remaining:12,Best.Remaining:4,Choices.Length:1,Spent:1},
            "blood now capped to two vs eight later");
        Check(heal.Preferred==0 && heal.Rows[3].Note.Contains("仍耗"),"delaying a bottle can beat using it now");
        var two=Read(hit with{HP=12,MaxHP=20,Block=10,Incoming=10},shield,blood).Project(0);
        Check(two.Rows[4].First.Steps[0]==blood && two.Rows[4].Best is {Bottle.Slot:0,Remaining:20},
            "later-listed potion opening wins the comparison");
        var high=Read(hit with{Block=20},guard,shield).Project(10);
        Check(high.Rows[0].Best is {Loss:6,Block:18,Remaining:10},"only new guard applies");
        var bad=Read(hit with{HP=1,Block=0},blood).Project(0);
        Check(bad.Preferred<0 && bad.Rows.All(r=>r.Best==null && r.Choices.Length==0),
            "blood cannot revive a dead actor");
        var save=Read(hit with{HP=8,Block=0},shield).Project(0);
        Check(save.Rows[0].Best==null && save.Rows[1].First.Remaining==8 &&
            save.Rows[1].Best.Remaining==0 && save.Preferred<0,"surviving once is insufficient");

        var execute=attack with{Endurance=6};
        var safe=Read(hit with{HP=30,Block=0,Incoming=6},guard,execute).Project(0);
        Check(safe.Preferred==2 && safe.Rows[2].First is {Reached:1,Loss:6,Remaining:24} &&
            safe.Rows[2].Best.Remaining==18 && safe.Reason.Contains("可能斩杀"),
            "a possible finish never waives either incoming attack");
        var fragile=Read(hit with{HP=11,Block=0,Incoming=6},guard,execute).Project(0);
        Check(fragile.Preferred==1 && fragile.Rows[2].Best.Remaining==0,"survival before a possible finish");
        var unknown=Read(hit,guard with{Verified=false}).Project(0);
        Check(unknown.Rows[1].Best.Remaining==2 && !unknown.Rows[1].Verified && unknown.Preferred<0,
            "unverified current power remains conditional");
        var uncertain=Read(hit with{Block=20},shield with{Verified=false}).Project(0);
        Check(uncertain.Rows[0].Best is {Verified:false,Remaining:16} && uncertain.Preferred<0,
            "unverified second-turn effect not promoted");
        var second=shield with{Slot=1,ChoiceIndex=14};
        var tie=Read(hit with{Block=20},shield,second).Project(0);
        Check(tie.Rows[0].Choices.Length==3 && tie.Rows[0].Tied && tie.Preferred<0,
            "two equally helpful slots give no definite choice");
        var waste=Read(hit with{Incoming=0,HP=30},blood,shield).Project(0);
        Check(waste.Rows[0].Best.Bottle==null && !waste.Rows[0].Tied &&
            waste.Rows[0].Choices.All(c=>c.Restored==0),"do not consume a useless potion");
        var exotic=Read(hit,shield with{Cost=1},blood with{Block=3}).Project(0);
        Check(exotic.Rows.All(r=>r.Choices.All(c=>c.Bottle==null)),"no future energy or mixed effects");
        var direct=Read(hit with{Details=new Projection(0,0,0,0,0,true)},guard,blood).Project(0);
        Check(direct.Rows.All(r=>r.First.Remaining==0 && r.Best==null) && direct.Preferred<0,
            "hidden lethal warning is binding");
        var model=Read(hit with{Details=new Projection(12,0,0,0,0,false)},guard).Project(0);
        Check(model.Rows[1].First is {Loss:12,Remaining:4,Verified:false} && model.Preferred<0,
            "model discrepancy retained");
        var dread=Read(hit with{InDread=true,EndDamage=2,EndLoss=3},guard).Project(5);
        Check(dread.Rows[1].First is {Loss:3,Remaining:13} && dread.Incoming==19 &&
            dread.Rows[1].Best.Loss==19,"current end costs, not projected recurrent effects");
        var blast=Read(hit with{HP=5,InDread=true,Incoming=0},execute with{Explosive=10}).Project(0);
        Check(blast.Rows[2] is {First:{Reached:1,BlastLoss:6,BlastSpent:4,Remaining:0},Best:null},
            "lethal explosion aborts even a full-clear line");
        var locked=Read(hit with{DreadLimit=0},guard,blood).Project(0);
        Check(locked.Rows.All(r=>r.First.Steps.All(s=>s.Potion)),"card limit leaves potions available");
        Check(Horizon.Build(hit,1,[guard with{Stars=1}],1).Project(0).Rows[1].First.Stars==1,
            "first-turn star cost retained");
        foreach(var unavailable in new[]{Threat.Waiting,hit with{UnclearDread=true},hit with{Unreadable=1},
            hit with{UpdatingIntent=true},hit with{RespawnFading=true},hit with{PracticeTurns=1},
            hit with{HP=0},hit with{HP=42},hit with{DreadLimit=-1},hit with{EndLoss=-1}}){
            Check(Read(unavailable,guard).Project(0) is {Preferred:-1,Incoming:null,Rows.Length:0},
                "unknown / transitions never become zero damage");
        }
        Check(Read(hit,guard,shield with{ChoiceIndex=3}).Project(0).Rows.Length==0 &&
            Read(hit,shield,blood with{Slot=0}).Project(0).Rows.Length==0,"ambiguous mapping rejected");
        Check(Read(hit).Project(0).Rows.Length==0 && Horizon.Build(hit,0,null,1).Project(0).Rows.Length==0,
            "no comparable menu");
        Check(study.Project(-5).Rows.Length==0 && study.Project(1).Rows.Length==0 &&
            Read(hit with{Incoming=int.MaxValue},guard).Project(10).Rows.Length==0,"invalid pressure / overflow");
        var wide=Enumerable.Range(0,49).Select(i=>guard with{ChoiceIndex=i,Slot=i,Cost=0}).ToArray();
        var many=Read(hit,wide);
        Check(many.Truncated && many.Project(0).Rows.Length==0,"do not silently discard extra menu entries");
        var capped=Horizon.Build(hit,0,wide[..8],8);
        Check(capped.Truncated && capped.Project(0) is {Preferred:-1,Rows.Length:4} &&
            capped.Seen<=BranchSearch.MaxSeen && capped.Checks<=BranchSearch.MaxChecks,
            "limits retain examples but never designate a winner");
        return tests;
    }
}
