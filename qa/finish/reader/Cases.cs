using System;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Dread.Dominions;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Sts2Headless;

namespace PrismHUD;

public static class FinishCases
{
    sealed class OtherCard:CardModel;
    sealed class OtherEnemy:MonsterModel;
    sealed class OtherDamage(int amount):DamageVar(amount);
    static class Other {internal sealed class WaterfallGiantDominion:DominionModel;}

    sealed class Scene {
        public readonly Bridge UI=new();
        public readonly Player P=new();
        public readonly CombatState Battle=new();
        public readonly CombatRoom Room=new(){Encounter=new ToadpolesWeak()};
        public readonly RunState Run=new();
        public readonly NCombatRoom Screen=new();
        public readonly Decision Menu=new();
        public readonly Creature Left=new(){CurrentHp=24,Block=2,IsEnemy=true,CombatId=4};
        public readonly Creature Right=new(){CurrentHp=21,IsEnemy=true,CombatId=17};
        public readonly StrikeIronclad Strike=new();
        public readonly DefendIronclad Guard=new(){TargetType=TargetType.Self};
        public Threat Live=new(57,72,3,5,12,2,1,1);
        public Hand Visible=>Screen.Ui.Hand;
        public Scene(){
            RunManager.Instance=new();RunSession.State=Run;
            CombatManager.Instance=new(){State=Battle};
            NCombatRoom.Instance=Screen;PilotGuard.Watch.Ticket=Menu;
            Run.CurrentRoom=Room;Run.Players.Add(P);P.RunState=Run;
            Room.CombatState=Battle;Battle.RunState=Run;Battle.Players.Add(P);
            P.Creature=new(){CombatState=Battle,CurrentHp=57,MaxHp=72,Block=3};
            Battle.Allies.Add(P.Creature);
            foreach(var foe in new[]{Left,Right}){
                foe.CombatState=Battle;foe.Monster=new Toadpole{Creature=foe};
                Battle.Enemies.Add(foe);
            }
            CombatReadout.During=null;CombatReadout.Hit=Live;
            CombatReadout.Sample=new(1,12,[new("同名目标",17,12),new("同名目标",4,0)]);
            ModFacts.Limit=5;ModFacts.Hidden=false;
            Strike.Ready(1,new(){{"Damage",new DamageVar(6)}});
            Guard.Ready(1,new(){{"Block",new BlockVar(5)}});
            Add(Strike);Add(Guard);
            // Neither hand order nor target order is the decision index.
            Visible.ActiveHolders.Reverse();
            Menu.Choices.AddRange([new(ActionKind.UsePotion),new(ActionKind.PlayCard,Strike,Right),
                new(ActionKind.EndTurn),new(ActionKind.PlayCard,Guard,P.Creature),new(ActionKind.PlayCard,Strike,Left)]);
        }
        public void Add(CardModel card){
            card.Owner=P;P.PlayerCombatState.Hand.Cards.Add(card);
            Visible.ActiveHolders.Add(new(){CardModel=card});
        }
        public FinishInput Read()=>UI.ReadFinish(P,Screen,Menu,Live);
    }

    public static int Run(){
        int checks=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
        void Reject(Action<Scene> change,string note){
            var s=new Scene();change(s);Check(s.Read()==null,note);
        }
        void Incomplete(Action<Scene> change,string note){
            var s=new Scene();change(s);Check(s.Read() is {Complete:false},note);
        }
        var scene=new Scene();
        var report=scene.Read();
        Check(report is {Complete:true,Enemies.Length:2,Cards.Length:3,CardLimit:5,Stars:0} &&
            report.Hit==scene.Live,"verified combat");
        Check(report.Enemies[0] is {Id:4,HP:24,Block:2,Incoming:0,Verified:true} &&
            report.Enemies[1] is {Id:17,HP:21,Block:0,Incoming:12},"bind sorted threat by combat ID, not name");
        Check(report.Cards[0] is {ChoiceIndex:1,Slot:1,Target:17,Damage:6,Cost:1,Hits:1} &&
            report.Cards[1] is {ChoiceIndex:3,Slot:0,Target:-1,Block:5} &&
            report.Cards[2] is {ChoiceIndex:4,Slot:1,Target:4,Damage:6},"visible holder, same card two legal targets");
        scene.Menu.Choices.RemoveAt(4);
        Check(scene.Read().Cards.Length==2,"never invent missing legal targets");
        scene.Add(new OtherCard());
        Check(scene.Read().Complete,"no preview read of unoffered cards");
        scene.Menu.Choices.Add(new(ActionKind.PlayCard,scene.P.PlayerCombatState.Hand.Cards.Last(),scene.Right));
        Check(scene.Read() is {Complete:false,Cards.Length:2},"unknown offered effect retained as coverage gap");
        scene=new Scene();
        var hero=scene.P.Creature;
        hero.Powers.AddRange([new StrengthPower{Owner=hero,Amount=3},new WeakPower{Owner=hero,Amount=1},
            new DexterityPower{Owner=hero,Amount=2},new FrailPower{Owner=hero,Amount=2}]);
        scene.Right.Powers.AddRange([new VulnerablePower{Owner=scene.Right,Amount=1},new ArtifactPower{Owner=scene.Right,Amount=2}]);
        scene.Guard.CurrentUpgradeLevel=1;scene.Guard.Data.Block.BaseValue=8;
        report=scene.Read();
        Check(report is {Complete:true,Strength:3,Weak:true} && report.Cards[0].Damage==6 &&
            report.Cards[1].Block==7 && report.Enemies[1] is {Vulnerable:true,Artifact:2},
            "strength and weak deferred, upgraded guard plus dexterity before frail");
        scene.Left.Powers.AddRange([new SlipperyPower{Owner=scene.Left,Amount=2},new HardToKillPower{Owner=scene.Left,Amount=9},
            new ExplosivePower{Owner=scene.Left,Amount=3}]);
        Check(scene.Read().Enemies[0] is {Slippery:2,Cap:9,Explosive:3},"target-local hit cap, slip and explosion");
        scene=new Scene();
        scene.P.Relics.Add(new BurningBlood{Owner=scene.P});
        scene.P.Relics.Add(new PenNib{IsMelted=true});
        Check(scene.Read().Complete,"native post-combat relic and melted modifier");
        foreach(var pair in new (EncounterModel,MonsterModel)[]{(new HunterKillerNormal(),new HunterKiller()),
            (new FuzzyWurmCrawlerWeak(),new FuzzyWurmCrawler()),(new ShrinkerBeetleWeak(),new ShrinkerBeetle()),
            (new TurretOperatorWeak(),new TurretOperator())}){
            var s=new Scene();s.Room.Encounter=pair.Item1;
            s.Battle.Enemies.Remove(s.Right);s.Left.Monster=pair.Item2;pair.Item2.Creature=s.Left;
            s.Live=CombatReadout.Hit=s.Live with{EnemyCount=1};
            CombatReadout.Sample=new(1,12,[new("敌人",4,12)]);
            s.Menu.Choices.RemoveAt(1);
            Check(s.Read().Complete,pair.Item1.GetType().Name);
        }

        // Raw numbers are verified against the type, expected set of
        // already initialized variables and the exact upgrade level.
        FinishCard ReadCard(CardModel c,int fee,DynamicVarSet set,TargetType aim,bool upgraded=false){
            var s=new Scene();
            c.Ready(fee,set);c.TargetType=aim;c.CurrentUpgradeLevel=upgraded?1:0;
            s.Add(c);
            s.Menu.Choices.Add(new(ActionKind.PlayCard,c,aim==TargetType.AnyEnemy?s.Left:null));
            return s.Read()?.Cards.SingleOrDefault(x=>x.ChoiceIndex==5);
        }
        const TargetType one=TargetType.AnyEnemy,all=TargetType.AllEnemies,self=TargetType.Self;
        foreach(var c in new CardModel[]{new StrikeIronclad(),new StrikeSilent(),new StrikeNecrobinder(),
            new StrikeRegent(),new StrikeFool(),new StrikeDefect()})
            Check(ReadCard(c,1,new(){{"Damage",new DamageVar(9)}},one,true) is {Damage:9,Target:4},c.GetType().Name);
        foreach(var c in new CardModel[]{new DefendIronclad(),new DefendSilent(),new DefendNecrobinder(),
            new DefendRegent(),new DefendFool(),new DefendDefect()})
            Check(ReadCard(c,1,new(){{"Block",new BlockVar(5)}},self) is {Block:5,Target:-1},c.GetType().Name);
        Check(ReadCard(new Bash(),2,new(){{"Damage",new DamageVar(10)},{"Vulnerable",new PowerVar<VulnerablePower>(3)}},
            one,true) is {Damage:10,ApplyVulnerable:true,Cost:2},"Bash upgrades");
        Check(ReadCard(new Bludgeon(),3,new(){{"Damage",new DamageVar(42)}},one,true) is {Damage:42,Cost:3},
            "Bludgeon+ for follow-up");
        Check(ReadCard(new TwinStrike(),1,new(){{"Damage",new DamageVar(5)},{"HitCount",new HitCountVar(2)}},one)
            is {Damage:5,Hits:2,Target:4,All:false},"two separate hits");
        Check(ReadCard(new DaggerSpray(),1,new(){{"Damage",new DamageVar(6)},{"HitCount",new HitCountVar(2)}},all,true)
            is {All:true,Target:-1,Damage:6,Hits:2},"area attack");
        Check(ReadCard(new Thunderclap(),1,new(){{"Damage",new DamageVar(4)},{"Vulnerable",new PowerVar<VulnerablePower>(1)}},all)
            is {All:true,Target:-1,Damage:4,ApplyVulnerable:true},"area attack applies vulnerability after hit");
        Check(ReadCard(new Inflame(),1,new(){{"Strength",new PowerVar<StrengthPower>(3)}},self,true)
            is {Target:-1,Strength:3,Damage:0},"strength opener");
        Check(ReadCard(new Leap(),1,new(){{"Block",new BlockVar(9)}},self) is {Block:9},"base leap");
        Check(ReadCard(new Deflect(),0,new(){{"Block",new BlockVar(4)}},self) is {Cost:0,Block:4},"free guard");
        Check(ReadCard(new TwinStrike(),1,new(){{"Damage",new DamageVar(5)}},one)==null,"no inferred hit count");
        Check(ReadCard(new TwinStrike(),1,new(){{"Damage",new DamageVar(5)},{"Other",new HitCountVar(2)}},one)==null,
            "unrelated number cannot supply the hit count");
        Check(ReadCard(new Bash(),2,new(){{"Damage",new DamageVar(8)},{"Vulnerable",new PowerVar<StrengthPower>(2)}},one)==null,
            "power identity, not just number");
        Check(ReadCard(new OtherCard(),1,new(){{"Damage",new DamageVar(6)}},one)==null,"unsupported type with same title");
        Check(ReadCard(new StrikeIronclad(),1,new(){{"Damage",new OtherDamage(6)}},one)==null,"nonstandard damage contract");
        Check(ReadCard(new StrikeIronclad(),1,new(){{"Damage",new DamageVar(6)}},all)==null,"unexpected target category");

        Incomplete(s=>s.UI.CanDeepen=false,"adaptive restriction");
        Incomplete(s=>s.Menu.Choices.Add(new(ActionKind.Unsupported)),"unmodelled menu action");
        Incomplete(s=>s.P.Relics.Add(new PenNib{Owner=s.P}),"conditional multiplier");
        Incomplete(s=>s.P.Relics.Add(new BurningBlood()),"detached relic");
        Incomplete(s=>s.Room.RoomType=RoomType.Boss,"boss");
        Incomplete(s=>s.Run.Modifiers.Add(new object()),"global modifier");
        Incomplete(s=>s.Run.GameMode=GameMode.Dread,"dread remains conditional");
        Incomplete(s=>s.Right.Monster=new OtherEnemy{Creature=s.Right},"unknown native death");
        Incomplete(s=>s.Left.Monster=new ShrinkerBeetle{Creature=s.Left},"wrong encounter for a known monster");
        Incomplete(s=>s.Right.Powers.Add(new ThornsPower{Owner=s.Right,Amount=3}),"retaliation");
        Incomplete(s=>s.Right.Powers.Add(new VulnerablePower{Owner=s.Left,Amount=1}),"power owner mismatch");
        Incomplete(s=>s.P.Creature.Powers.Add(new StrengthPower{Owner=s.P.Creature,Amount=1,IsVisible=false}),"hidden power");
        Incomplete(s=>s.P.Creature.Powers.Add(new NoBlockPower{Owner=s.P.Creature,Amount=1}),"no block");
        scene=new Scene();scene.Left.Monster=new TestSubject{Creature=scene.Left};
        Check(scene.Read() is {Complete:false} revived && revived.Enemies[0] is {Revives:true,Verified:false},
            "a health bar is not proof of a kill");
        scene=new Scene();scene.Left.Powers.Add(new AdaptablePower{Owner=scene.Left,Amount=1});
        Check(scene.Read().Enemies[0].Revives,"revival effect independent of encounter ID");
        Incomplete(s=>s.Strike.Price.Reprice(0),"cost changed");
        Incomplete(s=>s.Strike.Price.HasLocalModifiers=true,"local costs");
        Incomplete(s=>s.Strike.Price.CostsX=true,"X cost");
        Incomplete(s=>s.Strike.Stars(1),"star override");
        Incomplete(s=>s.Strike.TemporaryStarCost=0,"temporary star cost");
        Incomplete(s=>s.Strike.ExtraReplayThisTurn=1,"replay");
        Incomplete(s=>s.Strike.Affliction=new object(),"afflicted");
        Incomplete(s=>s.Strike.Extra="BONUS","multi-enchantment");
        Incomplete(s=>s.Strike.Enchantment=new object(),"enchanted");
        Incomplete(s=>s.Strike.Data.Damage.Props=ValueProp.Unpowered,"unpowered hit");
        Incomplete(s=>s.Strike.Data.Damage.BaseValue=6.5m,"fractional hit");
        Incomplete(s=>s.Strike.Data.Add("extra",new DamageVar(6)),"unexpected variable");
        Incomplete(s=>s.Strike.Ready(1,null),"missing variables");
        Incomplete(s=>s.Strike.HasBeenRemovedFromState=true,"discarded card");
        Incomplete(s=>ModFacts.Limit=0,"choker exhausted");
        Reject(s=>s.Live=s.Live with{Complete=false},"unknown intent");
        Reject(s=>s.Live=s.Live with{RespawnFading=true},"fading revival");
        Reject(s=>s.Live=s.Live with{PracticeTurns=1},"timed encounter");
        Reject(s=>s.Live=s.Live with{UpdatingIntent=true},"transition");
        Reject(s=>s.Live=s.Live with{Energy=4},"stale energy");
        Reject(s=>s.Live=s.Live with{Turn=2},"stale turn");
        Reject(s=>s.Live=s.Live with{HP=56},"stale player HP");
        Reject(s=>CombatReadout.Hit=s.Live with{Incoming=7},"fresh read disagrees");
        Reject(s=>CombatReadout.Sample.Rows[0]=new("敌方",17,11),"sum mismatch");
        Reject(s=>CombatReadout.Sample.Rows[0]=new("敌方",17,12,true),"hidden per-target intent");
        Reject(s=>CombatReadout.Sample.Rows[0]=new("敌方",4,12),"missing ID");
        Reject(s=>s.Left.CombatId=17,"duplicate combat ID");
        Reject(s=>s.Right.IsHittable=false,"intangible target");
        Reject(s=>s.Left.Block=int.MaxValue,"enemy total overflow");
        Reject(s=>s.Right.CombatState=new(),"target from another room");
        Reject(s=>s.Menu.Choices[1]=new(ActionKind.PlayCard,s.Strike,new Creature{CombatId=17}),"fake target reuses ID");
        Reject(s=>s.Menu.Choices.Add(s.Menu.Choices[1]),"duplicate choice");
        Reject(s=>s.Visible.ActiveHolders[1].Waiting=true,"queued card");
        Reject(s=>s.Visible.ActiveHolders[0].Visible=false,"unbound visible shield");
        Reject(s=>s.Visible.ActiveHolders.Add(new(){CardModel=s.Guard}),"ambiguous holder");
        Reject(s=>s.Visible.IsInCardSelection=true,"selection screen");
        Reject(s=>s.Screen.Deleted=true,"detached room");
        Reject(s=>s.Strike.Owner=new(),"foreign card");
        Reject(s=>s.P.PlayerCombatState.Hand.Cards.Remove(s.Guard),"card left hand");
        Reject(s=>s.UI.Solo=false,"co-op");
        Reject(s=>RunManager.Instance.NetService.Type=NetGameType.Remote,"not a real local single-player run");
        Reject(s=>RunManager.Instance.ActionQueueSet.IsEmpty=false,"busy");
        Reject(s=>CombatManager.Instance.IsOverOrEnding=true,"ending");
        Reject(s=>PilotGuard.Watch.Ticket=new Decision(),"different menu");
        Reject(s=>ModFacts.Hidden=true,"hidden intent relic");
        Reject(s=>CombatReadout.During=()=>PilotGuard.Watch.Ticket=new Decision(),"late ticket replacement");
        Reject(s=>CombatReadout.During=()=>s.Menu.Choices.Reverse(),"same ticket reordered");
        Reject(s=>CombatReadout.During=()=>RunManager.Instance.ActionQueueSet.NextActionId++,"action during read");
        Reject(s=>CombatReadout.During=()=>s.Battle.CurrentSide=CombatSide.Enemy,"enemy turn during read");
        Reject(s=>CombatReadout.During=()=>s.Screen.Ui.Hand=new(),"hand rebound during read");
        Dread(Check);
        return checks;
    }

    static void Dread(Action<bool,string> check){
        Scene New(DominionModel domain){
            var s=new Scene();
            s.P.Creature.Player=s.P;
            s.Run.GameMode=GameMode.Dread;
            s.Run.RunModels.AddRange([new MultiplayerScalingModel(),new DreadRunModel()]);
            s.Run.Dominion=s.Battle.Dominion=domain;
            domain.RunState=s.Run;
            s.Live=s.Live with{InDread=true};
            return s;
        }
        Scene Water(){
            var s=New(new WaterfallGiantDominion());
            s.Left.Powers.Add(new ExplosivePower{Owner=s.Left,Amount=3});
            s.Right.Powers.Add(new ExplosivePower{Owner=s.Right,Amount=5});
            s.Live=s.Live with{MaxBlast=5};
            return s;
        }
        Scene Sloth(){
            var s=New(new KnowledgeDemonDominion());
            s.P.Creature.Powers.Add(new SlothPower{Owner=s.P.Creature,Amount=4,DisplayAmount=2});
            s.Live=s.Live with{DreadLimit=2};
            return s;
        }
        Scene Hunger(){
            var s=New(new InsatiableDominion());
            var cost=new InsatiableDominionPower{Owner=s.P.Creature,Amount=1,DisplayAmount=4};
            cost.Ready(new(){{"Damage",new DamageVar(4){Props=ValueProp.Unpowered}}});
            s.P.Creature.Powers.Add(cost);
            s.Live=s.Live with{EndDamage=4};
            return s;
        }
        Scene Held(bool piercing){
            var s=New(piercing?new SoulFyshDominion():new AeonglassDominion());
            CardModel status= piercing?new Beckon():new Wither();
            status.HasTurnEndInHandEffect=true;
            if(piercing){
                status.Ready(-1,new(){{"HpLoss",new HpLossVar(3)}});
                s.Live=s.Live with{EndLoss=3};
            }else{
                s.P.Creature.Powers.Add(new AeonglassDominionPower{Owner=s.P.Creature,Amount=1});
                status.Ready(-1,new(){{"Damage",new DamageVar(5){Props=ValueProp.Unpowered}}});
                s.Live=s.Live with{EndDamage=5};
            }
            s.Add(status);
            return s;
        }
        void Block(Scene s,Action<Scene> mutate,string why){
            mutate(s);
            var result=s.Read();
            check(result==null || !result.Complete && result.Dominion=="",why);
        }
        var sample=Water();
        var read=sample.Read();
        check(read is {Complete:true,Dominion:nameof(WaterfallGiantDominion),Cards.Length:3} &&
            read.Enemies[0] is {Id:4,Explosive:3,Incoming:0} && read.Enemies[1] is {Id:17,Explosive:5,Incoming:12},
            "visible explosions bound to different real combat IDs");
        check(!sample.UI.ReadAdaptive(sample.P).CanDeepen && sample.UI.DreadChecks==1,
            "allowance is confined to the verified reader");
        Block(Water(),s=>s.UI.CanDeepen=false,"adaptive mod conflict");
        Block(Water(),s=>s.Run.GameMode=GameMode.Standard,"stale mode");
        Block(Water(),s=>s.Live=s.Live with{InDread=false},"unmarked Dread threat");
        Block(Water(),s=>s.Live=s.Live with{UnclearDread=true},"uncertain threat");
        Block(Water(),s=>s.Live=s.Live with{MaxBlast=3},"stale explosion value");
        Block(Water(),s=>s.Live=s.Live with{Slippery=true},"conflicting hit flags");
        Block(Water(),s=>s.Left.Powers.Clear(),"cannot infer unobserved damage from the boss");
        Block(Water(),s=>s.Right.Powers[0].IsVisible=false,"invisible explosion");
        Block(Water(),s=>s.Right.Powers[0].IsCanonical=true,"canonical power");
        Block(Water(),s=>s.Right.Powers[0].Owner=s.Left,"power on the wrong actor");
        Block(Water(),s=>s.Right.Powers.Add(new SlipperyPower{Owner=s.Right,Amount=1}),"mixed domains");
        Block(Water(),s=>s.Right.Powers.Add(new ThornsPower{Owner=s.Right,Amount=3}),"retaliation");
        Block(Water(),s=>s.Left.Powers.Add(s.Left.Powers[0]),"duplicate status");
        Block(Water(),s=>s.Right.Powers[0].Amount=0,"exhausted explosive");
        Block(Water(),s=>s.Room.RoomType=RoomType.Boss,"boss room");
        Block(Water(),s=>s.Room.RoomType=RoomType.Elite,"elite room");
        Block(Water(),s=>s.Run.Dominion=null,"lost domain");
        Block(Water(),s=>s.Run.Dominion.IsCanonical=true,"canonical domain");
        Block(Water(),s=>s.Run.Dominion.RunState=new(),"foreign domain");
        Block(Water(),s=>s.Battle.Dominion=new WaterfallGiantDominion{RunState=s.Run},"encounter mismatch");
        Block(Water(),s=>s.Battle.Dominion=s.Run.Dominion=new Other.WaterfallGiantDominion{RunState=s.Run},
            "same name is not a native domain");
        Block(Water(),s=>s.P.Creature.Player=new(),"foreign hero");
        Block(Water(),s=>s.Run.Modifiers.Add(new object()),"unknown modifier");
        Block(Water(),s=>s.Run.RunModels.Add(new RunModel()),"extra run hook");
        Block(Water(),s=>s.Run.RunModels.Add(new DreadRunModel()),"duplicate Dread model");
        Block(Water(),s=>s.Run.RunModels.Clear(),"no Dread model");
        Block(Water(),s=>s.P.Relics.Add(new PenNib{Owner=s.P}),"unknown relic multiplier");
        Block(Water(),s=>s.Menu.Choices.Clear(),"no actual card menu");
        Block(Water(),s=>CombatReadout.During=()=>PilotGuard.Watch.Ticket=new Decision(),"ticket changed");
        Block(Water(),s=>CombatReadout.During=()=>s.Battle.Dominion=null,"stale domain at refresh");
        Block(Water(),s=>CombatManager.Instance.IsAboutToLose=true,"terminal read");
        Block(Water(),s=>s.Strike.Extra="unmodelled","non-native extra");
        var unknown=New(new QueenDominion());
        check(unknown.Read() is {Complete:false,Dominion:""} && unknown.UI.DreadChecks==0,
            "unsupported domain cannot invoke the local adaptive allowance");
        var slip=New(new VantomDominion());
        slip.Left.Powers.Add(new SlipperyPower{Owner=slip.Left,Amount=2});
        slip.Live=slip.Live with{Slippery=true};
        var hit=slip.Read();
        check(hit is {Complete:true,Dominion:nameof(VantomDominion)} && hit.Enemies[0].Slippery==2 &&
            hit.Enemies[1].Slippery==0,"no invented layers on an enemy that has spent them");
        Block(slip,s=>s.Left.Powers.Clear(),"all slip layers missing");
        var slow=Sloth();ModFacts.Limit=1;
        check(slow.Read() is {Complete:true,Dominion:nameof(KnowledgeDemonDominion),CardLimit:1,Hit.DreadLimit:2},
            "remaining count uses stricter of relic and Sloth");
        check(Sloth().Read() is {Complete:true,CardLimit:2},"Sloth usage counted once");
        Block(Sloth(),s=>s.P.Creature.Powers[0].DisplayAmount=3,"stale Sloth counter");
        Block(Sloth(),s=>s.P.Creature.Powers[0].DisplayAmount=-1,"invalid Sloth usage");
        Block(Sloth(),s=>s.P.Creature.Powers.Add(new AmnesiaPower{Owner=s.P.Creature,Amount=1}),"amnesia branch");
        Block(Sloth(),s=>s.P.Creature.Powers.Clear(),"missing Sloth");
        check(Hunger().Read() is {Complete:true,Dominion:nameof(InsatiableDominion),Hit.EndDamage:4,Hit.EndLoss:0},
            "read visible blockable damage instead of deriving it from turn number");
        Block(Hunger(),s=>s.P.Creature.Powers[0].DisplayAmount=7,"hunger display mismatch");
        Block(Hunger(),s=>s.P.Creature.Powers[0].Ready(null),"uninitialized damage");
        Block(Hunger(),s=>s.P.Creature.Powers[0].Ready(new(){{"Damage",new OtherDamage(4)}}),"substituted damage binding");
        Block(Hunger(),s=>s.P.Creature.Powers[0].Ready(new(){{"Damage",new DamageVar(4.5m)}}),"fractional damage");
        Block(Hunger(),s=>s.Live=s.Live with{EndLoss=4,EndDamage=0},"incorrect shield bypass");
        check(Held(false).Read() is {Complete:true,Dominion:nameof(AeonglassDominion),Hit.EndDamage:5,Hit.EndLoss:0},
            "Wither in a real holder and the native effect");
        check(Held(true).Read() is {Complete:true,Dominion:nameof(SoulFyshDominion),Hit.EndLoss:3,Hit.EndDamage:0},
            "Beckon uses piercing HP loss");
        Block(Held(false),s=>s.P.Creature.Powers.Clear(),"Wither without matching power");
        Block(Held(false),s=>s.Visible.ActiveHolders[^1].Waiting=true,"withering card already queued");
        Block(Held(false),s=>s.P.PlayerCombatState.Hand.Cards[^1].Data.Damage.Props=ValueProp.Move,
            "unverified scaling on end damage");
        Block(Held(true),s=>s.Visible.ActiveHolders[^1].Visible=false,"not an observable held effect");
        Block(Held(true),s=>s.P.PlayerCombatState.Hand.Cards[^1].HasTurnEndInHandEffect=false,"disabled end effect");
        Block(Held(true),s=>s.P.PlayerCombatState.Hand.Cards[^1].Extra="extra","modified status effect");
        Block(Held(true),s=>s.Menu.Choices.Add(new(ActionKind.PlayCard,s.P.PlayerCombatState.Hand.Cards[^1])),
            "an offered unsupported removal must not be treated as a fixed cost");
        var ordinary=new Scene();
        ordinary.P.Creature.Powers.Add(new SlothPower{Owner=ordinary.P.Creature,Amount=4});
        check(ordinary.Read() is {Complete:false,Dominion:""} && ordinary.UI.DreadChecks==0,
            "standard still rejects Dread-only powers");
    }
}
