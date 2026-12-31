using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    sealed record Proposal(int Index,CampaignNote Note);
    sealed record PlanTicket(Decision Menu,Choice[] Choices,double[] Scores,int Model,ReadPoint At,
        Proposal Plan,int Gold,int Mode,int Reserve,int Style)
    {
        internal Choice Original=>Choices[Model];
        internal Choice First=>Choices[Plan.Index];
        internal bool Intact(){
            if(Menu.Choices.Count!=Choices.Length)return false;
            for(int i=0;i<Choices.Length;i++)if(!ReferenceEquals(Choices[i],Menu.Choices[i]))return false;
            return true;
        }
    }
    PlanTicket journey;
    bool LinkPlans=>Policy.Campaign==2 && Policy.Mode!=Preset.Learn;

    internal void ClearCampaign(){
        if(journey!=null)scoresSeen=null;
        journey=null;Journey=null;
    }
    Choice OriginalRoute(Choice shown)=>journey!=null && ReferenceEquals(shown,journey.First)?journey.Original:shown;
    internal Choice CampaignVisual(Choice original)=>journey is { } t && ReferenceEquals(original,t.Original) &&
        t.Intact() ? t.First:original;

    // Called on the main thread at the same matched decision as the native
    // recommendation. No controller indices, stocks, maps or scores are edited.
    internal void ObserveCampaign(Decision d,double[] scores)
    {
        if(!CampaignReady || Policy.Campaign==0 || d?.Kind is not
           (DecisionKind.Map or DecisionKind.Shop or DecisionKind.CardReward) ||
           !Solo || UnsafeSave || Stats.SaveProblem || PilotGuard.Moving || PilotGuard.Failed ||
           AdvisorCompat.BloomPaused || Manual.Length!=0 || Shop!=null ||
           !ReferenceEquals(Value(controller,"lastScores"),scores) ||
           Value(controller,"lastBestIndex") is not int model || !CampaignRules.Valid(scores,model) ||
           scores.Length!=d.Choices.Count || Value(controller,"lastKey") is not object key ||
           !ReferenceEquals(Value(key,"Run"),RunSession.State)){
            ClearCampaign();return;
        }
        var p=RunSession.TryAdvicePlayer(RunSession.State);
        if(p==null || !ReferenceEquals(p.RunState,RunSession.State)){ClearCampaign();return;}
        var now=PilotGuard.Sample(p);
        if(!ReferenceEquals(PilotGuard.Watch.Peek(now),d)){ClearCampaign();return;}
        // MapRecommendation.Show runs immediately before RunReview.Observe.
        if(d.Kind==DecisionKind.Map && journey is { } map && ReferenceEquals(map.Menu,d) &&
           ReferenceEquals(map.Scores,scores) && map.Style==RouteStyle && map.Mode==Policy.Campaign &&
           map.At.Same(now) && map.Intact())return;
        var plan=Propose(p,now.Screen,d,scores,model);
        if(plan==null){ClearCampaign();return;}
        if(journey?.Plan.Index!=plan.Index)scoresSeen=null;
        journey=new(d,d.Choices.ToArray(),scores,model,now,plan,p.Gold,Policy.Campaign,Policy.Reserve,RouteStyle);
    }

    int VisibleCampaign(double[] scores)
    {
        Journey=null;
        if(journey is not { } t || !ReferenceEquals(scores,t.Scores) || Thinking || AwaitingScreen ||
           !t.Intact() || Policy.Campaign!=t.Mode || Policy.Reserve!=t.Reserve || RouteStyle!=t.Style ||
           !ReferenceEquals(CurrentAdvice(),t.First))return -1;
        var p=RunSession.TryAdvicePlayer(RunSession.State);
        if(p==null || p.Gold!=t.Gold || !t.At.Same(PilotGuard.Sample(p)))return -1;
        Journey=t.Plan.Note;
        return t.Plan.Index;
    }

    internal bool ValidateCampaign(Player p,Decision d,ref int index,out string question)
    {
        question=null;
        if(d.Kind==DecisionKind.Shop && d.Choices[index] is {Kind:ActionKind.Buy} buy){
            if(PilotGuard.Sample(p).Screen is not NMerchantInventory {IsOpen:true} shop ||
               !ReferenceEquals(shop.Inventory?.Player,p) ||
               CueBindings.FindSlot(shop,buy.A) is not {Hitbox.IsEnabled:true} slot ||
               !CueBindings.PriceMatches(buy,slot.Entry,p.Gold))return false;
            if(LinkPlans && buy.F0>p.Gold-Policy.Reserve)question="建议留金，仍购买？";
        }
        if(journey is not { } t || d.Kind!=t.Menu.Kind)return true;
        if(!ReferenceEquals(d,t.Menu) || index!=t.Model || !t.Intact() || Policy.Campaign!=t.Mode ||
           !ReferenceEquals(Value(controller,"lastScores"),t.Scores) || p.Gold!=t.Gold ||
           t.Style!=RouteStyle || t.Reserve!=Policy.Reserve || !t.At.Same(PilotGuard.Sample(p)))return false;
        if(!t.Plan.Note.Ask)return true;
        if(!LinkPlans)return false;
        var fresh=Propose(p,t.At.Screen,d,t.Scores,index);
        if(fresh==null || !fresh.Note.Ask || fresh.Index!=t.Plan.Index ||
           fresh.Note.Summary!=t.Plan.Note.Summary || fresh.Note.Reason!=t.Plan.Note.Reason)return false;
        if(fresh.Note.Market && !fresh.Note.Items.SequenceEqual(t.Plan.Note.Items))return false;
        index=fresh.Index;
        question=fresh.Note.Changed?fresh.Note.Topic+"改选":"建议留金，仍购买？";
        return true;
    }

    Proposal Propose(Player p,object screen,Decision d,double[] scores,int model)
    {
        var prior=d.Choices[model];
        var label=Clean(prior.Label);
        if(prior.Kind==ActionKind.MapMove && d.Kind==DecisionKind.Map){
            var route=RecommendRoute(p,d,model);
            if(route==null || (uint)route.Index>=scores.Length || route.Model!=model ||
               d.Choices[route.Index].A is not MapPoint point)return null;
            bool change=LinkPlans && CampaignRules.Route(scores,model,route.Index,route.Margin,route.Urgent);
            var direction=change?"改荐":route.Index==model?"一致":"参考";
            string line=$"{direction} · 第 {point.coord.col+1} 列 · {route.Line}";
            return new(change?route.Index:model,new("路线",line,label,route.Reason,change,change));
        }
        if(d.Kind==DecisionKind.CardReward && prior.Kind==ActionKind.PickCardReward &&
           screen is NCardRewardSelectionScreen reward && Live(reward) &&
           prior.A is CardModel original && RewardContains(reward,original)){
            var profile=Scan(p);
            var initial=profile.Gain(Describe(original));
            if(!initial.Reliable)return null;
            int best=model;
            var gain=initial;
            for(int i=0;i<scores.Length;i++){
                if(i==model || d.Choices[i] is not {Kind:ActionKind.PickCardReward,A:CardModel card} ||
                   !RewardContains(reward,card))continue;
                var fit=profile.Gain(Describe(card));
                if(!fit.Reliable || !CampaignRules.Card(scores,model,i,initial.Points,fit.Points))continue;
                if(fit.Points>gain.Points || fit.Points==gain.Points && scores[i]>scores[best]){
                    best=i;gain=fit;
                }
            }
            if(best==model)return null;
            string note=(LinkPlans?"改荐":"参考")+" · "+Clean(d.Choices[best].Label)+" · "+gain.Reason;
            return new(LinkPlans?best:model,new("构筑",note,label,gain.Reason,LinkPlans,LinkPlans));
        }
        if(d.Kind!=DecisionKind.Shop || prior.Kind is not (ActionKind.Buy or ActionKind.Leave) ||
           screen is not NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false} store ||
           !ReferenceEquals(store.Inventory.Player,p))return null;
        return PlanShop(p,store,d,scores,model,label);
    }

    Proposal PlanShop(Player p,NMerchantInventory store,Decision menu,double[] scores,int model,string original)
    {
        var offers=new List<MarketOffer>();
        var cards=new Dictionary<int,DeckCard>();
        var seen=new HashSet<object>(ReferenceEqualityComparer.Instance);
        var deck=Scan(p);
        var facts=ModFacts.For(p);
        bool removable=p.Deck.Cards.Any(c=>c.IsRemovable);
        for(int i=0;i<menu.Choices.Count;i++){
            var row=menu.Choices[i];
            if(row.Kind!=ActionKind.Buy)continue;
            var slot=CueBindings.FindSlot(store,row.A);
            if(!Live(slot) || !Live(slot.Hitbox) || !slot.Hitbox.IsEnabled ||
               !CueBindings.PriceMatches(row,slot.Entry,p.Gold) || !seen.Add(row.A))return null;
            string name=Clean(row.Label).Split('·')[0].Trim();
            int price=(int)row.F0;
            switch(row.A){
                case CardModel card:
                    var desc=Describe(card);
                    var gain=deck.Gain(desc);
                    int fit=gain.Reliable?gain.Points switch {>=5=>3,>=3=>2,>=1=>1,<0=>-1,_=>0}:0;
                    if(gain.Reliable)cards[i]=desc;
                    offers.Add(new(i,MarketKind.Card,card.Id.Entry,name,price,scores[i],fit,Why:gain.Reason));
                    break;
                case RelicModel relic:
                    offers.Add(new(i,MarketKind.Relic,ModFacts.Id(relic),name,price,scores[i]));
                    break;
                case PotionModel pot:
                    bool denied=ItemRules.Conflict(p,row,DecisionKind.Shop)!=null ||
                        facts.NoHeal && pot is BloodPotion or RegenPotion;
                    offers.Add(new(i,MarketKind.Potion,pot.Id.Entry,name,price,scores[i],Available:!denied));
                    break;
                case MerchantCardRemovalEntry:
                    bool useful=p.Deck.Cards.Any(c=>c.IsRemovable && (c.IsBasicStrikeOrDefend ||
                        c.Type==MegaCrit.Sts2.Core.Entities.Cards.CardType.Curse));
                    offers.Add(new(i,MarketKind.Removal,"REMOVE",name,price,scores[i],useful?2:0,removable,
                        "删牌参考 · "+deck.Remove.Name));
                    break;
                default:return null;
            }
        }
        if(offers.Count==0 || offers.Count>24)return null;
        int Pair(int a,int b)=>cards.TryGetValue(a,out var left)&&cards.TryGetValue(b,out var right)?
            deck.CandidatePair(left,right):0;
        var basket=MarketPlan.Build(offers,p.Gold,p.MaxPotionCount-p.Potions.Count(),facts.NoPotions,
            removable,facts.ActiveIds,Math.Min(Policy.Reserve,p.Gold),Pair);
        var prior=menu.Choices[model];
        // Never turn leave, use or discard into a purchase. Never submit a
        // sequence: only the current item can be authorized, then reprice.
        bool spending=prior.Kind==ActionKind.Buy;
        bool change=LinkPlans && spending && basket.FirstIndex>=0 &&
            CampaignRules.Purchase(scores,model,basket.FirstIndex,(int)prior.F0,p.Gold-Policy.Reserve);
        bool ask=change || LinkPlans && spending && (basket.FirstIndex<0 || prior.F0>p.Gold-Policy.Reserve);
        var items=basket.Picks.Select(x=>new ShoppingRow(x.Name,x.Price,x.Why)).ToArray();
        string summary=!change && basket.FirstIndex>=0 && basket.FirstIndex!=model?"参考 · "+basket.Line:basket.Line;
        return new(change?basket.FirstIndex:model,new("购物",summary,original,basket.Reason,change,
            ask,items,basket.Spent,basket.Balance,Policy.Reserve));
    }
}
