using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PrismHUD;

// A receipt identifies a model, not a price, an order number or proof
// that the player still owns it. A missing translation is not a lost receipt.
internal sealed record PurchaseItem(string Kind,string Name,string Id,bool Known)
{
    internal string Label=>Kind+" · "+Name;
    internal static bool Usable(string value)=>!string.IsNullOrWhiteSpace(value) && value.Length<=128 &&
        !value.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==UnicodeCategory.Format);

    internal static PurchaseItem Read(string kind,string id,string title){
        if(!Usable(id))return null;
        bool known=Usable(title) && title!=id;
        return new(kind,known?title:"ID: "+id,id,known);
    }
}

internal sealed record PurchaseRow(int Floor,int Act,bool Pending,int? Spent,int? Gained,
    int? Lost,int? Stolen,int? Added,int? Removed,PurchaseItem[] Items)
{
    internal int? Balance {get;init;}
    internal bool Complete {get;init;}=true;
    internal bool Recorded=>Items.Length>0;
    internal string Status=>Pending?"本层未结算":!Complete?Recorded?"部分记录":"记录未核实":
        Recorded?"已记录":"未见明细";
    internal string Title=>Recorded?string.Join("、",Items.Select(item=>item.Name)):
        !Complete?"购买记录未核实":Spent>0?"有支出 · 明细未列":"未见购买明细";
    static string Amount(int? n)=>n?.ToString(CultureInfo.InvariantCulture)??"—";
    // A recovered theft decrements GoldStolen instead of incrementing
    // GoldGained. StolenLoot is not another debit and is never added here.
    internal string Theft=>Stolen<0?$"净追回 {-(long)Stolen.Value}":"净被盗 "+Amount(Stolen);
    internal string Detail=>$"整层 · 支出 {Amount(Spent)} · 获得 {Amount(Gained)} · 失去 {Amount(Lost)} · {Theft}";
    internal string CardNote=>$"整层增牌 {Amount(Added)} · 移除 {Amount(Removed)}（不等于购买数量）";
}

internal sealed record PurchaseLedger(string Summary,PurchaseRow[] Rows)
{
    internal static PurchaseLedger Collect(IEnumerable<PurchaseRow> shops)
    {
        var rows=shops.OrderByDescending(row=>row.Floor).ToArray();
        if(rows.Length==0)return new("本局尚无商店记录",rows);
        var closed=rows.Where(row=>!row.Pending).ToArray();
        int known=closed.Count(row=>row.Spent>=0);
        long spent=closed.Sum(row=>Math.Max(0L,row.Spent??0));
        string scope=known==closed.Length?"已结算支出":"可核支出";
        string total=known==0?"结算支出待核实":$"{scope} {spent} 金";
        return new($"商店 {rows.Length} 层 · {total}",rows);
    }
}
