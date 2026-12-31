using System;

namespace PrismHUD;

// Known describes one catalogue key, never the implementation of an item.
// Score is a deck-fit scale, not a probability or permission to acquire.
internal enum OfferState { Rated, Neutral, Conflict, Unknown }
internal sealed record OfferReview(string Source,int Gold,OfferRow[] Rows);
internal sealed record OfferRow(string Name,string Category,int? Price,bool? Known,
    int? Score,OfferState State,string Reason,string Detail)
{
    internal static OfferRow Pending(string name,string category,int? price,bool? known)=>
        new(name,category,price,known,null,OfferState.Unknown,
            "效果未核实","不按同名原版物品计分，请查看实际说明。");

    internal OfferRow Card(DeckGain gain,string basis)
    {
        if(!gain.Reliable)return this with{Reason="构筑证据不足",Detail=gain.Reason};
        if(gain.Points==0)return this with{State=OfferState.Neutral,Reason="未发现明确增益",Detail=gain.Reason};
        // DeckProfile.Gain is bounded to [-6,+6]. A zero or unverifiable
        // effect is not assigned an arbitrary midpoint.
        return this with{State=OfferState.Rated,Score=50+8*Math.Clamp(gain.Points,-6,6),
            Reason=gain.Reason,Detail=gain.Label+" · "+basis};
    }
    internal OfferRow Relic(RelicNote evidence)=>this with{
        State=evidence.Kind switch{
            Pairing.Conflict=>OfferState.Conflict,Pairing.Unknown=>OfferState.Unknown,_=>OfferState.Neutral},
        Reason=evidence.Summary,Detail=evidence.Detail};

    internal OfferRow Eligibility(int gold,bool shop,bool enabled,bool noPotions,bool full,bool noHeal)
    {
        if(noPotions)return Block("添水 · 无法获得新药水","请保留现有药水，腾空槽位也不能补充。");
        if(noHeal)return Block("禁疗 · 回复药水不能回血","无法作为回复手段。"+(full?"药水槽也已满。":""));
        if(full)return Block("药水槽已满","需要先腾出槽位，不自动丢弃或使用药水。");
        if(Price>gold)return Block($"金币不足 · 差 {Price-gold} 金",Reason);
        if(shop && !Price.HasValue)return this with{Score=null,State=OfferState.Unknown,
            Reason="价格未核实",Detail=Reason};
        if(!enabled)return Block("当前不可选","请等待界面刷新并核对限制。");
        return this;
    }
    OfferRow Block(string why,string detail)=>this with{
        State=OfferState.Conflict,Score=null,Reason=why,Detail=detail};
}
