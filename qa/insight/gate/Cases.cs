using System;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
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
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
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
        foreach(bool full in new[]{false,true}){
            Reset();ui.FullActive=full;
            var hit=new Threat(63,69,100,0,0,1,0,0,true){InDread=true,Turn=1,EndLoss=63};
            ui.DreadHit=hit;
            Check(!Try(End())&&!ui.Driving&&ui.Forecast.Level==Danger.Lethal &&
                ui.StoppedMode==(full?1:2),"Dread HP loss alone stops end even at 100 block");
            Reset();ui.DreadHit=hit with{EndLoss=0,EndDamage=65};
            Check(Try(End()) && ui.Driving && ui.Forecast.Loss==0,"covered end damage may proceed");
            Reset();ui.DreadHit=hit with{EndLoss=0,UnclearDread=true};
            Check(!Try(End())&&!ui.Driving && PilotGuard.LastPause.Contains("恐惧"),"unverified cost");
            Reset();ui.DreadHit=null;ui.SlothSpent=true;
            var play=new Decision([new(ActionKind.PlayCard,"打击",new CardModel(0))]);
            Check(!Try(play)&&!ui.Driving && PilotGuard.LastPause.Contains("懒惰"),"late Sloth limit");
            Reset();ui.SlothSpent=false;ui.Explosion="恐惧 · 击杀可能触发 8 点致命爆炸，请先确认";
            var prompt=PilotGuard.Confirmation;
            Check(!Try(play)&&ui.Driving && prompt.Pending?.Brief.Why==ui.Explosion,"potential lethal blast asks");
            Check(prompt.Approve(prompt.Pending,Time.Now),"approve only one blast risk");
            ui.Explosion="恐惧 · 击杀可能触发 9 点致命爆炸，请先确认";
            Check(!Try(play)&&!prompt.Armed && prompt.Pending?.Brief.Why==ui.Explosion,"updated blast cannot reuse confirmation");
            Check(prompt.Approve(prompt.Pending,Time.Now),"approve exact target configuration");
            ui.ExplosionKey="new creature, same total";
            Check(!Try(play)&&!prompt.Armed,"same sum with other targets requires new approval");
            Check(prompt.Approve(prompt.Pending,Time.Now)&&Try(play)&&!prompt.Waiting,"current confirmation applies once");
            ui.ExplosionKey=null;
            Check(!Try(play with{})&&!ui.Driving&&!prompt.Waiting,"expired blast binding is never confirmable");
            ui.ExplosionKey="";
            ui.Explosion=null;
        }
        ui.FullActive=false;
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
        foreach(bool full in new[]{false,true}){
            Reset();ui.FullActive=full;
            ui.Explosion="爆炸 ×3 · 共 9 点 · 可能致命，先核对";
            ui.ExplosionKey="1:2:3";
            var area=Use();
            Check(!Try(area) && ui.Driving && consent.Pending?.Brief.Why==ui.Explosion,
                "F7/F8: group blast from a potion is reviewed");
            Check(consent.Approve(consent.Pending,Time.Now),"approve one splash");
            ui.ExplosionKey="2:3:4";
            Check(!Try(area)&&!consent.Armed&&consent.Pending?.BottleSlot==0,"replacement enemies require new consent");
            Check(consent.Approve(consent.Pending,Time.Now)&&Try(area)&&!consent.Waiting,"approved exact splash");
            ui.Explosion=null;ui.ExplosionKey="";
        }
        Reset();ui.FullActive=false;
        ui.Policy.Change(Channel.Potion,Rule.Ask);
        Check(!Try(Use())&&consent.Pending?.BottleSlot==0&&ui.Driving,"first-slot area potion waits for permission");
        p.PotionSlots[0]=null;p.PotionSlots[1]=source;PilotGuard.Sync();
        Check(!ui.Driving&&!consent.Waiting,"moving the potion invalidates confirmation");
        p.PotionSlots[0]=source;p.PotionSlots[1]=null;
        foreach(bool full in new[]{false,true}){
            Reset();ui.FullActive=full;
            ui.Explosion="爆炸 ×3 · 共 9 点 · 可能致命，先核对";
            ui.ExplosionKey="1:2:3";
            var area=Use();
            Check(!Try(area)&&consent.Pending?.Brief.Why==ui.Explosion && ui.Driving,
                "dangerous potion application prompts before dispatch");
            Check(consent.Approve(consent.Pending,Time.Now),"explicit area consent");
            ui.ExplosionKey="1:3:4";
            Check(!Try(area)&&!consent.Armed,"changed group does not inherit potion approval");
            Check(consent.Approve(consent.Pending,Time.Now)&&Try(area)&&!consent.Waiting,"current area decision approved once");
            ui.Explosion=null;ui.ExplosionKey="";
        }
        Reset();ui.FullActive=false;
        p.PotionSlots[0]=null;p.PotionSlots[1]=source;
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

        // Reserve is an alternative to approving the current submission. It
        // must be tested through the same Allow gate as the subsequent reads.
        var card1=new Choice(ActionKind.PlayCard,"打击",new CardModel(1),foe);
        var card2=new Choice(ActionKind.PlayCard,"防御",new CardModel(1));
        var drink=new Choice(ActionKind.UsePotion,"爆炸安瓿",source);
        var drop=new Choice(ActionKind.DiscardPotion,"丢弃爆炸安瓿",source);
        var pass=new Choice(ActionKind.EndTurn,"结束回合");
        Decision Options()=>new([drink,card1,drop,card2,new(ActionKind.UsePotion,"污浊药水",foul),pass]);
        void Begin(bool full=false){
            Reset();
            combat.History=new();
            ui.FullActive=full;ui.Solo=ui.InCombat=true;
            ui.Rescue=ui.UnsafeSave=ui.SaveProblem=ui.Thinking=ui.AwaitingScreen=false;
            ui.Policy.Change(Channel.Potion,Rule.Ask);ui.Policy.Change(Channel.Discard,Rule.Ask);
            combat.IsInProgress=true;
            RunSession.State.CurrentRoom=new object();RunSession.Me=p;
            p.Phase=PlayerTurnPhase.Play;p.Creature.CurrentHp=95;p.Creature.Block=0;p.Energy=3;
            p.PotionSlots[0]=source;p.PotionSlots[1]=foul;
            source.IsQueued=false;foul.TargetType=TargetType.AllEnemies;
            foe.Monster=dummy;dummy.Intents=[];foe.IntentContainer.Children.Clear();
        }
        Begin();ui.Policy.Change(Channel.Potion,Rule.Auto);
        PotionEconomy.Next=new("留药复核",true);
        Check(!Try(Options()) && consent.Pending?.Brief?.Why=="留药复核" && ui.Driving,
            "a verified waste case asks before automatic use");
        Begin();ui.Policy.Change(Channel.Potion,Rule.Manual);
        Check(!Try(Options())&&!ui.Driving&&!consent.Waiting,"advice never upgrades manual control");
        Begin();ui.Policy.Change(Channel.Potion,Rule.Auto);ui.Policy.Guard=false;
        Check(Try(Options()),"guard option respected");
        Begin();ui.Policy.Change(Channel.Potion,Rule.Auto);
        PotionEconomy.Next=new("群伤基础",false);
        Check(Try(Options()),"information alone does not block automatic use");
        PotionEconomy.Next=null;
        Begin();ui.Policy.Change(Channel.Potion,Rule.Auto);ui.Stalled=true;
        Check(!Try(Options())&&ui.Driving&&!consent.Waiting,"duplicate does not reach submission");
        ActionStamp Prompt(Decision menu,int index=0){
            Check(!Try(menu,index)&&consent.Waiting&&consent.Pending.CanReserve&&ui.Driving,
                "current battle action with card alternatives can reserve");
            return consent.Pending;
        }
        void Keep(Decision menu,int index=0){
            var claim=Prompt(menu,index);var before=menu.Choices.ToArray();int clears=ui.TacticClears;
            Check(PilotGuard.KeepPotions(claim)&&PilotGuard.KeepingPotions&&ui.Driving&&
                !consent.Waiting&&PilotGuard.Watch.Waiting,"reserve without approving, submitting or stopping the pilot");
            Check(ui.TacticClears>clears&&menu.Choices.SequenceEqual(before)&&!PilotGuard.KeepPotions(claim)&&
                !consent.Approve(claim,Time.Now),"old decision and score targets untouched, no ticket replay");
        }
        var strike=new Played(p,card1.A,foe);
        void Admit(bool full=false,bool confirmed=false,Action before=null){
            Begin(full);Keep(Options());
            if(confirmed)ui.Policy.Change(Channel.Battle,Rule.Ask);
            before?.Invoke();
            var menu=Options();
            Check(PilotGuard.FilterReserved(p,menu),"fresh menu for admission");
            if(confirmed)Check(!Try(menu)&&consent.Approve(consent.Pending,Time.Now),"explicit card approval");
            Check(Try(menu) && ui.Driving && !consent.Waiting,"card admitted, not yet played");
            ui.Policy.Change(Channel.Battle,Rule.Auto);
        }
        void AskEnd(string why){
            var follow=End();
            Check(PilotGuard.FilterReserved(p,follow)&&!Try(follow)&&consent.Waiting&&ui.Driving&&
                consent.Pending.Brief.Why.Contains("留药"),why);
        }
        foreach(bool full in new[]{false,true}){
            Admit(full);AskEnd("admission without actual play cannot auto-end");
            Admit(full,true);AskEnd("approval without actual play cannot auto-end");
            Admit(full,before:()=>combat.History.Items.Add(new CardPlayStartedEntry(strike)));
            AskEnd("play before admission is not evidence");
            Admit(full);combat.History.Items.Add(new CardPlayStartedEntry(strike));
            Check(Try(End())&&!consent.Waiting,"matching attack in this turn releases a safe automatic end");
            Begin(full);
            var previous=Options();Keep(previous,full?2:0);
            Check(!PilotGuard.FilterReserved(p,previous)&&previous.Choices.Count==6,
                "never mask the old pending list in place");
            Check(!PilotGuard.FilterReserved(p,new Decision(previous.Choices))&&previous.Choices.Count==6,
                "a different decision still cannot reuse the old model target list");
            Check(!Try(previous,1,false),"even a card from the stale decision must not pass");
            Check(!Try(previous,1)&&!Try(Options(),1)&&!Try(Options(),0)&&!Try(Options(),2)&&
                !consent.Waiting&&ui.Driving,"Apply rejects old or unfiltered reads even if re-observed");
            var current=Options();
            Check(PilotGuard.FilterReserved(p,current)&&current.Choices.SequenceEqual(new[]{card1,card2,pass}),
                "fresh request masks every use and discard, preserving all other choices");
            Check(!Try(current,0,false),"filtering alone does not issue a new observation");
            Check(Try(current,1)&&ui.Driving&&!consent.Waiting&&ui.FullActive==full,
                "only a freshly observed card passes and F7/F8 mode remains unchanged");
            Check(!Try(current,1,false),"one submission per observation");
            combat.History.Items.Add(new CardPlayStartedEntry(new(p,card2.A,null)));
            var selection=new Decision([new(ActionKind.SelectCard,"选择",card2.A)],DecisionKind.CardSelect);
            Check(PilotGuard.FilterReserved(p,selection)&&selection.Choices.Count==1&&PilotGuard.KeepingPotions,
                "temporary selection does not inherit the combat mask or cancel its lifetime");
            var next=Options();
            Check(PilotGuard.FilterReserved(p,next)&&next.Choices.SequenceEqual(new[]{card1,card2,pass}),
                "reservation survives a card within the same turn");
            Check(Try(next,2)&&!consent.Waiting,"ordinary safe end may follow a played card");
            p.TurnNumber++;
            var again=Options();
            Check(PilotGuard.FilterReserved(p,again)&&again.Choices.Count==6&&!PilotGuard.KeepingPotions,
                "new turn restores potions");
            Check(!Try(again)&&consent.Waiting&&consent.Pending.CanReserve,"new turn keeps original potion policy");
        }
        foreach(var wrong in new[]{strike with{Player=new()},strike with{Card=new CardModel(1)},
            strike with{Target=new Creature()},strike with{IsAutoPlay=true},strike with{IsFirstInSeries=false}}){
            Admit();combat.History.Items.Add(new CardPlayStartedEntry(wrong));
            AskEnd("wrong actor, same-name copy, target or triggered play cannot unlock end");
        }
        Admit();combat.History.Items.Add(new CardPlayStartedEntry(strike){Current=false});
        AskEnd("other turn");
        Begin();Keep(Options());var rejected=Options();ui.Stalled=true;
        Check(PilotGuard.FilterReserved(p,rejected)&&!Try(rejected)&&ui.Driving,"card refused before admission");
        ui.Stalled=false;combat.History.Items.Add(new CardPlayStartedEntry(strike));
        AskEnd("refused proposal cannot claim a later play");
        Admit();AskEnd("no receipt before end");
        var explicitEnd=consent.Pending;
        combat.History.Items.Add(new CardPlayStartedEntry(strike));
        Check(!Try(End()) && ReferenceEquals(consent.Pending,explicitEnd) && ui.Driving,"late play cannot auto-confirm");
        Check(consent.Approve(explicitEnd,Time.Now)&&Try(End())&&!consent.Waiting,"explicit approval still works");
        Admit();combat.History.Missing=true;AskEnd("missing history");
        Admit(before:()=>combat.History.Missing=true);combat.History.Missing=false;
        combat.History.Items.Add(new CardPlayStartedEntry(strike));AskEnd("no initial history");
        Admit();combat.History=new();combat.History.Items.Add(new CardPlayStartedEntry(strike));AskEnd("replaced history");
        Admit(before:()=>combat.History.Items.Add(new()));
        combat.History.Items[0]=new();combat.History.Items.Add(new CardPlayStartedEntry(strike));
        AskEnd("clear and refill invalidates original anchor");
        Admit(before:()=>combat.History.Items.Add(new()));
        combat.History.Items.Clear();AskEnd("truncated history");
        Admit(before:()=>{for(int i=0;i<10000;i++)combat.History.Items.Add(new());});
        combat.History.Items.Add(new());combat.History.Items.Add(new CardPlayStartedEntry(strike));
        var another=Options();
        Check(PilotGuard.FilterReserved(p,another)&&Try(another,1),"second card after actual play");
        Check(Try(End())&&!consent.Waiting&&combat.History.Reads<10,"preserve matched evidence without rescanning old entries");
        Admit();combat.History.Items.Add(new CardPlayStartedEntry(strike));
        var more=Options();Check(PilotGuard.FilterReserved(p,more)&&Try(more,1),"consume proof");
        combat.History.Items[0]=new();AskEnd("prior proof removed from log");
        Begin();Keep(Options());
        var filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&!Try(filtered,2)&&consent.Waiting&&
            !consent.Pending.CanReserve&&ui.Driving,"direct safe end is not implicit in keeping potions");
        Check(consent.Pending.Brief.Why.Contains("留药")&&!consent.Armed,"end-turn prompt explains why it appeared");
        Check(consent.Approve(consent.Pending,Time.Now)&&Try(filtered,2)&&!consent.Waiting,"allow the separate end-turn consent");
        Begin();Keep(Options());
        var onlyEnd=new Decision([drink,pass]);
        Check(PilotGuard.FilterReserved(p,onlyEnd)&&onlyEnd.Choices.Count==1&&!Try(onlyEnd)&&
            consent.Waiting&&ui.Driving,"the single-option fast path also asks before an immediate pass");
        Begin();Keep(Options());
        var empty=new Decision([drink,drop]);
        Check(!PilotGuard.FilterReserved(p,empty)&&!ui.Driving&&!consent.Waiting,"no remaining actions stops safely");
        Begin();Keep(Options());ui.Policy.Change(Channel.Battle,Rule.Ask);
        filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&!Try(filtered)&&consent.Waiting&&consent.Pending.Item==card1.A,
            "a new card still follows the card consent policy");
        Check(consent.Approve(consent.Pending,Time.Now)&&Try(filtered)&&PilotGuard.KeepingPotions,
            "the new card can be approved without clearing the reservation");
        combat.History.Items.Add(new CardPlayStartedEntry(strike));
        ui.Policy.Change(Channel.Battle,Rule.Auto);
        var followUp=End();
        Check(PilotGuard.FilterReserved(p,followUp)&&Try(followUp)&&!consent.Waiting,
            "a confirmed and played card also permits a subsequent safe automatic end");
        Begin();Keep(Options());filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&Try(filtered),"safe release before policy change");
        ui.Policy.Guard=false;
        Check(!Try(End())&&!ui.Driving&&!PilotGuard.KeepingPotions,"changed protection cannot implicitly end a held turn");
        Begin();Keep(Options());ui.Policy.Change(Channel.Battle,Rule.Manual);
        filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&!Try(filtered)&&!ui.Driving&&!consent.Waiting,
            "manual card policy is never elevated");
        Begin();Keep(Options());dummy.Intents=[attack];
        foe.IntentContainer.Children.Add(new NIntent(foe,attack,p.Creature,"95"));
        filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&!Try(filtered,2)&&!ui.Driving&&
            !consent.Waiting&&ui.Forecast.Level==Danger.Lethal,"a lethal end cannot be confirmed");
        Begin();Keep(Options());foe.Monster=new Monster{StateId="NOTHING_MOVE",Intents=[]};
        filtered=Options();
        Check(PilotGuard.FilterReserved(p,filtered)&&!Try(filtered,2)&&!consent.Waiting,
            "unknown intent must not silently end or offer a bypass");
        Time.Now+=1251;PilotGuard.Sync();
        Check(!ui.Driving&&!PilotGuard.KeepingPotions,"unknown intent timeout stops and clears reservation");

        Begin();var pending=Prompt(Options());
        Check(!PilotGuard.KeepPotions(pending with {})&&ReferenceEquals(consent.Pending,pending),
            "an equal but not displayed ticket cannot be consumed");
        Check(consent.Approve(pending,Time.Now)&&!PilotGuard.KeepPotions(pending)&&consent.Armed,
            "cannot repurpose a previously approved action");
        Begin();var stale=Prompt(Options());var replacement=Prompt(Options(),2);
        Check(!PilotGuard.KeepPotions(stale)&&ReferenceEquals(consent.Pending,replacement),
            "old mouse release cannot reserve the replacement ticket");
        void StaleClick(string why,Action change){
            Begin();var seen=Prompt(Options());change();
            Check(!PilotGuard.KeepPotions(seen)&&!PilotGuard.KeepingPotions&&!consent.Armed,
                "stale reserve click: "+why);
        }
        StaleClick("screen",()=>ActiveScreenContext.Instance=new());
        StaleClick("room",()=>RunSession.State.CurrentRoom=new());
        StaleClick("turn",()=>p.TurnNumber++);
        StaleClick("health",()=>p.Creature.CurrentHp--);
        StaleClick("energy",()=>p.Energy--);
        StaleClick("block",()=>p.Creature.Block++);
        StaleClick("new inference",()=>ui.Thinking=true);
        StaleClick("changed phase",()=>p.Phase=PlayerTurnPhase.Other);
        StaleClick("foreign player",()=>RunSession.Me=new());
        StaleClick("same ID, replacement bottle",()=>p.PotionSlots[0]=new PotionModel(TargetType.AllEnemies));
        StaleClick("already queued bottle",()=>source.IsQueued=true);
        StaleClick("stopped pilot",()=>ui.Driving=false);
        StaleClick("save warning",()=>ui.UnsafeSave=true);
        StaleClick("lost observation",()=>PilotGuard.Watch.Invalidate());
        StaleClick("different decision on the same screen",()=>{
            var at=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(at,at,Options());
        });
        void NoReserve(string why,Decision menu){
            Check(!Try(menu)&&consent.Pending?.CanReserve!=true&&!PilotGuard.KeepPotions(consent.Pending),
                "no reserve option: "+why);
        }
        Begin();NoReserve("no card left",new([drink,pass]));
        Begin();NoReserve("reward screen",new([drop,card1],DecisionKind.Rewards));
        Begin();ui.Policy.Guard=false;NoReserve("guard disabled",Options());
        Begin();ui.Solo=false;NoReserve("not solo",Options());
        Begin();ui.Rescue=true;NoReserve("life-saving choice",Options());
        Begin();p.Phase=PlayerTurnPhase.Other;NoReserve("not in play phase",Options());
        Begin();Keep(Options());RunSession.State.CurrentRoom=new();PilotGuard.Sync();
        Check(!PilotGuard.KeepingPotions,"room change clears reservation");
        Begin();Keep(Options());RunSession.Me=new();PilotGuard.Sync();
        Check(!PilotGuard.KeepingPotions,"player change clears reservation");
        Begin();Keep(Options());ui.Driving=false;PilotGuard.Sync();
        Check(!PilotGuard.KeepingPotions,"manual handoff clears reservation");
        Begin();Keep(Options());ui.FullActive=true;PilotGuard.Sync();
        Check(!PilotGuard.KeepingPotions,"a different pilot mode does not inherit the turn reservation");
        Begin();Keep(Options());combat.IsEnemyTurnStarted=true;PilotGuard.Sync();
        Check(!PilotGuard.KeepingPotions,"enemy turn clears reservation before next player turn");
        combat.IsEnemyTurnStarted=false;
        Begin();Keep(Options());PilotGuard.Reset();
        Check(!PilotGuard.KeepingPotions,"restart/analysis reset clears reservation");
        return count;
    }
}
