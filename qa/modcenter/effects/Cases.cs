using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class EffectCases
{
    static T Foreign<T>(){
        var mod=AssemblyBuilder.DefineDynamicAssembly(new("ForeignFx"),AssemblyBuilderAccess.Run).DefineDynamicModule("fake");
        var type=mod.DefineType("Fake."+typeof(T).Name,TypeAttributes.Public,typeof(T)).CreateType();
        return (T)Activator.CreateInstance(type);
    }
    public static int Run(){
        int checks=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
        var ui=new Bridge();
        var run=RunSession.State=RunManager.Instance=new RunManager();
        var p=new Player{RunState=run};
        run.Players.Add(p);
        var room=new CombatRoom{RunState=run,Players=[p]};
        run.CurrentRoom=p.Creature.CombatState=room;
        var a=new CardModel{Owner=p};
        var hit=new DamageVar{BaseValue=6};var block=new BlockVar{BaseValue=5};
        a.DynamicVars.Add("Damage",hit);a.DynamicVars.Add("Block",block);
        p.PlayerCombatState.Hand.Cards.Add(a);
        p.Deck.Cards.Add(new CardModel{Owner=p,Id=new("NOT_IN_HAND")});
        EffectLens Read()=>ui.ReadEffects(p);
        EffectRow Hand()=>Read().Rows.First(r=>r.Group=="手牌");
        Check(Read().Rows.Length==1 && !Hand().Name.Contains("NOT_IN_HAND"),"only present hand");
        Check(Hand().Detail=="原费 1 · 伤害 6 · 格挡 5" && !Hand().Unknown,"raw fields");
        a.Enchantment=new Sharp{Card=a,Id=new("SHARP"),Amount=2};
        var nimble=new Nimble{Card=a,Id=new("NIMBLE"),Amount=3};
        var vigorous=new Vigorous{Card=a,Id=new("VIGOROUS"),Amount=1};
        EffectRow Card(params EnchantmentModel[] extra)=>Bridge.ReadEffectCard(a,"手牌",false,extra);
        Check(Hand().Detail.Contains("6 + 2 = 8"),"primary once on SDK path");
        var row=Card(a.Enchantment,nimble,nimble,vigorous);
        Check(row.Source.Contains("×3") && row.Detail=="原费 1 · 伤害 6 + 3 = 9 · 格挡 5 + 3 = 8","deduplicate references");
        Check(row.Note.Contains("SHARP +2") && row.Note.Contains("NIMBLE +3") &&
            row.Note.Contains("VIGOROUS +1"),"name each contribution");
        Check(Card(new Sharp{Card=a,Id=new("SHARP"),Amount=2}).Detail.Contains("6 + 4 = 10"),"same name distinct instances");
        Check(Card(nimble,vigorous,new Sharp{Card=a}).Unknown,"untrusted fourth instance");
        Check(Card(new Sharp{Card=new(),Id=new("SHARP")}).Unknown,"wrong source card");
        Check(Card(null).Unknown,"getter unavailable");
        var foreign=Foreign<Sharp>();foreign.Card=a;foreign.Amount=9;
        var uncertain=Card(foreign);
        Check(uncertain.Unknown && uncertain.Note.Contains("ForeignFx") && !uncertain.Detail.Contains('='),"derived modifier");
        Check(Card(new Momentum{Card=a}).Unknown && !Card(new Momentum{Card=a}).Detail.Contains('='),"dynamic enchantment");
        vigorous.Status=EnchantmentStatus.Disabled;
        Check(Card(vigorous).Unknown && !Card(vigorous).Detail.Contains('='),"disabled effect not counted as zero");
        hit.Props=false;Check(Card().Unknown && !Card().Detail.Contains('='),"unpowered attack");hit.Props=true;
        a.DynamicVars["HitCount"]=new HitCountVar{BaseValue=2};
        Check(Card().Detail.Contains("6 + 2 = 8") && Card().Detail.Contains("2 段"),"per-hit basis only");
        a.DynamicVars.Remove("HitCount");
        a.Cost.SetBase(0);a.Star(3);a.Cost.HasLocalModifiers=true;
        Check(Hand().Unknown && Hand().Detail.StartsWith("原费 0 · 星辰 3") && Hand().Note.Contains("实付"),"modified cost not spend quote");
        a.Cost.CostsX=a.HasStarCostX=true;Check(Hand().Detail.StartsWith("X 费 · 星辰 X"),"X labels, not zero");
        a.Cost.HasLocalModifiers=a.Cost.CostsX=a.HasStarCostX=false;
        a.Affliction=new();Check(Hand().Unknown,"affliction");a.Affliction=null;
        a.ExtraReplayThisTurn=1;Check(Hand().Unknown,"additional play");a.ExtraReplayThisTurn=0;
        Check(hit.BaseValue==6 && block.BaseValue==5 && a.Enchantment.Amount==2,"inspection does not mutate");
        a.Uninitialized();
        Check(Hand().Unknown && !a.Initialized && !Hand().Detail.Contains("伤害 0"),"no lazy initialization");
        var fake=Foreign<CardModel>();fake.Owner=p;
        p.PlayerCombatState.Hand.Cards.Add(fake);
        Check(Read().Rows.Last() is {Unknown:true} last && last.Source.Contains("ForeignFx"),"unknown assembly");
        p.PlayerCombatState.Hand.Cards.Remove(fake);
        run.CurrentRoom=new();
        Check(Read().Rows.Single() is {Group:"牌组"} deck && deck.Name.Contains("NOT_IN_HAND"),"outside battle");
        run.CurrentRoom=room;
        var potion=new PotionModel{Owner=p,Id=new("EXPLOSIVE_AMPOULE")};
        potion.Vars["Damage"]=new DamageVar{BaseValue=11};
        p.PotionSlots=[null,potion,new(){Owner=p,IsQueued=true},new(){Owner=p,HasBeenRemovedFromState=true}];
        EffectRow Bottle()=>Read().Rows.Single(x=>x.Group=="药水");
        Check(Bottle().Name.StartsWith("2 · ") && Bottle().Detail.Contains("群伤 11"),"owned potion with open slot");
        p.Relics=[new Sozu{Owner=p},new(){Owner=p,Id=new("SACRED_BARK")},new(){Owner=p,IsMelted=true}];
        Check(Bottle().Unknown && Bottle().Detail.Contains("11") && !Bottle().Detail.Contains("22"),"no double application");
        Check(Read().Rows.Count(r=>r.Group=="遗物" && r.Conflict)==2 && Read().Rows.Length==4,"pair conflict, ignore melted");
        potion.Id=new("ENTROPIC_BREW");Check(Bottle().Conflict,"Sozu");
        potion.Id=new("BLOOD_POTION");potion.Vars["HealPercent"]=new(){BaseValue=20};
        p.Relics=[new(){Owner=p,Id=new("MARK_OF_THE_BLOOM")}];
        Check(Bottle().Conflict && Bottle().Note.Contains("禁疗"),"healing restriction");
        var fakeItem=Foreign<RelicModel>();fakeItem.Id=new("MARK_OF_THE_BLOOM");fakeItem.Owner=p;p.Relics=[fakeItem];
        Check(!Bottle().Conflict && Read().Rows.Last().Unknown,"same ID not enough");
        p.Relics=[new(){Owner=p,Id=new("BLUE_CANDLE")}];a.Type=CardType.Curse;
        Check(Hand().Conflict && Hand().Note.Contains("自伤"),"curse warning");
        var empty=EffectLens.Unavailable;
        potion.Owner=new();Check(Read()==empty,"potion ownership");potion.Owner=p;
        a.Owner=new();Check(Read()==empty,"wrong actor");a.Owner=p;
        room.Players.Add(new());Check(Read()==empty,"two players");room.Players.RemoveAt(1);
        run.Type=NetGameType.Client;Check(Read()==empty,"multiplayer");run.Type=NetGameType.Singleplayer;
        PilotGuard.Moving=true;Check(Read()==empty,"transition");PilotGuard.Moving=false;
        CombatManager.Instance.IsOverOrEnding=true;Check(Read()==empty,"closed combat");
        return checks;
    }
}
