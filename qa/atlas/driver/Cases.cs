using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;
using static Sts2Headless.ActionKind;
using static Sts2Headless.DecisionKind;

namespace PrismHUD;

public static class CampaignProbe { public static int Run()=>new Bridge().Test(); }
internal sealed partial class Bridge
{
    internal int Test()
    {
        int count=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message); count++;}
        var p=RunSession.State=new();
        Decision menu=null;
        void Show(object screen,Decision d,params double[] scores){
            menu=d;
            PilotGuard.Screen=screen;
            var point=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(point,point,d);
            var before=scores.ToArray();
            var available=d.Choices.ToArray();
            Scores=scores;
            Model=Array.IndexOf(scores,scores.Max());
            ObserveCampaign(d,scores);
            shown=CampaignVisual(d.Choices[Model]);
            int i=VisibleCampaign(scores);
            Check(ReferenceEquals(shown,d.Choices[i<0?Model:i]) && ReferenceEquals(OriginalRoute(shown),available[Model]),
                "HUD must map back to original model choice");
            Check(before.SequenceEqual(scores) && d.Choices.Count==available.Length &&
                available.Select((c,j)=>ReferenceEquals(c,d.Choices[j])).All(x=>x),"mutated candidate list or probabilities");
        }
        void Submit(int expected,string ask=null){
            int i=Model;
            bool ok=ValidateCampaign(p,menu,ref i,out var q);
            Check(expected<0?!ok && i==Model:ok && i==expected && q==ask,
                $"{menu.Kind}: expected {expected}/{ask}, got {ok} {i}/{q}");
        }

        var a=new CardModel("甲",0);var b=new CardModel("乙",5);
        var rewards=new NCardRewardSelectionScreen {Cards={a,b}};
        var cards=new Decision(CardReward,[new(PickCardReward,a,"甲"),new(PickCardReward,b,"乙")]);
        Show(rewards,cards,.54,.46);
        Check(Journey is {Changed:true,Ask:true,Model:"甲"} && shown.A==b,"stronger fit should be shown");
        Submit(1,"构筑改选");
        cards.Choices[1]=cards.Choices[1] with {};
        Check(VisibleCampaign(Scores)<0 && CampaignVisual(cards.Choices[0]).A==a,"equal but replaced candidate");
        Submit(-1);
        Show(rewards,cards,.54,.46);
        rewards.Cards.Remove(b);Submit(-1);rewards.Cards.Add(b);
        Show(rewards,cards,.57,.43);Submit(0);
        Show(rewards,cards,.55,.45);Submit(1,"构筑改选");
        Show(rewards,cards,.551,.449);Submit(0);
        Check(!CampaignRules.Valid([double.NaN,.5],1) && !CampaignRules.Valid([.5,.6],1) &&
              !CampaignRules.Valid([.1,.9],0) && !CampaignRules.Valid([1],0),"reject non-model rankings");
        Check(!CampaignRules.Route([.6,.4],0,1,100,false) && CampaignRules.Route([.6,.4],0,1,100,true)
            && !CampaignRules.Route([.51,.49],0,1,29,false),"large gap needs verified pressure, close gap needs gain");
        Check(!CampaignRules.Purchase([.7,.3],0,1,100,100) && CampaignRules.Purchase([.7,.3],0,1,100,99),
            "only overspending can override a large gap");
        b.Reliable=false;Show(rewards,cards,.54,.46);Submit(0);b.Reliable=true;
        Policy.Mode=Preset.Learn;
        Show(rewards,cards,.54,.46);
        Check(Journey is {Changed:false,Ask:false} && shown.A==a,"learn mode should compare only");
        Submit(0);Policy.Mode=Preset.Auto;
        Show(rewards,new(CardReward,[cards.Choices[1],new(CardRewardAlt,null,"跳过")]),.49,.51);
        Check(Journey==null,"do not change skip");Submit(1);

        var map=new object();
        var routes=new Decision(Map,[new(MapMove,new MapPoint(0),"精英"),new(MapMove,new MapPoint(4),"营火")]);
        Show(map,routes,.9,.1);
        Check(Journey is {Changed:true} && Journey.Summary.Contains("第 5 列"),"low HP vs elite");
        Submit(1,"路线改选");
        p.HP=80;Submit(-1);
        Show(map,routes,.9,.1);Submit(0);
        p.HP=30;Policy.Campaign=1;
        Show(map,routes,.51,.49);Submit(0);
        Check(Journey is {Changed:false,Ask:false},"compare route");
        Policy.Campaign=2;
        Show(map,routes,.51,.49);RouteStyle=0;Submit(-1);RouteStyle=1;

        var relic=new RelicModel("遗物");
        var sale=new MerchantCardEntry(b){Cost=73};
        var stock=new MerchantRelicEntry(relic){Cost=107};
        var store=new NMerchantInventory(new NMerchantSlot(stock),new NMerchantSlot(sale));
        var buys=new Decision(DecisionKind.Shop,[new(Buy,relic,"遗物",107),new(Buy,b,"乙 · 73 金",73)]);
        Show(store,buys,.54,.46);
        Check(Journey is {Market:true,Spent:73,Balance:34,Items:[{Name:"乙",Price:73}]},"real quote and balance");
        Submit(1,"购物改选");
        sale.Cost++;Submit(-1);sale.Cost--;
        stock.Cost--;Submit(-1);stock.Cost++;
        sale.IsStocked=false;Submit(-1);sale.IsStocked=true;
        p.Gold++;Submit(-1);p.Gold--;
        Scores=Scores.ToArray();Submit(-1);
        Policy.Reserve=50;
        Show(store,buys,.54,.46);
        Check(Journey is {Changed:false,Ask:true,Items:[],Spent:0,Balance:107,Reserve:50},"reserve cash");
        Submit(0,"建议留金，仍购买？");
        Policy.Reserve=0;Policy.Campaign=1;
        Show(store,buys,.54,.46);Submit(0);
        Check(Journey is {Changed:false,Ask:false,Spent:73},"compare shopping list");
        stock.Cost--;Submit(-1);stock.Cost++;
        buys.Choices[0]=buys.Choices[0] with {};Submit(-1);
        Policy.Campaign=2;
        Show(store,new(DecisionKind.Shop,[new(Leave,null,"离店"),buys.Choices[1]]),.51,.49);
        Check(Journey is {Changed:false,Ask:false,Spent:73},"do not turn leave into buy");Submit(0);

        var bottle=new BloodPotion();
        var bottles=new Decision(DecisionKind.Shop,[new(Buy,bottle,"药水",25),buys.Choices[1]]);
        var shelf=new NMerchantInventory(new NMerchantSlot(new MerchantPotionEntry(bottle){Cost=25}),new NMerchantSlot(sale));
        Show(shelf,bottles,.54,.46);
        Check(Journey is {Spent:98,Balance:9,Items.Length:2},"two-item basket, one submission");
        Submit(1,"购物改选");
        p.NoPotions=true;Submit(-1);p.NoPotions=false;
        p.Potions.Add(bottle);Submit(-1);p.Potions.Clear();
        p.NoHeal=true;Show(shelf,bottles,.54,.46);
        Check(Journey is {Items:[{Name:"乙"}]},"no healing excludes Blood Potion");
        p.NoHeal=false;p.DenyPickup=true;Show(shelf,bottles,.54,.46);
        Check(Journey is {Items:[{Name:"乙"}]},"mod veto excludes potion");
        p.DenyPickup=false;p.NoPotions=true;Show(shelf,bottles,.54,.46);
        Check(Journey==null,"unavailable item invalidates quote");Submit(-1);
        return count;
    }
}
