using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Headless;

namespace PrismHUD;

// Read an already offered action. Never ask the game to play, spend,
// preview, select a random creature or re-run a potion's usability checks.
internal static class BlastReader
{
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly FieldInfo CardVars=typeof(CardModel).GetField("_dynamicVars",Instance);
    static readonly FieldInfo PotionVars=typeof(PotionModel).GetField("_dynamicVars",Instance);
    // A broken binding isn't the same thing as no risk. No confirmation
    // can authorize a target or action that is no longer on this ticket.
    static readonly BlastInput Changed=new(0,0,0,0,false,false,true,0,1,[]);

    static bool Native(object item)=>item?.GetType().Assembly==typeof(CardModel).Assembly;
    static bool Offered(Decision menu,Choice pick)
    {
        foreach(var move in menu.Choices)
            if(move.Kind==pick.Kind && ReferenceEquals(move.A,pick.A) && ReferenceEquals(move.B,pick.B))return true;
        return false;
    }

    static bool Held(Player p,CardModel card)
    {
        if(card.IsCanonical || card.HasBeenRemovedFromState || !ReferenceEquals(card.Owner,p))return false;
        int matches=0;
        foreach(var item in p.PlayerCombatState.Hand.Cards)if(ReferenceEquals(item,card))matches++;
        return matches==1;
    }

    static bool Number<T>(DynamicVarSet vars,string name,out int result) where T:DynamicVar
    {
        result=0;
        if(vars==null || !vars.TryGetValue(name,out var v) || v?.GetType()!=typeof(T))return false;
        decimal amount=v.BaseValue;
        if(amount is <=0 or >100000 || decimal.Truncate(amount)!=amount)return false;
        result=(int)amount;
        return true;
    }

    static bool Plain(PowerModel power,Creature owner)=>Native(power) && !power.IsCanonical &&
        ReferenceEquals(power.Owner,owner) && power.IsVisible;

    // Only these scalar effects are modelled. Buffer, Intangible, Thorns,
    // conditional multipliers and modded reactions require an upper bound.
    static bool Simple(PowerModel power)=>power is StrengthPower or DexterityPower or
        WeakPower or FrailPower or ArtifactPower or VulnerablePower or FocusPower or
        TemporaryStrengthPower or TemporaryDexterityPower or TemporaryFocusPower or
        RitualPower or PoisonPower or NoBlockPower or SlothPower or InsatiableDominionPower or
        AeonglassDominionPower or LagavulinMatriarchDominionPower;

    static bool Modified(Player p,bool potion)
    {
        foreach(var relic in p.Relics){
            if(relic==null || relic.IsMelted)continue;
            if(!Native(relic) || relic.GetType().Name is "BeatingRemnant" or "LizardTail" or
               "TheBoot" or "TungstenRod" or "DemonTongue" or "LavaLamp" or "SelfFormingClay")return true;
            if(!potion && relic.GetType().Name is "StrikeDummy" or "FakeStrikeDummy" or "MiniatureCannon" or
               "MysticLighter" or "PenNib" or "ThrowingAxe" or "Thumbscrew" or "UndyingSigil" or
               "VitruvianMinion" or "PaperPhrog" or "MusicBox" or "PaelsEye")return true;
        }
        return false;
    }

    // v0.115.0 uses a single attack with either one hit or the fixed
    // HitCount for these cards. Hyperbeam applies Focus AFTER the attack.
    // A Damage variable alone does not prove the number or order of hits.
    static bool Fixed(CardModel card,DynamicVarSet vars,bool all,out int hits)
    {
        hits=1;
        bool multiple=card is TwinStrike or DaggerSpray or SevenStars or Exterminate or AstralPulse or Conflagration;
        if(all ? card is not (DaggerSpray or SevenStars or Exterminate or AstralPulse or Conflagration or
            Hyperbeam or Thunderclap or SweepingBeam or DramaticEntrance or GrandFinale or HowlFromBeyond or
            Sow or Shatter or Breakthrough) : card is not (StrikeDefect or StrikeFool or StrikeIronclad or
            StrikeNecrobinder or StrikeRegent or StrikeSilent or TwinStrike or Bash or Bludgeon or Hemokinesis))return false;
        if(card.Affliction!=null || card.BaseReplayCount!=0 || card.ExtraReplayThisTurn!=0 ||
           vars.TryGetValue("CalculatedDamage",out _) || vars.TryGetValue("CalculatedHitCount",out _))return false;
        if(!multiple)return !vars.TryGetValue("HitCount",out _);
        if(!Number<HitCountVar>(vars,"HitCount",out int count) || count>100)return false;
        hits=count;
        return true;
    }

    static BlastInput Hit(Player p,object source,DynamicVarSet vars,bool all,bool random,BlastTarget[] targets)
    {
        var hero=p.Creature;
        bool potion=source is PotionModel,uncertain=random || !Native(source) || Modified(p,potion);
        int strength=0,hits=1,cost=0;
        bool weak=false;
        foreach(var power in hero.Powers){
            if(!Simple(power) || !Plain(power,hero)){uncertain=true;continue;}
            if(power is StrengthPower)strength=power.Amount;
            if(power is WeakPower && power.Amount>0)weak=true;
        }
        bool known=Number<DamageVar>(vars,"Damage",out int amount);
        if(source is FoulPotion && !known)return Changed; // self damage must not silently become zero
        if(source is CardModel card){
            if(card is Breakthrough or Hemokinesis){
                if(!Number<HpLossVar>(vars,"HpLoss",out cost))return Changed;
            }else if(vars!=null && vars.TryGetValue("HpLoss",out _))return Changed;
            if(!known || random || !Fixed(card,vars,all,out hits) ||
               vars.Damage.Props!=ValueProp.Move)known=false;
            else{
                var bonus=ModFacts.Enchantments(card);
                if(!bonus.Complete || bonus.Unknown || bonus.Count>1 ||
                   card.Enchantment is { } effect && (effect.IsCanonical || !ReferenceEquals(effect.Card,card)))
                    uncertain=true;
                long total=(long)amount+strength+bonus.Damage;
                // The DTO stores whole points before Vulnerable. Do not
                // round twice when the game combines fractional multipliers.
                if(weak && total%4!=0 && Array.Exists(targets,t=>t.Vulnerable))uncertain=true;
                if(weak)total=total*3/4;
                if(total is <=0 or >100000)known=false;
                else amount=(int)total;
            }
        }else if(!known || vars.Damage.Props!=ValueProp.Unpowered)uncertain=true;
        return new(hero.CurrentHp,hero.Block,source is FoulPotion?amount:0,cost,all,potion,
            !known || uncertain,known?amount:0,hits,targets);
    }

    static BlastTarget Target(Creature foe,uint id,bool potion)
    {
        bool uncertain=!Native(foe.Monster),vulnerable=false;
        int blast=0,slip=0,cap=0;
        foreach(var power in foe.Powers){
            if(power is ExplosivePower or SlipperyPower or HardToKillPower){
                if(!Plain(power,foe) || power.Amount<=0)return null;
                if(power is ExplosivePower && blast==0)blast=power.Amount;
                else if(power is SlipperyPower && slip==0)slip=power.Amount;
                else if(power is HardToKillPower && cap==0)cap=power.Amount;
                else return null;
            }else{
                if(power?.Id?.Entry is "EXPLOSIVE_POWER" or "SLIPPERY_POWER" or "HARD_TO_KILL_POWER")return null;
                if(!Simple(power) || !Plain(power,foe)){uncertain=true;continue;}
                if(power is VulnerablePower && power.Amount>0)vulnerable=!potion;
            }
        }
        if(blast==0)return null;
        string name="敌人";
        if(Native(foe.Monster)){
            if(foe.Monster.IsCanonical || !ReferenceEquals(foe.Monster.Creature,foe))return null;
            name=Bridge.Clean(foe.Name);
        }
        return new(id,name+" #"+id,foe.CurrentHp,foe.Block,slip,blast,vulnerable,uncertain,cap);
    }

    internal static BlastInput Read(Player p,Choice pick)
    {
        if(p==null || pick is not ({Kind:ActionKind.PlayCard,A:CardModel} or
           {Kind:ActionKind.UsePotion,A:PotionModel}) ||
           RunSession.State is not {GameMode:GameMode.Dread,Players.Count:1,CurrentRoom:CombatRoom battle} run ||
           RunManager.Instance?.NetService?.Type!=NetGameType.Singleplayer ||
           !ReferenceEquals(run.Players[0],p) || !ReferenceEquals(RunSession.TrySoloPlayer(run),p))return null;
        try{
            var card=pick.A as CardModel;
            var item=pick.A as PotionModel;
            // These are the only native potions dealing direct combat damage.
            // Foul Potion is not targeted at a merchant in a combat room.
            if(item!=null && Native(item) && item is not (ExplosiveAmpoule or FoulPotion or FirePotion or PotionShapedRock))
                return null;
            var vars=(card!=null?CardVars:PotionVars)?.GetValue(pick.A) as DynamicVarSet;
            TargetType type;
            if(!Native(pick.A)){
                // Do not execute a foreign targeting override to guess an effect.
                if(pick.B is not Creature {IsEnemy:true} &&
                   (vars==null || !vars.TryGetValue("Damage",out _)))return null;
                type=pick.B==null?TargetType.RandomEnemy:TargetType.AnyEnemy;
            }else if(card!=null){
                if(card.Type!=CardType.Attack && card is not CaptureSpirit)return null;
                type=card.TargetType;
            }else type=item.TargetType;
            if(type is not (TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy))return null;
            bool single=type==TargetType.AnyEnemy;
            var state=battle.CombatState;
            var hand=p.PlayerCombatState;
            var point=PilotGuard.Sample(p);
            bool Ready()=>RunManager.Instance is {IsInProgress:true,HasRunEnded:false,IsCleaningUp:false,
                    IsChangingRooms:false,NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false}} &&
                CombatManager.Instance is {IsInProgress:true,IsStarting:false,IsAboutToLose:false,
                    IsEnemyTurnStarted:false} manager &&
                ReferenceEquals(RunSession.State,run) && run.GameMode==GameMode.Dread &&
                ReferenceEquals(run.CurrentRoom,battle) && ReferenceEquals(run,p.RunState) &&
                ReferenceEquals(RunSession.TrySoloPlayer(run),p) && ReferenceEquals(state,battle.CombatState) &&
                ReferenceEquals(manager.DebugOnlyGetState(),state) && ReferenceEquals(state.RunState,run) &&
                state.Players.Count==1 && ReferenceEquals(state.Players[0],p) &&
                ReferenceEquals(p.Creature.CombatState,state) && ReferenceEquals(p.Creature.Player,p) &&
                p.Creature.IsAlive && state.CurrentSide==CombatSide.Player && ReferenceEquals(p.PlayerCombatState,hand) &&
                hand is {TurnNumber:>0,Phase:PlayerTurnPhase.Play} && hand.TurnNumber==point.Turn;
            if(point.Screen is not NCombatRoom room || !Ready() ||
               PilotGuard.Watch.Peek(point) is not Decision {Kind:DecisionKind.Combat} menu || !Offered(menu,pick) ||
               (single?pick.B is not Creature {IsEnemy:true,IsAlive:true}:pick.B!=null))return Changed;
            int slot=-1;
            if(card!=null){
                if(!Held(p,card))return Changed;
            }else if(item.IsCanonical || RunManager.Instance.IsPotionUseLocked || (slot=PotionFocus.Slot(p,item))<0)return Changed;
            var targets=new List<BlastTarget>();
            bool found=false,reaction=false;
            foreach(var foe in state.Enemies){
                if(single && !ReferenceEquals(foe,pick.B) || !foe.IsAlive)continue;
                if(!foe.IsEnemy || !ReferenceEquals(foe.CombatState,state) || single && found)return Changed;
                found=true;
                bool explosive=false,reflects=false;
                foreach(var power in foe.Powers){
                    explosive|=power is ExplosivePower || power?.Id?.Entry=="EXPLOSIVE_POWER" ||
                        power?.GetType().Name==nameof(ExplosivePower);
                    // Another target of this same attack can spend some of
                    // the hero's block even when it has no explosion itself.
                    reflects|=card!=null && power is ThornsPower or FlameBarrierPower or ReflectPower;
                }
                if(!explosive && !reflects)continue;
                // IsHittable runs the game's target predicate. Sample at
                // most once per affected enemy. Foul instead hits non-pets.
                if(item is FoulPotion?foe.IsPet:!foe.IsHittable){
                    if(single)return Changed;
                    continue;
                }
                reaction|=reflects;
                if(!explosive)continue;
                var node=room.GetCreatureNode(foe);
                if(!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion() || !node.IsVisibleInTree() ||
                   !ReferenceEquals(node.Entity,foe) || foe.CombatId is not uint id ||
                   targets.Exists(t=>t.Id==id) || Target(foe,id,item!=null) is not { } target)return Changed;
                targets.Add(target);
            }
            if(single && !found)return Changed;
            if(targets.Count==0)return null;
            var result=Hit(p,pick.A,vars,type==TargetType.AllEnemies,type==TargetType.RandomEnemy,targets.ToArray());
            if(!Ready() || !ReferenceEquals(menu,PilotGuard.Watch.Peek(PilotGuard.Sample(p))) ||
               !Offered(menu,pick) || (card!=null?!Held(p,card):PotionFocus.Slot(p,item)!=slot))return Changed;
            return reaction?result with{Uncertain=true}:result;
        }catch(Exception){return Changed;}
    }
}
