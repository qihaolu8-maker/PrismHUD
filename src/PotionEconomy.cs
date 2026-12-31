using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Rooms;
using Sts2Headless;

namespace PrismHUD;

// Called for an already validated potion. This layer never invokes game hooks,
// plans a kill, reads hidden rooms or converts a manual action into an auto one.
internal static class PotionEconomy
{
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
            if(potion is ExplosiveAmpoule){
                int enemies=battle.HittableEnemies.Count;
                return enemies>0 && action.B==null?Hint($"群伤基础 {amount:0.##} · {enemies} 敌"):null;
            }
            if(action.B is not Creature {IsEnemy:true,IsAlive:true,IsHittable:true} target ||
               !ReferenceEquals(target.CombatState,battle))return null;
            return Hint($"基础 {amount:0.##} · 目标血盾 {(long)target.CurrentHp+target.Block}");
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
