using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rewards;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    const BindingFlags OfferFields=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly FieldInfo QuoteLabel=typeof(NMerchantSlot).GetField("_costLabel",OfferFields);
    static readonly FieldInfo ShownCard=typeof(NMerchantCard).GetField("_cardNode",OfferFields);
    static readonly FieldInfo ShownBottle=typeof(NMerchantPotion).GetField("_potionNode",OfferFields);
    static readonly FieldInfo ShownGear=typeof(NMerchantRelic).GetField("_relicNode",OfferFields);
    // Do not initialise EnergyCost or DynamicVars on an offered model.
    static readonly FieldInfo OfferEnergy=typeof(CardModel).GetField("_energyCost",OfferFields);
    static readonly FieldInfo OfferBase=typeof(CardEnergyCost).GetField("_base",OfferFields);
    static readonly FieldInfo OfferVars=typeof(CardModel).GetField("_dynamicVars",OfferFields);
    static readonly FieldInfo BottleVars=typeof(PotionModel).GetField("_dynamicVars",OfferFields);
    static string OfferName(string table,string id)=>Clean(new LocString(table,id+".title").GetFormattedText());

    static bool OfferVisible(CanvasItem node,Control root)
    {
        for(Node n=node;n!=null;n=n.GetParent()){
            if(!GodotObject.IsInstanceValid(n) || n.IsQueuedForDeletion() ||
               n is CanvasItem c && (!Live(c) || c.SelfModulate.A<=.05f))return false;
            if(ReferenceEquals(n,root))return true;
        }
        return false;
    }
    static bool NativeOffer(object model)=>model?.GetType().Assembly==typeof(CardModel).Assembly;
    static int? DisplayedPrice(NMerchantSlot slot)
    {
        // MerchantEntry.Cost invokes pricing hooks. Only parse the label
        // already drawn for the exact visible slot; no quotes on demand.
        return QuoteLabel?.GetValue(slot) is Label price && OfferVisible(price,slot) &&
            int.TryParse(price.Text?.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int cost)?cost:null;
    }

    static Control OfferArt(NMerchantSlot slot,object item)=>slot switch{
        NMerchantCard when ShownCard?.GetValue(slot) is NCard c && OfferVisible(c,slot) && ReferenceEquals(c.Model,item)=>c,
        NMerchantPotion when ShownBottle?.GetValue(slot) is NPotion p && OfferVisible(p,slot) && ReferenceEquals(p.Model,item)=>p,
        NMerchantRelic when ShownGear?.GetValue(slot) is NRelic r && OfferVisible(r,slot) && ReferenceEquals(r.Model,item)=>r,
        _=>null};

    static OfferRow InspectOfferCard(CardModel card,DeckProfile profile,int? price)
    {
        bool native=NativeOffer(card);
        string key=card.Id.Entry;
        string name=native?OfferName("cards",key):key;
        if(native && card.CurrentUpgradeLevel>0)name+=card.CurrentUpgradeLevel==1?"+":"+"+card.CurrentUpgradeLevel;
        var row=OfferRow.Pending(name,"卡牌",price,AdvisorCompat.InVocabulary("card",key));
        if(!native || profile==null)return row;
        var primary=card.Enchantment;
        string enchant=primary==null?"":AdvisorCompat.InVocabulary("enchantment",primary.Id.Entry) switch{
            true=>" · 主附魔已收录",false=>" · 主附魔词表外",_=>" · 主附魔待核对"};
        if(OfferEnergy?.GetValue(card) is not CardEnergyCost energy || OfferBase?.GetValue(energy) is not int cost ||
           OfferVars?.GetValue(card) is not DynamicVarSet vars || cost<0 ||
           vars.TryGetValue("CalculatedDamage",out _) || vars.TryGetValue("CalculationBase",out _) ||
           card.Affliction!=null || energy.CostsX || card.HasStarCostX || card.TemporaryStarCost!=null ||
           energy.HasLocalModifiers || card.BaseReplayCount!=0 ||
           card.ExtraReplayThisTurn!=0 || primary!=null && !NativeOffer(primary))
            return row with{Reason="含动态效果",Detail="按牌面核对费用与附加效果"+enchant};
        var fx=ModFacts.Enchantments(card);
        if(!fx.Complete || fx.Unknown)return row with{Reason="附魔未核实",Detail="不将部分增量当作完整效果"+enchant};
        var kind=card.Type switch{CardType.Skill=>DeckKind.Skill,CardType.Attack=>DeckKind.Attack,
            CardType.Power=>DeckKind.Power,_=>DeckKind.Other};
        var desc=new DeckCard(key,name,kind,cost,Blocks:card.GainsBlock);
        if(!desc.Known || desc.Energy<0)return row;
        var gain=profile.Gain(desc);
        var basis=desc.Fee+enchant;
        if(fx.Count>1)basis+=$" · 共 {fx.Count} 层";
        var result=row.Card(gain,basis);
        return result.Score!=null?result:result with{Detail=result.Detail+enchant};
    }

    static OfferRow InspectBottle(PotionModel item,int? price,bool bark)
    {
        bool native=NativeOffer(item);
        string id=item.Id.Entry;
        var row=OfferRow.Pending(native?OfferName("potions",id):id,"药水",price,
            AdvisorCompat.InVocabulary("potion",id));
        if(!native)return row;
        if(item is FoulPotion)return row with{State=OfferState.Conflict,Reason="战斗中波及自己",Detail="使用前核对自身生命和格挡。"};
        if(bark)return row with{Reason="神圣树皮 · 核对实际药效",Detail="不把基础值当作强化后的结果。"};
        if(BottleVars?.GetValue(item) is not DynamicVarSet vars)return row;
        var (name,field)=item switch{
            FirePotion=>("单体基础伤害","Damage"),
            ExplosiveAmpoule=>("群体基础伤害","Damage"),
            BlockPotion=>("基础格挡","Block"),
            _=>("","")};
        if(field=="" || !vars.TryGetValue(field,out var value) || !NativeOffer(value))return row;
        var amount=value.BaseValue;
        if(amount is <=0 or >100000)return row;
        return row with{State=OfferState.Neutral,Reason=$"{name} {amount:0.##}",Detail="仅列基础数值，不预测下一场战斗。"};
    }

    // Called only by the compatibility pane. Its results never enter the
    // controller menu, real hand, ownership, reward or purchase handlers.
    internal OfferReview ReadOfferReview(Player player)
    {
        try{
            if(!Solo || PilotGuard.Moving || player==null || RunSession.State is not {Players.Count:1} run ||
               !ReferenceEquals(run,player.RunState) || !ReferenceEquals(run.Players[0],player) ||
               !ReferenceEquals(RunSession.TrySoloPlayer(run),player))return null;
            var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
            string source=scene switch{
                NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} shop when ReferenceEquals(shop.Inventory.Player,player)=>"普通商店",
                NCardRewardSelectionScreen=>"卡牌奖励",NTreasureRoom=>"宝箱遗物",
                NChooseARelicSelection=>"遗物选择",NRewardsScreen {IsComplete:false}=>"奖励领取",_=>null};
            if(source==null || scene is not Control root || !OfferVisible(root,root))return null;
            int gold=player.Gold;
            var seen=new Dictionary<object,(int? Price,bool Enabled)>(ReferenceEqualityComparer.Instance);
            void Add(object item,int? price,bool enabled){
                if(item==null)return;
                if(seen.TryGetValue(item,out var prior)){
                    if(prior.Price!=price)price=null;
                    enabled&=prior.Enabled;
                }
                seen[item]=(price,enabled);
            }
            if(scene is NMerchantInventory store){
                foreach(var slot in store.GetAllSlots()){
                    if(!NativeOffer(slot) || !OfferVisible(slot,root) || slot.Entry is not { } entry ||
                       !NativeOffer(entry) || !entry.IsStocked || !ReferenceEquals(entry.Player,player))continue;
                    var item=CueBindings.Product(entry);
                    if(OfferArt(slot,item)!=null)Add(item,DisplayedPrice(slot),Live(slot.Hitbox)&&slot.Hitbox.IsEnabled);
                }
            }else foreach(var node in root.FindChildren("*","",true,false)){
                if(node is not Control control || !OfferVisible(control,root) || !NativeOffer(control))continue;
                switch(scene,control){
                    case (NCardRewardSelectionScreen pick,NCardHolder h) when OfferVisible(h.CardNode,h) &&
                        h.CardModel is { } c && ReferenceEquals(c,h.CardNode.Model) && RewardContains(pick,c):
                        Add(c,null,Live(h.Hitbox)&&h.Hitbox.IsEnabled);break;
                    case (NTreasureRoom,NTreasureRoomRelicHolder h) when OfferVisible(h.Relic,h):
                        Add(h.Relic.Model,null,true);break;
                    case (NChooseARelicSelection,NRelicBasicHolder h) when OfferVisible(h.Relic,h):
                        Add(h.Relic.Model,null,true);break;
                    case (NRewardsScreen,NRewardButton b) when b.Reward is { } reward &&
                        NativeOffer(reward) && !reward.SuccessfullySelected && ReferenceEquals(reward.Player,player):
                        Add(reward switch{RelicReward r=>r.Relic,PotionReward p=>p.Potion,_=>null},null,b.IsEnabled);break;
                }
            }
            if(seen.Count==0)return null;
            var profile=ReferenceEquals(player,deckOwner)&&ReferenceEquals(scene,deckScene)?Profile:null;
            var owned=player.Relics.Where(r=>!r.IsMelted).Select(r=>new RelicInput(ModFacts.RelicKey(r),"")).ToArray();
            bool Has(string id)=>owned.Any(r=>r.Key==id);
            bool sozu=Has("SOZU"),bloom=Has("MARK_OF_THE_BLOOM"),bark=Has("SACRED_BARK");
            var rows=new List<OfferRow>();
            foreach(var (item,quote) in seen){
                OfferRow row;
                if(item is CardModel card)row=InspectOfferCard(card,profile,quote.Price);
                else if(item is PotionModel potion)row=InspectBottle(potion,quote.Price,bark);
                else if(item is RelicModel relic){
                    string key=ModFacts.RelicKey(relic);
                    string name=NativeOffer(relic)?OfferName("relics",relic.Id.Entry):relic.Id.Entry;
                    row=OfferRow.Pending(name,"遗物",quote.Price,AdvisorCompat.InVocabulary("relic",relic.Id.Entry));
                    if(key.Length>0 && profile!=null)
                        row=row.Relic(profile.InspectRelics(owned,[new(key,name,quote.Price)],gold,
                            player.Potions.Count(),player.MaxPotionCount).Offers[0]);
                }else continue;
                bool bottle=item is PotionModel;
                rows.Add(row.Eligibility(gold,scene is NMerchantInventory,quote.Enabled,bottle&&sozu,
                    bottle&&!player.HasOpenPotionSlots,bloom&&NativeOffer(item)&&item is BloodPotion or RegenPotion));
            }
            return rows.Count==0 || PilotGuard.Moving || !ReferenceEquals(scene,ActiveScreenContext.Instance?.GetCurrentScreen()) ||
                !ReferenceEquals(run,RunSession.State) || gold!=player.Gold?null:new(source,gold,rows.ToArray());
        }catch(Exception ex){Stats.Issue("候选适配暂不可用",ex);return null;}
    }
}
