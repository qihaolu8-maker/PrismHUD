using System;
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
public static class PotionCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;}
        var battle=new CombatState();
        var me=new Player();var hero=me.Creature;
        hero.CombatState=battle;battle.Players.Add(me);
        var foe=new Creature{IsEnemy=true,CombatState=battle,CurrentHp=17,Block=4};
        battle.Enemies.Add(foe);battle.HittableEnemies.Add(foe);
        var normal=new CombatRoom(battle);
        var run=me.RunState;
        run.CurrentRoom=normal;
        var next=run.CurrentMapPoint.Children;
        var blood=new BloodPotion();blood.DynamicVars["HealPercent"]=new(20);
        var guard=new BlockPotion();
        var fire=new FirePotion();
        var splash=new ExplosiveAmpoule();splash.DynamicVars.Damage=new(10);
        var brew=new EntropicBrew();
        me.PotionSlots.AddRange([blood,null]);
        var clear=new Threat(70,70,0,1,0,1,0,0,true){Turn=4};
        Threat hit=clear;
        PotionOpinion? Read(PotionModel bottle,Creature target=null){
            me.PotionSlots[0]=bottle;
            return PotionEconomy.Evaluate(me,new Choice(ActionKind.UsePotion,bottle,target),hit);
        }
        void CheckOpinion(PotionModel bottle,bool ask,string word,Creature target=null){
            var advice=Read(bottle,target);
            Check(advice is PotionOpinion row && row.Ask==ask && row.Reason.Contains(word) &&
                row.Reason.Length<=30,$"{word}, ask={ask}: {advice}");
        }
        void Neutral(PotionModel bottle,string test)=>Check(Read(bottle)?.Ask!=true,test);

        CheckOpinion(blood,true,"已满血",hero);
        CheckOpinion(blood,true,"空槽 1");
        CheckOpinion(guard,true,"建议留药");
        foreach(var kind in new[]{ActionKind.DiscardPotion,ActionKind.PlayCard,ActionKind.Buy,ActionKind.TakeReward})
            Check(PotionEconomy.Evaluate(me,new Choice(kind,blood),hit)==null,"only potion use: "+kind);
        Check(Read(null)==null && Read(new PotionModel())==null,"unknown potion");
        Check(Read(new FoulPotion())==null,"FoulPotion belongs to the existing protection");
        Check(Read(blood,foe)==null && Read(guard,foe)==null,"no healing or blocking for other creatures");
        Check(Read(fire)==null && Read(fire,hero)==null && Read(splash,foe)==null,"wrong targets");

        me.PotionSlots[1]=fire;
        CheckOpinion(blood,false,"药槽已满");
        next.Add(new MapPoint(MapPointType.Unknown));
        CheckOpinion(guard,false,"药槽已满");
        next.Add(new MapPoint(MapPointType.Elite));
        CheckOpinion(guard,true,"下站有精英");
        next.Add(new MapPoint(MapPointType.Boss));
        CheckOpinion(blood,true,"下站有首领");
        run.CurrentRoom=normal with{RoomType=RoomType.Boss};
        CheckOpinion(guard,false,"首领战");
        run.CurrentRoom=normal with{RoomType=RoomType.Elite};
        CheckOpinion(blood,false,"精英战");
        run.CurrentRoom=normal;next.Clear();me.PotionSlots[1]=null;
        run.MapChanging=true;Check(Read(guard)==null,"invalidated map during evaluation");run.MapChanging=false;
        guard.DynamicVars.Guard=null;Check(Read(guard)==null,"detached block effect");guard.DynamicVars.Guard=new(12);
        CheckOpinion(fire,false,"目标血盾 21",foe);
        CheckOpinion(splash,false,"群伤基础 10");
        var second=new Creature{IsEnemy=true,CombatState=battle};
        battle.HittableEnemies.Add(second);battle.Enemies.Add(second);
        hit=clear with{EnemyCount=2};CheckOpinion(splash,false,"2 敌");
        hit=clear;battle.HittableEnemies.Remove(second);battle.Enemies.Remove(second);
        CheckOpinion(brew,false,"空槽 1");
        me.Relics.Add(new("SOZU"));
        CheckOpinion(brew,true,"添水");CheckOpinion(fire,false,"目标血盾",foe);
        me.Relics.Clear();

        hero.CurrentHp=54;hit=clear with{HP=54};
        CheckOpinion(blood,false,"基础可回 14");
        blood.DynamicVars["HealPercent"]=new(30);
        CheckOpinion(blood,false,"基础可回 16");
        blood.DynamicVars["HealPercent"]=new(-1);
        Check(Read(blood)==null,"invalid heal");
        blood.DynamicVars.Clear();Check(Read(blood)==null,"missing effect");
        blood.DynamicVars["HealPercent"]=new(20);
        hero.CurrentHp=70;hero.Block=5;
        hit=clear with{Incoming=11,Block=5,Attacks=1};
        CheckOpinion(guard,false,"格挡缺口 6");
        hit=hit with{Incoming=5};CheckOpinion(guard,true,"格挡 5");
        hit=hit with{Details=new Projection(7,0,12,12,0,false)};
        Neutral(guard,"other expected damage");
        hero.Block=0;
        foreach(var invalid in new[]{clear with{HP=62},clear with{MaxHP=90},clear with{Turn=3},
            clear with{Energy=2},clear with{Block=1},clear with{Unreadable=1},clear with{PlayerTurn=false},
            clear with{EnemyCount=0},clear with{UpdatingIntent=true},clear with{Incoming=-3},
            clear with{Incoming=71},clear with{Details=new Projection(2,0,0,0,0,true)}}){
            hit=invalid;Check(Read(guard)==null,"unknown, lethal or stale state");
        }
        hit=clear;
        battle.Players.Add(new Player());Check(Read(guard)==null,"not single-player");battle.Players.RemoveAt(1);
        battle.CurrentSide=CombatSide.Enemy;Check(Read(guard)==null,"enemy turn");battle.CurrentSide=CombatSide.Player;
        me.Phase=PlayerTurnPhase.End;Check(Read(guard)==null,"ending");me.Phase=PlayerTurnPhase.Play;
        run.CurrentRoom=new CombatRoom(new());Check(Read(guard)==null,"changed combat instance");run.CurrentRoom=normal;
        hero.CurrentHp=20;hit=clear with{HP=20};Neutral(guard,"low HP");hero.CurrentHp=70;hit=clear;
        foreach(var key in new[]{"MARK_OF_THE_BLOOM","RUNIC_DOME","SACRED_BARK","BELT_BUCKLE","REPTILE_TRINKET"}){
            me.Relics.Add(new(key));Neutral(blood,"relic: "+key);me.Relics.Clear();
        }
        me.Relics.Add(new("STURDY_CLAMP"));Neutral(guard,"block carries over");me.Relics.Clear();
        me.Relics.Add(new("STURDY_CLAMP",true));CheckOpinion(guard,true,"留药");me.Relics.Clear();
        me.Cards.Add(new BodySlam());Neutral(guard,"block fuels damage");me.Cards.Clear();
        hero.Powers.Add(new Power(1));Neutral(guard,"power reaction");hero.Powers.Clear();
        foe.Powers.Add(new Power(1));Neutral(guard,"enemy effect");foe.Powers.Clear();

        var slots=me.PotionSlots.ToArray();
        var choice=new Choice(ActionKind.UsePotion,guard,hero);
        var before=PotionEconomy.Evaluate(me,choice,hit);
        for(int i=0;i<20;i++)Check(PotionEconomy.Evaluate(me,choice,hit)==before,"stable rechecks");
        Check(slots.SequenceEqual(me.PotionSlots) && next.Count==0 && hero.Block==0 &&
            hero.CurrentHp==70 && me.Energy==1 && choice.A==guard && choice.B==hero,"read-only");
        return n;
    }
}
