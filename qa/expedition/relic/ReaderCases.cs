using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Rewards;

namespace PrismHUD;

public static class ReaderCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        var hud=new Bridge();
        var p=new Player{Relics=[new("SOZU",true),new("KUNAI")]};
        var bark=new RelicModel("SACRED_BARK");
        var twin=bark with {};
        var store=new NMerchantInventory(p);
        Slot Offer(RelicModel item,int price)=>new(new MerchantRelicEntry(p,item,price));
        store.Slots=[Offer(bark,100),Offer(bark,100),Offer(twin,55)];
        var sheet=hud.Read(p,store);
        Check(sheet.Owned.Single().Item.Key=="KUNAI" && sheet.Offers.All(x=>x.Kind!=Pairing.Conflict),"exclude melted");
        Check(sheet.Gold==72 && sheet.Offers.Select(x=>x.Item.Price).SequenceEqual(new int?[]{100,55}),
            "deduplicate by object, not equal values or text; retain prices even if unaffordable");
        p.Relics[0]=new("SOZU");
        Check(hud.Read(p,store).Offers.All(x=>x.Kind==Pairing.Conflict && x.Detail.Contains("1/2")),"active effect and slots");
        Check(hud.Read(new Player(),store).Offers.Length==0,"different player");
        store.IsOpen=false;
        Check(hud.Read(p,store).Offers.Length==0,"closed shop");
        store.IsOpen=store.IsBlitzShop=true;
        Check(hud.Read(p,store).Offers.Length==0,"blitz shop");
        store.IsBlitzShop=false;
        store.Slots=[new(new MerchantRelicEntry(new(),bark,1)),new(new MerchantRelicEntry(p,bark,1,false)),
            new(new object()),Offer(bark,-1),Offer(twin,25),Offer(twin,30)];
        store.Slots[4].Hidden=true;store.Slots[5].Deleted=true;
        Check(hud.Read(p,store).Offers.Length==0,"wrong seller, sold, unrelated, invalid price, hidden or queued");
        store.Slots=[Offer(bark,-1),Offer(bark,76)];
        Check(hud.Read(p,store).Offers.Single().Item.Price==76,"invalidated slot cannot hide the current offer");
        store.Slots=[Offer(bark,76),Offer(twin,51),Offer(bark,81),Offer(bark,76)];
        Check(hud.Read(p,store).Offers.Single().Item.Price==51,"conflicting prices do not authorize a guessed quote");

        var chest=new NTreasureRoom();
        Check(hud.Read(p,chest).Offers.Length==0,"unopened chest");
        var holder=new NTreasureRoomRelicHolder(new Icon(bark){Hidden=true});
        chest.Children=[holder,new NRelicBasicHolder(new Icon(twin))];
        Check(hud.Read(p,chest).Offers.Length==0,"hidden icon or wrong holder type");
        holder.Relic.Hidden=false;
        Check(hud.Read(p,chest).Offers.Single().Item.Price==null,"visible chest relic");
        holder.Hidden=true;
        Check(hud.Read(p,chest).Offers.Length==0,"hidden holder");
        var choice=new NChooseARelicSelection{Children=[new NRelicBasicHolder(new Icon(twin)),holder]};
        Check(hud.Read(p,choice).Offers.Length==1,"selection screen");
        var rewards=new NRewardsScreen{Children=[new NRewardButton(new RelicReward(bark,true)),
            new NRewardButton(new RelicReward(twin)){Deleted=true},new NRewardButton(new object())]};
        Check(hud.Read(p,rewards).Offers.Length==0,"claimed and removed rewards");
        rewards.Children.Add(new NRewardButton(new RelicReward(bark)));
        Check(hud.Read(p,rewards).Offers.Single().Item.Key==bark.Key,"unclaimed");
        rewards.IsComplete=true;
        Check(hud.Read(p,rewards).Offers.Length==0,"completed reward screen");
        hud.Profile=null;
        Check(hud.Read(p,store)==null,"no deck profile");
        return count;
    }
}
