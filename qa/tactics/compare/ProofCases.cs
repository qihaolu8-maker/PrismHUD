using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;
internal static class ProofCases
{
    internal static int Run()
    {
        int checks=0;
        var p=new Player();
        var place=new CombatRoom();
        var state=place.CombatState;
        var screen=NCombatRoom.Instance=new();
        var run=RunSession.State=new Run{Players={p},CurrentRoom=place};
        p.Creature.CombatState=state;
        p.Relics.Add(new BurningBlood());
        var foe=new Creature{CombatState=state,CombatId=11,CurrentHp=5,Block=1};
        state.Enemies.Add(foe);
        screen.Body.Entity=foe;
        var card=new StrikeDefect{Owner=p};
        p.Cards.Add(card);screen.ActiveHolders.Add(new(card));
        var menu=PilotGuard.Current=new Decision{Choices={new(ActionKind.PlayCard,card,foe)}};
        var hit=new Threat(40,70,0,2,10,1,1,0,true){Turn=4};
        var step=new HandStep(0,"Strike",1,0,6,0,11,"foe",6,Verified:true,ChoiceIndex:0);
        var study=new TurnStudy(hit,4,0,[step]);
        void Check(string label,bool expect=false){
            var proof=RouteEvidence.Read(p,screen,menu,study);
            var result=RouteCompare.Build(study,proof);
            if((result.Finish==FinishState.BaseCovered)!=expect)
                throw new Exception("changed evidence: "+label);
            checks++;
        }
        Check("one native strike",true);
        foe.Block=2;Check("shield changed");foe.Block=1;
        foe.Powers.Add(new());Check("unknown foe effect");foe.Powers.Clear();
        p.Relics.Add(new Relic());Check("unknown relic");p.Relics.RemoveAt(1);
        p.Creature.Powers.Add(new());Check("unknown actor effect");p.Creature.Powers.Clear();
        screen.Body.Visible=false;Check("hidden node");screen.Body.Visible=true;
        screen.Body.Entity=new Creature{CombatId=11};Check("wrong actor");screen.Body.Entity=foe;
        screen.ActiveHolders.Add(new(card));Check("duplicate holder");screen.ActiveHolders.RemoveAt(1);
        screen.QueuedCard=true;Check("queued");screen.QueuedCard=false;
        screen.IsInCardSelection=true;Check("selection");screen.IsInCardSelection=false;
        card.BaseValue=5;Check("changed face");card.BaseValue=6;
        card.HasLocalModifiers=true;Check("temporary cost");card.HasLocalModifiers=false;
        card.Unknown=true;Check("unknown enchantment");card.Unknown=false;
        card.Affliction=new();Check("affliction");card.Affliction=null;
        card.ExtraReplayThisTurn=1;Check("extra replay");card.ExtraReplayThisTurn=0;
        CombatManager.Instance.IsEnemyTurnStarted=true;Check("enemy action");CombatManager.Instance.IsEnemyTurnStarted=false;
        RunManager.Instance.Type=NetGameType.Network;Check("network");RunManager.Instance.Type=NetGameType.Singleplayer;
        run.Modifiers.Add(new());Check("run modifier");run.Modifiers.Clear();
        place.RoomType=RoomType.Elite;Check("elite");place.RoomType=RoomType.Monster;
        p.TurnNumber++;Check("turn changed");p.TurnNumber--;
        p.Energy--;Check("energy changed");p.Energy++;
        p.Creature.CurrentHp--;Check("HP changed");p.Creature.CurrentHp++;
        PilotGuard.Current=new();Check("stale menu");PilotGuard.Current=menu;
        Check("same state still possible",true);
        return checks;
    }
}
