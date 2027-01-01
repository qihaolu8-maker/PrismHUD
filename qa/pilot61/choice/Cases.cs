using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class RobustPilotCases
{
    sealed class Menu(HandStep[] steps):IReadOnlyList<HandStep>
    {
        public int Reads;
        public int Count=>steps.Length;
        public HandStep this[int i]=>Reads++==i?steps[i]:throw new Exception("menu read twice");
        public IEnumerator<HandStep> GetEnumerator()=>throw new Exception("unexpected enumeration");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    public static int Run()
    {
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        Threat Hit(int hp=17,int incoming=6,int block=0)=>new Threat(hp,80,block,1,incoming,1,1,0,true){
            Turn=2,Details=new Projection(Math.Max(incoming-block,0),0,8,0,0,false)};
        var hit=Hit();
        var weak=new HandStep(0,"guard",1,0,0,5,-1,"",0,Verified:true,ChoiceIndex:0);
        var strong=weak with{Slot=1,Name="guard+",Block=8,ChoiceIndex=1};
        var attack=new HandStep(0,"hit",1,0,6,0,21,"enemy",30,Verified:true,ChoiceIndex:0);
        HandStep[] cards=[weak,strong];
        double[] scores=[.48,.45,.07];
        TacticalChoice Old(Threat h)=>TacticalChoice.Choose(2,new TurnStudy(h,h.Turn,0,cards,6),scores,0,false);
        TacticalChoice Pick(Threat h,TacticalChoice original=null)=>
            RobustPilot.Choose(h,0,cards,6,scores,0,2,original);
        bool No(HandStep first,HandStep next,int stars=0)=>
            RobustPilot.Choose(hit,stars,[first,next],1,scores,0,2)==null;

        // A one-point advantage did not meet the old threshold. It does
        // matter when the same fixed play survives an extra pressure tier.
        var shown=new Menu(cards);
        var newPick=RobustPilot.Choose(hit,0,shown,6,scores,0,2);
        Check(Old(hit)==null && newPick is {Index:1,Rescue:false,Line:{Remaining:17,Loss:0,Verified:true,
            Potions:0,Steps.Length:1}} && newPick.Line.Steps[0]==strong && newPick.Reason.Contains("0 → 1"),
            "17 HP, 6 incoming: all three tiers improve; the last goes from zero to one");
        Check(shown.Reads==2 && cards.SequenceEqual([weak,strong]) && scores.SequenceEqual([.48,.45,.07]),
            "one read; no reordering or rescoring");
        var reference=Robust.Compare(Horizon.Build(hit,0,cards,6),0,noPotions:true);
        Check(reference.Model.Replies.Select(r=>r.Remaining).SequenceEqual([10,5,0]) &&
            reference.Rows[reference.Preferred].Replies.Select(r=>r.Remaining).SequenceEqual([11,6,1]),
            "actual three pressures for both roots");
        Check(Old(Hit(18,7))==null && Pick(Hit(18,7))?.Index==1,"two-point crossing");
        Check(Pick(Hit(16))==null,"best route still hits zero");
        Check(Pick(Hit(18))==null && Pick(Hit(25,7))==null,"tiny gains without a crossing stay with the model");
        Check(Pick(Hit(19,8,2))?.Index==1,"old shield paid once, not carried forward");
        Check(Pick(Hit(30,4))==null && Pick(Hit(30,5))==null,"no gain from excess block");
        var normal=Hit(35,9);
        var old=Old(normal);
        Check(old is {Index:1,Rescue:false} && Pick(normal,old) is {Index:1,Rescue:false} confirmed &&
            confirmed.Line.Steps.SequenceEqual(old.Line.Steps) && confirmed.Reason.Contains("稳健首步"),
            "same existing choice gains an explanation");
        Check(Pick(normal,old with{Rescue=true})==null && Pick(normal,old with{Index=0})==null,
            "never overrule rescue or a different accepted action");
        Check(Pick(normal,old with{Line=old.Line with{Remaining=old.Line.Remaining-1}})==null &&
            Pick(normal,old with{Line=old.Line with{Steps=[weak]}})==null,"stale evidence is not endorsed");

        // Real decision indices, including an end-turn entry in the middle
        // and explicit non-card holes. A potion can never be remapped.
        HandStep[] sparse=[strong with{ChoiceIndex=4},weak with{ChoiceIndex=2}];
        double[] mixed=[.03,.04,.48,.02,.43];
        int[] excluded=[0,3];
        Check(RobustPilot.Choose(hit,0,sparse,1,mixed,2,1,null,excluded) is
            {Index:4,Line.Steps:[{ChoiceIndex:4,Slot:1}]} && excluded.SequenceEqual([0,3]),
            "model and winner use menu IDs, not row offsets");
        Check(RobustPilot.Choose(hit,0,cards,6,[.54,.46],0,-1)?.Index==1,"no end-turn row");
        foreach(int[] holes in new int[][]{[3],[0,0],[0,2],[0,1],[0,-1],[0,5],[0,4]})
            Check(RobustPilot.Choose(hit,0,sparse,1,mixed,2,1,null,holes)==null,"missing / aliased hole");
        Check(RobustPilot.Choose(hit,0,sparse,1,[.48,.01,.45,.03,.03],0,1,null,excluded)==null,
            "a potion chosen by the model stays untouched");
        Check(RobustPilot.Choose(hit,0,sparse,1,[.01,.48,.45,.03,.03],1,1,null,excluded)==null,
            "an end-turn choice stays untouched");
        Check(RobustPilot.Choose(hit,0,cards,1,scores,0,3)==null &&
            RobustPilot.Choose(hit,0,cards,1,scores,0,-2)==null &&
            RobustPilot.Choose(hit,0,cards,1,scores,0,1)==null,"invalid end index");
        Check(RobustPilot.Choose(hit,0,cards,1,scores,-1,2)==null &&
            RobustPilot.Choose(hit,0,cards,1,scores,3,2)==null,"invalid model index");
        Check(RobustPilot.Choose(hit,0,cards,1,[.54,.44,.02],0,2)?.Index==1 &&
            RobustPilot.Choose(hit,0,cards,1,[.54,.439,.021],0,2)==null,"honor model margin");
        Check(RobustPilot.Choose(hit,0,cards,1,[.1,.025,.01],0,2)?.Index==1 &&
            RobustPilot.Choose(hit,0,cards,1,[.1,.024,.01],0,2)==null,"candidate floor");
        foreach(double[] weights in new double[][]{null,[],[.48,.45],[.48,.45,.07,.01],
            [double.NaN,.46,.07],[.48,double.PositiveInfinity,.07],[.48,.45,-.1],[1.1,1,.1],
            [.48,.49,.03],[.48,.45,.51],[.48,.45,double.NaN]})
            Check(RobustPilot.Choose(hit,0,cards,6,weights,0,2)==null,"invalid score snapshot");

        Check(No(weak,strong with{Slot=0}) && No(weak,strong with{ChoiceIndex=0}) &&
            No(weak,strong with{ChoiceIndex=-1}) && No(weak,strong with{ChoiceIndex=3}),"duplicate or expired action");
        Check(No(weak,strong with{Cost=2}) && No(weak,strong with{Stars=1}) &&
            No(weak,strong with{Slot=64}) && No(weak,strong with{Cost=-1}),"unplayable card");
        Check(No(weak with{Cost=0},strong) && No(weak,strong with{Stars=1},1),"no extra energy or stars");
        Check(No(attack,strong),"do not sacrifice immediate damage for block");
        Check(No(attack with{Endurance=6},strong),"no optimistic kill");
        Check(No(weak with{Verified=false},strong) && No(weak,strong with{Verified=false}),"unknown alternative");
        foreach(var step in new[]{strong with{Potion=true},strong with{Explosive=1},
            strong with{HpCost=1},strong with{Heal=1},strong with{AppliesVulnerable=true},strong with{Vulnerable=true}})
            Check(No(weak,step),"potion or reactive effect");
        var third=strong with{ChoiceIndex=2,Slot=2};
        Check(RobustPilot.Choose(hit,0,[weak,strong,third],6,[.45,.42,.08,.05],0,3)==null,
            "score order cannot settle a robust tie");
        Check(RobustPilot.Choose(hit,0,[weak,strong,third with{Verified=false}],6,[.45,.42,.08,.05],0,3)==null,
            "unknown competitors are not silently discarded");
        Check(RobustPilot.Choose(hit,0,[weak,strong,attack with{Slot=2,ChoiceIndex=2,Endurance=4}],
            6,[.45,.42,.08,.05],0,3)==null,"another physical kill candidate");
        Check(RobustPilot.Choose(hit,0,cards,0,scores,0,2)==null &&
            RobustPilot.Choose(hit,-1,cards,6,scores,0,2)==null &&
            RobustPilot.Choose(hit,0,null,6,scores,0,2)==null,"play limits or missing cards");
        var longMenu=Enumerable.Range(0,8).Select(i=>weak with{Cost=0,Slot=i,ChoiceIndex=i}).ToArray();
        Check(Horizon.Build(hit,0,longMenu,8).Truncated &&
            RobustPilot.Choose(hit,0,longMenu,8,[.48,.45,.01,.01,.01,.01,.01,.01,.01],0,8)==null,
            "truncated preview has no control authority");

        var estimate=hit.Details.Value;
        foreach(var unsafeHit in new[]{Threat.Waiting,hit with{Turn=0},hit with{Unreadable=1},hit with{PlayerTurn=false},
            hit with{EnemyCount=0},hit with{Attacks=0},hit with{RespawnFading=true},hit with{UpdatingIntent=true},
            hit with{PracticeTurns=1},hit with{InDread=true},hit with{UnclearDread=true},hit with{DreadLimit=0},
            hit with{EndDamage=2},hit with{EndLoss=1},hit with{Slippery=true},hit with{MaxBlast=1},
            hit with{Details=null},hit with{Details=estimate with{KillCount=1}},hit with{Details=estimate with{Loss=5}},
            hit with{Details=estimate with{Lethal=true}},hit with{Details=estimate with{MinLoss=1}},Hit(6,6)})
            Check(Pick(unsafeHit)==null,"incomplete, changed, lethal or special state");
        return n;
    }
}
