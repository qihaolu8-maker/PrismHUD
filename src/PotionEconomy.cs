using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Headless;

namespace PrismHUD;

// Called for an already validated potion. No plays, queries for future
// cards, or conversions from a manual action into an automatic one.
internal static class PotionEconomy
{
    // EnergyCost, BaseStarCost and DynamicVars can initialize mutable state.
    // Inspect only an already populated, unmodified v0.115.0 cost and base.
    const BindingFlags Field=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly FieldInfo Energy=typeof(CardModel).GetField("_energyCost",Field);
    static readonly FieldInfo BaseCost=typeof(CardEnergyCost).GetField("_base",Field);
    static readonly FieldInfo StarsSet=typeof(CardModel).GetField("_starCostSet",Field);
    static readonly FieldInfo Stars=typeof(CardModel).GetField("_baseStarCost",Field);
    static readonly FieldInfo Vars=typeof(CardModel).GetField("_dynamicVars",Field);

    static string Enough(CardModel card,int energy,long needed)
    {
        if(card is not (StrikeDefect or StrikeFool or StrikeIronclad or StrikeNecrobinder or
            StrikeRegent or StrikeSilent or TwinStrike or Bludgeon) || card.HasBeenRemovedFromState ||
           card.TargetType!=TargetType.AnyEnemy || card.Affliction!=null || card.Enchantment!=null ||
           card.BaseReplayCount!=0 || card.ExtraReplayThisTurn!=0 || card.CurrentUpgradeLevel is <0 or >1 ||
           card.TemporaryStarCost!=null || StarsSet?.GetValue(card) is not bool set ||
           (set?Stars?.GetValue(card) as int?:card.CanonicalStarCost)!=-1 ||
           Energy?.GetValue(card) is not CardEnergyCost {CostsX:false,HasLocalModifiers:false} cost ||
           cost.Canonical!=(card is Bludgeon?3:1) || cost.Canonical>energy ||
           BaseCost?.GetValue(cost) is not int price || price!=cost.Canonical ||
           Vars?.GetValue(card) is not DynamicVarSet vars || !vars.TryGetValue("Damage",out var value) ||
           value?.GetType()!=typeof(DamageVar) || vars.Damage.Props!=ValueProp.Move)return null;
        bool plus=card.CurrentUpgradeLevel==1;
        var (label,hit)=card switch{
            TwinStrike=>("双重打击",plus?7:5),Bludgeon=>("重锤",plus?42:32),_=>("打击",plus?9:6)
        };
        bool multi=card is TwinStrike;
        if(value.BaseValue!=hit || (multi?2:1)*hit<needed || vars.Count!=(multi?2:1) ||
           vars.TryGetValue("HitCount",out var count)!=multi ||
           multi && (count?.GetType()!=typeof(HitCountVar) || count.BaseValue!=2) ||
           ModFacts.EnchantmentKey(card)!="")return null;
        return $"{label} {hit}{(multi?"×2":"")} 已够收尾";
    }

    // Evidence for asking, not authority to switch actions. Both options
    // must be on the same live ticket and independently finish the last foe.
    static string Alternative(Player p,Choice action,Threat threat,Creature foe,decimal amount)
    {
        if(threat.EnemyCount!=1 || threat.Energy<1 || threat.InDread || threat.DreadLimit!=null ||
           threat.PracticeTurns>0 || threat.RespawnFading || threat.HasEndCost || threat.Incoming>threat.Block ||
           foe is not {IsEnemy:true,IsAlive:true,CurrentHp:>0,Block:>=0,Powers.Count:0} ||
           foe.Monster?.GetType().Assembly!=typeof(CardModel).Assembly || foe.Monster.IsCanonical ||
           !ReferenceEquals(foe.Monster.Creature,foe) || p.Creature.Powers.Count!=0 ||
           amount<(long)foe.CurrentHp+foe.Block || amount!=(action.A is FirePotion?20:10) ||
           RunManager.Instance is not {IsInProgress:true,IsChangingRooms:false,IsPotionUseLocked:false,
               IsCleaningUp:false,HasRunEnded:false,
               NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false}} ||
           RunSession.State is not {Players.Count:1,GameMode:GameMode.Standard,Modifiers.Count:0} run ||
           !ReferenceEquals(run,p.RunState) || !ReferenceEquals(run.Players[0],p) ||
           CombatManager.Instance is not {IsInProgress:true,IsStarting:false,IsAboutToLose:false,
               IsEnemyTurnStarted:false,PlayerActionsDisabled:false} cm ||
           !ReferenceEquals(foe.CombatState,p.Creature.CombatState) || !ReferenceEquals(cm.DebugOnlyGetState(),foe.CombatState) ||
           foe.CombatState.Enemies.Count(e=>e.IsAlive)!=1 || !foe.CombatState.Enemies.Any(e=>ReferenceEquals(e,foe)) ||
           PotionFocus.Slot(p,action.A as PotionModel)<0)return null;
        var point=PilotGuard.Sample(p);
        if(point.Screen is not NCombatRoom room || !ReferenceEquals(room,NCombatRoom.Instance) ||
           !GodotObject.IsInstanceValid(room) || room.IsQueuedForDeletion() || !room.IsVisibleInTree() ||
           room.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} ui ||
           PilotGuard.Watch.Peek(point) is not Decision {Kind:DecisionKind.Combat} menu ||
           !menu.Choices.Any(c=>c.Kind==action.Kind && ReferenceEquals(c.A,action.A) && ReferenceEquals(c.B,action.B)))return null;
        var node=room.GetCreatureNode(foe);
        if(!GodotObject.IsInstanceValid(node) || !node.IsVisibleInTree() || node.IsQueuedForDeletion() ||
           !ReferenceEquals(node.Entity,foe))return null;
        var holders=ui.ActiveHolders;
        foreach(var pick in menu.Choices){
            if(pick is not {Kind:ActionKind.PlayCard,A:CardModel card} || !ReferenceEquals(pick.B,foe) ||
               card.IsCanonical || !ReferenceEquals(card.Owner,p) ||
               p.PlayerCombatState.Hand.Cards.Count(c=>ReferenceEquals(c,card))!=1)continue;
            int index=ActionCue.FindSlot(holders,card,h=>GodotObject.IsInstanceValid(h) &&
                !h.IsQueuedForDeletion() && h.IsVisibleInTree()?h.CardModel:null);
            if(index<0 || ui.IsAwaitingPlay(holders[index]))continue;
            if(Enough(card,threat.Energy,(long)foe.CurrentHp+foe.Block) is string why &&
               ReferenceEquals(menu,PilotGuard.Watch.Peek(PilotGuard.Sample(p))))return why;
        }
        return null;
    }

    internal static PotionOpinion? Evaluate(Player player,Choice action,Threat threat)
    {
        if(action is not {Kind:ActionKind.UsePotion,A:PotionModel potion} ||
           potion is not (BloodPotion or BlockPotion or FirePotion or ExplosiveAmpoule or EntropicBrew) ||
           !threat.Complete || threat.Level==Danger.Lethal || threat.UpdatingIntent ||
           player?.PlayerCombatState is not {Phase:PlayerTurnPhase.Play} hand ||
           player.RunState?.CurrentRoom is not CombatRoom room ||
           player.Creature.CombatState is not {Players.Count:1,CurrentSide:CombatSide.Player} battle ||
           !ReferenceEquals(room.CombatState,battle) || !ReferenceEquals(battle.Players[0],player))return null;

        var hero=player.Creature;
        if(threat.HP!=hero.CurrentHp || threat.MaxHP!=hero.MaxHp || threat.Block!=hero.Block ||
           threat.Turn<=0 || threat.Turn!=hand.TurnNumber || threat.Energy!=hand.Energy || threat.Incoming<0 ||
           threat.HP>threat.MaxHP || threat.Incoming>=(long)threat.HP+threat.Block)return null;

        // A transition can detach the map point or invalidate dynamic variables.
        // Only these optional inputs may fail open; action gates live upstream.
        RelicFacts facts;
        bool nearBoss,nearElite;
        int free;
        decimal amount;
        try{
            facts=ModFacts.For(player);
            var paths=player.RunState.Map==null?null:player.RunState.CurrentMapPoint?.Children;
            nearBoss=paths?.Any(p=>p.PointType==MapPointType.Boss)==true;
            nearElite=paths?.Any(p=>p.PointType==MapPointType.Elite)==true;
            free=player.PotionSlots.Count(x=>x==null);
            amount=potion switch{
                BlockPotion=>potion.DynamicVars.Block.BaseValue,
                FirePotion or ExplosiveAmpoule=>potion.DynamicVars.Damage.BaseValue,
                BloodPotion when potion.DynamicVars.TryGetValue("HealPercent",out var percent)=>percent.BaseValue,
                _=>0
            };
        }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or KeyNotFoundException or IndexOutOfRangeException){
            return null;
        }
        if(facts.HiddenIntent || facts.Has("SACRED_BARK") || potion is not EntropicBrew && amount<=0)return null;

        // A visible next branch is an option, never a prediction of the route.
        bool elite=room.RoomType==RoomType.Elite,boss=room.RoomType==RoomType.Boss;
        string context=boss?"首领战":elite?"精英战":nearBoss?"下站有首领":nearElite?"下站有精英":
            free==0?"药槽已满":$"空槽 {free}";

        // A use can have value on its own (triggers or making room for loot).
        // Do not second-guess it in a pressured fight or with uncertain effects.
        bool CanAsk()=>room.RoomType==RoomType.Monster && threat.Level==Danger.Covered &&
            threat.HP*2L>threat.MaxHP && (free>0 || nearBoss || nearElite || facts.NoPotions) &&
            !facts.Has("BELT_BUCKLE") && !facts.Has("REPTILE_TRINKET") &&
            !player.Relics.Any(r=>!r.IsMelted && r.GetType().Assembly!=typeof(PotionModel).Assembly) &&
            !hero.Powers.Any(power=>power.Amount!=0) &&
            !battle.Enemies.Any(e=>e.IsAlive && e.Powers.Any(power=>power.Amount!=0));

        PotionOpinion Hint(string why)=>new($"{why} · {context}",false);
        PotionOpinion Save(string why)=>CanAsk()?new($"{why} · {context}，建议留药",true):Hint(why);

        if(potion is FirePotion or ExplosiveAmpoule){
            PotionOpinion? Finish(Creature foe){
                if(!CanAsk() || facts.Has("VELVET_CHOKER"))return null;
                try{
                    if(Alternative(player,action,threat,foe,amount) is string why)
                        return new($"{why} · {context}，建议留药",true);
                }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or KeyNotFoundException
                    or IndexOutOfRangeException or MemberAccessException){return null;} // fall back to the original hint
                return null;
            }
            if(potion is ExplosiveAmpoule){
                var enemies=battle.HittableEnemies;
                if(enemies.Count==0 || action.B!=null)return null;
                if(enemies.Count==1 && Finish(enemies[0]) is PotionOpinion offer)return offer;
                return Hint($"群伤基础 {amount:0.##} · {enemies.Count} 敌");
            }
            if(action.B is not Creature {IsEnemy:true,IsAlive:true,IsHittable:true} target ||
               !ReferenceEquals(target.CombatState,battle))return null;
            return Finish(target)??Hint($"基础 {amount:0.##} · 目标血盾 {(long)target.CurrentHp+target.Block}");
        }
        if(action.B!=null && !ReferenceEquals(action.B,hero))return null;
        if(potion is EntropicBrew)
            return facts.NoPotions?Save("添水阻止补药"):Hint("按可用空槽补药");
        if(potion is BloodPotion){
            if(facts.NoHeal || amount>100)return null;
            int missing=hero.MaxHp-hero.CurrentHp;
            if(missing==0)return Save("已满血，当前无回复量");
            int heal=(int)(hero.MaxHp*amount/100m);
            return Hint($"缺 {missing} 血 · 基础可回 {Math.Min(heal,missing)}");
        }
        int gap=Math.Max(0,threat.Incoming-hero.Block);
        if(gap>0)return Hint($"格挡缺口 {gap} · 药水基础 {amount:0.##}");
        if(threat.Loss!=0 || facts.Has("STURDY_CLAMP") ||
           hand.Hand.Cards.Any(card=>card is BodySlam || card.GetType().Assembly!=typeof(CardModel).Assembly))
            return Hint($"格挡药水基础 {amount:0.##}");
        return Save($"格挡 {hero.Block} 已覆盖来袭 {threat.Incoming}");
    }
}
