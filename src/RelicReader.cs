using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Rewards;

namespace PrismHUD;

internal sealed partial class Bridge
{
    RelicSheet ReadRelicSheet(Player player,IScreenContext screen)
    {
        if(Profile==null)return null;
        var offers=new List<RelicInput>();
        static RelicInput DescribeRelic(RelicModel r,int? price=null)=>
            new(ModFacts.RelicKey(r),Clean(r.Title.GetFormattedText()),price);
        var owned=player.Relics.Where(r=>!r.IsMelted).Select(r=>DescribeRelic(r)).ToArray();
        if(screen is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} store &&
            ReferenceEquals(store.Inventory.Player,player)){
            // A refresh can briefly keep the old slot alongside its replacement.
            // Ignore retired prices and omit the item if live quotes disagree.
            var prices=new Dictionary<RelicModel,int>(ReferenceEqualityComparer.Instance);
            foreach(var slot in store.GetAllSlots()){
                if(!Live(slot) || slot.IsQueuedForDeletion() ||
                   slot.Entry is not MerchantRelicEntry {Model:{ } relic} entry ||
                   !CueBindings.Available(entry,store.Inventory,relic))continue;
                int price=entry.Cost;
                if(price<0)continue;
                if(!prices.TryAdd(relic,price) && prices[relic]!=price)prices[relic]=-1;
            }
            foreach(var (item,price) in prices)
                if(price>=0)offers.Add(DescribeRelic(item,price));
        }else if(screen is NTreasureRoom or NChooseARelicSelection or NRewardsScreen {IsComplete:false}){
            var seen=new HashSet<RelicModel>(ReferenceEqualityComparer.Instance);
            // Do not inspect an unopened chest's pending rewards. Only
            // visible, instantiated holders belong to the comparison.
            foreach(var node in ((Node)screen).FindChildren("*","",true,false)){
                if(node is not Control control || !Live(control) || control.IsQueuedForDeletion())continue;
                RelicModel candidate=(screen,control) switch{
                    (NTreasureRoom,NTreasureRoomRelicHolder h) when Live(h.Relic)=>h.Relic.Model,
                    (NChooseARelicSelection,NRelicBasicHolder h) when Live(h.Relic)=>h.Relic.Model,
                    (NRewardsScreen,NRewardButton {Reward:RelicReward reward}) when !reward.SuccessfullySelected=>reward.Relic,
                    _=>null
                };
                if(candidate!=null && seen.Add(candidate))offers.Add(DescribeRelic(candidate));
            }
        }
        return Profile.InspectRelics(owned,offers.ToArray(),player.Gold,player.Potions.Count(),player.MaxPotionCount);
    }
}
