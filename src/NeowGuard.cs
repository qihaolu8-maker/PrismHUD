using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// BetterExperience adds a non-relic "skip" to Ancient events. It has no
// dedicated token in this adapter. Only intervene on a verified Neow offer.
internal static class NeowGuard
{
    internal const string Key="BETTER_CHARACTERS_ANCIENT_SKIP";
    internal static bool Skip(Choice c)=>c is {Kind:ActionKind.EventOption,
        A:EventOption {TextKey:Key,Relic:null,IsProceed:false}};

    static bool Live(Neow e,EventOption o)=>o is {IsLocked:false,WasChosen:false,IsProceed:false} &&
        e.CurrentOptions.Any(x=>ReferenceEquals(x,o));

    static bool Benefit(Player p,Neow e,EventOption o)
    {
        if(!Live(e,o) || o.Relic==null || o.WillKillPlayer!=null ||
           o.Relic.GetType().Assembly!=typeof(Neow).Assembly)return false;
        // Subset of Neow's positive pool. Do not treat a curse trade, a
        // forced transform, or an unrecognized modded relic as a free choice.
        return o.Relic.Id.Entry switch{
            "KALEIDOSCOPE" or "BOOMING_CONCH" or "WINGED_BOOTS" or "LOST_COFFER" or "PHIAL_HOLSTER"=>true,
            "PRECISE_SCISSORS"=>p.Deck.Cards.Any(c=>c.IsRemovable && (c.IsBasicStrikeOrDefend ||
                c.Type==CardType.Curse && c.Id.Entry!="GUILTY")),
            "FISHING_ROD"=>p.Deck.Cards.Any(c=>c.IsUpgradable),
            _=>false
        };
    }

    static Neow Current(Player p)=>p!=null && ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)) &&
        RunManager.Instance?.EventSynchronizer?.GetEventForPlayer(p) is Neow {IsFinished:false} e &&
        ReferenceEquals(e.Owner,p)?e:null;

    internal static bool Filter(Player p,Decision d)
    {
        if(d?.Kind!=DecisionKind.Event)return false;
        int index=d.Choices.FindIndex(Skip);
        if(index<0 || Current(p) is not Neow e ||
           !Live(e,(EventOption)d.Choices[index].A) || d.Choices.Count(Skip)!=1 ||
           !d.Choices.Exists(c=>c.Kind==ActionKind.EventOption && c.A is EventOption o && Benefit(p,e,o)))return false;
        // Keep every other original Choice in order. Do not touch the live
        // EventModel, its buttons or the player's ability to skip manually.
        d.Choices.RemoveAt(index);
        return true;
    }

    // The recommendation might predate a screen refresh. Never replay such
    // a skip into a different offer, even if its text is identical.
    internal static bool Reject(Player p,Choice c)
    {
        if(!Skip(c) || Current(p) is not Neow e)return false;
        return !Live(e,(EventOption)c.A) || e.CurrentOptions.Any(o=>Benefit(p,e,o));
    }
}
