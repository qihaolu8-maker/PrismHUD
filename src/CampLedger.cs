using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PrismHUD;

// One row per floor. A recorded selection is not proof that the floor
// finished or that the selection caused every change on that floor.
internal sealed record CampRow(int Floor,int Act,bool Pending,string[] Choices,
    int? Healed,int? Upgraded,int? Removed)
{
    internal bool Complete {get;init;}=true;
    internal bool Recorded=>Choices.Length!=0;
    internal string Status=>Pending?Recorded?"本层已记录 · 未结算":"本层未结算":
        !Complete?Recorded?"部分已记录":"记录未核实":
        Recorded?"已记录":"历史无记录";
    internal string Title=>Recorded?string.Join("  ›  ",Choices):
        !Complete?"无法核实本人的选择记录":Pending?"等待本层操作回执":"未见选择记录";
    internal string Detail=>$"整层 · 回复 {Value(Healed)} · 升级 {Value(Upgraded)} · 移除 {Value(Removed)}";
    static string Value(int? n)=>n?.ToString(CultureInfo.InvariantCulture)??"—";

    // Exact, case-sensitive option IDs, not localized option names or
    // inferred outcomes. An unrecognised ID is still a genuine receipt.
    static string Describe(string id)=>id switch{
        "HEAL"=>"休息","SMITH"=>"锻造","TOKE"=>"移除卡牌","DIG"=>"挖掘",
        "CLONE"=>"复制","COOK"=>"烹饪","EVOLVE"=>"进化","HATCH"=>"孵化",
        "KINDLE"=>"添火","LIFT"=>"举重","MEND"=>"修补","RESTORE"=>"恢复",
        _=>"ID: "+id
    };

    internal static CampRow Read(int floor,int act,bool pending,IReadOnlyList<string> receipts,
        int? healed,int? upgraded,int? removed)
    {
        var names=new List<string>();
        bool complete=receipts!=null;
        if(receipts!=null)foreach(string id in receipts){
            if(string.IsNullOrWhiteSpace(id) || id.Length>128 ||
               id.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format)){
                complete=false;
                continue;
            }
            names.Add(Describe(id));
        }
        return new(floor,act,pending,names.ToArray(),healed>=0?healed:null,
            upgraded>=0?upgraded:null,removed>=0?removed:null){Complete=complete};
    }
}

internal sealed record CampLedger(string Summary,CampRow[] Rows)
{
    internal static CampLedger Collect(IEnumerable<CampRow> camps)
    {
        var rows=camps.OrderByDescending(row=>row.Floor).ToArray();
        int choices=rows.Sum(row=>row.Choices.Length);
        string note=rows.Length==0?"本局尚无营火记录":$"营火 {rows.Length} 层 · 已记录 {choices} 次选择";
        if(rows.Any(row=>row.Pending))note+=" · 本层未结算";
        return new(note,rows);
    }
}
