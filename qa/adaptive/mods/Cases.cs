using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Sts2Headless;

namespace PrismHUD;
public static class AdaptiveCases
{
    // Empty subclasses from a separate assembly can share a display name
    // or an ID with a built-in. They are still not trusted SDK models.
    static T Foreign<T>() where T:class{
        var module=AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("SampleContent"),AssemblyBuilderAccess.Run)
            .DefineDynamicModule("sample");
        var model=module.DefineType("Example."+typeof(T).Name,TypeAttributes.Public,typeof(T)).CreateType();
        return (T)Activator.CreateInstance(model);
    }
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var hud=new Bridge();
        var run=RunSession.State=RunManager.Instance=new();
        var p=new Player{RunState=run};
        run.Players.Add(p);
        var room=new CombatRoom{RunState=run,Players=[p],Allies=[p.Creature],Enemies=[new()]};
        run.CurrentRoom=p.Creature.CombatState=room;
        var hand=p.PlayerCombatState;
        var a=new CardModel{Owner=p};
        hand.Hand.Cards.Add(a);
        AdaptiveFacts Read()=>hud.ReadAdaptive(p);
        bool Denied(AdaptiveFacts f)=>!f.CanDeepen && !f.CanRetry;
        bool Unknown()=>Read() is {UnknownCount:>0,CanDeepen:false,CanRetry:false};
        bool Conflict()=>Read() is {ConflictCount:>0,UnknownCount:0,CanDeepen:false,CanRetry:false};
        Check(Read() is {CanDeepen:true,CanRetry:true,Rows.Length:0},"ordinary single-player board");
        Check(Denied(hud.ReadAdaptive(null)) && Denied(hud.ReadAdaptive(new())),"no stale player");
        run.Type=NetGameType.Multi;Check(Unknown(),"multiplayer");run.Type=NetGameType.Singleplayer;
        PilotGuard.Moving=true;Check(Unknown(),"scene transition");PilotGuard.Moving=false;
        run.Modifiers.Add(new());Check(Unknown(),"custom modifiers");run.Modifiers.Clear();
        run.GameMode=GameMode.Custom;Check(Unknown(),"different game mode");run.GameMode=GameMode.Standard;
        run.GameMode=GameMode.Dread;
        Check(Unknown() && Read().Rows.Any(r=>r.Title.Contains("恐惧模式")),"Dread preview is not automatic retry permission");
        run.GameMode=GameMode.Standard;
        hand.Phase=PlayerTurnPhase.Other;Check(Denied(Read()),"non-play phase");hand.Phase=PlayerTurnPhase.Play;
        room.CurrentSide=CombatSide.Enemy;Check(Denied(Read()),"enemy side");room.CurrentSide=CombatSide.Player;
        run.CurrentRoom=new();Check(Denied(Read()) && Read().Summary.Contains("牌组"),"deck view is not a turn");run.CurrentRoom=room;
        var foreign=Foreign<RelicModel>();foreign.Id=new("SOZU");
        p.Relics.Add(foreign);
        Check(Unknown() && Read().Rows.All(x=>x.Kind!=AdaptiveKind.Verified),"unknown assembly, known ID");
        foreign.IsMelted=true;Check(Read().CanRetry,"ignore melted");
        p.Relics.AddRange([new Sozu(),new(){Id=new("SACRED_BARK")}]);
        Check(Read() is {ConflictCount:1,CanRetry:false,CanDeepen:true},"economic conflict not an attack veto");
        p.Relics=[new(){Id=new("COFFEE_DRIPPER")},new(){Id=new("FUSION_HAMMER")}];
        Check(Read().Rows.Single().Title.Contains("营火"),"both camp options");
        p.Relics=[new(){Id=new("MARK_OF_THE_BLOOM")}];
        p.PotionSlots.Add(new BloodPotion{Owner=p});Check(Conflict(),"healing not a rescue");
        p.PotionSlots.Clear();Check(Read().CanRetry,"no longer carrying the bottle");
        p.Relics=[new(){Id=new("RUNIC_DOME")}];Check(Conflict(),"hidden intent");
        p.Relics=[new(){Id=new("BLUE_CANDLE")}];a.Type=CardType.Curse;
        Check(Conflict(),"curse cost");a.Type=CardType.Attack;
        var cap=new VelvetChoker{DisplayAmount=6};
        p.Relics=[cap];Check(Conflict(),"cap exhausted");
        cap.DisplayAmount=4;Check(Read().Rows.Single().Detail.Contains("2 张")&&Read().CanDeepen,"current cap");
        p.Relics.Clear();
        var foreignCard=Foreign<CardModel>();foreignCard.Owner=p;
        hand.Hand.Cards.Add(foreignCard);Check(Unknown(),"same title foreign card");
        hand.Hand.Cards.RemoveAt(1);
        a.Owner=new();Check(Unknown(),"replacement owner");a.Owner=p;
        a.Affliction=new();Check(Unknown(),"affliction");a.Affliction=null;
        a.ExtraReplayThisTurn=1;Check(Unknown(),"extra play");a.ExtraReplayThisTurn=0;
        a.DynamicVars["Damage"]=new DamageVar();
        a.DynamicVars["Block"]=new BlockVar();
        a.Enchantment=new Sharp{Amount=3};
        Check(Read().Rows.Single().Detail.Contains("+3")&&Read().CanRetry,"verified enchantment");
        a.Enchantment=Foreign<Sharp>();a.Enchantment.Amount=9;
        Check(Unknown()&&Read().Rows.Single().Detail.Contains("SampleContent"),"derived modifier is not certified");
        var derived=ModFacts.Describe(a,[],true);
        Check(derived.Unknown&&derived.Damage==0,"derived modifier cannot provide the damage delta");
        a.Enchantment=new Sharp{Amount=3};
        var same=new Sharp{Amount=3};
        Check(!ModFacts.Describe(a,[a.Enchantment],true).Complete,"do not count the same primary twice");
        Check(!ModFacts.Describe(a,[same,same],true).Complete,"repeated extra instance is not a unique layer");
        Check(ModFacts.Describe(a,[same],true).Damage==6,"same type and amount on different instances stack");
        var multi=ModFacts.Describe(a,[new Nimble{Amount=2},new Vigorous{Amount=1}],true);
        AdaptiveFacts Enchant(EnchantFacts fx){
            var scan=new AdaptiveScan();
            scan.Enchants("测试卡",fx.Complete,fx.Unknown,fx.Count,fx.Damage,fx.Block);
            return scan.Finish(true,true,1,0,0,3,0,0);
        }
        var row=Enchant(multi).Rows.Single();
        Check(row.Kind==AdaptiveKind.Verified && row.Title.Contains("×3") &&
              row.Detail.Contains("+4") && row.Detail.Contains("+2"),"stacked additive effects");
        var mixed=ModFacts.Describe(a,[new Momentum()],true);
        Check(Denied(Enchant(mixed)) && !Enchant(mixed).Rows.Single().Detail.Contains("+3"),"unknown partial stack");
        Check(Denied(Enchant(EnchantFacts.Unavailable)),"missing optional adapter");
        a.Enchantment=new Momentum();Check(Unknown(),"unquantified enchantment");
        a.Enchantment=null;
        room.Enemies[0].Monster=new object();Check(Unknown(),"custom enemy");
        room.Enemies[0].Monster=new CombatManager();
        p.Creature.Powers.Add(new object());Check(Unknown(),"custom power");p.Creature.Powers.Clear();
        hand.Orbs.Add(new object());Check(Unknown(),"custom orb");hand.Orbs.Clear();
        var bottle=Foreign<PotionModel>();bottle.Owner=p;
        p.PotionSlots.Add(bottle);Check(Unknown(),"unknown bottle");p.PotionSlots.Clear();
        Check(hud.Issues==0 && p.Relics.Count==0 && hand.Hand.Cards.Single()==a &&
            a.Owner==p && p.Creature.IsAlive && Read().CanRetry,"read-only, no stale warnings");
        return n;
    }
}
