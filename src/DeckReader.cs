using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal DeckProfile Profile {get;private set;}
    internal DeckOffers Comparison {get;private set;}
    internal string BuildHint {get;private set;}="";
    Player deckOwner;
    IScreenContext deckScene;
    ulong nextProfile;
    bool panelRead,profileOnly;
    ulong retryDeck;
    Choice comparedChoice;
    int lastGold;
    static readonly System.Reflection.FieldInfo RewardList=typeof(NCardRewardSelectionScreen).GetField("_options",ChoiceFields);

    internal static DeckCard Describe(CardModel c)=>Describe(c,ModFacts.Enchantments(c));

    static DeckCard Describe(CardModel c,EnchantFacts fx)
    {
        var kind=c.Type switch{
            CardType.Attack=>DeckKind.Attack,CardType.Skill=>DeckKind.Skill,CardType.Power=>DeckKind.Power,
            CardType.Curse=>DeckKind.Curse,_=>DeckKind.Other};
        var cost=c.EnergyCost;
        return new(c.Id.Entry,Clean(c.Title),kind,cost.Canonical,cost.CostsX,c.GainsBlock,
            c.IsBasicStrikeOrDefend,c.IsUpgraded,c.Enchantment!=null,c.IsRemovable,c.IsUpgradable,
            c.GetType().Assembly==typeof(CardModel).Assembly,!fx.Complete||fx.Unknown);
    }

    internal static DeckProfile Scan(Player p)=>new(Clean(p.Character.Title.GetFormattedText()),p.MaxEnergy,p.Relics.Count,
        p.Deck.Cards.Select(Describe).ToArray(),p.Relics.Where(r=>!r.IsMelted &&
            r.GetType().Assembly==typeof(CardModel).Assembly).Select(r=>r.Id.Entry).ToArray());

    // Use only the preview already constructed for this option. Never call
    // UpgradeInternal, clone a card, apply a modifier or execute any Choice.
    static readonly (string Key,string Label)[] PreviewVars={("Block","基础格挡"),("Damage","基础伤害"),("Cards","卡牌数值")};
    internal static string UpgradeDelta(CardModel card,object preview)
    {
        if(preview is not CardModel next || next.GetType()!=card.GetType() ||
           next.GetType().Assembly!=typeof(CardModel).Assembly || next.Id.Entry!=card.Id.Entry ||
           next.CurrentUpgradeLevel!=card.CurrentUpgradeLevel+1)return "";
        var old=card.EnergyCost;var cost=next.EnergyCost;
        if(!old.CostsX && !cost.CostsX && old.Canonical>=0 && cost.Canonical>=0 && old.Canonical!=cost.Canonical)
            return $"基础费用 {old.Canonical} → {cost.Canonical}";
        foreach(var (key,label) in PreviewVars){
            if(card.DynamicVars.TryGetValue(key,out var a) && next.DynamicVars.TryGetValue(key,out var b) &&
               a.BaseValue>=0 && b.BaseValue>=0 && a.BaseValue!=b.BaseValue)
                return $"{label} {a.BaseValue:0.##} → {b.BaseValue:0.##}";
        }
        return "";
    }

    static bool Same(Choice a,Choice b)=>a!=null && b!=null && a.Kind==b.Kind &&
        ReferenceEquals(a.A,b.A) && a.F0==b.F0;
    static bool RewardContains(NCardRewardSelectionScreen reward,CardModel card)=>
        Live(reward) && RewardList?.GetValue(reward) is IReadOnlyList<CardCreationResult> list &&
        list.Count(x=>ReferenceEquals(x.Card,card))==1;

    DeckOffers Compare(IScreenContext scene,Player p,Decision d,Choice model)
    {
        var items=new List<DeckPick>();
        string title;
        if(scene is NCardRewardSelectionScreen reward && Live(reward) &&
           RewardList?.GetValue(reward) is IReadOnlyList<CardCreationResult> list){
            title="卡牌奖励";
            foreach(var result in list){
                if(result.Card is not CardModel c || !RewardContains(reward,c))continue;
                var card=Describe(c);
                items.Add(new(card,Profile.Evaluate(card),model?.Kind==ActionKind.PickCardReward && ReferenceEquals(model.A,c),
                    Gain:Profile.Gain(card)));
            }
        }else if(scene is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} market &&
                ReferenceEquals(market.Inventory.Player,p)){
            title="商店卡牌";
            foreach(var slot in market.GetAllSlots()){
                if(!Live(slot) || slot.Entry is not MerchantCardEntry entry ||
                   entry.CreationResult?.Card is not CardModel c ||
                   !CueBindings.Available(entry,market.Inventory,c))continue;
                int price=entry.Cost;
                if(price<0)continue;
                var card=Describe(c);
                bool match=model?.Kind==ActionKind.Buy && ReferenceEquals(model.A,c) && model.F0==price && price<=p.Gold;
                items.Add(new(card,Profile.Evaluate(card),match,price,Gain:Profile.Gain(card)));
            }
        }else if(scene is NDeckUpgradeSelectScreen && d?.Kind==DecisionKind.CardSelect){
            title="可选升级";
            foreach(var action in d.Choices){
                if(action.Kind!=ActionKind.SelectCard || action.A is not CardModel {IsUpgradable:true} c ||
                   !p.Deck.Cards.Any(x=>ReferenceEquals(x,c)))continue;
                var card=Describe(c);
                items.Add(new(card,Profile.Evaluate(card,true),Same(model,action),null,UpgradeDelta(c,action.B)));
            }
        }else return null;
        // The verified current advice stays first, even when the explanatory
        // score would prefer another card. Upgrades keep their separate scale.
        return new(title,items.OrderByDescending(x=>x.Model).ThenBy(x=>x.Price>p.Gold)
            .ThenBy(x=>x.Gain is {Reliable:false}).ThenByDescending(x=>x.Gain?.Points??x.Fit.Level).ToArray(),p.Gold);
    }

    string Explain(IScreenContext scene,Player p,Choice choice)
    {
        if(choice==null)return "";
        if(scene is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} market &&
           ReferenceEquals(market.Inventory.Player,p) && choice.Kind==ActionKind.Buy){
            var slot=CueBindings.FindSlot(market,choice.A);
            if(!Live(slot) || !Live(slot.Hitbox) || !slot.Hitbox.IsEnabled ||
               !CueBindings.PriceMatches(choice,slot.Entry,p.Gold))return "";
            if(choice.A is MerchantCardRemovalEntry)return "删牌参考 · "+Profile.Remove.Name;
            if(choice.A is not CardModel)return "";
        }else if(scene is NCardRewardSelectionScreen reward){
            // A reroll may replace an option with another card of the same title.
            if(choice.Kind!=ActionKind.PickCardReward || choice.A is not CardModel pick ||
               !RewardContains(reward,pick))return "";
        }else if(scene is NDeckUpgradeSelectScreen && choice.Kind==ActionKind.SelectCard &&
                 choice.A is CardModel {IsUpgradable:true} original && p.Deck.Cards.Any(c=>ReferenceEquals(c,original))){
            string delta=UpgradeDelta(original,choice.B);
            return delta.Length==0?Profile.Evaluate(Describe(original),true).Reason:delta;
        }else return "";
        var selected=(CardModel)choice.A;
        var fx=ModFacts.Enchantments(selected);
        if(!fx.Complete)return "附魔未核实 · 请查看牌面实际效果";
        if(fx.Count>1){
            string gain=(fx.Damage>0?$"伤害 +{fx.Damage} ":"")+(fx.Block>0?$"格挡 +{fx.Block}":"");
            return $"多重附魔 ×{fx.Count} · "+gain+(fx.Unknown?"含未计入效果":"");
        }
        var rating=Profile.Gain(Describe(selected,fx));
        return rating.Reliable?rating.Delta+" · "+rating.Reason:rating.Reason;
    }

    internal void ClearBuild()
    {
        deckScene=null;deckOwner=null;Profile=null;Comparison=null;comparedChoice=null;
        nextProfile=0;BuildHint="";panelRead=false;
    }

    internal void ReadBuild(ulong now,bool panel,bool inline,bool onlyProfile=false)
    {
        BuildHint="";
        if(now<retryDeck)return;
        try{
            var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
            bool relevant=scene is NCardRewardSelectionScreen or NDeckUpgradeSelectScreen or
                NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false};
            if(!Solo || PilotGuard.Moving || scene==null || (!panel && (!inline || !relevant ||
               !AnalysisEnabled || Manual.Length>0 || Shop!=null || PilotGuard.Confirmation.Waiting))){
                ClearBuild();return;
            }
            var p=RunSession.TryAdvicePlayer(RunSession.State);
            if(p==null || p.Deck.Cards.Count==0){ClearBuild();return;}
            var decision=PilotGuard.Watch.Peek(PilotGuard.Sample(p)) as Decision;
            var current=AnalysisEnabled&&!Thinking&&!AwaitingScreen?CurrentAdvice():null;
            var model=current==null?null:decision?.Choices.FirstOrDefault(c=>Same(c,current));
            if(!panel && model?.Kind is not (ActionKind.SelectCard or ActionKind.PickCardReward or ActionKind.Buy)){
                ClearBuild();return;
            }
            bool refresh=profileOnly!=onlyProfile || !ReferenceEquals(deckOwner,p) || !ReferenceEquals(deckScene,scene) ||
                now>=nextProfile || panelRead!=panel || Profile?.Count!=p.Deck.Cards.Count ||
                Profile?.Relics!=p.Relics.Count || lastGold!=p.Gold;
            if(refresh){
                profileOnly=onlyProfile;
                Profile=onlyProfile?OfferProfile(p):Scan(p);
                deckOwner=p;deckScene=scene;panelRead=panel;lastGold=p.Gold;nextProfile=now+500;
                Comparison=null;
            }
            // The compatibility view reads the already rendered quote. Do not
            // run the normal card comparison or pricing hooks for this page.
            if(onlyProfile)return;
            if(panel){
                if(refresh || !(ReferenceEquals(comparedChoice,model)||Same(comparedChoice,model))){
                    Comparison=Compare(scene,p,decision,model);
                    comparedChoice=model;
                }
            }else BuildHint=Explain(scene,p,model);
        }
        catch(Exception ex){
            ClearBuild();
            retryDeck=now+5000;
            Stats.Issue("构筑参考暂不可用",ex);
        }
    }
}
