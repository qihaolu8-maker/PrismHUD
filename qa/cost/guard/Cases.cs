using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;
namespace PrismHUD;

public static class CostCases
{
    public static int Run(){
        int checks=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
        var p=RunSession.State;
        var potion=new FoulPotion();
        var curse=new CardModel(p,CardType.Curse);
        var candle=new BetterExperience.BlueCandle();
        p.Relics.Add(candle);p.Cards.Add(curse);p.PotionSlots.Add(potion);
        var play=new Choice(ActionKind.PlayCard,curse,"进阶之灾");
        var use=new Choice(ActionKind.UsePotion,potion,"污浊药水");
        var attack=new Choice(ActionKind.PlayCard,new CardModel(p,CardType.Attack),"打击");
        var end=new Choice(ActionKind.EndTurn,null,"结束回合");
        var discard=use with{Kind=ActionKind.DiscardPotion};
        Decision Menu(params Choice[] choices)=>new(choices.ToList());
        var point=PilotGuard.Sample(p);
        void See(Decision d)=>PilotGuard.Watch.Observe(point,point,d);
        Threat Now()=>new(p.CurrentHp,87,p.Block,3,7,1,1,0,true){Turn=3};
        ActionCost? Read(Choice c)=>CostProof.Read(p,Now(),c);
        var all=Menu(use,play,attack,end);
        See(all);
        p.CurrentHp=2;p.Block=999;
        Check(Read(play) is {Before:2,After:1,Spent:0,Risk:true,Curse:true},"no block on candle");
        Check(Read(play with{})!=null,"current object in fresh wrapper");
        Check(Read(attack)==null && Read(play with{Kind=ActionKind.SelectCard})==null,"not a curse play");
        p.Cards.Clear();Check(Read(play)==null,"not in hand");p.Cards.Add(curse);
        candle.IsMelted=true;Check(Read(play)==null,"inactive relic");candle.IsMelted=false;
        Check(Read(play with{A=new CardModel(p,CardType.Curse)})==null,"unrelated copy");
        p.CurrentHp=15;p.Block=4;
        Check(Read(use) is {Before:15,After:7,Spent:4,Risk:false,Curse:false},"partial block");
        Check(Read(use)?.Line.Contains("15 → 7")==true && Read(use)?.Compact.Contains("7 血")==true,"base-value UI");
        Check(Now().Remaining==12,"enemy forecast not mixed into self-hit");
        Check(CostProof.Read(p,Now() with{Unreadable=1},use)?.After==7,"unknown intent independent");
        Check(Read(discard)==null && Read(end)==null,"not a use");
        Check(Read(use with{A=new FoulPotion()})==null,"same label is not identity");
        Check(Read(use with{B=p})==null,"unexpected target");
        foreach(var old in new[]{Now() with{HP=1},Now() with{Turn=2},Now() with{Block=0},Now() with{PlayerTurn=false}})
            Check(CostProof.Read(p,old,use)==null,"reject stale forecast");
        potion.IsQueued=true;Check(Read(use)==null,"queued");potion.IsQueued=false;
        potion.Owner=new Player();Check(Read(use)==null,"wrong owner");potion.Owner=p;
        potion.TargetType=TargetType.TargetedNoCreature;
        Check(Read(use)==null && !FoulGuard.Fatal(p,use),"merchant variant");
        potion.TargetType=TargetType.AllEnemies;
        var stamp=new ActionStamp(point.Screen,p,p,potion,null,new(),"use",0,3,15,4,3,0,4,0);
        foreach(var old in new[]{stamp with{Turn=2},stamp with{Hp=14},stamp with{Discard=true},stamp with{BottleSlot=1},
            stamp with{Item=curse},stamp with{Target=p},stamp with{Room=new()},stamp with{Actor=new()},stamp with{Screen=new()},stamp with{Block=5}}){
            PilotGuard.Confirmation.Request(old,"test",1);
            Check(Read(use)==null,"different consent");
        }
        PilotGuard.Confirmation.Request(stamp,"test",2);
        Check(Read(use)?.After==7 && !PilotGuard.Confirmation.Armed,"preview does not grant consent");
        PilotGuard.Confirmation.Clear();
        PilotGuard.Scene=new NCombatRoom();Check(Read(use)==null,"changed room");PilotGuard.Scene=point.Screen;
        See(all with{Kind=DecisionKind.CardSelect});Check(Read(play)==null,"selection screen");
        See(all);PilotGuard.Watch.Issued(all,1);Check(Read(use)==null,"issued ticket");
        See(all);PilotGuard.Watch.Invalidate();Check(Read(use)==null,"invalid ticket");
        foreach(decimal d in new[]{-1m,0m,1.9m,decimal.MaxValue})Check(ActionCost.Foul(10,3,d)==null,"unknown damage");
        Check(ActionCost.Foul(int.MaxValue,int.MaxValue,int.MaxValue)?.After==int.MaxValue,"large values");
        foreach(int hp in new[]{1,2,9,12,13,87})
        foreach(int block in new[]{0,1,3,11,12,99}){
            p.CurrentHp=hp;p.Block=block;
            int expected=Math.Clamp(hp+block-12,0,hp);
            var cost=ActionCost.Foul(hp,block,12);
            Check(cost?.After==expected && cost.Value.Spent==Math.Min(block,12) && cost.Value.Risk==(expected<=1),"base damage");
            Check(FoulGuard.Fatal(p,use)==(expected==0) && (FoulGuard.Block(p,all,use)!=null)==(expected==0),"read and submit agree");
            var options=Menu(use,end);
            Check((ItemRules.Filter(p,options)!=null)==(expected==0),"no implicit end from a lethal bottle");
        }
        p.CurrentHp=9;p.Block=3;
        var only=Menu(use,discard,end);
        Check(ItemRules.Filter(p,only)!=null && only.Choices.SequenceEqual([discard,end]),"do not auto-discard or end");
        var clean=Menu(end);Check(ItemRules.Filter(p,clean)==null,"natural end only not held");
        var safe=Menu(use,attack,end);
        Check(!CandleGuard.Current(p,safe,attack),"old score vector includes a lethal bottle");
        Check(ItemRules.Filter(p,safe)==null && safe.Choices.SequenceEqual([attack,end]),"keep real alternatives");
        Check(CandleGuard.Current(p,safe,attack),"filtered alternative has its own receipt");
        var alone=Menu(use,new Choice(ActionKind.UsePotion,new PotionModel(),"其他药水"));
        Check(ItemRules.Filter(p,alone)!=null && alone.Choices.Count==1,"no forced use of another bottle");
        Check(ItemRules.Filter(p,Menu(use,attack))==null,"a real surviving play is still available");
        var both=Menu(use,play,end);p.CurrentHp=1;
        Check(ItemRules.Filter(p,both)==null && CandleGuard.Filter(p,both) && CandleGuard.NeedsReview(both),"both sources removed, no auto-end");
        p.CurrentHp=9;
        var b=new Bridge{Lead=use,RunnerUp=attack,OldTargets=all.Choices};
        b.BindCandleClear(typeof(Visuals).GetMethod(nameof(Visuals.ClearAdvice)));
        See(safe);b.Visual.previous=use;
        Check(b.Paint() && b.CandleReviewing && b.Visual.Clears==1 && b.Lead==null && b.Paused==FoulGuard.Stop,"clear stale lethal bottle");
        Check(b.Rows.Single().Probability==null && !b.Rows[0].Text.Contains("污浊药水"),"no obsolete odds");
        b.Visual.previous=attack;
        Check(b.Paint() && b.Lead==attack && b.Paused==FoulGuard.Stop && !b.CandleReviewing,"safe substitute without old score");
        b.ResetCandleMenu();b.OldTargets=null;See(all);p.CurrentHp=10;
        Check(!b.Paint() && Read(use)?.After==1,"new safe frame resumes");
        return checks;
    }
}
