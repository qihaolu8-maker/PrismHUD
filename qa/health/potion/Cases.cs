using System;
using System.Linq;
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
        LastEnemy(Check);
        return n;
    }

    static void LastEnemy(Action<bool,string> check)
    {
        var p=new Player();
        var run=RunSession.State=p.RunState;
        run.Players.Add(p);
        var battle=CombatManager.Instance.State=p.Creature.CombatState=new();
        battle.Players.Add(p);
        var foe=new Creature{IsEnemy=true,CurrentHp=4,Block=2,CombatState=battle};
        foe.Monster=new(){Creature=foe};
        battle.Enemies.Add(foe);battle.HittableEnemies.Add(foe);
        var map=run.CurrentMapPoint.Children;
        var ordinary=new CombatRoom(battle);
        run.CurrentRoom=ordinary;
        var screen=NCombatRoom.Instance=new();
        screen.Target.Entity=foe;
        var view=screen.Ui;
        var holder=new Node();
        view.ActiveHolders.Add(holder);
        var fire=new FirePotion{Owner=p};
        var amp=new ExplosiveAmpoule{Owner=p};
        amp.DynamicVars.Damage=new(10);
        p.PotionSlots.AddRange([fire,null]);
        var clear=new Threat(70,70,0,1,0,1,0,0,true){Turn=4};
        Threat now=clear;
        var bottle=new Choice(ActionKind.UsePotion,fire,foe);
        var menu=new Decision();
        void Ticket(){
            var pt=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(pt,pt,menu);
        }
        void Offer(CardModel card,int damage,bool plus=false){
            card.Vars["Damage"]=new DamageVar(damage);
            card.CurrentUpgradeLevel=plus?1:0;
            card.Owner=p;
            p.Cards.Clear();p.Cards.Add(card);
            holder.CardModel=card;
            menu.Choices.Clear();
            menu.Choices.Add(bottle with{});
            menu.Choices.Add(new(ActionKind.PlayCard,card,foe));
            Ticket();
        }
        PotionOpinion? Read()=>PotionEconomy.Evaluate(p,bottle,now);
        void Save(string phrase){
            var result=Read();
            check(result is {Ask:true} r && r.Reason.Contains(phrase) &&
                r.Reason.Contains("建议留药") && r.Reason.Length<=30,phrase+": "+result);
        }
        void Skip(string text)=>check(Read()?.Ask!=true,text);
        foreach(var card in new CardModel[]{new StrikeIronclad(),new StrikeSilent(),new StrikeRegent(),
                new StrikeDefect(),new StrikeNecrobinder(),new StrikeFool()}){
            Offer(card,6);Save("打击 6");
        }
        foe.Block=3;Skip("one short including block");
        Offer(new StrikeIronclad(),9,true);Save("打击 9");
        var twin=new TwinStrike();
        foe.Block=6;Offer(twin,5);
        Skip("no assumed second hit");
        twin.Vars["HitCount"]=new HitCountVar(2);
        Save("5×2");
        twin.Vars["HitCount"]=new HitCountVar(3);Skip("nonstandard hit count");
        var heavy=new Bludgeon{Cost=new(3)};
        foe.Block=16;Offer(heavy,32);
        Skip("cannot pay for Bludgeon");
        p.Energy=3;now=clear with{Energy=3};Save("32");
        foe.Block++;Skip("fire alone would not finish");
        p.Energy=1;now=clear;
        var strike=new StrikeSilent();
        foe.Block=2;Offer(strike,6);
        p.PotionSlots[1]=amp;Skip("full slots with no visible threat");
        map.Add(new(MapPointType.Unknown));Skip("unknown next room");
        map.Add(new(MapPointType.Elite));Save("下站有精英");
        map.Clear();p.PotionSlots[1]=null;Save("空槽 1");
        run.CurrentRoom=ordinary with{RoomType=RoomType.Boss};Ticket();Skip("boss");
        run.CurrentRoom=ordinary with{RoomType=RoomType.Elite};Ticket();Skip("elite");
        run.CurrentRoom=ordinary;Ticket();
        foreach(string key in new[]{"VELVET_CHOKER","BELT_BUCKLE","REPTILE_TRINKET","RUNIC_DOME","SACRED_BARK"}){
            p.Relics.Add(new(key));Skip("interaction "+key);p.Relics.Clear();
        }
        p.Creature.Powers.Add(new(0));Skip("power even at zero stacks");p.Creature.Powers.Clear();
        foe.Powers.Add(new(1));Skip("reactive target");foe.Powers.Clear();
        p.Creature.CurrentHp=35;now=clear with{HP=35};Skip("low health");p.Creature.CurrentHp=70;
        foreach(var pressure in new[]{clear with{Incoming=70},clear with{Incoming=1},clear with{Unreadable=1},
            clear with{DreadLimit=0},clear with{InDread=true},clear with{EndLoss=1},clear with{RespawnFading=true},
            clear with{Incoming=3,Details=new Projection(0,0,12,10,1,false)},clear with{EnemyCount=2},
            clear with{UpdatingIntent=true},clear with{PracticeTurns=2},clear with{Energy=0}}){
            now=pressure;Skip("danger, transition or stale forecast: "+pressure);
        }
        now=clear;
        run.GameMode=GameMode.Dread;Skip("actual Dread despite stale forecast");run.GameMode=GameMode.Standard;
        run.Modifiers.Add(new());Skip("modified run");run.Modifiers.Clear();
        RunManager.Instance.NetService.Type=NetGameType.Other;Skip("non-solo");RunManager.Instance.NetService.Type=NetGameType.Singleplayer;
        CombatManager.Instance.PlayerActionsDisabled=true;Skip("disabled");CombatManager.Instance.PlayerActionsDisabled=false;
        CombatManager.Instance.IsAboutToLose=true;Skip("pending loss");CombatManager.Instance.IsAboutToLose=false;
        foe.Monster.Creature=new();Skip("detached enemy");foe.Monster.Creature=foe;
        fire.DynamicVars.Damage=new(29);Skip("modified potion");fire.DynamicVars.Damage=new(20);
        strike.Cost.HasLocalModifiers=true;Skip("modified cost");strike.Cost.HasLocalModifiers=false;
        strike.Cost.Change(2);Skip("base cost changed");strike.Cost.Change(1);
        strike.Stars(1);Skip("star fee");strike.Stars(-1);
        strike.Bonus=null;Skip("unknown attachments");strike.Bonus="";
        strike.BaseReplayCount=1;Skip("replay");strike.BaseReplayCount=0;
        strike.Enchantment=new();Skip("enchantment");strike.Enchantment=null;
        strike.Affliction=new();Skip("affliction");strike.Affliction=null;
        strike.Owner=new Player();Skip("other owner");strike.Owner=p;
        strike.TargetType=TargetType.AllEnemies;Skip("changed targeting");strike.TargetType=TargetType.AnyEnemy;
        strike.Vars["HpLoss"]=new DynamicVar(2);Skip("unexpected self cost");strike.Vars.Remove("HpLoss");
        strike.Vars["Damage"]=new DamageVar(12);Skip("non-native amount");
        strike.Vars=null;Skip("uninitialized card variables");
        strike.Vars=new();Offer(strike,6);
        view.InCardPlay=true;Skip("already playing");view.InCardPlay=false;
        holder.Awaiting=true;Skip("in queue");holder.Awaiting=false;
        holder.Visible=false;Skip("hidden");holder.Visible=true;
        view.ActiveHolders.Add(holder);Skip("duplicate visible card");view.ActiveHolders.RemoveAt(1);
        p.Cards.Clear();Skip("no longer held");p.Cards.Add(strike);
        var other=new Creature{IsEnemy=true,CurrentHp=1,CombatState=battle};
        battle.Enemies.Add(other);Skip("more than one alive, even if a second cannot be hit");battle.Enemies.Remove(other);
        menu.Choices[1]=menu.Choices[1] with{B=other};Skip("different attack target");
        menu.Choices[1]=menu.Choices[1] with{B=foe,A=new StrikeSilent()};Skip("another strike instance");
        menu.Choices.RemoveAt(1);Skip("unavailable card despite sufficient energy");
        Offer(strike,6);
        menu.Choices[0]=bottle with{A=new FirePotion()};Skip("replacement with same name");
        Offer(strike,6);
        PilotGuard.Watch.Invalidate();Skip("old ticket");
        p.PotionSlots[0]=amp;bottle=new(ActionKind.UsePotion,amp);
        Offer(strike,6);Save("打击 6");
        battle.HittableEnemies.Add(other);Skip("AoE affects more than one enemy");
        battle.HittableEnemies.Remove(other);
        amp.Queued=true;Skip("potion already queued");amp.Queued=false;
        for(int i=0;i<5;i++)Save("收尾");
        check(ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(p)),menu) && p.Cards.Single()==strike &&
            p.PotionSlots[0]==amp && p.Energy==1 && menu.Choices.Count==2,"no card, potion or ticket consumed");
    }
}
