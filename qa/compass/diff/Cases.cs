using System;
using System.Linq;

namespace PrismHUD;

public static class AttemptCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        var action=new AttemptAction(2,"打击","守卫 · 位1",false,1,0);
        var a=new AttemptFact("STRIKE",0,"GUARD#0","",action);
        var guard=new AttemptFact("DEFEND",0,"","",new(2,"防御","",false,1,0));
        var poison=new AttemptFact("POTION",0,"GUARD#1","",new(3,"毒药","守卫 · 位2",true,0,0));
        Check(AttemptDiff.Compare([],[],false)==null,"empty evidence");
        Check(AttemptDiff.Caption("打击","STRIKE")=="打击" &&
            AttemptDiff.Caption("","STRIKE")=="ID: STRIKE" &&
            AttemptDiff.Caption("STRIKE","STRIKE")=="ID: STRIKE","localized or explicit fallback");
        Check(action.Label=="打击 → 守卫 · 位1" && poison.Action.Label=="药水 · 毒药 → 守卫 · 位2" &&
            guard.Action.Label=="防御","label shape");
        var pending=AttemptDiff.Compare([],[a,poison],true);
        Check(pending is {Pending:true,Matched:false,FirstDifference:0} && pending.Rows.All(x=>x.Previous==null)
            && pending.Rows[1].Current==poison.Action && pending.Summary.Contains("待重启"),"not yet matched");
        Check(!AttemptDiff.Compare([],[a],false).Summary.Contains("致命"),"live steps are not deaths");
        var waiting=AttemptDiff.Compare([a,guard],[],false);
        Check(waiting is {FirstDifference:0,Matched:true} &&
            waiting.Rows.All(x=>x.Current==null && x.Change=="尚未执行"),"pending steps are not differences");
        var prefix=AttemptDiff.Compare([a,guard,poison],[a],false);
        Check(prefix.FirstDifference==0 && prefix.Rows[0].Change=="一致" && prefix.Rows[1].Change=="尚未执行",
            "shared prefix");
        var textOnly=a with{Action=action with{Name="Strike",Target="Guard 1"}};
        Check(AttemptDiff.Compare([a],[textOnly],false).FirstDifference==0,"localized strings are not keys");
        var otherTarget=a with{Target="GUARD#1",Action=action with{Target="守卫 · 位2"}};
        Check(AttemptDiff.Compare([a],[otherTarget],false).Rows[0].Change=="仅换目标","same monster, different slot");
        Check(AttemptDiff.Compare([a],[a with{Card="OTHER"}],false).Rows[0].Change=="换牌",
            "distinct IDs that display identically");
        foreach(var (move,reason) in new[]{
            (a with{Action=action with{Turn=3}},"时机变化"),
            (a with{Action=action with{Energy=0}},"代价变化"),
            (a with{Action=action with{Stars=2}},"代价变化"),
            (a with{Action=action with{Turn=3,Energy=0}},"时机与代价变化"),
            (a with{Upgrade=1},"牌面变化"),(a with{Effects="different"},"牌面变化"),
            (otherTarget with{Action=otherTarget.Action with{Turn=3}},"目标与时机变化"),
            (otherTarget with{Action=otherTarget.Action with{Stars=1}},"目标与代价变化"),
            (poison,"改用药水")
        }){
            var diff=AttemptDiff.Compare([guard,a,poison],[guard,move,guard],true);
            Check(diff is {FirstDifference:2,Pending:true,Matched:true} &&
                diff.Rows[1].Step==2 && diff.Rows[1].Change==reason && diff.Summary.Contains(reason),
                "first difference: "+reason);
        }
        Check(AttemptDiff.Compare([poison],[guard],false).Rows[0].Change=="改为出牌","potion removed");
        Check(AttemptDiff.Compare([poison],[poison with{Card="OTHER"}],false).Rows[0].Change=="换药水","potion type");
        Check(AttemptDiff.Compare([poison],[poison with{Target="GUARD#0"}],false).Rows[0].Change=="仅换目标","potion target");
        var longer=AttemptDiff.Compare([a],[a,guard],false);
        Check(longer.FirstDifference==2 && longer.Rows[1] is {Previous:null,Change:"本次新增"},
            "extended beyond last observation, not a fabricated previous play");
        var route=Enumerable.Repeat(a,200).ToArray();
        var repeated=AttemptDiff.Compare(route,route,false);
        Check(repeated.FirstDifference==0 && repeated.Rows.Length==200 &&
            repeated.Rows.Last().Step==200,"all steps through the room memory bound");
        route[0]=guard;
        Check(repeated.Rows[0].Current.Name=="打击","report owns copies, not source arrays");
        return count;
    }
}
