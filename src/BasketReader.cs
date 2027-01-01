using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    static readonly FieldInfo RemovalSlot=typeof(NMerchantInventory).GetField("_cardRemovalNode",OfferFields);
    static readonly FieldInfo RemovalArt=typeof(NMerchantCardRemoval).GetField("_removalVisual",OfferFields);

    // Slot numbers distinguish visible positions, not action or model indices.
    // Bind actual references as well: a restock can reuse the name and price.
    readonly record struct BasketSlot(int Number,NMerchantSlot Node,MerchantEntry Entry,object Item,
        CanvasItem Visual,object Label,object Input,Vector2 Position,int? Price,int Upgrade,bool Visible,bool Enabled)
    {
        internal bool Same(BasketSlot b)=>Number==b.Number && Position==b.Position && Price==b.Price &&
            Upgrade==b.Upgrade && Visible==b.Visible && Enabled==b.Enabled &&
            ReferenceEquals(Node,b.Node) && ReferenceEquals(Entry,b.Entry) && ReferenceEquals(Item,b.Item) &&
            ReferenceEquals(Visual,b.Visual) && ReferenceEquals(Label,b.Label) && ReferenceEquals(Input,b.Input);
    }
    sealed record BasketFrame(object Run,object Room,object Player,object Character,ulong Seat,object Screen,object Inventory,
        int Act,int Col,int Row,int Gold,object[] Belt,HashSet<string> Owned,List<BasketSlot> Items)
    {
        internal bool Same(BasketFrame b){
            if(b==null || !ReferenceEquals(Run,b.Run) || !ReferenceEquals(Room,b.Room) ||
               !ReferenceEquals(Player,b.Player) || !ReferenceEquals(Character,b.Character) || Seat!=b.Seat ||
               !ReferenceEquals(Screen,b.Screen) ||
               !ReferenceEquals(Inventory,b.Inventory) || Act!=b.Act || Col!=b.Col || Row!=b.Row ||
               Gold!=b.Gold || Items.Count!=b.Items.Count || !Owned.SetEquals(b.Owned) ||
               !Belt.SequenceEqual(b.Belt,ReferenceEqualityComparer.Instance))return false;
            for(int i=0;i<Items.Count;i++)if(!Items[i].Same(b.Items[i]))return false;
            return true;
        }
    }
    BasketFrame basketFrame;
    BasketStock basketStock;
    internal void ClearBasket(){basketFrame=null;basketStock=null;}

    // No price, spending, purchase, keyword or potion-procurement hooks.
    // Stock and product must belong to the same current inventory and also
    // have a visible matching node. Do not inspect a foreign player's item.
    BasketFrame BasketSnapshot()
    {
        if(!Solo || PilotGuard.Moving || RunManager.Instance is not
            {IsInProgress:true,HasRunEnded:false,IsCleaningUp:false,IsChangingRooms:false,
             NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false}} ||
           RunSession.State is not {Players.Count:1,CurrentRoom:MerchantRoom room,CurrentMapCoord:{ } at} run ||
           RunSession.TrySoloPlayer(run) is not { } player || !ReferenceEquals(player,run.Players[0]) ||
           !ReferenceEquals(player.RunState,run) || player.Gold<0 ||
           ActiveScreenContext.Instance?.GetCurrentScreen() is not NMerchantInventory
               {IsOpen:true,Inventory:{IsBlitzShop:false} inv} shop || !NativeOffer(shop) ||
           !ReferenceEquals(inv.Player,player) || !OfferVisible(shop,shop))return null;

        int gold=player.Gold,act=run.CurrentActIndex;
        var character=player.Character;var seat=player.NetId;
        var belt=player.PotionSlots.Cast<object>().ToArray();
        foreach(var item in player.PotionSlots)
            if(item!=null && (!ReferenceEquals(item.Owner,player) || item.IsQueued || item.HasBeenRemovedFromState))return null;
        var owned=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in player.Relics){
            if(r==null || r.IsMelted || r.HasBeenRemovedFromState)continue;
            if(!ReferenceEquals(r.Owner,player))return null;
            string key=ModFacts.RelicKey(r);
            if(!string.IsNullOrEmpty(key))owned.Add(key);
        }
        var items=new List<BasketSlot>();
        var seen=new HashSet<object>(ReferenceEqualityComparer.Instance);
        HashSet<object> duplicates=null;
        int index=-1;
        foreach(var slot in shop.GetAllSlots()){
            if(++index>=64)return null;
            if(!NativeOffer(slot) || !OfferVisible(slot,shop) || slot.Entry is not { } entry ||
               !NativeOffer(entry) || !ReferenceEquals(entry.Player,player) || !entry.IsStocked)continue;
            bool bound=(slot,entry) switch{
                (NMerchantCard,MerchantCardEntry)=>inv.CardEntries.Any(x=>ReferenceEquals(x,entry)),
                (NMerchantRelic,MerchantRelicEntry)=>inv.RelicEntries.Any(x=>ReferenceEquals(x,entry)),
                (NMerchantPotion,MerchantPotionEntry)=>inv.PotionEntries.Any(x=>ReferenceEquals(x,entry)),
                (NMerchantCardRemoval,MerchantCardRemovalEntry)=>ReferenceEquals(entry,inv.CardRemovalEntry) &&
                    ReferenceEquals(RemovalSlot?.GetValue(shop),slot),
                _=>false
            };
            if(!bound || CueBindings.Product(entry) is not { } product)continue;
            var art=entry is MerchantCardRemovalEntry?RemovalArt?.GetValue(slot) as Sprite2D:
                (CanvasItem)OfferArt(slot,product);
            if(!OfferVisible(art,slot))continue;
            if(!seen.Add(product)){
                (duplicates??=new(ReferenceEqualityComparer.Instance)).Add(product);
                continue;
            }
            var input=slot.Hitbox;
            bool visible=OfferVisible(input,slot);
            int upgrade=product is CardModel c && NativeOffer(c)?c.CurrentUpgradeLevel:0;
            items.Add(new(index,slot,entry,product,art,QuoteLabel?.GetValue(slot),input,slot.Position,
                DisplayedPrice(slot),upgrade,visible,visible && input.IsEnabled));
        }
        // A stale and a new slot for the same object may coexist for a tick.
        if(duplicates!=null)items.RemoveAll(x=>duplicates.Contains(x.Item));
        if(items.Count==0 || PilotGuard.Moving || !ReferenceEquals(RunSession.State,run) ||
           !ReferenceEquals(ActiveScreenContext.Instance?.GetCurrentScreen(),shop) ||
           !ReferenceEquals(run.CurrentRoom,room) || !ReferenceEquals(RunSession.TrySoloPlayer(run),player) ||
           player.Gold!=gold || player.NetId!=seat || !ReferenceEquals(character,player.Character) ||
           run.CurrentActIndex!=act || run.CurrentMapCoord is not { } end || end.row!=at.row || end.col!=at.col ||
           !shop.IsOpen || !ReferenceEquals(shop.Inventory,inv) || inv.IsBlitzShop ||
           !ReferenceEquals(inv.Player,player) || !belt.SequenceEqual(player.PotionSlots,ReferenceEqualityComparer.Instance))return null;
        return new(run,room,player,character,seat,shop,inv,act,at.col,at.row,gold,belt,owned,items);
    }

    static BasketStock BasketRows(BasketFrame f)
    {
        int free=f.Belt.Count(x=>x==null);
        bool sozu=f.Owned.Contains("SOZU");
        BasketRow DescribeRow(BasketSlot slot){
            var kind=slot.Item switch{
                CardModel=>MarketKind.Card,RelicModel=>MarketKind.Relic,
                PotionModel=>MarketKind.Potion,_=>MarketKind.Removal
            };
            bool native=NativeOffer(slot.Item);
            string id=slot.Item switch{
                CardModel c=>c.Id.Entry,RelicModel r=>r.Id.Entry,PotionModel p=>p.Id.Entry,_=>"REMOVE"
            };
            string label=kind switch{
                MarketKind.Removal=>"删牌服务",_ when !native=>id,
                MarketKind.Card=>OfferName("cards",id)+(slot.Upgrade>1?"+"+slot.Upgrade:slot.Upgrade==1?"+":""),
                MarketKind.Relic=>OfferName("relics",id),_=>OfferName("potions",id)
            };
            string key=slot.Item is RelicModel gear?ModFacts.RelicKey(gear):native?id:"";
            string note=kind==MarketKind.Removal?"仅按服务标价，删牌目标另选":
                !native?"模组商品 · 效果需核对":key is "MEMBERSHIP_CARD" or "THE_COURIER"?
                "买后价格可能变化":slot.Item is FoulPotion?"战斗中使用会波及自己":"";
            bool bottle=kind==MarketKind.Potion;
            string block=bottle && sozu?"添水 · 不能获得新药水":
                bottle && native && slot.Item is BloodPotion or RegenPotion && f.Owned.Contains("MARK_OF_THE_BLOOM")?
                    "禁疗 · 回复药水不能回血":
                bottle && free==0?"药水槽已满":
                kind==MarketKind.Relic && f.Owned.Contains(key)?"已有同类遗物":
                string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label)?"商品未核实":
                !slot.Price.HasValue?"价格未核实":
                !slot.Visible || !slot.Enabled && slot.Price<=f.Gold?"货位不可用":"";
            if(slot.Price>f.Gold && block.Length==0)
                note=$"差 {slot.Price-f.Gold} 金"+(note.Length==0?"":" · "+note);
            return new(slot.Number,kind,string.IsNullOrEmpty(key)?"MOD:"+id:key,label,slot.Price,block,note);
        }
        return new(f.Gold,free,sozu,f.Items.Select(DescribeRow).ToArray());
    }

    internal BasketStock ReadBasket()
    {
        try{
            if(BasketSnapshot() is { } frame){
                if(frame.Same(basketFrame))return basketStock;
                var next=BasketRows(frame);
                // Even localization can coincide with a screen or price change.
                if(frame.Same(BasketSnapshot())){
                    basketFrame=frame;basketStock=next;
                    return next;
                }
            }
        }catch(Exception ex){Stats.Issue("试算报价暂不可用",ex);}
        ClearBasket();
        return null;
    }
}
