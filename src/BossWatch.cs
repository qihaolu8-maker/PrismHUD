using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal static partial class AdvisorCompat
{
    // A changed selection invalidates the hint but never cancels the manual stop.
    sealed class BossWatch(Player player,object session,RelicModel[] offered)
    {
        BossFacts previous;
        ulong nextCheck;
        public BossGuide Guide {get;private set;}

        public bool Refresh(NTreasureRoom room)
        {
            if(!room.IsVisibleInTree() || RunSession.State is not RunState run ||
               run.CurrentRoom is not CombatRoom {RoomType:RoomType.Boss} ||
               !ReferenceEquals(player.RunState,run) ||
               !ReferenceEquals(MegaCrit.Sts2.Core.Context.LocalContext.GetMe(run),player) ||
               !SessionFor(room,out var state) || !ReferenceEquals(state,session) ||
               !Read<bool>(state,"Opened") || Read<bool>(state,"ChestCompleted") ||
               Read<bool>(state,"SelectionInProgress") || Read<bool>(state,"TransitionRequested"))return false;
            var rewards=Read<object>(state,"LocalRewards");
            if(!ReferenceEquals(Read<Player>(rewards,"Player"),player))return false;
            var items=Read<IReadOnlyList<RelicReward>>(rewards,"Options");
            var taken=Read<HashSet<int>>(rewards,"SelectedIndexes");
            int n=0;
            for(int i=0;i<items.Count;i++)
            {
                if(taken.Contains(i))continue;
                if(n>=offered.Length||!ReferenceEquals(offered[n],items[i].Relic))return false;
                n++;
            }
            if(n!=offered.Length)return false;
            var now=Time.GetTicksMsec();
            if(now<nextCheck)return true;
            nextCheck=now+500;
            var cards=player.Deck.Cards;
            var mod=ModFacts.For(player);
            var ids=mod.ActiveIds;
            if(previous!=null && ids.SequenceEqual(previous.Owned))ids=previous.Owned;
            var facts=new BossFacts(player.Creature.CurrentHp,player.Creature.MaxHp,cards.Count,
                cards.Count(c=>c.Type==CardType.Attack),
                cards.Count(c=>c.IsBasicStrikeOrDefend && c.IsRemovable),
                cards.Count(c=>c.Type==CardType.Curse && c.IsRemovable && c.Id.Entry!="GUILTY"),
                cards.Count(c=>c.IsBasicStrikeOrDefend && c.IsTransformable),
                cards.Count(c=>c.IsUpgradable && !c.IsBasicStrikeOrDefend),
                cards.Count(c=>!c.EnergyCost.CostsX && c.EnergyCost.Canonical is 0 or 1),
                cards.Count(c=>!c.EnergyCost.CostsX && c.EnergyCost.Canonical>=2),
                player.MaxEnergy,player.Potions.Count(p=>!mod.NoHeal ||
                    p is not (MegaCrit.Sts2.Core.Models.Potions.BloodPotion or MegaCrit.Sts2.Core.Models.Potions.RegenPotion)),
                player.MaxPotionCount,run.CurrentActIndex+1,run.GameMode==GameMode.Blitz,ids,mod.NoHeal,
                cards.Count(c=>c.IsBasicStrikeOrDefend && c.IsTransformable && ModFacts.Enchantments(c).Count>1),
                ui.Policy.Guard);
            if(facts==previous)return true;
            var lines=offered.Select(r=>new BossLine(Bridge.Clean(r.Title.GetFormattedText()),r.Icon,
                !knownRelics.Contains(r.Id.Entry),facts.Rate(ModFacts.Id(r)),r)).ToArray();
            if(lines.Any(x=>string.IsNullOrWhiteSpace(x.Name)))throw new InvalidDataException("Missing relic title");
            Guide=new BossGuide(lines);
            previous=facts;
            GD.Print($"[PrismHUD] Boss rules · {lines.Length} slots · {Guide.Title} · manual");
            return true;
        }
    }
}
