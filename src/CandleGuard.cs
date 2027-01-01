using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using Sts2Headless;

namespace PrismHUD;

// BetterExperience.BlueCandle.AfterCardPlayed deals 1 unblockable damage
// for playing a curse. Never count block or assume another trigger saves us.
internal static class CandleGuard
{
    internal const string Warning="蓝蜡烛 · 1 点不可格挡自伤，已排除打出诅咒";
    internal const string Stop="蓝蜡烛 · 仅剩 1 血，不要打出诅咒";
    internal const string Manual="已排除致命诅咒 · 请手动决定下一步";

    internal static bool Fatal(Player player,Choice choice)=>
        player?.Creature is {CurrentHp:<=1} && choice is {Kind:ActionKind.PlayCard,A:CardModel card} &&
        ReferenceEquals(card.Owner,player) && PlayableEnergy.Candle(card);

    // Only on the fresh combat decision before encoding. Preserve the order
    // and object identities of surviving actions and never edit a score array.
    internal static bool Filter(Player player,Decision menu)=>
        menu?.Kind==DecisionKind.Combat && player?.Creature is {CurrentHp:<=1} &&
        menu.Choices.RemoveAll(c=>Fatal(player,c))!=0;

    // The adapter auto-submits a sole option. Losing the last playable card
    // is not permission to discard, drink or end the turn on the user's behalf.
    internal static bool NeedsReview(Decision menu)=>menu.Choices.Count==0 ||
        menu.Choices.All(c=>c.Kind is ActionKind.EndTurn or ActionKind.DiscardPotion) ||
        menu.Choices.Count==1 && menu.Choices[0].Kind!=ActionKind.PlayCard;

    internal static bool Current(Player p,Decision menu,Choice pick)=>
        menu?.Kind==DecisionKind.Combat && pick!=null && !NeedsReview(menu) &&
        !menu.Choices.Any(c=>Fatal(p,c) || FoulGuard.Fatal(p,c)) && menu.Choices.Any(c=>ReferenceEquals(c,pick));
}
