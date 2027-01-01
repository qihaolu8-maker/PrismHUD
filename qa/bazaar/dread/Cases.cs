using System;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Dread.Dominions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class DreadBindingCases
{
    sealed class Fight {
        internal RunManager Manager=RunManager.Instance=new RunManager();
        internal CombatManager Combat=CombatManager.Instance=new CombatManager();
        internal RunState Run=RunSession.State=new RunState();
        internal Player Hero=RunSession.Local=new Player();
        internal CombatState State=new();
        internal CombatRoom Room=new();
        internal Creature Foe=new(){CombatId=3};
        internal Fight(){
            PilotGuard.Moving=false;
            Run.CurrentRoom=Room;
            Run.Players.Add(Hero);Hero.RunState=Run;
            Hero.Creature.Player=Hero;Hero.Creature.IsEnemy=false;
            State.RunState=Run;State.Players.Add(Hero);
            Combat.State=Room.CombatState=Hero.Creature.CombatState=Foe.CombatState=State;
            State.Enemies.Add(Foe);
            Set(new KinDominion());
        }
        internal void Set(DominionModel d){
            if(d!=null)d.RunState=Run;
            State.Dominion=Run.Dominion=d;
        }
        internal DreadFacts Check()=>DreadReader.Read(Hero);
        internal T Card<T>(decimal? n=null) where T:CardModel,new(){
            var card=new T{Owner=Hero};
            if(n.HasValue)card.Set(card is Beckon?new(){["HpLoss"]=new HpLossVar{BaseValue=n.Value}}:
                new(){["Damage"]=new DamageVar{BaseValue=n.Value}});
            Hero.PlayerCombatState.Hand.Cards.Add(card);
            return card;
        }
        internal T Power<T>(int amount,Creature who=null) where T:PowerModel,new(){
            var power=new T{Owner=who??Hero.Creature,Amount=amount};
            power.Owner.Powers.Add(power);
            return power;
        }
    }

    public static int Run(){
        int n=0;
        void Assert(bool ok,string label){if(!ok)throw new InvalidOperationException(label);n++;}
        void Wait(Action<Fight> change,string reason){
            var setup=new Fight();change(setup);Assert(setup.Check()==null,reason);
        }
        void Unknown(Action<Fight> change,string reason){
            var setup=new Fight();change(setup);Assert(setup.Check() is {Uncertain:true},reason);
        }
        var f=new Fight();
        foreach(var d in new DominionModel[]{
            new AeonglassDominion(),new CeremonialBeastDominion(),new InsatiableDominion(),
            new KaiserCrabDominion(),new KinDominion(),new KnowledgeDemonDominion(),
            new LagavulinMatriarchDominion(),new QueenDominion(),new SoulFyshDominion(),
            new TestSubjectDominion(),new VantomDominion(),new WaterfallGiantDominion()}){
            f.Set(d);var result=f.Check();
            Assert(result is {Boss:false,Act:2,Hunger:0,Wither:0,Beckon:0,Sloth:null,Uncertain:false} &&
                result.Dominion==d.GetType().Name,"identify by native type, no invented powers: "+d.GetType().Name);
        }
        f.Set(null);f.Room.RoomType=RoomType.Boss;
        Assert(f.Check() is {Boss:true,Dominion:"",Uncertain:false},"boss naturally clears both slots");
        f.Card<Beckon>(4);f.Power<SlothPower>(5).DisplayAmount=2;
        Assert(f.Check() is {Boss:true,Dominion:"",Beckon:4,Sloth:3,Uncertain:false},"actual boss hand and powers still count");
        f.Combat.IsInProgress=false;f.Run.CurrentRoom=new object();f.Hero.PlayerCombatState=null;
        Assert(f.Check() is {Boss:false,Dominion:"",Uncertain:false,Enemies.Length:0,Sloth:null,Beckon:0},"no leaked fight outside combat");
        f.Set(new VantomDominion());f.Run.CurrentActIndex=2;
        Assert(f.Check() is {Act:3,Dominion:"VantomDominion",Uncertain:false},"noncombat reads the active act only");

        f=new();f.Set(new InsatiableDominion());
        var hunger=f.Power<InsatiableDominionPower>(37);
        hunger.DisplayAmount=99;hunger.Set(new(){["Damage"]=new DamageVar{BaseValue=13}});
        var wither=f.Card<Wither>(4);f.Card<Wither>(7);f.Card<Beckon>(3);f.Card<Beckon>(6);
        var cap=f.Power<SlothPower>(6);cap.DisplayAmount=4;
        var blast=f.Power<ExplosivePower>(17,f.Foe);f.Power<SlipperyPower>(2,f.Foe);
        var twin=new Creature{CombatId=4,CombatState=f.State};
        f.State.Enemies.Add(twin);f.Power<ExplosivePower>(6,twin);
        var dead=new Creature{IsAlive=false,CombatId=5};
        f.State.Enemies.Add(dead);f.Power<ExplosivePower>(50,dead);
        var first=f.Check();
        Assert(first is {Hunger:13,Wither:11,Beckon:9,Sloth:2,Uncertain:false},"real base values and remaining plays");
        Assert(first.Enemies.Length==2 && first.Enemies[0]==new DreadEnemy("守卫 #3",17,2) &&
               first.Enemies[1]==new DreadEnemy("守卫 #4",6,0),"same names, distinct targets and amounts");
        wither.Vars["Damage"].BaseValue=0;hunger.Vars["Damage"].BaseValue=0;blast.Amount=9;cap.DisplayAmount=10;
        var second=f.Check();
        Assert(second is {Wither:7,Hunger:0,Sloth:0,Uncertain:false} && second.Enemies[0].Explosive==9,
            "live zero, capped remaining and no stale numbers");
        Assert(first.Wither==11 && first.Enemies[0].Explosive==17,"immutable presentation snapshot");
        f.Hero.PlayerCombatState.Cards.Clear();f.Hero.Creature.Powers.Clear();
        Assert(f.Check() is {Hunger:0,Wither:0,Beckon:0,Sloth:null,Uncertain:false},"no simulated play or future hand");
        f.Foe.WhileReading=()=>throw new InvalidOperationException();
        Assert(f.Check() is {Uncertain:false} safe && safe.Enemies[0].Name=="敌人 #3","cosmetic failure not a safety stop");
        f=new();f.Card<CardModel>();f.Power<PowerModel>(-1);
        Assert(f.Check().Uncertain==false,"unrelated mod effects do not imply a Dread damage amount");

        Wait(x=>x.Run.GameMode=GameMode.Standard,"not dread");
        Wait(x=>x.Manager.NetService.Type=NetGameType.Fake,"fake multiplayer");
        Wait(x=>x.Manager.NetService.Type=NetGameType.Client,"multiplayer client");
        Wait(x=>x.Run.Players.Add(new Player()),"extra player");
        Wait(x=>RunSession.Local=new Player(),"different local seat");
        Wait(x=>PilotGuard.Moving=true,"transition");
        Wait(x=>x.Manager.IsChangingRooms=true,"room switch");
        Wait(x=>x.Manager.NetService.IsGameLoading=true,"game loading");
        Wait(x=>x.Run.CurrentRoom=null,"no active room");
        Wait(x=>x.Manager.HasRunEnded=true,"game over");
        Wait(x=>x.Combat.IsStarting=true,"setup pending");
        Wait(x=>x.Combat.IsInProgress=false,"combat not live");
        Wait(x=>x.Combat.IsAboutToLose=true,"terminal combat state");
        Wait(x=>x.Hero.Creature.IsAlive=false,"player down");
        Wait(x=>x.Hero.PlayerCombatState.TurnNumber=0,"no first turn yet");
        Wait(x=>x.Foe.WhileReading=()=>x.Run.CurrentRoom=new object(),"room changed during sample");
        Wait(x=>x.Foe.WhileReading=()=>RunSession.State=new RunState(),"run replaced during sample");
        Wait(x=>x.Foe.WhileReading=()=>x.Hero.PlayerCombatState.TurnNumber++,"turn changed during sample");
        Unknown(x=>x.State.RunState=new RunState(),"foreign state");
        Unknown(x=>x.Combat.State=new CombatState(),"previous battle");
        Unknown(x=>x.State.Players[0]=new Player(),"wrong battle seat");
        Unknown(x=>x.Hero.Creature.CombatState=new CombatState(),"wrong hero combat");
        Unknown(x=>x.State.Dominion=new KinDominion{RunState=x.Run},"distinct copies are not equivalent");
        Unknown(x=>x.State.Dominion=null,"missing room domain only");
        Unknown(x=>x.Run.Dominion.RunState=new RunState(),"domain from another run");
        Unknown(x=>x.Set(new DominionModel()),"unknown type");
        Unknown(x=>x.Set(new OtherMod.InsatiableDominion()),"lookalike and subclass");
        Unknown(x=>x.Foe.CombatState=new CombatState(),"wrong enemy state");
        Unknown(x=>x.Foe.WhileReading=()=>x.Set(new VantomDominion()),"dominion switched during read");
        Unknown(x=>x.Card<Wither>(),"uninitialized damage");
        Unknown(x=>x.Card<Beckon>(7).Owner=new Player(),"another player's card");
        Unknown(x=>x.Card<Beckon>(1).IsCanonical=true,"canonical model is not a held card");
        Unknown(x=>x.Card<Wither>(1).Set(new(){["Damage"]=new HpLossVar{BaseValue=10}}),"incorrect variable type");
        Unknown(x=>x.Card<Beckon>(-1),"negative cost");
        Unknown(x=>x.Card<Wither>(2.5m),"no guessed rounding");
        Unknown(x=>{x.Card<Wither>(int.MaxValue);x.Card<Wither>(1);},"sum overflow");
        Unknown(x=>x.Power<InsatiableDominionPower>(99),"no amount substitution for damage");
        Unknown(x=>x.Power<SlothPower>(3).Owner=new Creature(),"wrong power owner");
        Unknown(x=>{x.Power<SlothPower>(3);x.Power<SlothPower>(4);},"duplicate cap");
        f=new();f.Card<OtherMod.Wither>(50);f.Card<OtherMod.Beckon>(60);
        f.Power<OtherMod.SlothPower>(8);f.Power<OtherMod.InsatiableDominionPower>(17);
        Assert(f.Check() is {Hunger:0,Wither:0,Beckon:0,Sloth:null,Uncertain:true},"fake names never treated as native");
        f=new();f.Power<OtherMod.ExplosivePower>(90,f.Foe);
        Assert(f.Check() is {Uncertain:true} unknown && unknown.Enemies.Single().Explosive<0,"impostor explosion not zero");
        f=new();f.Power<SlipperyPower>(0,f.Foe);
        Assert(f.Check() is {Uncertain:false} zero && zero.Enemies.Single().Slippery==0,"verified zero");
        f.Power<SlipperyPower>(3,f.Foe);
        Assert(f.Check() is {Uncertain:true} duplicate && duplicate.Enemies.Single().Slippery<0,"duplicate counter");
        var bridge=new Bridge();
        f=new();f.Set(new SoulFyshDominion());
        f.Card<Beckon>(6);f.Card<Wither>(3);f.Card<Wither>(3);
        var current=bridge.CurrentThreat(f.Hero);
        Assert(current is {InDread:true,EndDamage:6,EndLoss:6,Remaining:0,Level:Danger.Lethal},
            "3 block cannot stop 6 pierce plus remaining 3");
        f.Hero.Creature.CurrentHp++;
        Assert(!bridge.CurrentThreat(f.Hero).Complete,"HP changed before display");
        f=new();f.Set(new KnowledgeDemonDominion());
        var actualLimit=f.Power<SlothPower>(3);actualLimit.DisplayAmount=2;
        Assert(!bridge.SlothLimitReached(f.Hero) && bridge.CurrentThreat(f.Hero).DreadLimit==1,"one remaining");
        actualLimit.DisplayAmount++;
        Assert(bridge.SlothLimitReached(f.Hero) && bridge.CurrentThreat(f.Hero).DreadLimit==0,"zero remaining");
        f.Run.GameMode=GameMode.Standard;
        Assert(bridge.ReadDread()==null && !bridge.SlothLimitReached(f.Hero) &&
            bridge.CurrentThreat(f.Hero)==bridge.Sample,"not a Dread run");
        f=new();f.Set(new WaterfallGiantDominion());
        var danger=f.Power<ExplosivePower>(11,f.Foe);
        var menu=new Decision(DecisionKind.Combat,[new(ActionKind.PlayCard,f.Foe)]);
        bridge.Aim=new HandStep(0,"打击",1,0,6,0,3,"守卫",6,Explosive:11,ChoiceIndex:0);
        Assert(bridge.BlastCaution(f.Hero,menu,0)?.Contains("11 点")==true,"exact lethal on target");
        bridge.Aim=bridge.Aim.Value with{Slippery=1};
        Assert(bridge.BlastCaution(f.Hero,menu,0)==null,"slip prevents kill");
        bridge.Aim=null;
        Assert(bridge.BlastCaution(f.Hero,menu,0)!=null,"unverified attack on hazardous target");
        danger.Amount=10;Assert(bridge.BlastCaution(f.Hero,menu,0)==null,"survivable unknown attack");
        danger.Amount=11;
        Assert(bridge.BlastCaution(f.Hero,menu with{Kind=DecisionKind.Shop},0)==null,"no cross-scene caution");
        f.Foe.CombatState=new();
        Assert(bridge.BlastCaution(f.Hero,menu,0)==null,"other combat");
        Assert(Model.LazyReads==0,"never initialise dynamic variables");
        return n;
    }
}
