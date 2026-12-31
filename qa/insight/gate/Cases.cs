using System;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using PrismHUD;
using Sts2Headless;

public static class GateCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;}
        var p=RunSession.Me;
        p.Creature.CurrentHp=63;p.Creature.MaxHp=69;p.Creature.Block=0;p.Energy=0;
        var combat=CombatManager.Instance=new CombatManager{Encounter=new BattlewornDummyEventV2Encounter()};
        combat.Players.Add(p);
        var dummy=new BattleFriendV2{StateId="NOTHING_MOVE",Intents=Array.Empty<AbstractIntent>()};
        var foe=new Creature{CurrentHp=79,MaxHp=150,Monster=dummy,Clock=new(),Name="战斗好伙伴 V2.0"};
        combat.Enemies.Add(foe);
        var ui=new Bridge();
        PilotGuard.Failed=false;
        PilotGuard.Install(new HarmonyLib.Harmony(),(t,m)=>null,ui);
        var gate=typeof(PilotGuard).GetMethod("Allow",BindingFlags.NonPublic|BindingFlags.Static);
        bool Try(Decision d,int index=0,bool fresh=true){
            Time.Now++;
            var at=PilotGuard.Sample(p);
            if(fresh && !PilotGuard.Watch.Observe(at,at,d))throw new Exception("read rejected");
            object[] args={p,d,index};
            bool allowed=(bool)gate.Invoke(null,args);
            if((int)args[2]!=index)throw new Exception("changed action");
            return allowed;
        }
        Decision End()=>new([new(ActionKind.EndTurn,"结束回合")]);
        void Reset(){
            PilotGuard.Reset();ui.Driving=true;ui.Policy.Set(Preset.Auto);
            p.TurnNumber=1;foe.Clock.Amount=3;
        }
        Reset();
        for(int turn=1;turn<=3;turn++){
            p.TurnNumber=turn;foe.Clock.Amount=4-turn;
            foe.IntentContainer.Visible=turn!=2;
            var card=new Decision([new(ActionKind.EndTurn,"结束回合"),new(ActionKind.PlayCard,"零费",new CardModel(0))]);
            Check(Try(card,1)&&ui.Driving,"legal zero-cost card");
            Check(!Try(card,1,false),"same ticket cannot play twice");
            var end=End();
            Check(Try(end) && ui.Forecast.PracticeTurns==4-turn && ui.Forecast.Incoming==0,"timed end "+turn);
            PilotGuard.Sync();
            Check(ui.Driving&&!ui.FullActive&&!ui.Policy.CheckingIntent&&!PilotGuard.Confirmation.Waiting,"F8 continues");
            Check(!Try(end,0,false),"no double end turn");
        }
        Check(ui.Results.SequenceEqual(new[]{"自动放行","自动放行","自动放行"}),"one automatic note per round");
        Reset();ui.Policy.Change(Channel.Battle,Rule.Ask);
        var action=End();var consent=PilotGuard.Confirmation;
        Check(!Try(action)&&consent.Waiting&&ui.Driving,"ask overrides practice");
        Check(consent.Approve(consent.Pending,Time.Now),"approve once");
        Check(Try(action)&&!consent.Waiting&&ui.Results.Single()=="确认放行","one exact submission");
        Check(!Try(End())&&consent.Waiting,"next turn not preapproved");
        Reset();ui.Policy.Change(Channel.Battle,Rule.Manual);
        Check(!Try(End())&&!ui.Driving,"manual stays manual");
        Reset();
        foe.Monster=new Monster{StateId="NOTHING_MOVE",Intents=Array.Empty<AbstractIntent>()};
        Check(!Try(End())&&ui.Driving&&ui.Policy.CheckingIntent,"ordinary blank intent waits");
        Time.Now+=1249;PilotGuard.Sync();
        Check(ui.Driving&&ui.Policy.CheckingIntent,"grace period");
        Time.Now++;PilotGuard.Sync();
        Check(!ui.Driving&&ui.StoppedMode==2&&PilotGuard.Notice.Contains("意图未核实"),"unknown timeout stops F8");
        Check(!Try(End()),"no auto restart");
        Reset();
        var attack=new AttackIntent();foe.Monster=dummy;dummy.Intents=new[]{attack};
        foe.IntentContainer.Children.Add(new NIntent(foe,attack,p.Creature,"65"));
        Check(!Try(End())&&!ui.Driving&&ui.StoppedMode==2&&ui.Forecast.Level==Danger.Lethal,"lethal attack stops F8");
        Check(!consent.Waiting&&ui.Results.Single()=="已暂停","no dangerous confirmation");
        Reset();
        p.Creature.CurrentHp=p.Creature.MaxHp=95;p.Energy=3;
        foe.CurrentHp=foe.MaxHp=165;
        var source=new PotionModel(TargetType.AllEnemies);
        p.PotionSlots.AddRange([source,null]);
        foe.IsEnemy=foe.IsHittable=true;
        Decision Use(object target=null)=>new([new(ActionKind.UsePotion,"爆炸安瓿",source,target)]);
        var splash=Use();
        Check(PotionFocus.Valid(p,splash.Choices[0],out int slot)&&slot==0,"first slot recognized");
        Check(Try(splash)&&ui.Driving&&!ui.FullActive&&!consent.Waiting,"F8 opens with all-enemies potion");
        Check(source.Validations==1&&source.LastTarget==null,"validate area effect with null, not player");
        source.IsQueued=true;
        Check(Try(new([new(ActionKind.PlayCard,"零费",new CardModel(0))]))&&ui.Driving,
            "subsequent card remains available after potion");
        void Reject(string why,object target=null){
            Reset();
            Check(!Try(Use(target))&&!ui.Driving&&!consent.Waiting&&PilotGuard.Notice.Contains("药水"),why);
        }
        Reject("queued potion cannot be used twice");source.IsQueued=false;
        source.HasBeenRemovedFromState=true;Reject("already discarded");source.HasBeenRemovedFromState=false;
        RunManager.Instance.IsPotionUseLocked=true;Reject("use locked");RunManager.Instance.IsPotionUseLocked=false;
        source.PassesCustomUsabilityCheck=false;Reject("custom restriction");source.PassesCustomUsabilityCheck=true;
        source.Owner=new();Reject("foreign owner");source.Owner=p;
        p.CanUseOrRemovePotions=false;Reject("disabled belt");p.CanUseOrRemovePotions=true;
        source.Usage=PotionUsage.Automatic;Reject("passive trigger only");source.Usage=PotionUsage.CombatOnly;
        p.PotionSlots[0]=new PotionModel(TargetType.AllEnemies);Reject("same type replacement is not same object");
        p.PotionSlots[0]=source;p.PotionSlots[1]=source;Reject("ambiguous duplicate slots");p.PotionSlots[1]=null;
        Reject("wrong explicit enemy on area effect",foe);
        Reject("wrong explicit player on area effect",p.Creature);
        Reject("malformed target",new object());
        source.TargetType=TargetType.AnyEnemy;
        Reject("enemy potion must have a target");
        Reject("cannot target player",p.Creature);
        foe.IsHittable=false;Reject("untargetable",foe);foe.IsHittable=true;
        foe.CurrentHp=0;Reject("dead enemy",foe);foe.CurrentHp=79;
        Reset();
        Check(Try(Use(foe))&&source.LastTarget==foe&&ui.Driving,"pass intended enemy unchanged");
        source.TargetType=TargetType.AllEnemies;
        ui.Policy.Change(Channel.Potion,Rule.Ask);
        Check(!Try(Use())&&consent.Pending?.BottleSlot==0&&ui.Driving,"first-slot area potion waits for permission");
        p.PotionSlots[0]=null;p.PotionSlots[1]=source;PilotGuard.Sync();
        Check(!ui.Driving&&!consent.Waiting,"moving the potion invalidates confirmation");
        // Probe Controller.Apply's real gate. Try does not actually drink a
        // potion: a new model decision still points to the same test bottle.
        var foul=new FoulPotion {TargetType=TargetType.AllEnemies};
        p.PotionSlots[0]=foul;
        Decision Foul(DecisionKind kind=DecisionKind.Combat)=>
            new([new(ActionKind.UsePotion,"污浊药水",foul)],kind);
        Reset();p.Creature.CurrentHp=12;p.Creature.Block=0;
        var lethal=Foul();
        Check(!Try(lethal)&&!ui.Driving&&!consent.Waiting,"even exact lethal self-damage cannot be confirmed");
        Check(PilotGuard.Notice.Contains("致命"),"critical self-damage explains the stop");
        Check(!Try(lethal)&&!consent.Armed,"a fresh ticket cannot restart a halted pilot");
        Reset();p.Creature.CurrentHp=95;
        var safe=Foul();
        Check(!Try(safe)&&ui.Driving&&consent.Pending?.BottleSlot==0&&!consent.Armed,
            "F8 asks even when Foul Potion is survivable");
        Check(consent.Pending.Brief.Why.Contains("自己")&&consent.Pending.Brief.Why.Contains("12"),
            "confirmation identifies self-hit and its base amount");
        Check(!Try(safe)&&consent.Waiting&&!consent.Armed,"re-reading does not count as consent");
        Check(consent.Approve(consent.Pending,Time.Now),"allow one specific Foul Potion");
        Check(Try(safe)&&ui.Driving&&!consent.Waiting&&ui.Results.Single()=="确认放行",
            "the approved submission passes exactly once");
        Check(!Try(safe,0,false),"the same Foul Potion ticket cannot pass twice");
        var later=Foul();
        Check(!Try(later)&&consent.Waiting&&!consent.Armed,"the next bottle action needs new consent");
        Check(consent.Approve(consent.Pending,Time.Now),"approve before the external HP change");
        p.Creature.CurrentHp=12;
        Check(!Try(later)&&!ui.Driving&&!consent.Waiting,"a newly lethal move revokes stale consent");
        Reset();p.Creature.Block=1;
        var shielded=Foul();
        Check(!Try(shielded)&&consent.Waiting&&consent.Approve(consent.Pending,Time.Now),
            "12 HP plus 1 block can be confirmed, never auto-used");
        foul.DynamicVars.Damage.BaseValue=13;
        Check(!Try(shielded)&&!ui.Driving&&!consent.Waiting,"changed damage is re-evaluated against HP and block");
        foul.DynamicVars.Damage.BaseValue=12;p.Creature.Block=0;
        Reset();p.Creature.CurrentHp=95;
        ui.Policy.Change(Channel.Potion,Rule.Manual);
        Check(!Try(Foul())&&!ui.Driving&&!consent.Waiting,"Foul warning cannot upgrade a manual policy");

        Reset();combat.IsInProgress=false;ui.FullActive=true;
        RunSession.State.CurrentRoom=new EventRoom{CanonicalEvent=new FakeMerchant()};
        foul.TargetType=TargetType.TargetedNoCreature;
        var shop=Foul(DecisionKind.Event);
        Check(!Try(shop)&&ui.Driving&&consent.Waiting&&consent.Pending.Target==null,
            "F7 asks before a merchant throw, not a targeted attack");
        Check(consent.Pending.Brief.Why.Contains("假商人")&&consent.Pending.Brief.Why.Contains("战斗"),
            "fake merchant confirmation warns of combat instead of advertising gold");
        Check(consent.Approve(consent.Pending,Time.Now)&&Try(shop)&&!consent.Waiting,
            "merchant action can be approved explicitly");
        Reset();RunSession.State.CurrentRoom=new MerchantRoom();
        var merchant=Foul(DecisionKind.Shop);
        Check(!Try(merchant)&&ui.Driving&&consent.Pending?.BottleSlot==0,
            "ordinary merchant use must not spend the bottle automatically");
        Check(consent.Pending.Brief.Why.Contains("100")&&consent.Pending.Brief.Why.Contains("金"),
            "merchant confirmation includes the quoted base reward");
        Check(consent.Approve(consent.Pending,Time.Now),"accept current merchant estimate");
        foul.DynamicVars.Gold.BaseValue=50;
        Check(!Try(merchant)&&consent.Waiting&&!consent.Armed&&consent.Pending.Brief.Why.Contains("50"),
            "a changed merchant quote requires fresh consent");
        Check(consent.Approve(consent.Pending,Time.Now)&&Try(merchant)&&!consent.Waiting,
            "approved ordinary merchant use passes");
        Reset();
        var discard=new Choice(ActionKind.DiscardPotion,"丢弃污浊药水",foul);
        Check(Try(new Decision([discard],DecisionKind.Event))&&!consent.Waiting,
            "discard is not a damage or merchant-use action");
        // At full capacity Screens.Rewards places pending bottles in Shown,
        // not Choices. Two independent copies are not a reason to throw out
        // the exact same potion. An actually different reward remains legal.
        Reset();RunSession.State.CurrentRoom=new EventRoom();
        Decision Rewards(params PotionReward[] offers){
            var decision=new Decision([discard,new(ActionKind.Leave,"继续前进")],DecisionKind.Rewards);
            foreach(var reward in offers)decision.Shown.Add((reward,Zone.Offer,0));
            return decision;
        }
        var copy1=new PotionReward(new FoulPotion());
        var copy2=new PotionReward(new FoulPotion());
        var other=new PotionReward(new PotionModel(TargetType.Self));
        Check(!Try(Rewards(copy1,copy2))&&!ui.Driving&&!consent.Waiting,
            "floor 21: cannot auto discard Foul Potion to take another");
        Reset();
        var duplicate=Rewards(copy1);
        duplicate.Choices[0]=new Choice(ActionKind.DiscardPotion,"丢弃爆炸安瓿",source);
        Check(!Try(duplicate)&&!ui.Driving,"do not sacrifice a different bottle to avoid the duplicate discard guard");
        Reset();
        Check(Try(Rewards(other))&&ui.Driving&&!consent.Waiting,
            "floor 25: discarding for a different reward remains possible");
        Check(Try(Rewards(copy1,other))&&ui.Driving,"a mixed reward is not a same-only exchange");
        other.SuccessfullySelected=true;
        Check(!Try(Rewards(copy2,other))&&!ui.Driving,"a collected alternative cannot justify duplicate discard");
        return count;
    }
}
