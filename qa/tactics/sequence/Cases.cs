using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

public static class SequenceCases
{
    static int count;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException(name);
        count++;
    }
    sealed class Fight {
        internal Bridge Hud=new();
        internal Player Actor=new();
        internal Creature Enemy=new();
        internal NCombatRoom Room=new();
        internal Decision Menu;
        internal Fight(){
            ModFacts.Searches=0;
            NCombatRoom.Instance=Room;
            RunSession.State=Actor;
            Enemy.CombatState=Actor.Creature.CombatState;
            Enemy.CombatState.Players.Add(Actor);
            Enemy.CombatState.Enemies.Add(Enemy);
            Room.Enemy.Entity=Enemy;
            for(int i=0;i<3;i++){
                var card=new CardModel();
                Actor.Cards.Add(card);
                Room.Holders.Add(new(){CardModel=card,Body=new(){Matrix=new(i*100,500,1,0)}});
            }
            // Same titles, different entities; index 2 is the first card to
            // play, even though the other two can legally be played first.
            Menu=new(DecisionKind.Combat,new(){
                new(ActionKind.PlayCard,Actor.Cards[0],Enemy),
                new(ActionKind.UsePotion,new PotionModel()),
                new(ActionKind.PlayCard,Actor.Cards[2],Enemy),
                new(ActionKind.PlayCard,Actor.Cards[1],Enemy),
                new(ActionKind.EndTurn)
            });
            Hud.Advice=Menu.Choices[2];
            NewKey();
            Observe();
        }
        internal void NewKey()=>Hud.lastKey=new(){Targets=Menu.Choices.Select(c=>c with {}).ToList()};
        internal void Observe(){
            var at=PilotGuard.Sample(Actor);
            PilotGuard.Watch.Observe(at,at,Menu);
        }
        internal FollowPins Read(){
            Hud.ReadSequence(Room,Actor,Hud.Advice);
            return Hud.FollowSequence();
        }
    }
    static void Hide(Action<Fight> mutate,string name){
        var f=new Fight();
        if(f.Read()==default)throw new InvalidOperationException("fixture failed: "+name);
        mutate(f);
        Check(f.Hud.FollowSequence()==default,name);
    }

    public static int Run(){
        count=0;
        var f=new Fight();
        var expected=new FollowPins(new Vector2(50,500),new Vector2(150,500));
        var scores=f.Hud.lastScores.ToArray();
        var choices=f.Menu.Choices.ToArray();
        Check(f.Read()==expected,"exact model root and ordered follow-ups");
        int scans=f.Room.Searches;
        f.Room.Holders[0].Body.Matrix=new(4,7,0,2);
        Check(f.Hud.FollowSequence()==new FollowPins(new Vector2(4,107),new Vector2(150,500)),"transformed top midpoint");
        for(int i=0;i<100;i++)f.Hud.FollowSequence();
        Check(f.Room.Searches==scans && ModFacts.Searches==1,"no per-frame lookup or turn search");
        f.Menu=new(DecisionKind.Combat,choices.Select(c=>c with {}).ToList());
        f.Observe();
        Check(f.Hud.FollowSequence().Third!=null && ModFacts.Searches==1 && f.Room.Searches==scans,
            "no blink for a fresh identical menu between paint and HUD read");
        Check(f.Read().Third!=null && ModFacts.Searches==1 && f.Room.Searches==scans,"rebind fresh equivalent menu");
        Check(f.Hud.lastScores.SequenceEqual(scores) && f.Hud.lastBestIndex==2 &&
              f.Menu.Choices.SequenceEqual(choices) && ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(f.Actor)),f.Menu),
              "read-only preview: no ticket consumed, reordering or score edit");
        f.NewKey();
        Check(f.Hud.FollowSequence()==default && f.Read().Third!=null && ModFacts.Searches==2,"new key");
        f.Hud.Override=f.Hud.Advice=f.Menu.Choices[0];
        Check(f.Read().Second==new Vector2(150,500) && ModFacts.Searches==3,"honor verified tactical first card");
        f.Hud.ClearSequence();
        Check(f.Hud.FollowSequence()==default,"fight exit");

        Hide(x=>x.Hud.Layer.Focused=false,"focus");
        Hide(x=>x.Room.InCardPlay=true,"dragging");
        Hide(x=>x.Room.IsInCardSelection=true,"selection");
        Hide(x=>x.Room.IsPeeking=true,"peeking");
        Hide(x=>NTargetManager.Instance.IsInSelection=true,"aiming");
        NTargetManager.Instance.IsInSelection=false;
        Hide(x=>x.Hud.PulseRefreshing=true,"watchdog");
        Hide(x=>x.Hud.pending=new(),"inference");
        Hide(x=>x.Hud.preparing=new(),"preparation");
        Hide(x=>x.Hud.lastScores=x.Hud.lastScores.ToArray(),"new scores");
        Hide(x=>x.Hud.lastKey.Frame=new byte[]{1,2,3},"replaced frame");
        Hide(x=>x.Hud.lastBestIndex=0,"changed model index");
        Hide(x=>x.Hud.lastKey.Targets[3]=x.Menu.Choices[3] with {F2=2},"different target metadata");
        Hide(x=>x.Menu.Choices[3]=x.Menu.Choices[3] with {B=new Creature()},"retargeting");
        Hide(x=>{
            x.Menu=new(DecisionKind.Combat,x.Menu.Choices.Select(c=>c with {}).ToList());
            x.Menu.Choices[4]=x.Menu.Choices[4] with {Key="changed"};
            x.Observe();
        },"replacement menu differs outside the displayed line");
        Hide(x=>x.Room.Enemy.Entity=new Creature(),"reused enemy node");
        Hide(x=>x.Enemy.IsHittable=false,"unhittable");
        Hide(x=>x.Enemy.Block++,"target defense");
        Hide(x=>x.Enemy.CombatId++,"target ID");
        Hide(x=>x.Actor.Cards.Reverse(),"hand reordered");
        Hide(x=>x.Actor.Cards[0]=new CardModel(),"lookalike card");
        Hide(x=>x.Room.Holders[1].Awaiting=true,"queued card");
        Hide(x=>x.Room.Holders[1].CardModel=x.Actor.Cards[2],"holder recycled");
        Hide(x=>x.Room.Holders[0].Body.Deleted=true,"node exiting");
        Hide(x=>x.Actor.TurnNumber++,"turn");
        Hide(x=>x.Actor.Stars++,"stars");
        Hide(x=>NCombatRoom.Instance=new(),"room exit");
        Hide(x=>PilotGuard.Watch.Invalidate(),"menu invalidated");
        Hide(x=>PilotGuard.Watch.Issued(x.Menu,1),"already issued");
        var m=new Fight();
        m.Actor.Cards[2].Type=CardType.Power;
        Check(m.Read()==default && m.Read()==default && ModFacts.Searches==1,"unmodeled root: cache miss");
        m=new Fight();
        m.Actor.Limit=2;
        Check(m.Read()==new FollowPins(new Vector2(50,500),null),"two plays left");
        m=new Fight();
        m.Menu.Choices[3]=m.Menu.Choices[2] with {};
        m.NewKey();
        Check(m.Read()==default && ModFacts.Searches==0,"ambiguous root");
        m=new Fight();
        m.Hud.Advice=m.Hud.Advice with {Key="stale"};
        Check(m.Read()==default && ModFacts.Searches==0,"different label key");
        m=new Fight();
        m.Room.Holders[0].Body.Fail=true;
        Check(m.Read()==default && m.Hud.FollowSequence()==default && m.Hud.Errors==1 &&
            ReferenceEquals(m.Hud.Advice,m.Menu.Choices[2]),"bad optional body does not affect the real cue");
        return count;
    }
}
