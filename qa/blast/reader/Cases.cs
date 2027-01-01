using System;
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
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Headless;

namespace PrismHUD;

public static class BlastReadCases
{
    static int count;
    static void Check(bool ok,string why)
    {
        if(!ok)throw new Exception(why);
        count++;
    }

    sealed class Fight
    {
        public readonly Player P=new();
        public readonly RunState Run=new();
        public readonly CombatState Battle=new();
        public readonly Decision Menu=new();
        public Choice Pick;
        public Fight()
        {
            P.RunState=Run;P.Creature.Player=P;P.Creature.CombatState=Battle;
            Run.CurrentRoom=new CombatRoom{CombatState=Battle};
            Run.Players.Add(P);
            Battle.RunState=Run;Battle.Players.Add(P);
            RunSession.State=Run;RunSession.Local=P;
            RunManager.Instance=new();
            CombatManager.Instance=new(){State=Battle};
            PilotGuard.Screen=new();PilotGuard.Watch.Reset();
        }
        public Creature Enemy(int hp,int blast,int block=0)
        {
            var foe=new Creature{CurrentHp=hp,IsEnemy=true,Block=block,
                CombatId=(uint)Battle.Enemies.Count+1,CombatState=Battle};
            foe.Monster=new(){Creature=foe};
            if(blast!=0)foe.Powers.Add(new ExplosivePower{Owner=foe,Amount=blast});
            Battle.Enemies.Add(foe);
            PilotGuard.Screen.Nodes[foe]=new(foe);
            return foe;
        }
        public void Offer(ActionModel item,int damage,Creature target=null,int hits=1)
        {
            item.Owner=P;
            item.TargetType=target==null?TargetType.AllEnemies:TargetType.AnyEnemy;
            var vars=new DynamicVarSet{["Damage"]=new DamageVar(damage,item is CardModel?ValueProp.Move:ValueProp.Unpowered)};
            if(hits>1)vars["HitCount"]=new HitCountVar(hits);
            if(item is CardModel card){
                card.Vars=vars;P.PlayerCombatState.Hand.Cards.Add(card);
            }else if(item is PotionModel potion){
                potion.Vars=vars;P.PotionSlots.Add(potion);
            }
            Pick=new(item is CardModel?ActionKind.PlayCard:ActionKind.UsePotion,item,target);
            Menu.Choices.Clear();
            Menu.Choices.Add(Pick with{}); // same game objects, new wrapper
            var point=PilotGuard.Sample(P);
            PilotGuard.Watch.Observe(point,point,Menu);
        }
        public BlastInput Read()=>BlastReader.Read(P,Pick);
        public BlastReport Risk()=>BlastRisk.Evaluate(Read());
        public void Stale(string why)=>Check(Risk() is {Stale:true,Review:true},why);
    }

    static void Cards()
    {
        var f=new Fight();
        f.P.Creature.CurrentHp=7;f.P.Creature.Block=2;
        var a=f.Enemy(24,3);var b=f.Enemy(26,3,4);var c=f.Enemy(28,3);
        var safe=f.Enemy(1,0);var hidden=f.Enemy(1,99);hidden.Hittable=false;
        var dead=f.Enemy(0,99);
        f.Offer(new Hyperbeam(),30);
        var shot=f.Read();
        Check(shot is {All:true,Potion:false,Uncertain:false,Damage:30,Hits:1,Targets.Length:3} &&
            shot.Targets[1] is {Id:2,Hp:26,Block:4,Explosive:3,Uncertain:false},"actual upgraded variable, target details");
        Check(BlastRisk.Evaluate(shot) is {Count:3,Explosion:9,Spent:2,Loss:7,Remaining:0,Review:true},"combined lethal at equality");
        Check(a.Checks==1 && b.Checks==1 && c.Checks==1 && hidden.Checks==1 &&
            dead.Checks==0 && safe.Checks==0,"one eligibility sample, only for live explosive candidates");
        Check(ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(f.P)),f.Menu),"read did not consume ticket");
        a.Block=7;
        Check(f.Risk() is {Count:2,Explosion:6,Review:false} && shot.Targets[0].Block==0,"read new shields, no mutable snapshot");
        f.Offer(new Bludgeon(),32,b);
        Check(f.Risk() is {Count:1,Explosion:3,Uncertain:false},"Bludgeon single");
        f.Offer(new StrikeDefect(),6,safe);
        Check(f.Read()==null,"unrelated explosives");
        f.Offer(new StrikeIronclad(),6,a);
        Check(f.Risk()==null,"do not claim kill for weak single-target hit");
        f.P.Creature.Powers.Add(new StrengthPower{Owner=f.P.Creature,Amount=2});
        f.P.Creature.Powers.Add(new WeakPower{Owner=f.P.Creature});
        a.Powers.Add(new VulnerablePower{Owner=a});a.Block=1;a.CurrentHp=8;
        Check(f.Read() is {Damage:6,Uncertain:false,Targets:[{Vulnerable:true}]} && f.Risk()?.Count==1,"strength + weak, vulnerable after");
        f.P.Creature.Powers.Clear();
        a.Powers.Add(new SlipperyPower{Owner=a});a.CurrentHp=2;a.Block=6;
        f.Offer(new TwinStrike(),5,a,2);
        Check(f.Read() is {Hits:2,Targets:[{Slippery:1}]} && f.Risk()?.Count==1,"slip consumed only when penetrating");
        a.Block=7;
        Check(f.Risk()==null,"first hit stops at shield, second capped");
        var multi=new DaggerSpray();
        f.Offer(multi,4,hits:2);
        Check(f.Read() is {All:true,Damage:4,Hits:2,Uncertain:false},"known fixed multi");
        multi.Vars["HitCount"]=new HitCountVar(101);
        Check(f.Read() is {Uncertain:true,Hits:1,Damage:0},"invalid hit count not simulated");
        var blood=new Breakthrough();
        f.Offer(blood,12);
        blood.Vars["HpLoss"]=new HpLossVar(2);
        Check(f.Read() is {HpCost:2,SelfDamage:0,Uncertain:false},"unblockable self cost");
        f.Offer(new CardModel{Type=CardType.Skill},0);
        Check(f.Read()==null,"no attack on all-enemy debuff skill");
    }

    static void HardToKill()
    {
        var f=new Fight();
        f.P.Creature.CurrentHp=9;
        var a=f.Enemy(24,3);var b=f.Enemy(26,3);var c=f.Enemy(28,3);
        foreach(var foe in f.Battle.Enemies)foe.Powers.Add(new HardToKillPower{Owner=foe,Amount=9});
        f.Offer(new Hyperbeam(),30);
        Check(f.Read() is {Uncertain:false,Targets:[{Cap:9},{Cap:9},{Cap:9}]} &&
            f.Risk()==null,"three healthy Exoskeletons will not die in one hit");
        a.CurrentHp=b.CurrentHp=9;
        Check(f.Risk() is {Count:2,Remaining:3,Review:false},"two damaged enemies at cap");
        c.CurrentHp=9;
        Check(f.Risk() is {Count:3,Remaining:0,Review:true},"three lethal explosions at exact cap");
        f.Offer(new Bludgeon(),32,c);
        c.CurrentHp=10;
        Check(f.Risk()==null,"single protected enemy");
        f.Offer(new TwinStrike(),15,c,2);
        Check(f.Risk() is {Count:1,Uncertain:false},"cap is per packet");
        c.Powers.Add(new SlipperyPower{Owner=c});
        Check(f.Risk()?.Count==1,"one slippery hit and one capped hit");
        c.CurrentHp=11;
        Check(f.Risk()==null,"respect both per-hit effects");
        c.Powers[1].Owner=a;
        f.Stale("do not borrow another enemy's cap");
    }

    static void Bottles()
    {
        var f=new Fight();
        var a=f.Enemy(10,4);var b=f.Enemy(10,7);var c=f.Enemy(12,2);
        var pet=f.Enemy(5,50);pet.IsPet=true;pet.Hittable=false;
        b.Powers.Add(new VulnerablePower{Owner=b});
        c.Hittable=false;
        f.P.Creature.CurrentHp=17;f.P.Creature.Block=8;
        f.P.Creature.Powers.Add(new StrengthPower{Owner=f.P.Creature,Amount=17});
        var amp=new ExplosiveAmpoule();
        f.Offer(amp,10);
        Check(f.Read() is {All:true,Potion:true,Uncertain:false,Damage:10,SelfDamage:0,
            Targets:[_,{Vulnerable:false}]} && f.Risk() is {Count:2,Explosion:11,Remaining:14},"ampoule non-powered AoE");
        amp.IsQueued=true;f.Stale("queued bottle");amp.IsQueued=false;
        f.P.PotionSlots.Add(amp);f.Stale("ambiguous slot");f.P.PotionSlots.Remove(amp);
        RunManager.Instance.IsPotionUseLocked=true;f.Stale("locked bottle");RunManager.Instance.IsPotionUseLocked=false;
        f.Offer(new FirePotion(),20,a);
        Check(f.Read() is {All:false,Targets:[{Id:1}],Damage:20,Uncertain:false},"fire");
        f.Offer(new PotionShapedRock(),15,b);
        Check(f.Read() is {All:false,Targets:[{Id:2}],Damage:15,Uncertain:false},"rock");
        f.Offer(new PotionModel(),1);
        Check(f.Read()==null,"do not convert debuff to damage");
        var foul=new FoulPotion();
        int before=c.Checks;
        f.Offer(foul,12);
        Check(f.Read() is {Damage:12,SelfDamage:12,HpCost:0,Targets.Length:3} &&
            f.Risk() is {Explosion:13,Loss:17,Review:true} && c.Checks==before,"foul includes self + non-pets, not just selectable");
        foul.Vars=null;f.Stale("unverified self damage");
        foul.TargetType=TargetType.TargetedNoCreature;
        Check(f.Read()==null,"merchant context");
    }

    static void Uncertain()
    {
        var f=new Fight();
        var a=f.Enemy(10,5);f.Enemy(100,6);
        f.Offer(new CardModel(),30);
        Check(f.Risk() is {Review:true,Remaining:null,Uncertain:true},"unknown attack bounded");
        ((CardModel)f.Pick.A).TargetType=TargetType.RandomEnemy;
        Check(f.Read() is {All:false,Damage:0,Uncertain:true,Targets.Length:2},"no random target selection");
        var beam=new Hyperbeam();
        f.Offer(beam,30);
        f.P.Creature.Powers.Add(new SlothPower{Owner=f.P.Creature});
        a.Powers.Add(new RitualPower{Owner=a});
        Check(f.Risk() is {Uncertain:false,Count:1},"turn-only effects do not change the shot");
        var other=f.Enemy(30,0);
        other.Powers.Add(new ReflectPower{Owner=other});
        Check(f.Read() is {Uncertain:true,Targets.Length:2},"other target can also consume block");
        other.Hittable=false;
        Check(f.Read() is {Uncertain:false,Targets.Length:2},"unreachable target cannot reflect this attack");
        beam.BaseReplayCount=1;
        Check(f.Read() is {Uncertain:true,Damage:0},"replay");
        beam.BaseReplayCount=0;
        beam.Enchantment=new(){Card=beam,Damage=3};
        Check(f.Read() is {Damage:33,Uncertain:false},"base + one bonus only");
        beam.Enchantment.Card=new Hyperbeam();
        Check(f.Read()?.Uncertain==true,"different enchantment owner");
        beam.Enchantment=null;
        f.P.Relics.Add(new PenNib());
        Check(f.Read()?.Uncertain==true,"damage multiplier relic");
        f.P.Relics.Clear();
        f.P.Creature.Powers.Add(new BufferPower{Owner=f.P.Creature});
        Check(f.Risk() is {Uncertain:true,Remaining:null},"hero buffer");
        f.P.Creature.Powers.Clear();
        a.Powers.Add(new IntangiblePower{Owner=a});
        Check(f.Read()?.Targets[0].Uncertain==true,"enemy intangible");
        a.Powers[^1]=new ThornsPower{Owner=a};
        Check(f.Read()?.Targets[0].Uncertain==true,"enemy reaction");
        beam.Vars["Damage"]=new DamageVar(12.5m,ValueProp.Move);
        Check(f.Read() is {Uncertain:true,Damage:0},"no fractional truncation");
        beam.Vars=null;
        Check(f.Read() is {Uncertain:true,Damage:0} && ActionModel.LazyReads==0,"no lazy creation");
    }

    static void Scope()
    {
        var f=new Fight();
        var a=f.Enemy(5,15);
        var strike=new StrikeSilent();
        f.Offer(strike,6,a);
        f.Run.GameMode=GameMode.Standard;Check(f.Read()==null,"not Dread");f.Run.GameMode=GameMode.Dread;
        RunManager.Instance.NetService.Type=NetGameType.Coop;Check(f.Read()==null,"not solo");
        RunManager.Instance.NetService.Type=NetGameType.Singleplayer;
        RunSession.Local=new();Check(f.Read()==null,"not local");RunSession.Local=f.P;
        f.Run.Players.Add(new());Check(f.Read()==null,"other players");f.Run.Players.RemoveAt(1);
        RunManager.Instance.IsChangingRooms=true;f.Stale("moving");RunManager.Instance.IsChangingRooms=false;
        f.Menu.Choices[0]=f.Pick with {A=new StrikeSilent()};f.Stale("matching label is not the action");
        f.Menu.Choices[0]=f.Pick with {B=new Creature()};f.Stale("bound target differs");
        f.Menu.Choices[0]=f.Pick with {Kind=ActionKind.SelectCard};f.Stale("action kind differs");
        f.Menu.Choices[0]=f.Pick;
        strike.Owner=new();f.Stale("wrong owner");strike.Owner=f.P;
        f.P.PlayerCombatState.Hand.Cards.Add(strike);f.Stale("duplicate card");f.P.PlayerCombatState.Hand.Cards.RemoveAt(1);
        a.Hittable=false;f.Stale("lost eligibility");a.Hittable=true;
        PilotGuard.Screen.Nodes[a].Visible=false;f.Stale("not visible");PilotGuard.Screen.Nodes[a].Visible=true;
        a.Powers[0].Owner=new();f.Stale("power moved");a.Powers[0].Owner=a;
        a.Powers[0].IsVisible=false;f.Stale("hidden power");a.Powers[0].IsVisible=true;
        a.Powers.Add(new ExplosivePower{Owner=a});f.Stale("duplicated power");a.Powers.RemoveAt(1);
        f.P.PlayerCombatState.TurnNumber++;f.Stale("previous turn");f.P.PlayerCombatState.TurnNumber--;
        a.Checking=()=>PilotGuard.Watch.Invalidate();
        f.Stale("ticket changed mid-read");
        var g=new Fight();
        var b=g.Enemy(1,5);g.Enemy(2,6).CombatId=b.CombatId;
        g.Offer(new Hyperbeam(),24);g.Stale("duplicate combat ID");
    }

    public static int Run(){count=0;Cards();HardToKill();Bottles();Uncertain();Scope();return count;}
}
