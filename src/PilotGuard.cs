using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Rewards;
using Sts2Headless;

namespace PrismHUD;

// Stop at the adapter boundary, never enqueue a game action. F7 and F8 both
// dispatch through Controller.Apply. Independent battle rewards have a second path.
internal static class PilotGuard
{
    static Bridge ui;
    static IScreenContext Current=>ActiveScreenContext.Instance?.GetCurrentScreen();
    internal static bool Installed {get;private set;}
    internal static readonly Consent Confirmation=new();
    internal static readonly PilotWatch Watch=new();
    internal static bool Moving=>NGame.Instance?.Transition?.InTransition==true || NMapScreen.Instance?.IsTraveling==true;
    internal static ReadPoint Sample(Player player)=>new(Current,RunSession.State?.CurrentRoom,player,
        player?.PlayerCombatState?.TurnNumber??0,Moving);
    static ulong expires;
    static string message="";
    static object messageScreen;
    static ReadPoint stoppedAt;
    internal static bool InSettings;
    internal static string LastPause {get;private set;}="";
    internal static bool Failed;
    internal static string Notice => Time.GetTicksMsec()<expires &&
        ReferenceEquals(messageScreen,Current)?message:"";
    internal static bool Locked=>!Installed || Failed || InSettings || ui.Policy.NoDrive || ui.UnsafeSave;

    // A negative preference, never a queued move. It belongs only to this
    // player and combat turn, not to the hand UI (which may open a subview).
    sealed record Reserve(ReadPoint Start,object Battle,object Hand,bool Full,Decision Rejected)
    {
        // Allow runs BEFORE the adapter tries to play a card. An admission,
        // including one approved by the user, is not an execution receipt.
        sealed record Mark(IReadOnlyList<CombatHistoryEntry> Rows,int Count,CombatHistoryEntry Tail,
            object Card,object Target,bool Confirmed=false);
        Mark pending;

        internal void Admit(Player player,Choice action)
        {
            if(ObservedPlay(player) || !Playing(player) ||
               action.A is not MegaCrit.Sts2.Core.Models.CardModel card || !ReferenceEquals(card.Owner,player) ||
               CombatManager.Instance is not {History.Entries:IReadOnlyList<CombatHistoryEntry> rows})return;
            pending=new(rows,rows.Count,rows.Count==0?null:rows[^1],card,action.B);
        }

        internal bool ObservedPlay(Player player)
        {
            if(pending is not { } mark)return false;
            // Consume the unproven attempt once. A late event must not
            // silently release an already requested end-turn confirmation.
            pending=null;
            var state=player.Creature.CombatState;
            if(!Playing(player) || !ReferenceEquals(state,Battle) ||
               CombatManager.Instance is not {History.Entries:IReadOnlyList<CombatHistoryEntry> rows} ||
               !ReferenceEquals(rows,mark.Rows) || rows.Count<mark.Count ||
               mark.Count>0 && !ReferenceEquals(rows[mark.Count-1],mark.Tail))return false;
            if(mark.Confirmed){
                if(!mark.Tail.HappenedThisTurn(state))return false;
                pending=mark;
                return true;
            }
            for(int i=mark.Count;i<rows.Count;i++){
                if(rows[i] is not CardPlayStartedEntry entry ||
                   entry.CardPlay is not {IsAutoPlay:false,IsFirstInSeries:true} play ||
                   !ReferenceEquals(play.Player,player))continue;
                if(!entry.HappenedThisTurn(state) || !ReferenceEquals(play.Card,mark.Card) ||
                   !ReferenceEquals(play.Target,mark.Target))return false;
                pending=mark with{Count=i+1,Tail=entry,Confirmed=true};
                return true;
            }
            return false;
        }
    }
    static Reserve reserve;
    internal static bool KeepingPotions=>reserve!=null;

    static bool Playing(Player player)=>player?.PlayerCombatState is {TurnNumber:>0,Phase:PlayerTurnPhase.Play} &&
        player.Creature.IsAlive && player.Creature.CombatState?.CurrentSide==CombatSide.Player &&
        CombatManager.Instance is {IsInProgress:true,IsOverOrEnding:false,IsEnemyTurnStarted:false};

    // While an EndTurn is already waiting for visible intent, the hand,
    // active side and enemy-turn flag can change on separate frames. A
    // partial transition is not a new hidden intent or a fresh time budget.
    static bool HandoffDuringWait(Player player,ulong now)
    {
        if(!ui.Policy.CheckingIntent || !ui.Policy.Guard || ui.Policy[Channel.Battle]!=Rule.Auto ||
           Confirmation.Waiting || !ui.Solo || !ui.InCombat || !player.Creature.IsAlive ||
           player.PlayerCombatState is not {TurnNumber:>0} hand ||
           player.Creature.CombatState is not {Players.Count:1} battle || !ReferenceEquals(battle.Players[0],player) ||
           CombatManager.Instance is not {IsInProgress:true,IsOverOrEnding:false} combat ||
           RunSession.State is not {CurrentRoom:{ } room} run ||
           !ReferenceEquals(RunSession.TryAdvicePlayer(run),player))return false;
        bool due=ui.Policy.IntentDue(now,Current,player,hand.TurnNumber,room);
        if(!ui.Policy.CheckingIntent)return false;
        // More than one obsolete callback may arrive before the next player
        // turn. Keep the original deadline even when the handoff looks done.
        if(due && hand.Phase!=PlayerTurnPhase.Play && battle.CurrentSide==CombatSide.Enemy && combat.IsEnemyTurnStarted)
            ui.Policy.ClearWait(); // End already happened; discard the obsolete request.
        else if(due || Playing(player))return false;
        Watch.Invalidate(); // Only the normal reader may issue another ticket.
        return true;
    }

    static bool SameTurn(Player player)
    {
        if(reserve is not { } hold)return false;
        if(!Moving && ui.Solo && ui.Driving && ui.FullActive==hold.Full &&
           ReferenceEquals(player,hold.Start.Player) && ReferenceEquals(RunSession.State?.CurrentRoom,hold.Start.Room) &&
           ReferenceEquals(player.Creature.CombatState,hold.Battle) &&
           ReferenceEquals(player.PlayerCombatState,hold.Hand) && player.PlayerCombatState.TurnNumber==hold.Start.Turn &&
           CombatManager.Instance is {IsInProgress:true,IsOverOrEnding:false,IsEnemyTurnStarted:false})return true;
        reserve=null;
        return false;
    }

    static bool OfferReserve(Player player,Decision menu)=>ui.Solo && ui.InCombat && ui.Policy.Guard &&
        menu.Kind==DecisionKind.Combat && Playing(player) && menu.Choices.Any(c=>c.Kind==ActionKind.PlayCard);

    internal static bool KeepPotions(ActionStamp seen)
    {
        if(seen is not {CanReserve:true,Actor:Player player,BottleSlot:>=0} ||
           !ReferenceEquals(seen,Confirmation.Pending) || Confirmation.Armed || Locked || Moving ||
           !ui.Driving || ui.Thinking || ui.Stats.SaveProblem || ui.NativeRequired || !ui.Layer.Visible ||
           RunSession.State==null || NModalContainer.Instance?.OpenModal!=null ||
           !ReferenceEquals(player,RunSession.TryAdvicePlayer(RunSession.State)))return false;
        var now=Sample(player);
        if(Watch.Peek(now) is not Decision d || !OfferReserve(player,d) ||
           !ReferenceEquals(now.Screen,seen.Screen) || !ReferenceEquals(now.Room,seen.Room) ||
           now.Turn!=seen.Turn || !ReferenceEquals(seen.Frame,ui.FrameIdentity(d)) ||
           player.Creature.CurrentHp!=seen.Hp || player.Creature.Block!=seen.Block ||
           player.PlayerCombatState.Energy!=seen.Energy || player.Gold!=seen.Left ||
           d.Selected!=seen.Selected || d.Choices.Count!=seen.Count ||
           PotionFocus.Slot(player,seen.Item as MegaCrit.Sts2.Core.Models.PotionModel)!=seen.BottleSlot ||
           !d.Choices.Any(c=>c.Kind==(seen.Discard?ActionKind.DiscardPotion:ActionKind.UsePotion) &&
             ReferenceEquals(c.A,seen.Item) && ReferenceEquals(c.B,seen.Target)))return false;
        reserve=new(now,player.Creature.CombatState,player.PlayerCombatState,ui.FullActive,d);
        Confirmation.Clear();
        Watch.Invalidate();
        ui.ClearTactic();
        ui.Journal.Note("本回合留药",seen.Brief,"已保留药水，等待重新选牌");
        return true;
    }

    // Called on the freshly read menu before the adapter builds its position.
    // The old Choices list can still be referenced by a pending inference.
    internal static bool FilterReserved(Player player,Decision fresh)
    {
        if(!SameTurn(player) || fresh.Kind!=DecisionKind.Combat)return true;
        if(ReferenceEquals(fresh.Choices,reserve.Rejected.Choices))return false;
        fresh.Choices.RemoveAll(c=>c.Kind is ActionKind.UsePotion or ActionKind.DiscardPotion);
        if(fresh.Choices.Count!=0)return true;
        Halt("留药后没有可核对的动作，请手动处理");
        return false;
    }

    internal static void Install(Harmony hooks,Func<string,string,MethodInfo> target,Bridge bridge)
    {
        ui=bridge;
        HarmonyMethod Patch(string name)=>new(typeof(PilotGuard),name);
        hooks.Patch(target("Controller","Apply"),prefix:Patch(nameof(Allow)));
        hooks.Patch(target("Screens","NextCombatReward"),prefix:Patch(nameof(RewardFilter)));
        hooks.Patch(target("Controller","OnInput"),prefix:Patch(nameof(BeforeInput)),postfix:Patch(nameof(AfterInput)));
        hooks.Patch(target("Controller","EndAnalysis"),prefix:Patch(nameof(Reset)));
        Installed=true;
    }

    internal static void Reset()
    {
        ui.ResetPulse();
        LastPause="";
        reserve=null;
        Watch.Reset();
        ui.Policy.ClearWait();
        Confirmation.Clear();
        messageScreen=null;message="";expires=0;
        stoppedAt=default;ui.StoppedMode=0;
        InSettings=false;
        ui.Stats.ResetRun();
        ui.ClearTactic();
        ui.ClearCampaign();
        ui.Journal.Clear();
        ui.ResetAudit();
        ui.ResetField();
    }

    internal static void Halt(string text)
    {
        ui.Audit.Cancel();
        ui.ResetPulse();
        reserve=null;
        var pending=Confirmation.Pending?.Brief;
        Watch.Reset();
        ui.Policy.ClearWait();
        Confirmation.Clear();
        ui.StopForManual();
        if(text.Length==0)return;
        if(!InSettings && text!="打开控制中心，接管已暂停")LastPause=text;
        message=text;
        messageScreen=Current;
        expires=Time.GetTicksMsec()+6500;
        ui.Stats.Log(text);
        if(pending!=null)ui.Journal.Note("未放行",pending,text);
    }

    internal static void Sync()
    {
        if(reserve!=null)SameTurn(RunSession.State==null?null:RunSession.TryAdvicePlayer(RunSession.State));
        if(ui.StoppedMode!=0 && (ui.Driving || RunSession.State==null ||
            !stoppedAt.Same(Sample(RunSession.TryAdvicePlayer(RunSession.State))))){
            ui.StoppedMode=0;stoppedAt=default;expires=0;
        }
        if(!ui.Driving){ui.Policy.ClearWait();Confirmation.Clear();return;}
        if(NModalContainer.Instance?.OpenModal is NAbandonRunConfirmPopup){Halt("放弃本局需手动确认");return;}
        if(Locked) {Halt("");return;}
        if(Watch.Expired(Time.GetTicksMsec())){Halt("读取超时，已交还控制");return;}
        if(ui.Policy.CheckingIntent){
            var player=RunSession.State==null?null:RunSession.TryAdvicePlayer(RunSession.State);
            var now=Time.GetTicksMsec();
            if(Moving || player?.PlayerCombatState==null)ui.Policy.ClearWait();
            else if(ui.Policy.IntentDue(now,Current,player,player.PlayerCombatState.TurnNumber,RunSession.State.CurrentRoom)){
                // No submission during the grace period? End the wait here too.
                // This path may stop the pilot, but never ends a turn itself.
                if(HandoffDuringWait(player,now))return;
                ui.Policy.ClearWait();
                try{
                    ui.Forecast=ui.CurrentThreat(player);
                    if(!ui.Forecast.Complete || ui.Forecast.Level==Danger.Lethal){
                        StopEnd(player,ui.Forecast);return;
                    }
                }catch(Exception e){Halt("复核异常，已交还控制");ui.Stats.Issue("结束回合复核",e);return;}
            }
        }
        if(Confirmation.Pending is not { } pending)return;
        Confirmation.Expire(Time.GetTicksMsec());
        if(!ReferenceEquals(Current,pending.Screen))Halt("界面已变，接管已暂停");
        else if(pending.BottleSlot>=0 && PotionFocus.Slot(pending.Actor as Player,
            pending.Item as MegaCrit.Sts2.Core.Models.PotionModel)!=pending.BottleSlot)
            Halt("药水槽位已变，请手动核对");
    }

    static bool BeforeInput(InputEvent __0)=>!Plugin.EscapeHub(__0);

    static void AfterInput(InputEvent __0)
    {
        if(__0 is not InputEventKey {Pressed:true,Echo:false})return;
        if(!ui.Driving){ui.ResetPulse();reserve=null;Watch.Reset();Confirmation.Clear();return;}
        if(Locked)Halt("");
        else expires=0;
    }

    static void RewardFilter(ref bool __1,ref bool __2)
    {
        bool allowed=!Locked && !Moving && !Watch.Recovering && !Confirmation.Waiting;
        __1=allowed && ui.Policy.CanClaim(Channel.Loot,__1);
        __2=allowed && ui.Policy.CanClaim(Channel.Relic,__2);
    }

    internal static bool Navigate(IScreenContext screen)
    {
        if(Locked){Halt("");return false;}
        if(Confirmation.Waiting||Moving||Watch.Recovering)return false;
        // Opening a shop or chest merely reveals choices. Do not auto-confirm
        // a separate modal when its category is not fully automated.
        Channel? direct=screen switch {
            NEventRoom => Channel.Event,
            _ when screen?.GetType().Name is "NSimpleCardsViewScreen" or "NChooseABundleSelectionScreen" => Channel.Cards,
            _ => null
        };
        if(direct.HasValue && ui.Policy[direct.Value]!=Rule.Auto)
        {
            // Navigate can advance spoken dialogue, but the actual event choice
            // is always gated in Controller.Apply.
            if(screen is NEventRoom && ui.Policy[Channel.Event]==Rule.Ask)return true;
            if(screen is NEventRoom){Halt("事件已设为手动");return false;}
            Halt("请手动确认选牌");return false;
        }
        return true;
    }

    internal static Channel? Classify(Decision decision,Choice action)
    {
        switch(action.Kind)
        {
            case ActionKind.UsePotion:return Channel.Potion;
            case ActionKind.DiscardPotion:return Channel.Discard;
            case ActionKind.PlayCard:
            case ActionKind.EndTurn: return Channel.Battle;
            case ActionKind.MapMove: return Channel.Route;
            case ActionKind.EventOption:
            case ActionKind.MinigameCell:return Channel.Event;
            case ActionKind.Buy:return Channel.Buy;
            case ActionKind.RestOption:return Channel.Camp;
            case ActionKind.OpenChest:
            case ActionKind.PickRelic:
            case ActionKind.SkipRelic:return Channel.Relic;
            case ActionKind.TakeReward:
                return action.A switch {
                    RelicReward=>Channel.Relic,CardReward=>Channel.Cards,
                    GoldReward or PotionReward=>Channel.Loot,_=>null
                };
            case ActionKind.SelectCard:
            case ActionKind.ConfirmSelection:
            case ActionKind.PickCardReward:
            case ActionKind.CardRewardAlt:
            case ActionKind.PickBundle:return Channel.Cards;
            case ActionKind.Leave:
                return decision.Kind switch{
                    DecisionKind.CardSelect or DecisionKind.Bundle or DecisionKind.CardReward=>Channel.Cards,
                    DecisionKind.Shop=>Channel.Buy, DecisionKind.Rewards=>Channel.Loot,
                    DecisionKind.Event or DecisionKind.Minigame=>Channel.Event,
                    DecisionKind.Treasure=>Channel.Relic, DecisionKind.RestSite=>Channel.Camp,_=>null
                };
            default:return null;
        }
    }

    internal static bool CheckOption(Player player,Choice action)
    {
        if(action.Kind is not (ActionKind.RestOption or ActionKind.EventOption))return true;
        try
        {
            if(AdvisorCompat.Events?.Blocks(action)==true || EventSafety.Reject(player,action)){
                Halt("危险或失效的事件选项，未执行");
                return false;
            }
            if(NeowGuard.Skip(action) && (AdvisorCompat.NeowFiltered || NeowGuard.Reject(player,action))){
                Halt("涅奥奖励仍可选，未自动跳过");
                return false;
            }
            if(player!=null && !AdvisorCompat.BloomPaused && !BloomGuard.Reject(player,action))return true;
            Halt("营火或事件需要手动核对，接管已暂停");
        }
        catch(Exception ex)
        {
            Halt("选项校验失败，已暂停接管");
            ui.Stats.Issue("营火或事件校验",ex);
        }
        return false;
    }

    static void StopEnd(Player player,Threat live){
        stoppedAt=Sample(player);
        ui.StoppedMode=ui.FullActive?1:2;
        if(!Confirmation.Waiting)ui.Journal.Note("已暂停",new(player.RunState.TotalFloor,live.Turn,
            ui.FullActive?ui.Keys[0]:ui.Keys[1],"","结束回合",live.Complete?
            $"致命风险 · 生命 {live.HP} · 估损 {live.LossText}":live.Unreadable>0?
            $"意图未核实 · {live.Unreadable} 项无法读取":"战斗状态尚未就绪"));
        Halt(live.UnclearDread?"恐惧 · 结算未核实，已暂停结束回合":
            !live.Complete?"意图未核实，已暂停结束回合":
            ui.RememberLethal(player,live)?"已暂停 · 已记录路线，重启后尝试换牌":"有致命风险，已暂停结束回合");
    }

    static bool Allow(Player __0,Decision __1,ref int __2)
    {
        try
        {
            if(Locked){Halt("");return false;}
            if(!ui.Driving)return false;
            if(Moving){Watch.Invalidate();return false;}
            if(__1==null || (uint)__2>=(uint)__1.Choices.Count || Current==null)
            {Halt("候选已失效，请手动操作");return false;}
            ulong frame=Engine.GetProcessFrames();
            if(!Watch.Current(__1,Sample(__0),frame))return false;
            bool holding=SameTurn(__0) && __1.Kind==DecisionKind.Combat;
            if(holding && !ui.Policy.Guard){
                Halt("留药期间保护设置已变，请手动核对");return false;
            }
            if(holding && (ReferenceEquals(__1.Choices,reserve.Rejected.Choices) ||
                __1.Choices.Any(c=>c.Kind is ActionKind.UsePotion or ActionKind.DiscardPotion))){
                Watch.Invalidate();return false;
            }
            int original=__2;
            if(!ui.ValidateTactic(__0,__1,ref __2,out bool rescue)){
                Halt("战术条件已变化，未提交旧动作");return false;
            }
            if(!ui.ValidateCampaign(__0,__1,ref __2,out string planAsk)){
                Halt("候选、路线或报价已变化，请重新核对");return false;
            }
            var action=__1.Choices[__2];
            if(action.Kind==ActionKind.PlayCard && ui.SlothLimitReached(__0)){
                Halt("恐惧 · 懒惰出牌次数已用完");return false;
            }
            if(action.Kind==ActionKind.PlayCard && ModFacts.CardPlaysLeft(__0)<=0){
                Halt("天鹅绒项圈 · 本回合出牌次数已用完");return false;
            }
            var conflict=ItemRules.Conflict(__0,action,__1.Kind)??FoulGuard.Block(__0,__1,action);
            if(conflict!=null){Halt(conflict+"，已暂停");return false;}
            int bottleSlot=-1;
            if(action.Kind is ActionKind.UsePotion or ActionKind.DiscardPotion &&
               !PotionFocus.CanAct(__0,action,out bottleSlot)){
                Halt("药水或目标已改变，请手动核对");return false;
            }
            if(AdvisorCompat.BloomPaused || !CheckOption(__0,action))return false;
            // Recheck live HP even with the optional end-turn guard off:
            // the card may have been scored before HP dropped to one.
            if(CandleGuard.Fatal(__0,action)){
                Halt(CandleGuard.Stop);
                return false;
            }
            var which=Classify(__1,action);
            if(!which.HasValue){Halt("未识别的动作，已转手动");return false;}
            if(action.Kind==ActionKind.Leave && __1.Kind==DecisionKind.Rewards)
            {
                // Leaving can silently forfeit an unclaimed manual reward.
                foreach(var offer in __1.Choices.Where(c=>c.Kind==ActionKind.TakeReward))
                {
                    var group=Classify(__1,offer);
                    if(!group.HasValue || ui.Policy[group.Value]!=Rule.Auto)
                    {Halt("尚有需确认的奖励，请手动处理");return false;}
                }
            }
            bool end=action.Kind==ActionKind.EndTurn;
            var live=end && ui.Policy.Guard ? ui.CurrentThreat(__0) : Threat.Waiting;
            // Decline only this submission. The controller's next normal update
            // reads a fresh decision; no queued action or automatic re-enable.
            if(end && ui.Policy.Guard)ui.Forecast=live;
            var now=Time.GetTicksMsec();
            if(end && !live.PlayerTurn && HandoffDuringWait(__0,now))return false;
            if(!Confirmation.Waiting && ui.Policy.WaitForIntent(live,now,Current,__0,RunSession.State?.CurrentRoom))
                return false;
            var rule=ui.Policy.Effective(which.Value,end,live);
            bool askEnd=holding && end && !reserve.ObservedPlay(__0);
            if(askEnd && rule==Rule.Auto)rule=Rule.Ask;
            string caution=FoulGuard.Caution(__0,action);
            string blastKey="";
            if(ui.Policy.Guard && action.Kind is ActionKind.PlayCard or ActionKind.UsePotion && rule!=Rule.Manual){
                string explosion=ui.BlastCaution(__0,__1,__2,out blastKey);
                if(blastKey==null){Halt("爆炸目标或动作已改变，已暂停");return false;}
                if(explosion!=null)caution=explosion;
            }
            if(caution==null && !rescue && ui.Solo && ui.Policy.Guard && rule!=Rule.Manual &&
               __1.Kind==DecisionKind.Combat && action.Kind==ActionKind.UsePotion &&
               PotionEconomy.Evaluate(__0,action,ui.CurrentThreat(__0)) is {Ask:true} opinion)
                caution=opinion.Reason;
            if((rescue || planAsk!=null || caution!=null) && rule==Rule.Auto)rule=Rule.Ask;
            if(AdvisorCompat.Events is { } protection && __1.Kind==DecisionKind.Event)
                rule=protection.Protect(rule);
            if(AdvisorCompat.NeowFiltered && which==Channel.Event && rule==Rule.Auto &&
               __1.Choices.Count(c=>c.Kind==ActionKind.EventOption)==1)rule=Rule.Ask;
            var kind=planAsk??(rescue?"自救复核":Policy.Channels[(int)which.Value]);
            if(rule==Rule.Manual)
            {
                if(end && ui.Policy.Guard && (!live.Complete||live.Level==Danger.Lethal))StopEnd(__0,live);
                else Halt($"{kind} · 已暂停，请手动处理");
                return false;
            }
            if(rule==Rule.Auto)
            {
                if(!Confirmation.Waiting){
                    if(!ui.PulsePermit(__0,__1,action))return false;
                    ui.Audit.Cancel();
                    if(original!=__2 || end && live.PracticeTurns>0){
                        var change=ui.DescribeGate(__0,__1,original,__2,kind,live);
                        ui.Journal.Note("自动放行",change);
                        if(original!=__2)ui.StagePilot(__0,__1,__2,change);
                    }
                    if(holding && action.Kind==ActionKind.PlayCard)reserve.Admit(__0,action);
                    Watch.Issued(__1,frame);return true;
                }
                Halt("待确认动作已改变，已暂停");return false;
            }
            if(ui.NativeRequired || !ui.Layer.Visible)
            {Halt($"{kind}需确认，已暂停");return false;}
            var run=RunSession.State;
            var turn=__0.PlayerCombatState;
            var brief=ui.DescribeGate(__0,__1,original,__2,kind,live);
            if(caution!=null)brief=brief with {Why=caution};
            if(askEnd)brief=brief with {Why="留药后建议直接结束回合，请单独确认"};
            var stamp=new ActionStamp(Current,run.CurrentRoom,__0,action.A,action.B,ui.FrameIdentity(__1),
                $"{__1.Kind}|{action.Kind}|{__2}|{action.Key}|{action.Label}|{action.F0}|{planAsk}|{blastKey}",__1.Selected,turn?.TurnNumber??0,
                __0.Creature.CurrentHp,__0.Creature.Block,turn?.Energy??0,__0.Gold,__1.Choices.Count,
                bottleSlot,action.Kind==ActionKind.DiscardPotion){
                    Brief=brief,CanReserve=bottleSlot>=0 && !rescue && OfferReserve(__0,__1)};
            if(!Confirmation.Request(stamp,stamp.Prompt(kind,Bridge.Clean(action.Label)),Time.GetTicksMsec()))return false;
            ui.ResetPulse();
            ui.Journal.Note("确认放行",stamp.Brief);
            ui.Audit.Cancel();
            if(original!=__2)ui.StagePilot(__0,__1,__2,stamp.Brief);
            if(holding && action.Kind==ActionKind.PlayCard)reserve.Admit(__0,action);
            Watch.Issued(__1,frame);
            return true;
        }
        catch(Exception e)
        {
            Halt("未能核验本次操作，已暂停");
            ui.Stats.Issue("动作核验",e);
            return false;
        }
    }
}
