using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class TempoCases
{
    public static int Run(){
        int tests=0;
        void Check(bool ok,string why){
            if(!ok)throw new Exception(why);
            tests++;
        }
        var hit=new Threat(17,77,0,1,6,1,1,0,true){Turn=1,Details=new(6,0,8,6,0,false)};
        var weak=new HandStep(0,"guard",1,0,0,5,-1,"",0,Verified:true,ChoiceIndex:0);
        var strong=weak with{Slot=1,ChoiceIndex=1,Block=8};
        List<HandStep> cards=[weak,strong];
        double[] scores=[.48,.45,.07];
        var memo=new TempoMemo();
        var stats=new TempoLog();
        TacticalChoice Read(bool final=false,int stars=0,int limit=5,int model=0,int end=2,int[] potions=null){
            var choice=memo.Choose(hit,stars,cards,limit,scores,model,end,null,potions,final);
            stats.Sample(memo.Reused,final);
            return choice;
        }
        Check(Read() is {Index:1,WorstGain:1} && !memo.Reused,"cold input");
        foreach(int speed in new[]{1,3,10,20}){
            for(int i=0;i<speed;i++){
                scores=scores.ToArray();cards=cards.ToList();
                Check(Read()?.Index==1 && memo.Reused,"new wrappers, identical values");
            }
            Check(Read(true)?.Index==1 && !memo.Reused,"mandatory final calculation");
            Check(Read()?.Index==1 && !memo.Reused,"submission expires display cache");
        }
        Check(stats.Reused==34 && stats.Rechecks==4 && stats.Searches==5,"independent counters");
        scores[1]=.3;Check(Read()==null && !memo.Reused,"same array changed");
        Check(Read()==null && memo.Reused,"negative decisions also reusable");
        scores[1]=.45;
        Check(Read()?.Index==1 && !memo.Reused,"restored inputs");
        cards[1]=strong with{Block=5};Check(Read()==null && !memo.Reused,"same list changed");
        cards[1]=strong;Read();
        Read(stars:1);Check(!memo.Reused,"star budget");
        Read(stars:1,limit:4);Check(!memo.Reused,"card limit");
        Read();Read(model:1);Check(!memo.Reused,"model");
        Read();Read(end:-1,potions:[2]);Check(!memo.Reused,"menu kind");
        var slots=new[]{2};Read(end:-1,potions:slots);slots[0]=0;
        Check(Read(end:-1,potions:slots)==null && !memo.Reused,"potion partition changed");
        Read();hit=hit with{HP=18};
        Check(Read()==null && !memo.Reused,"one health changes the verdict");
        hit=hit with{InDread=true};Read();Check(!memo.Reused,"Dread transition");
        var fight=new object();var card=new object();var foe=new object();
        var row=new TempoRow(new(5,1,"play","defend","defend+","reason"),true,true,1);
        void Arm()=>stats.Arm(row,fight,card,foe);
        Arm();stats.Played(fight,1,card,new object());
        Arm();stats.Played(fight,1,new object(),foe);
        Arm();stats.Played(new object(),1,card,foe);
        Arm();stats.Played(fight,2,card,foe);
        Arm();stats.Cancel();stats.Played(fight,1,card,foe);
        Check(stats.Rows.Count==0 && stats.Changed==0,"unrelated or cancelled plays");
        Arm();stats.Played(fight,1,card,foe);stats.Played(fight,1,card,foe);
        Check(stats.Changed==1 && stats.Gain==1,"only one confirmation");
        for(int i=0;i<6;i++){
            stats.Arm(row with{Full=false,Robust=false,Detail=row.Detail with{Floor=i}},fight,card,null);
            stats.Played(fight,1,card,null);
        }
        Check(stats.Rows.Count==4 && stats.Rows[0].Detail.Floor==5 && stats.Rows[3].Detail.Floor==2 &&
            stats.RobustCount==1 && stats.Gain==1 && stats.Changed==7,"recent four vs session totals");
        foreach(var pair in new[]{("存档","不要覆盖"),("预计致命","格挡"),("意图","来袭"),("超时","队列"),
            ("条件已变化","新手牌"),("暂无记录","手动开启"),("其他原因","快捷键")})
            Check(TempoLog.Recovery(pair.Item1).Contains(pair.Item2),"recovery "+pair.Item1);
        Arm();stats.Clear();stats.Played(fight,1,card,foe);
        Check(stats.Rows.Count==0 && stats.Gain==0 && stats.Changed==0 && stats.Reused==0 &&
            stats.Searches==0 && stats.Rechecks==0,"new session");
        return tests;
    }
}
