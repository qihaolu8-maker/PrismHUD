using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Snapshot of visible labels, not a MerchantEntry or a purchase ticket.
internal sealed record BasketRow(int Slot,MarketKind Kind,string Id,string Name,int? Price,string Block="",string Note="");
internal sealed record BasketStock(int Gold,int FreeSlots,bool NoPotions,BasketRow[] Rows);

internal sealed class QuoteBasket
{
    internal const int Limit=3;
    readonly List<BasketRow> picks=new(Limit);
    internal BasketStock Stock {get;private set;}
    internal IReadOnlyList<BasketRow> Picks=>picks;
    internal int Reserve {get;private set;}
    internal long Total=>picks.Sum(r=>(long)r.Price.Value);
    internal long Balance=>(Stock?.Gold??0)-Total;
    internal long AfterReserve=>Balance-Reserve;
    internal int Bottles=>picks.Count(r=>r.Kind==MarketKind.Potion);
    internal bool Reprice=>picks.Any(r=>r.Kind==MarketKind.Relic && r.Id is "MEMBERSHIP_CARD" or "THE_COURIER");

    internal bool Bind(BasketStock next)
    {
        if(ReferenceEquals(next,Stock))return false;
        picks.Clear();
        Stock=null;
        if(next is not {Gold:>=0,FreeSlots:>=0,Rows.Length:>0 and <=64})return true;
        var slots=new HashSet<int>();
        foreach(var row in next.Rows){
            if(row==null || row.Slot<0 || !Enum.IsDefined(row.Kind) ||
               string.IsNullOrWhiteSpace(row.Name) || !slots.Add(row.Slot))return true;
        }
        Stock=next;
        return true;
    }
    internal void SetReserve(int value){
        if(value is 0 or 50 or 100)Reserve=value;
    }
    internal void Clear()=>picks.Clear();
    internal bool Selected(BasketRow row)=>picks.Exists(c=>ReferenceEquals(c,row));
    internal string Blocked(BasketRow row)
    {
        if(row==null || Stock==null || !Stock.Rows.Any(item=>ReferenceEquals(item,row)))return "报价已更新";
        if(Selected(row))return "";
        if(!string.IsNullOrEmpty(row.Block))return row.Block;
        if(string.IsNullOrWhiteSpace(row.Id))return "商品未核实";
        if(row.Price is not >=0)return "价格未核实";
        bool bottle=row.Kind==MarketKind.Potion;
        static bool Sozu(BasketRow r)=>r.Kind==MarketKind.Relic && r.Id=="SOZU";
        if(bottle && Stock.NoPotions)return "添水 · 不能获得药水";
        if(bottle && picks.Exists(Sozu) || Sozu(row) && Bottles>0)return "添水与药水不能同篮";
        if(bottle && Stock.FreeSlots<=Bottles)return Stock.FreeSlots==0?"药水槽已满":"药槽已计入试算";
        if(row.Kind==MarketKind.Removal && picks.Exists(r=>r.Kind==MarketKind.Removal))return "已计入一次删牌";
        return picks.Count>=Limit?"试算篮已满":"";
    }
    internal bool Toggle(BasketRow row)
    {
        // Distinct copies with the same translated name are separate slots.
        int pos=picks.FindIndex(p=>ReferenceEquals(p,row));
        if(pos>=0){picks.RemoveAt(pos);return true;}
        if(Blocked(row).Length!=0)return false;
        // Allow overspending in the calculator so the shortfall is visible.
        picks.Add(row);
        return true;
    }
}
