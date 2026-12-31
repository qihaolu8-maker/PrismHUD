using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using SpireHost.Obs.Encoding;
using Sts2Headless;

namespace PrismHUD;

// Only the transient SpireNet hand row is corrected. No mutation of a
// CardModel, its cost, the playability bit, the relic, or the native damage.
internal static class PlayableEnergy
{
    // AlphaDefectAdvisor 3.0.2, v0.115.0 adapter, SchemaV1.CARDS.
    internal static readonly Guid Adapter=new("94549245-72d1-4266-9a06-84e5ac784ddf");
    const int Cards=1, Hand=1, Energy=6, Flags=18, Playable=1;

    internal static bool Candle(CardModel card)=>card?.Type==CardType.Curse &&
        Has(card.Owner,"BetterExperience.BlueCandle");

    static bool Has(Player player,string type)=>player!=null &&
        player.Relics.Any(r=>r!=null && !r.IsMelted && r.GetType().FullName==type);

    // Harmony injects the encoder's private _w field as ____w (three extra
    // underscores). Run after native CanPlay has populated this exact row.
    internal static void AfterCardRow(CardModel __0,int __1,int __2,int __3,int __result,FrameWriter ____w)
    {
        if(__1!=Hand || __2!=0 || __0?.Type is not (CardType.Curse or CardType.Status) ||
           __0.IsCanonical || !RunManager.Instance.IsSingleplayerOrFakeMultiplayer)return;
        var player=__0.Owner;
        var hand=player?.PlayerCombatState?.Hand.Cards;
        if(hand==null || (uint)__3>=(uint)hand.Count || !ReferenceEquals(hand[__3],__0) ||
           !ReferenceEquals(player,RunSession.TryAdvicePlayer(RunSession.State)))return;
        var cost=__0.EnergyCost;
        if(cost.CostsX || cost.Canonical!=-1)return;
        if(__0.Type==CardType.Curse ? !Candle(__0) : !Has(player,"BetterExperience.MedicalKit"))return;
        CorrectRow(____w,__result,__3,cost.GetAmountToSpend());
    }

    internal static void CorrectRow(FrameWriter writer,int row,int pos,int spend)
    {
        if(spend!=0 || (uint)row>=(uint)writer.Count(Cards) ||
           writer.Get(Cards,row,0)!=Hand || writer.Get(Cards,row,1)!=0 || writer.Get(Cards,row,2)!=pos ||
           (writer.Get(Cards,row,Flags)&Playable)==0 || writer.Get(Cards,row,Energy)!=-1)return;
        writer.Set(Cards,row,Energy,spend);
    }
}
