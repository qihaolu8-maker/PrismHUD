using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    NCreature enemyNode;
    Creature victim;
    object combat;
    uint? combatId;
    string enemyLabel;
    int enemyHp;

    NMerchantSlot productSlot;
    MerchantEntry productEntry;
    object product;
    int wallet;
    float quotedPrice;

    void BindEnemy(NCombatRoom room,Creature actor,Choice choice)
    {
        var node=CueBindings.Enemy(room,actor,choice);
        if(!Live(node)||!Live(node.Hitbox))return;
        var entity=node.Entity;
        if(!ReferenceEquals(entity,victim)||enemyHp!=entity.CurrentHp||combatId!=entity.CombatId)
        {
            victim=entity;
            combatId=entity.CombatId;
            enemyHp=entity.CurrentHp;
            string number=combatId.HasValue?"#"+combatId.Value:"目标";
            enemyLabel=$"{number}   {Clean(entity.Name)}   ·   {enemyHp} HP";
        }
        enemyNode=node;
        combat=actor.CombatState;
    }

    Choice CurrentAdvice(){
        if(PilotGuard.Watch.Waiting || PulseRefreshing || CandleReviewing)return null;
        if(AdvisorCompat.Events?.Fixed is Choice safe)return safe;
        if(Value(controller,"pending")!=null)return null;
        var choice=Value(Value(controller,"visuals"),"previous") as Choice;
        if(Solo && InCombat && choice?.Kind is ActionKind.PlayCard or ActionKind.UsePotion && RunSession.State!=null){
            var p=RunSession.TryAdvicePlayer(RunSession.State);
            if(CandleGuard.Fatal(p,choice) || FoulGuard.Fatal(p,choice))return null;
        }
        if(PilotGuard.KeepingPotions && choice?.Kind is ActionKind.UsePotion or ActionKind.DiscardPotion)return null;
        return AdvisorCompat.Events?.Blocks(choice)==true || EventSafety.Forbidden(choice) || ObsoleteBottle(choice)?null:choice;
    }

    EnemyPoint? FollowEnemy()
    {
        if(!Live(enemyNode)||enemyNode.IsQueuedForDeletion() || !Live(enemyNode.Hitbox) ||
           !victim.IsHittable ||
           !CueBindings.SameEnemy(CurrentAdvice(),(CardModel)lastChoice.A,victim,enemyNode,combat,combatId)
           || victim.CurrentHp!=enemyHp)return null;
        var hit=Bounds(enemyNode.Hitbox);
        var intents=enemyNode.IntentContainer;
        return new EnemyPoint(hit,Live(intents)?Bounds(intents):default,enemyLabel){Unit=enemyNode,Actor=victim};
    }

    ActionCue? ShopCue(NMerchantInventory screen)
    {
        if(!screen.IsOpen||screen.Inventory==null)return null;
        var inventory=screen.Inventory;
        if(!ReferenceEquals(inventory.Player,RunSession.TryAdvicePlayer(RunSession.State)))return null;
        var choice=inventory.IsBlitzShop?null:CurrentAdvice();
        string title,tag;
        bool blitz=inventory.IsBlitzShop;
        if(blitz)
        {
            var sheet=Shop;
            if(sheet==null || sheet.Left<=0 || sheet.Left!=inventory.BlitzChoicesRemaining ||
               sheet.Order.Length==0)return null;
            var good=sheet.Goods[sheet.Order[0]];
            product=good.Source;
            tag="建议选择";
            title=good.Name;
            wallet=sheet.Left;
        }
        else
        {
            if(Shop!=null || choice?.Kind!=ActionKind.Buy || choice.A==null)return null;
            product=choice.A;
            wallet=inventory.Player.Gold;
            quotedPrice=choice.F0;
            tag=product is MerchantCardRemovalEntry?"建议删牌":"建议购买";
            // The adapter already localizes the item's name and actual price.
            title=Clean(choice.Label);
        }
        var slot=CueBindings.FindSlot(screen,product);
        if(!Live(slot)||!Live(slot.Hitbox)||!slot.Hitbox.IsEnabled)return null;
        var entry=slot.Entry;
        if(!blitz && !CueBindings.PriceMatches(choice,entry,wallet))return null;
        productSlot=slot;
        productEntry=entry;
        choiceScreen=screen;
        anchor=slot.Hitbox;
        return new ActionCue(Bounds(anchor),tag,title,blitz?CueTone.Offer:CueTone.Buy){
            Mark=FocusArt.For(product),ChoiceArt=slot,Price=blitz?null:(int)quotedPrice,
            Removal=product is MerchantCardRemovalEntry
        };
    }

    bool StillOffered()
    {
        if(choiceScreen is not NMerchantInventory screen || !screen.IsOpen || !Live(productSlot)
           || !ReferenceEquals(productSlot.Entry,productEntry)||!ReferenceEquals(productSlot.Hitbox,anchor)
           || !productSlot.Hitbox.IsEnabled || screen.Inventory is not { } inv
           || !CueBindings.Available(productEntry,inv,product))return false;
        if(inv.IsBlitzShop)return inv.BlitzChoicesRemaining==wallet;
        var now=CurrentAdvice();
        return wallet==inv.Player.Gold && now?.Kind==ActionKind.Buy && now.F0==quotedPrice &&
               ReferenceEquals(now.A,product);
    }

    // Read only. Never hide, move or remove a game tooltip. A focused hand
    // card can create a preview of ANOTHER card above the recommended one.
    static readonly FieldInfo TipOwners=typeof(NHoverTipSet).GetField("_activeHoverTips",
        BindingFlags.Static|BindingFlags.NonPublic);
    static Dictionary<Control,NHoverTipSet> openTips;
    // Do not depend on a product cue: "leave shop" has no anchor. The
    // tooltip owner and the preview can be two completely different cards.
    internal static bool ShopObstacles(NMerchantInventory shop,List<Fusion.ShopBox> items)
    {
        bool unknown=false;
        bool Add(Control c){
            if(!Live(c) || c.IsQueuedForDeletion())return false;
            var r=Bounds(c);
            if(r.Size.X<3 || r.Size.Y<3)return false;
            items.Add(new(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y));
            return true;
        }
        foreach(var slot in shop.GetAllSlots()){
            if(!Live(slot) || slot.IsQueuedForDeletion())continue;
            Add(slot.Hitbox);
            Add(slot);
            // Some shop layouts enlarge the card visual, but leave the
            // purchase hitbox at its resting position. Only walk a hovered
            // slot, never the whole shop or scene tree.
            if(slot.Entry is MerchantCardEntry && Live(slot.Hitbox) &&
               new Rect2(Vector2.Zero,slot.Hitbox.Size).HasPoint(slot.Hitbox.GetLocalMousePosition())){
                int left=48;
                void Inspect(Node node,int depth){
                    foreach(var child in node.GetChildren()){
                        if(--left<0){unknown=true;return;}
                        if(child is NCard or NCardHolder)Add((Control)child);
                        else if(depth>0 && !child.IsQueuedForDeletion())Inspect(child,depth-1);
                    }
                }
                Inspect(slot,3);
            }
        }
        var tips=TipOwners?.GetValue(null) as Dictionary<Control,NHoverTipSet>;
        if(tips!=null)
            foreach(var pair in tips){
                var tip=pair.Value;
                if(!Live(tip) || tip.IsQueuedForDeletion())continue;
                Add(pair.Key);
                bool sized=Add(tip);
                foreach(var child in tip.GetChildren())
                    if(child is Control text)sized|=Add(text);
                unknown|=!sized;
            }
        return unknown;
    }
    bool ReadingDetails()
    {
        if(choiceScreen is NCombatRoom room && room.Ui?.Hand is { } hand &&
            !hand.InCardPlay && Live(hand.FocusedHolder))return true;
        if((anchor is NEndTurnButton || productSlot!=null) &&
           new Rect2(Vector2.Zero,anchor.Size).Grow(3).HasPoint(anchor.GetLocalMousePosition()))return true;
        if(TipsOpen())return true;
        var hovered=anchor.GetViewport().GuiGetHoveredControl();
        for(int i=0;i<7 && hovered!=null;i++,hovered=hovered.GetParentControl())
            if(hovered is NCardHolder or NCard or NEndTurnButton or NMerchantSlot or NHoverTipSet)return true;
        return false;
    }
    static bool TipsOpen()
    {
        openTips??=TipOwners?.GetValue(null) as Dictionary<Control,NHoverTipSet>;
        if(openTips!=null)
            foreach(var pair in openTips)if(Live(pair.Value))return true;
        return false;
    }
}
