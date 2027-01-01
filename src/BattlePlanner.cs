using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Read only the current legal menu. No clones, draws, RNG, or speculative
    // calls into gameplay hooks. A plan never receives a live action object.
    static int Power(Creature actor,string key)=>
        actor.Powers.FirstOrDefault(x=>x.Id.Entry==key)?.Amount??0;

    sealed record TurnInput(Threat Hit,int Stars,List<HandStep> Actions,int Limit)
    {
        internal TurnStudy Study(int firstOnly=-1)=>new(Hit,Hit.Turn,Stars,Actions,Limit,firstOnly);
        internal BranchSearch Explore()=>BranchSearch.Build(Hit,Stars,Actions,Limit);
    }

    TurnStudy PlanTurn(Player p,NCombatRoom room,Decision d,Threat live,bool preview,int firstOnly=-1)=>
        ReadTurn(p,room,d,live,preview,firstOnly)?.Study(firstOnly);

    internal BranchSearch ExploreTurn(Player p,NCombatRoom room,Decision d,Threat live)=>
        ReadTurn(p,room,d,live,true)?.Explore();

    // Snapshot once per comparison: do not evaluate game cost hooks twice
    // or rerun the three-step DFS just to obtain candidates for the UI.
    TurnInput ReadTurn(Player p,NCombatRoom room,Decision d,Threat live,bool preview,int firstOnly=-1)
    {
        var hand=p.PlayerCombatState;
        var hero=p.Creature;
        var combat=hero.CombatState;
        var uiHand=room.Ui?.Hand;
        if(!live.Complete || hand==null || hand.Phase!=PlayerTurnPhase.Play || !Live(uiHand) ||
           uiHand.InCardPlay || uiHand.IsInCardSelection || combat?.Players.Count!=1 ||
           d.Kind!=DecisionKind.Combat || live.Turn!=hand.TurnNumber)return null;
        if(live.InDread && !ReferenceEquals(combat.Players[0],p))return null;
        var facts=ModFacts.For(p);
        if(facts.HiddenIntent)return null;
        bool lethal=live.Level==Danger.Lethal;
        int dex=Power(hero,"DEXTERITY_POWER"),strength=Power(hero,"STRENGTH_POWER");
        bool noBlock=Power(hero,"NO_BLOCK_POWER")>0;
        bool weak=Power(hero,"WEAK_POWER")>0,frail=Power(hero,"FRAIL_POWER")>0;
        // Changes to turn-end damage, extra play triggers or reactive enemies
        // aren't simulated. Permit display but not a change of recommendation.
        bool simple=!hero.Powers.Any(power=>power.Amount!=0 &&
            power.Id.Entry is not ("DEXTERITY_POWER" or "STRENGTH_POWER" or "ARTIFACT_POWER" or "VULNERABLE_POWER"))
            && !combat.Enemies.Any(foe=>foe.IsAlive && foe.Powers.Any(power=>power.Amount!=0 &&
                power.Id.Entry is not ("STRENGTH_POWER" or "WEAK_POWER" or "ARTIFACT_POWER" or "VULNERABLE_POWER")));
        var actions=new List<HandStep>();
        var holders=uiHand.ActiveHolders;
        for(int i=0;i<d.Choices.Count;i++){
            var a=d.Choices[i];
            if(a.Kind==ActionKind.UsePotion && a.A is PotionModel bottle){
                if(firstOnly>=0)continue;
                if(!preview && (!lethal || Policy[Channel.Potion]==Rule.Manual))continue;
                if(!PotionFocus.CanAct(p,a,out int slot) || bottle.GetType().Assembly!=typeof(PotionModel).Assembly)continue;
                string id=bottle.Id.Entry;
                int heal=0,block=0;
                if(id=="BLOCK_POTION" && !noBlock)block=(int)Math.Clamp(bottle.DynamicVars.Block.BaseValue,0,100000);
                else if(id=="BLOOD_POTION" && !facts.NoHeal && bottle.DynamicVars.TryGetValue("HealPercent",out var percent))
                    heal=(int)Math.Floor(hero.MaxHp*Math.Clamp(percent.BaseValue,0,100)/100m);
                else continue;
                if(a.B!=null && !ReferenceEquals(a.B,hero))continue;
                actions.Add(new(slot,Clean(bottle.Title.GetFormattedText()),0,0,0,block,-1,"",0,
                    Potion:true,Heal:heal,Verified:simple && !facts.Has("SACRED_BARK"),ChoiceIndex:i));
                continue;
            }
            if(a.Kind!=ActionKind.PlayCard || a.A is not CardModel c ||
               c.GetType().Assembly!=typeof(CardModel).Assembly || !ReferenceEquals(c.Owner,p) ||
               !hand.Hand.Cards.Any(x=>ReferenceEquals(x,c)) || c.EnergyCost.CostsX ||
               c.HasStarCostX || c.EnergyCost.Canonical<0 ||
               c.Type is not (CardType.Attack or CardType.Skill))continue;
            int index=ActionCue.FindSlot(holders,c,h=>Live(h)?h.CardModel:null);
            if(index<0 || uiHand.IsAwaitingPlay(holders[index]))continue;
            int cost=c.EnergyCost.GetAmountToSpend(),stars=c.GetStarCostWithModifiers();
            int Base(string key)=>c.DynamicVars.TryGetValue(key,out var x) &&
                x.BaseValue is >0 and <=100000?(int)x.BaseValue:0;
            var fx=ModFacts.Enchantments(c);
            int target=-1,hp=0,damage=0,guard=0,shield=0,slippery=0,explosive=0,cap=0;
            bool vulnerable=false,apply=false;
            string enemy="",key=c.Id.Entry;
            bool basic=c.IsBasicStrikeOrDefend || key is "LEAP" or "DEFLECT" or "TWIN_STRIKE";
            bool verified=basic && simple && fx.Complete && !fx.Unknown && c.Affliction==null &&
                c.BaseReplayCount==0 && c.ExtraReplayThisTurn==0 && Base("HpLoss")==0;
            if(c.GainsBlock && !noBlock && Base("Block") is >0 and var raw){
                guard=Math.Max(0,raw+fx.Block+dex);
                if(frail)guard=guard*3/4;
            }
            int hits=Math.Max(1,Base("HitCount"));
            if(c.TargetType==TargetType.AnyEnemy){
                if(a.B is not Creature {IsAlive:true,IsHittable:true,IsEnemy:true} foe || !foe.CombatId.HasValue ||
                   !ReferenceEquals(foe.CombatState,combat)|| !Live(room.GetCreatureNode(foe)))continue;
                if(live.InDread){
                    // Only the visible native effect attached to THIS enemy
                    // counts. Never infer a remaining amount from the boss ID.
                    if(foe.Monster?.GetType().Assembly!=typeof(CardModel).Assembly ||
                       foe.CurrentHp<=0 || foe.Block<0 || foe.CurrentHp>int.MaxValue-foe.Block ||
                       foe.CombatId.Value>int.MaxValue)return null;
                    shield=foe.Block;
                    foreach(var power in foe.Powers){
                        if(power is not (SlipperyPower or ExplosivePower or HardToKillPower)){
                            if(power.Id.Entry is "SLIPPERY_POWER" or "EXPLOSIVE_POWER" or "HARD_TO_KILL_POWER")return null;
                            continue;
                        }
                        if(!ReferenceEquals(power.Owner,foe) || !power.IsVisible ||
                           power.Amount is <=0 or >1000000)return null;
                        if(power is SlipperyPower && slippery==0)slippery=power.Amount;
                        else if(power is ExplosivePower && explosive==0)explosive=power.Amount;
                        else if(power is HardToKillPower && cap==0)cap=power.Amount;
                        else return null;
                    }
                    if(slippery>0 || explosive>0 || cap>0)verified=false;
                }
                target=(int)foe.CombatId.Value;enemy=Clean(foe.Name)+" #"+foe.CombatId;
                hp=foe.CurrentHp+foe.Block;
                if(Base("Damage") is >0 and var rawHit)damage=Math.Max(0,rawHit+fx.Damage+strength);
                if(weak)damage=damage*3/4;
                vulnerable=Power(foe,"VULNERABLE_POWER")>0;
                apply=(Base("Vulnerable")>0 || key=="BASH") && Power(foe,"ARTIFACT_POWER")==0;
            }else if(c.TargetType!=TargetType.Self || a.B!=null && !ReferenceEquals(a.B,hero))continue;
            if(damage==0 && guard==0 && !apply)continue;
            if(!preview && !verified)continue;
            actions.Add(new(index,Clean(c.Title),cost,Math.Max(0,stars),damage,guard,target,enemy,hp,
                Hits:hits,AppliesVulnerable:apply,Vulnerable:vulnerable,HpCost:Base("HpLoss"),Verified:verified,ChoiceIndex:i,
                TargetBlock:shield,Slippery:slippery,Explosive:explosive,Cap:cap));
        }
        if(!preview && actions.Count>18)return null;
        return new(live,hand.Stars,actions,Math.Min(ModFacts.CardPlaysLeft(p),live.DreadLimit??int.MaxValue));
    }
}
