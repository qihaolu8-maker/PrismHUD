using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class StockCases
{
    public static int Run(){
        int count=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        var hud=new Bridge();
        var ctx=ActiveScreenContext.Instance;
        Player p=null;Run run=null;RunManager manager=null;
        NMerchantInventory shop=null;NMerchantCard card=null;
        void Open(){
            manager=RunManager.Instance=new();
            PilotGuard.Moving=false;hud.Solo=true;
            p=new Player();run=RunSession.State=p.RunState=new(){Players=[p]};
            ctx.Current=shop=new(p);
            card=shop.Stock(new NMerchantCard(p,new(){Entry="BACKFLIP"},"55"));
        }
        BasketStock Read()=>hud.ReadBasket();
        BasketRow First()=>Read().Rows[0];
        Open();
        var second=shop.Stock(new NMerchantCard(p,new(){Entry="BACKFLIP"},"55"));
        shop.Stock(new NMerchantPotion(p,new FirePotion{Entry="FIRE_POTION"},"0"));
        shop.Stock(new NMerchantRelic(p,new(){Entry="MEMBERSHIP_CARD"},"120"));
        var service=shop.Stock(new NMerchantCardRemoval(p,"75"));
        var current=Read();
        Check(current is {Gold:80,FreeSlots:2,Rows.Length:5},"four categories, two identical cards");
        Check(current.Rows.Select(x=>x.Slot).SequenceEqual([0,1,2,3,4]),"stable slot ordinal");
        Check(current.Rows[0].Name==current.Rows[1].Name && current.Rows[0].Price==55,"same name and price");
        Check(current.Rows[2] is {Kind:MarketKind.Potion,Price:0,Block:""},"zero price");
        Check(current.Rows[3].Block=="" && current.Rows[3].Note.Contains("差 40"),"overspend preview");
        Check(current.Rows[4] is {Id:"REMOVE",Kind:MarketKind.Removal,Price:75,Block:""},"verified deletion service");
        for(int i=0;i<40;i++)if(!ReferenceEquals(current,Read()))throw new Exception("unchanged labels flickered");
        var quote=new QuoteBasket();
        Check(quote.Bind(current) && quote.Toggle(current.Rows[0]) && !quote.Bind(Read()) && quote.Picks.Count==1,"retain simulated selection");
        void Changed(Action update,string why){
            var previous=Read();update();var next=Read();
            Check(previous!=null && next!=null && !ReferenceEquals(previous,next) && ReferenceEquals(next,Read()),why);
        }
        Changed(()=>card._cardNode.Model=(CardModel)(card.Entry.Product=new CardModel{Entry="BACKFLIP"}),"restocked same id");
        Check(quote.Bind(Read()) && quote.Picks.Count==0 && !quote.Toggle(current.Rows[0]),"old row revoked");
        Changed(()=>card.Position=new(24,42),"slot moved");
        Changed(()=>card._costLabel.Text="38","quoted price");
        Changed(()=>card._cardNode.Model.CurrentUpgradeLevel=1,"displayed upgrade");
        Changed(()=>p.Gold--,"wallet");
        Changed(()=>run.CurrentRoom=new MerchantRoom(),"room changed");
        Changed(()=>run.CurrentMapCoord=(3,5),"coordinate changed");
        Changed(()=>run.CurrentActIndex++,"act changed");
        Changed(()=>p.NetId++,"local seat changed");
        Changed(()=>p.Character=new(),"hero changed");
        Changed(()=>p.PotionSlots[0]=new(){Owner=p},"free capacity changed");
        Changed(()=>p.PotionSlots[0]=new(){Owner=p},"different bottle, same capacity");
        Changed(()=>p.PotionSlots.Reverse(),"bottle moved");
        Changed(()=>p.PotionSlots[0]=new(){Owner=p},"last slot filled");
        Check(Read().FreeSlots==0 && Read().Rows[2].Block.Contains("已满"),"full belt");
        p.Relics.Add(new(){Owner=p,Entry="SOZU"});
        Check(Read().NoPotions && Read().Rows[2].Block.Contains("添水"),"Sozu overrides full");
        p.Relics[0].IsMelted=true;p.PotionSlots.Clear();p.PotionSlots.Add(null);
        Check(!Read().NoPotions && Read().Rows[2].Block=="","melted restriction released");
        p.Relics.Add(new(){Owner=p,Entry="MEMBERSHIP_CARD"});
        Check(Read().Rows[3].Block.Contains("已"),"already owned");
        service._removalVisual.Visible=false;
        Check(Read().Rows.Length==4,"hidden removal art");
        service._removalVisual.Visible=true;shop.CardRemovalEntry=new();
        Check(Read().Rows.Length==4,"different removal service");
        shop.CardRemovalEntry=(MerchantCardRemovalEntry)service.Entry;
        shop._cardRemovalNode=null;Check(Read().Rows.Length==4,"removal must match shop holder");
        second._cardNode.Model=card._cardNode.Model;second.Entry.Product=card.Entry.Product;
        Check(Read().Rows.All(x=>x.Kind!=MarketKind.Card),"same object in two slots is ambiguous");
        second.Exiting=true;Check(First().Slot==0,"retired duplicate no longer suppresses replacement");

        Open();
        foreach(var bad in new[]{"","?","-1","+5","100 金","2.5","2147483648"}){
            card._costLabel.Text=bad;
            Check(First() is {Price:null,Block.Length:>0},"unknown quote: "+bad);
        }
        card._costLabel.Text="2147483647";card.Hitbox.IsEnabled=false;
        Check(First() is {Price:int.MaxValue,Block:""},"disabled and over budget remains comparable");
        card._costLabel.Text="80";Check(First().Block.Length>0,"disabled despite sufficient balance");
        card.Hitbox.IsEnabled=true;card._costLabel.Visible=false;
        Check(First().Price==null && First().Block.Length>0,"hidden quote");
        card._costLabel.Visible=true;card._costLabel.Parent=new();
        Check(First().Price==null,"detached label");
        Open();
        shop.Stock(new NMerchantPotion(p,new BloodPotion{Entry="BLOOD_POTION"},"58"));
        shop.Stock(new NMerchantPotion(p,new RegenPotion{Entry="REGEN_POTION"},"52"));
        p.Relics.Add(new(){Owner=p,Entry="MARK_OF_THE_BLOOM"});
        Check(Read().Rows.Skip(1).All(r=>r.Block.Contains("禁疗")),"healing prohibition");
        var asm=AssemblyBuilder.DefineDynamicAssembly(new("TestStock"),AssemblyBuilderAccess.Run);
        var type=asm.DefineDynamicModule("Stock").DefineType("Test.Sozu",TypeAttributes.Public,typeof(RelicModel)).CreateType();
        var fake=(RelicModel)Activator.CreateInstance(type);fake.Entry="SOZU";
        shop.Stock(new NMerchantRelic(p,fake,"57"));
        var unknown=Read().Rows.Last();
        Check(unknown.Id!="SOZU" && unknown.Note.Contains("模组"),"foreign implementation, same key");

        void Deny(Action edit,string why){
            Open();var seen=Read();edit();Check(seen!=null && Read()==null,why);
        }
        Deny(()=>hud.Solo=false,"non-solo HUD");
        foreach(var typeId in new[]{NetGameType.Fake,NetGameType.Host,NetGameType.Client})
            Deny(()=>manager.Type=typeId,"other connection "+typeId);
        Deny(()=>manager.IsGameLoading=true,"loading");
        Deny(()=>manager.IsChangingRooms=true,"room transition");
        Deny(()=>PilotGuard.Moving=true,"moving");
        Deny(()=>run.Players.Add(new()),"extra player");
        Deny(()=>p.RunState=new(),"stale player");
        Deny(()=>run.CurrentRoom=new(),"non-merchant room");
        Deny(()=>run.CurrentMapCoord=null,"ambiguous location");
        Deny(()=>shop.IsOpen=false,"closed");
        Deny(()=>shop.IsBlitzShop=true,"blitz");
        Deny(()=>shop.Visible=false,"invisible store");
        Deny(()=>shop.Player=new(),"foreign shop");
        Deny(()=>card.Entry.Player=new(),"foreign entry");
        Deny(()=>card.Entry.IsStocked=false,"sold");
        Deny(()=>card._cardNode.Model=new(){Entry="BACKFLIP"},"another actor with same label");
        Deny(()=>card._cardNode.Visible=false,"hidden image");
        Deny(()=>card.Parent=null,"detached slot");
        Deny(()=>card.Exiting=true,"node exiting");
        Deny(()=>shop.Cards.Clear(),"stale slot inventory");
        Deny(()=>p.PotionSlots[1]=new(){Owner=new()},"foreign belt");
        Deny(()=>shop.DuringRead=()=>ctx.Current=null,"scene changed during read");
        Deny(()=>shop.DuringRead=()=>p.Gold--,"wallet changed during read");
        Deny(()=>shop.DuringRead=()=>p.PotionSlots[0]=new(){Owner=p},"belt changed during read");
        Deny(()=>shop.DuringRead=()=>run.CurrentMapCoord=(1,7),"map changed during read");
        Deny(()=>shop.DuringRead=()=>shop.Replacement=new(p),"inventory replaced during read");
        Open();var prior=Read();hud.ClearBasket();Check(!ReferenceEquals(prior,Read()),"closed panel forgets stock");
        return count;
    }
}
