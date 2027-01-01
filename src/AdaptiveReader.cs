using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Sample the local player's actual objects. Never read draw order,
    // hidden enemy moves, pending mod options or future rewards.
    internal AdaptiveFacts ReadAdaptive(Player player)=>ScanAdaptive(player,false);

    // The finish reader checks the exact dominion and its live counters.
    // This exception is not available to retries or the general planner.
    bool CanCheckFinishDread(Player p)=>ScanAdaptive(p,true).CanDeepen;

    AdaptiveFacts ScanAdaptive(Player player,bool finishDread)
    {
        try{
            if(!Solo || PilotGuard.Moving || player==null ||
               RunManager.Instance?.NetService?.Type!=NetGameType.Singleplayer ||
               RunSession.State is not {Players.Count:1} run ||
               !ReferenceEquals(run,player.RunState) || !ReferenceEquals(run.Players[0],player) ||
               !ReferenceEquals(RunSession.TrySoloPlayer(run),player))return AdaptiveFacts.Unavailable;
            var room=run.CurrentRoom;
            var scan=new AdaptiveScan();
            var hand=player.PlayerCombatState;
            bool battle=room is CombatRoom;
            bool acting=false;
            if(finishDread && (run.GameMode!=GameMode.Dread || run.Modifiers.Count!=0))
                return AdaptiveFacts.Unavailable;
            if(run.GameMode==GameMode.Dread && !finishDread)
                scan.Unknown("恐惧模式 · 限定推演","按实际领地状态估算，未模拟所有触发。详见指挥台 → 恐惧模式。");
            else if(!finishDread && (run.GameMode!=GameMode.Standard || run.Modifiers.Count!=0))
                scan.Unknown("特殊对局规则","额外规则未纳入推演，请核对当前模式。");
            static bool Native(object model)=>model?.GetType().Assembly==typeof(CardModel).Assembly;
            static string Source(object model)=>model==null?"来源缺失":
                Native(model)?model.GetType().Name:model.GetType().Assembly.GetName().Name+" / "+model.GetType().Name;
            void CheckSource(string category,object model){
                if(!Native(model))scan.Unknown(category+" · "+Source(model),"非原生或来源缺失，效果需按实况核对。");
            }
            CheckSource("角色",player.Character);
            if(room is CombatRoom encounter){
                var state=encounter.CombatState;
                if(hand==null || state is not {Players.Count:1} || !ReferenceEquals(state.RunState,run) ||
                   !ReferenceEquals(state.Players[0],player) || !ReferenceEquals(player.Creature.CombatState,state))
                    return AdaptiveFacts.Unavailable;
                acting=hand is {Phase:PlayerTurnPhase.Play,TurnNumber:>0} && player.Creature.IsAlive &&
                    state.CurrentSide==CombatSide.Player && CombatManager.Instance is
                    {IsInProgress:true,IsOverOrEnding:false,IsEnemyTurnStarted:false,PlayerActionsDisabled:false};
                CheckSource("遭遇",encounter.Encounter);
                foreach(var power in player.Creature.Powers)CheckSource("玩家状态",power);
                foreach(var actor in state.Allies){
                    if(ReferenceEquals(actor,player.Creature))continue;
                    foreach(var power in actor.Powers)CheckSource("友方状态",power);
                }
                foreach(var enemy in state.Enemies){
                    if(!enemy.IsAlive)continue;
                    CheckSource("敌人",enemy.Monster);
                    foreach(var power in enemy.Powers)CheckSource("敌方状态",power);
                }
                if(hand.OrbQueue is { } queue)
                    foreach(var orb in queue.Orbs)if(orb!=null)CheckSource("充能球",orb);
            }

            foreach(var relic in player.Relics){
                if(relic==null)return AdaptiveFacts.Unavailable;
                if(relic.IsMelted)continue;
                // RelicKey checks the SDK or verified BetterExperience build
                // before accepting an ID. Never trust a matching display name.
                string key=ModFacts.RelicKey(relic);
                if(key.Length>0 && relic.GetType().FullName=="BetterExperience.MedicalKit")key="MEDICAL_KIT";
                scan.Relic(key,Source(relic),Native(relic));
            }
            int potions=0,healing=0;
            foreach(var item in player.PotionSlots){
                if(item==null)continue;
                if(!ReferenceEquals(item.Owner,player) || item.IsQueued || item.HasBeenRemovedFromState)
                    return AdaptiveFacts.Unavailable;
                CheckSource("药水",item);
                if(item is BloodPotion or RegenPotion)healing++;
                potions++;
            }
            var cards=battle?hand.Hand.Cards:player.Deck.Cards;
            int curses=0,statuses=0;
            for(int i=0;i<cards.Count;i++){
                var card=cards[i];
                // Model list order is not a hand-holder index. Do not
                // present it as a click target or read a mod's virtual title.
                string scope=battle?"手牌":"牌组";
                if(!Native(card)){
                    scan.Unknown(scope+" · "+Source(card),"非原生或来源缺失，不能按同名原版牌计算。");
                    continue;
                }
                if(battle && !ReferenceEquals(card.Owner,player))return AdaptiveFacts.Unavailable;
                if(card.Type==CardType.Curse)curses++;
                if(card.Type==CardType.Status)statuses++;
                if(card.Enchantment!=null && !Native(card.Enchantment)){
                    scan.Unknown(scope+" · "+Clean(card.Title),"模组附魔未量化 · "+Source(card.Enchantment));
                    continue;
                }
                var fx=ModFacts.Enchantments(card);
                if(fx.Complete && !fx.Unknown && fx.Count==0 && card.Affliction==null &&
                   card.BaseReplayCount==0 && card.ExtraReplayThisTurn==0)continue;
                string name=scope+" · "+Clean(card.Title);
                scan.Enchants(name,fx.Complete,fx.Unknown,fx.Count,fx.Damage,fx.Block);
                if(card.Affliction!=null || card.BaseReplayCount!=0 || card.ExtraReplayThisTurn!=0)
                    scan.Unknown(name,"额外打出或异常效果未建模，核对实际次数和费用。");
            }
            var result=scan.Finish(battle,acting,cards.Count,curses,statuses,
                battle?ModFacts.CardPlaysLeft(player):int.MaxValue,potions,healing);
            return !PilotGuard.Moving && ReferenceEquals(run,RunSession.State) &&
                ReferenceEquals(room,run.CurrentRoom) && ReferenceEquals(hand,player.PlayerCombatState)
                ?result:AdaptiveFacts.Unavailable;
        }catch(Exception e){
            Stats.Issue("模组适配读取失败",e);
            return AdaptiveFacts.Unavailable;
        }
    }
}
