using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    readonly CompatibilityCache compatibilityCache=new();

    // Ignore custom card implementations when measuring a deck gap. Unknown
    // cards still count towards the existing profile's uncertainty threshold.
    static DeckProfile OfferProfile(Player p)
    {
        var cards=p.Deck.Cards.Select(c=>c?.GetType().Assembly==typeof(CardModel).Assembly
            ?Describe(c):new DeckCard("","效果未知",DeckKind.Other,-1,Native:false,Uncertain:true)).ToArray();
        var keys=p.Relics.Where(r=>r!=null && !r.IsMelted).Select(ModFacts.RelicKey)
            .Where(k=>!string.IsNullOrEmpty(k)).ToArray();
        return new("",p.MaxEnergy,keys.Length,cards,keys);
    }

    internal void DropCompatibility(){
        compatibilityCache.Clear();
        Catalog=null;Effects=null;Offers=null;
    }

    internal void ReadCompatibility(ulong now,int tab,bool refresh)
    {
        Catalog=ReadModCatalog(refresh);
        if(tab==0 || !Solo || PilotGuard.Moving){
            Effects=null;Offers=null;compatibilityCache.Clear();return;
        }
        try{
            var run=RunSession.State;
            var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
            var player=run==null?null:RunSession.TrySoloPlayer(run);
            if(player==null || scene==null || !ReferenceEquals(player.RunState,run)){
                Effects=null;Offers=null;compatibilityCache.Clear();return;
            }
            CompatibilityStamp Stamp()=>new(run,run.CurrentRoom,scene,player,player.PlayerCombatState,tab,
                player.Gold,player.Creature.CurrentHp,player.Relics.Count,player.Deck.Cards.Count,
                player.PlayerCombatState?.Hand.Cards.Count??0,player.PlayerCombatState?.TurnNumber??0);
            var stamp=Stamp();
            if(!compatibilityCache.Due(stamp,now,refresh))return;
            Effects=null;Offers=null;
            var lens=tab==1?ReadEffects(player):null;
            var review=tab==2?ReadOfferReview(player):null;
            if(PilotGuard.Moving || !ReferenceEquals(RunSession.State,run) ||
               !ReferenceEquals(ActiveScreenContext.Instance?.GetCurrentScreen(),scene) ||
               !stamp.Matches(Stamp())){compatibilityCache.Clear();return;}
            Effects=lens;Offers=review;
            compatibilityCache.Accept(stamp,now);
        }catch(Exception e){
            Effects=null;Offers=null;compatibilityCache.Clear();
            Stats.Issue("适配快照不可用",e);
        }
    }
}
