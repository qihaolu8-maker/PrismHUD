using System;
using System.Linq;

namespace PrismHUD;

public static class ReviewCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string scenario){
            if(!ok)throw new Exception(scenario);
            n++;
        }
        static FloorLine Row(int floor,string kind,int hurt,int used=0,bool open=false)=>
            new(floor,floor<=3?1:2,kind,50,70,75,hurt,0,0,0,0,0,used,0,open);
        var b=new ReviewBook();
        b.Import([]);
        Check(b.Recent==default && b.Recent.Caption.Contains("等待"),"missing sample is not a zero-damage fight");
        Check(b.PeakFloor==0 && b.Damage==0,"empty history");
        var first=Row(1,"先祖",0) with{HP=70,Heal=70};
        FloorLine f=Row(2,"战斗",10),e=Row(3,"精英",9,2),eventRoom=Row(4,"事件",30,7);
        FloorLine boss=Row(5,"首领",0,1),now=Row(6,"战斗",16,1,true);
        b.Import([first,f,eventRoom,now]);
        Check(b.Recent==new RecentFights(1,10,1,0) && b.Recent.ForRoute==0,"one closed fight, no trend");
        Check(b.Recent.Caption=="上场受伤 10" && f.Summary.Contains("用药 0 次"),"untreated high loss is visible");
        Check(b.Damage==56 && b.Healed==0 && b.PeakFloor==4 && b.PeakHurt==30,"life track includes live floor, excludes spawn heal");
        Check(!eventRoom.Summary.Contains("用药 0") && !(now with{Potions=0}).Summary.Contains("用药"),"do not invent empty-belt history");
        Check(f.HighLoss && !e.HighLoss && f.Key && e.Key,"inclusive threshold and elite key flag");
        b.Import([first,f,e,eventRoom,boss,now]);
        Check(b.Recent==new RecentFights(3,19,1,3),"cross act, event excluded, zero loss counted");
        Check(b.Recent.Caption.Contains("6.3") && b.Recent.ForRoute==6,"display versus route precision");
        b.Import([first,f,e,eventRoom,boss,now with{Current=false}]);
        Check(b.Recent==new RecentFights(3,25,1,4),"latest completed fight displaces oldest");
        b.Import([first,e,boss,Row(7,"商店",0,1),Row(8,"营火",0) with{Heal=35},Row(9,"未知",50)]);
        Check(b.Recent==new RecentFights(2,9,0,3) && b.Healed==35,"noncombat use and healing excluded");
        Check(b.Recent.Caption.Contains("4.5") && b.Recent.ForRoute==4,"fractional average");
        b.Import([f with{Hurt=int.MaxValue},e with{Hurt=int.MaxValue},boss]);
        Check(b.Damage==2L*int.MaxValue && b.Recent.ForRoute==1431655764,"wide totals");
        b.Import([Row(1,"精英",-1)]);
        Check(b.Recent.Hurt==0 && b.Damage==0 && b.PeakFloor==0,"negative damage not healing");

        var same=new ReviewPick(3,false,"打击","打击",.4,.4,true);
        var tie=same with{Floor=4,SameOption=false};
        var different=same with{Floor=5,Actual="防御",Selected=.1,SameOption=false};
        Check(same.Match && !same.Tied && same.Comparison=="与首选一致","exact first");
        Check(tie.Match && tie.Tied && tie.Comparison=="并列最高","identically named, distinct tied choices");
        Check((tie with{SameOption=null}).Comparison=="获最高分","unknown option identity");
        Check((tie with{SameOption=null,Actual="防御"}).Tied,"legacy distinct names");
        Check((different with{Selected=.4-1e-10}).Match,"same tolerance as scoring callback");
        Check((different with{Selected=.39999}).Gap.Contains("不到"),"tiny difference cannot display as zero");
        Check(different.Gap=="30.0 个百分点","gap is probability points");
        b.Track(same);b.Track(tie);b.Track(different);
        b.Track(different with{Auto=true,Top=.9});b.Track(tie with{Auto=true});
        Check(b.Manual==3 && b.Agreed==2 && b.Automatic==2 && b.AutoAgreed==1,"separate denominators");
        Check(b.Different.SequenceEqual([different]) && b.LargestGap==different,"manual only, ties excluded");
        b.Track(different with{Floor=6});
        Check(b.LargestGap?.Floor==6,"most recent of equal gaps");
        b.Track(same with{Top=double.NaN});b.Track(same with{Selected=.8});
        Check(b.Picks.Length==6,"invalid rows ignored");
        for(int i=0;i<256;i++)b.Track(same with{Auto=true,Floor=i});
        Check(b.Picks.Length==256 && b.Picks[0].Floor==255 && b.Automatic==b.AutoAgreed,"rolling window");
        Check(b.Manual==0 && b.Different.Length==0 && b.LargestGap==null,"no stale divergence");
        b.Import([f,e,boss]);b.Track(different);b.Clear();
        Check(b.Recent==default && b.PeakHurt==0 && b.Floors.Length==0,"clear combat history");
        Check(b.AutoAgreed==0 && b.LargestGap==null && b.Picks.Length==0,"clear comparisons");
        return n;
    }
}
