using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class CampLedgerCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string note){if(!ok)throw new InvalidOperationException(note);n++;}
        var empty=CampLedger.Collect([]);
        Check(empty.Rows.Length==0 && empty.Summary.Contains("尚无"),"empty run");
        var before=CampRow.Read(2,1,false,[],0,0,0);
        Check(before.Status=="历史无记录" && before.Complete && !before.Recorded,"empty receipt is not a skip");
        Check(!before.Title.Contains("跳过"),"never infer a skip from absence");
        Check(before.Detail=="整层 · 回复 0 · 升级 0 · 移除 0","verified zero totals");
        var noOwner=CampRow.Read(7,1,false,null,null,null,null);
        Check(!noOwner.Complete && !noOwner.Recorded && noOwner.Status=="记录未核实","unknown ownership");
        Check(noOwner.Detail=="整层 · 回复 — · 升级 — · 移除 —","missing data not treated as zero");
        var open=CampRow.Read(18,2,true,[],6,1,2);
        Check(!open.Recorded && open.Pending && open.Status=="本层未结算","live floor can have no receipt yet");
        Check(!open.Title.Contains("休息") && !open.Title.Contains("移除") && !open.Title.Contains("锻造"),
            "do not guess choices from floor totals");
        var choices=new List<string>{"HEAL","SMITH","HEAL","TOKE"};
        var multi=CampRow.Read(23,2,true,choices,12,3,1);
        Check(multi.Choices.SequenceEqual(new[]{"休息","锻造","休息","移除卡牌"}),"multiple choices retain order and duplicates");
        Check(multi.Pending && multi.Recorded && multi.Status.Contains("未结算"),"receipt during unfinished camp");
        Check(multi.Detail.Contains("整层") && multi.Detail.Contains("回复 12") && multi.Detail.Contains("升级 3") &&
            multi.Detail.Contains("移除 1"),"one set of totals for the whole floor");
        Check(!multi.Title.Contains("12") && !multi.Title.Contains("3"),"never attribute a total to one choice");
        choices.Clear();
        Check(multi.Choices.Length==4,"no retained history list");
        var odd=CampRow.Read(14,1,false,["MOD.HEAL","heal","SKIP"],12,1,1);
        Check(odd.Recorded && odd.Complete && odd.Status=="已记录","unknown identifiers still represent actions");
        Check(odd.Choices.SequenceEqual(new[]{"ID: MOD.HEAL","ID: heal","ID: SKIP"}),"no guessing by substring or case");
        var mixed=CampRow.Read(9,1,false,["\t","DIG",null,"","  "],-1,null,-5);
        Check(mixed.Choices.SequenceEqual(new[]{"挖掘"}) && !mixed.Complete && mixed.Recorded,"partial choice list");
        Check(mixed.Healed==null && mixed.Upgraded==null && mixed.Removed==null,"invalid counters are unknown");
        foreach(string malformed in new[]{null,"","  ","HE\nAL","HE\u202eAL",new string('a',150)}){
            var row=CampRow.Read(8,1,false,[malformed],0,1,0);
            Check(!row.Complete && !row.Recorded && !row.Title.Contains("跳过"),"unreliable ID rejected");
        }
        foreach(string id in new[]{"CLONE","COOK","DIG","EVOLVE","HATCH","HEAL","KINDLE","LIFT","MEND","RESTORE","SMITH","TOKE"}){
            var row=CampRow.Read(11,1,false,[id],0,0,0);
            Check(row.Recorded && !row.Title.Contains("ID:") && !row.Title.Contains(id),"recognized ID: "+id);
        }
        var source=new[]{odd,before,multi,noOwner};
        var report=CampLedger.Collect(source);
        Check(report.Rows.Select(x=>x.Floor).SequenceEqual(new[]{23,14,7,2}),"latest floor first across acts");
        Check(source[0]==odd && source[1]==before,"source order unchanged");
        Check(report.Summary.Contains("4 层") && report.Summary.Contains("7 次") &&
            report.Summary.Contains("未结算"),"choices counted separately from floors");
        Check(!CampLedger.Collect([before,noOwner]).Summary.Contains("未结算"),"no false active floor");
        return n;
    }
}
