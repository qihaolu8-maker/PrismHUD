using System;
using System.Collections;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal string SupplyNote {get;private set;}="";
    bool foulPreview;
    Choice lastPreview;
    Threat previewThreat;
    string bottleHint;
    ulong nextBottleHint;
    internal bool SelfHitPreview=>InCombat && (foulPreview ||
        PilotGuard.Confirmation.Pending is {Item:FoulPotion,Discard:false});
    void ClearSupply(){
        SupplyNote="";foulPreview=false;
        if(!InCombat)lastPreview=null;
    }
    internal void ReadBottleWarning(ulong now){
        if(!Solo || Thinking || AwaitingScreen || CurrentAdvice() is not
           {Kind:ActionKind.UsePotion,A:MegaCrit.Sts2.Core.Models.PotionModel item} pick)return;
        var p=RunSession.TryAdvicePlayer(RunSession.State);
        if(PotionFocus.Slot(p,item)<0)return;
        if(item is FoulPotion){
            foulPreview=true;
            SupplyNote=FoulGuard.Caution(p,pick);
            return;
        }
        if(!InCombat || !PotionFocus.Valid(p,pick,out _))return;
        if(!ReferenceEquals(lastPreview,pick) || previewThreat!=Forecast || now>=nextBottleHint){
            lastPreview=pick;previewThreat=Forecast;nextBottleHint=now+250;
            bottleHint=PotionEconomy.Evaluate(p,pick,Forecast)?.Reason??"";
        }
        SupplyNote=bottleHint;
    }
    static DecisionKind? SupplyScene()=>ActiveScreenContext.Instance?.GetCurrentScreen() switch{
        NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false}=>DecisionKind.Shop,
        NRewardsScreen=>DecisionKind.Rewards,
        _=>null
    };

    static bool MatchesOffer(Decision d,Choice c)
    {
        if(d==null || c==null)return false;
        foreach(var live in d.Choices)
            if(live.Kind==c.Kind && ReferenceEquals(live.A,c.A) && ReferenceEquals(live.B,c.B) &&
               live.Key==c.Key && live.F0==c.F0)return true;
        return false;
    }

    // Cheap checks on render ticks. The actual game hook is evaluated when
    // building or submitting a decision, not every frame of the glow.
    bool ObsoleteBottle(Choice c)
    {
        if(!Solo || (!ItemRules.Pickup(c) && c?.Kind!=ActionKind.DiscardPotion))return false;
        var scope=SupplyScene();
        if(!ItemRules.Pickup(c) && !ItemRules.MakeSpace(c,scope))return false;
        var p=RunSession.TryAdvicePlayer(RunSession.State);
        if(p==null || ItemRules.NoPotions(p) || ItemRules.Pickup(c)&&!p.HasOpenPotionSlots)return true;
        var live=PilotGuard.Watch.Peek(PilotGuard.Sample(p)) as Decision;
        return !scope.HasValue || live?.Kind!=scope || !MatchesOffer(live,c) ||
            c.Kind==ActionKind.DiscardPotion && FoulGuard.RedundantSwap(p,live);
    }

    // A late response can still include the now-forbidden bottle among its
    // alternatives. Never promote its runner-up as if it had been rescored.
    internal bool SupplyFallback(IList scored)
    {
        ClearSupply();
        if(!Solo || SupplyScene() is not DecisionKind kind)return false;
        var p=RunSession.TryAdvicePlayer(RunSession.State);
        if(p==null)return false;
        bool blocked=ItemRules.NoPotions(p);
        if(blocked)SupplyNote="添水生效 · 不可获得新药水";
        var live=PilotGuard.Watch.Peek(PilotGuard.Sample(p)) as Decision;
        if(live?.Kind!=kind)live=null;
        bool duplicate=FoulGuard.RedundantSwap(p,live);
        if(!blocked){
            if(duplicate)SupplyNote=FoulGuard.Duplicate;
            else if(kind==DecisionKind.Shop)SupplyNote=FoulGuard.ShopHint(p);
        }
        bool stale=blocked && (scored==null || scored.Count==0 || live==null);
        if(scored!=null){
            foreach(var row in scored){
                if(row is not Choice c){stale|=blocked;continue;}
                if(!ItemRules.Pickup(c)&&!ItemRules.MakeSpace(c,kind))continue;
                if(blocked || duplicate&&c.Kind==ActionKind.DiscardPotion ||
                   ItemRules.Pickup(c)&&!p.HasOpenPotionSlots || !MatchesOffer(live,c)){
                    stale=true;break;
                }
            }
        }
        if(!stale)return false;
        var pick=CurrentAdvice();
        Rows.Clear();
        Rows.Add(new Row(MatchesOffer(live,pick)?Clean(pick.Label):
            kind==DecisionKind.Shop?"正在核对可购商品…":"正在核对可领取奖励…",null));
        return true;
    }
}
