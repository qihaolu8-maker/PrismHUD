using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// No loading, save access, random sampling, or action submission. This is a
// mask on a fresh model request, never a substitution for a returned index.
internal sealed partial class Bridge
{
    static readonly FieldInfo RunStarted=typeof(RunManager).GetField("_startTime",
        BindingFlags.Instance|BindingFlags.NonPublic);
    readonly RematchPlan rematch=new();
    Decision rerouted;
    readonly List<ReplayMove> played=new();
    // Text snapshots stay separate from ReplayMove equality and branch keys.
    // Only the actual history reader appends them, never a recommended action.
    readonly record struct MoveText(string Name,string Target);
    readonly List<MoveText> moveText=new();
    MoveText[] matchedText=[];
    readonly HashSet<ReplayMove> alternatives=new();
    readonly List<(WeakReference<Creature> Actor,string Slot)> targets=new();
    readonly StringBuilder battleKey=new();
    sealed class Captured
    {
        internal int Frame;
        internal ReplayMove Move;
    }
    readonly ConditionalWeakTable<CardModel,Captured> snapshots=new();
    readonly List<(int Index,ReplayMove Move)> verifiedCards=new();
    int sequence,observedTurn,historyIndex;
    WeakReference<CombatHistoryEntry> historyTail;
    WeakReference<CombatState> battle;
    string retryNote="";
    ulong retryUntil;
    int retryTurn;

    // Combat IDs can be reassigned on a reload. Keep the original encounter
    // slot for each individual monster, even when its neighbours disappear.
    string Slot(Creature target)
    {
        if(target?.Monster==null)return "";
        foreach(var item in targets)
            if(item.Actor.TryGetTarget(out var earlier) && ReferenceEquals(earlier,target))return item.Slot;
        string key=target.Monster.Id.Entry+"#"+targets.Count;
        targets.Add((new(target),key));
        return key;
    }
    // Capture cost and modifier identity while the card is in hand. Reading
    // its current values from a history reference after use is incorrect:
    // this-turn/next-play discounts, replay flags and enchantments can expire.
    ReplayMove? CaptureCard(CardModel card,PlayerCombatState hand)
    {
        string enchants=ModFacts.EnchantmentKey(card);
        if(enchants==null)return null;
        var cost=card.EnergyCost;
        int energy=cost.CostsX?hand.Energy:cost.Canonical<0?-1:cost.GetAmountToSpend();
        int stars=card.HasStarCostX?hand.Stars:Math.Max(0,card.GetStarCostWithModifiers());
        var effects=$"{enchants.Length}:{enchants}|{card.Affliction?.Id.Entry}:{card.Affliction?.Amount}"+
            $"|{(cost.CostsX?1:0)}/{(card.HasStarCostX?1:0)}/{card.BaseReplayCount}/{card.ExtraReplayThisTurn}"+
            $"/{(card.ExhaustOnNextPlay?1:0)}/{(card.ShouldRetainThisTurn?1:0)}";
        var snapshot=snapshots.GetValue(card,static _=>new Captured());
        snapshot.Frame=sequence;
        snapshot.Move=new(card.Id.Entry,card.CurrentUpgradeLevel,"",energy,stars,effects,hand.TurnNumber);
        return snapshot.Move;
    }

    static string DisplayText(Func<string> get,string id)
    {
        // Optional localization must not interrupt the existing retry mask.
        try{return AttemptDiff.Caption(Clean(get()).Replace('\r',' ').Replace('\n',' ').Trim(),id);}
        catch(Exception){return AttemptDiff.Caption(null,id);}
    }

    void NoteActual(Player owner,Creature target,Func<string> title)
    {
        var move=played[^1];
        string name=DisplayText(title,move.Card);
        string label=ReferenceEquals(target,owner.Creature)?"自身":"";
        int split=move.Target.LastIndexOf('#');
        if(split>=0 && int.TryParse(move.Target.AsSpan(split+1),out int index)){
            // The number is the stable observed slot (one-based), *not*
            // the live combat ID, which can differ between two reloads.
            label=DisplayText(()=>target.Name,move.Target[..split])+" · 位"+(index+1);
        }
        moveText.Add(new(name,label));
    }

    bool ReadPlays(Player p)
    {
        // Entries is the chronological list in v0.115.0. Validate the last
        // observed entry before consuming the tail, never replay a stale log.
        if(CombatManager.Instance.History.Entries is not IReadOnlyList<CombatHistoryEntry> entries ||
           historyIndex>entries.Count || historyIndex>0 && (!historyTail.TryGetTarget(out var prior) ||
           !ReferenceEquals(prior,entries[historyIndex-1])))return false;
        if(entries.Count==historyIndex)return true;
        for(;historyIndex<entries.Count;historyIndex++){
            var entry=entries[historyIndex];
            if(entry is PotionUsedEntry potion && ReferenceEquals(entry.Actor,p.Creature)){
                if(potion.Potion==null || played.Count>=RematchPlan.MaxSteps)return false;
                played.Add(new(potion.Potion.Id.Entry,0,Slot(potion.Target),Turn:observedTurn,Potion:true));
                NoteActual(p,potion.Target,()=>potion.Potion.Title.GetFormattedText());
            }else if(entry is CardPlayStartedEntry started){
                var play=started.CardPlay;
                if(!ReferenceEquals(play.Player,p) || play.IsAutoPlay || !play.IsFirstInSeries)continue;
                if(played.Count>=RematchPlan.MaxSteps || play.Card==null ||
                   !snapshots.TryGetValue(play.Card,out var seen) || seen.Frame!=sequence)return false;
                var spent=play.Resources;
                played.Add(seen.Move with{Target=Slot(play.Target),Energy=spent.EnergySpent,Stars=spent.StarsSpent});
                NoteActual(p,play.Target,()=>play.Card.Title);
            }
        }
        if(historyTail==null)historyTail=new(entries[^1]);
        else historyTail.SetTarget(entries[^1]);
        return true;
    }

    string VisibleState(Player p,CombatState state)
    {
        var hand=p.PlayerCombatState;
        sequence++;observedTurn=hand.TurnNumber;
        var b=battleKey.Clear().Append(hand.TurnNumber).Append('/').Append(hand.Energy).Append('/').Append(hand.Stars);
        void Actor(Creature actor){
            b.Append('|').Append(Slot(actor))
                .Append(':').Append(actor.CurrentHp).Append('/').Append(actor.MaxHp).Append('+').Append(actor.Block);
            foreach(var power in actor.Powers)b.Append(';').Append(power.Id.Entry).Append(':').Append(power.Amount);
        }
        Actor(p.Creature);
        foreach(var enemy in state.Enemies)Actor(enemy);
        foreach(var ally in state.Allies)if(!ReferenceEquals(ally,p.Creature))Actor(ally);
        b.Append("|R");
        foreach(var relic in p.Relics){
            if(relic.IsMelted)continue;
            b.Append(';').Append(relic.Id.Entry).Append(':').Append(relic.StackCount).Append(':').Append((int)relic.Status);
            if(relic.ShowCounter)b.Append(':').Append(relic.DisplayAmount);
        }
        if(hand.OrbQueue is { } orbs){
            b.Append("|O").Append(orbs.Capacity);
            foreach(var orb in orbs.Orbs)b.Append(';').Append(orb?.Id.Entry);
        }
        b.Append("|D").Append(hand.DrawPile.Cards.Count).Append('/').Append(hand.DiscardPile.Cards.Count);
        b.Append("|H");
        foreach(var card in hand.Hand.Cards){
            if(CaptureCard(card,hand) is not ReplayMove move)return null;
            b.Append(';').Append(move.Card).Append('+').Append(move.Upgrade).Append(':')
                .Append(move.Energy).Append('/').Append(move.Stars).Append(':').Append(move.Effects);
        }
        b.Append("|P");
        foreach(var bottle in p.PotionSlots)b.Append(';').Append(bottle?.Id.Entry);
        return b.ToString();
    }

    bool ReadyToRetry(Player p,CombatRoom room)=>p!=null && !UnsafeSave && !Stats.SaveProblem &&
        !PilotGuard.Failed && !PilotGuard.Moving && !PilotGuard.InSettings && Policy.Guard &&
        RunManager.Instance.IsSingleplayerOrFakeMultiplayer && room.CombatState is {Players.Count:1} state &&
        ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)) && ReferenceEquals(p.Creature.CombatState,state) &&
        p.PlayerCombatState?.Phase==PlayerTurnPhase.Play && p.Creature.IsAlive &&
        CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding;

    void ResetObserved()
    {
        rerouted=null;
        moveText.Clear();matchedText=[];
        played.Clear();snapshots.Clear();targets.Clear();alternatives.Clear();verifiedCards.Clear();
        historyIndex=observedTurn=retryTurn=0;historyTail=null;retryNote="";retryUntil=0;
    }
    void ForgetAttempt(){ResetObserved();rematch.Enter(null,0);}

    void RetryFault(Exception e)
    {
        ForgetAttempt();
        Stats.Issue("换线记录不可用，保留原始决策和致命保护",e);
    }

    // Repeated model reads of the same decision must not pin the notice or
    // fill diagnostics. A different branch, turn or room gets its own notice.
    void RetryNotice(string text,int turn,ulong now,bool record=false)
    {
        if(retryTurn==turn && retryNote==text)return;
        retryNote=text;retryTurn=turn;retryUntil=now+3800;
        if(record)Stats.Log(text);
    }

    string AvoidedLabel(Choice action,ReplayMove move,PlayerCombatState hand)
    {
        var card=(CardModel)action.A;
        string name=Clean(card.Title).Replace('\r',' ');
        if(name.Length>8)name=name[..(char.IsHighSurrogate(name[7])?7:8)]+"…";
        // Same title + target can represent distinct costs or enchantments.
        if(verifiedCards.Exists(x=>x.Move.Card==move.Card && x.Move.Target==move.Target && x.Move!=move)){
            int i=0;
            foreach(var other in hand.Hand.Cards){
                i++;
                if(ReferenceEquals(other,card)){name=$"手牌{i}·{name}";break;}
            }
        }
        return action.B is Creature {IsEnemy:true,CombatId:{ } id}?name+"→#"+id:name;
    }

    internal void CompareRetry(Player player,Decision d,ReadPoint point)
    {
        rerouted=null;
        if(d?.Kind!=DecisionKind.Combat || point.Screen is not NCombatRoom || point.Room is not CombatRoom room ||
           point.Moving || !ReferenceEquals(point.Player,player) || !ReferenceEquals(RunSession.State?.CurrentRoom,room))return;
        try{
            if(!ReadyToRetry(player,room) || PilotGuard.Confirmation.Waiting || point.Turn!=player.PlayerCombatState.TurnNumber)return;
            var state=room.CombatState;
            int turn=player.PlayerCombatState.TurnNumber;
            ulong now=Time.GetTicksMsec();
            bool entering=battle==null || !battle.TryGetTarget(out var current) || !ReferenceEquals(current,state);
            MoveText[] last=null;
            if(entering){
                if(rematch.Armed)last=moveText.ToArray();
                battle=new(state);ResetObserved();
            }else if(!rematch.Active)return;
            string visible=ReadPlays(player)?VisibleState(player,state):null;
            if(visible==null){
                bool retry=!entering && rematch.Attempts>0;
                ForgetAttempt();
                if(retry)RetryNotice("换线 · 战史或牌面未核实，保留全部候选",turn,now);
                return;
            }
            if(entering){
                var run=player.RunState;
                FightKey? key=null;
                if(turn==1 && played.Count==0 && run.CurrentMapCoord is { } tile &&
                   RunStarted?.GetValue(RunManager.Instance) is long started && started>0){
                    key=new(started,run.Rng.Seed,run.CurrentActIndex,run.TotalFloor,tile.col,tile.row,
                        player.Character.Id.Entry,room.Encounter.Id.Entry,visible);
                }
                var start=rematch.Enter(key,now);
                if(start==RetryStart.Matched){
                    matchedText=last;
                    Stats.Log($"换线 · 已试 {rematch.Attempts} 条 · 最远 {rematch.Furthest} 回合（溢伤 {rematch.BestOverkill}）");
                }
                else if(start==RetryStart.OpeningChanged)RetryNotice("换线 · 开局不同，不沿用旧路线",turn,now);
                else if(start==RetryStart.Expired)RetryNotice("换线 · 记录已过期，按新开局计算",turn,now);
            }
            if(!rematch.Active)return;
            rematch.Continued(turn,played.Count);
            alternatives.Clear();verifiedCards.Clear();
            for(int i=0;i<d.Choices.Count;i++){
                var c=d.Choices[i];
                if(c is not {Kind:ActionKind.PlayCard,A:CardModel card} ||
                   card.Type is not (CardType.Skill or CardType.Attack or CardType.Power) ||
                   !ReferenceEquals(card.Owner,player) || c.B is not (null or Creature) ||
                   c.B is Creature target && (!target.IsAlive || target.IsEnemy && !target.IsHittable ||
                       !ReferenceEquals(target.CombatState,state)) ||
                   !snapshots.TryGetValue(card,out var snapshot) || snapshot.Frame!=sequence ||
                   snapshot.Move.Energy<0 || snapshot.Move.Energy>player.PlayerCombatState.Energy ||
                   snapshot.Move.Stars>player.PlayerCombatState.Stars)continue;
                var move=snapshot.Move with{Target=Slot(c.B as Creature)};
                verifiedCards.Add((i,move));alternatives.Add(move);
            }
            var skip=rematch.Avoid(played,visible,alternatives,out var fork);
            if(skip==null){
                if(fork!=RetryFork.None)RetryNotice(fork switch {
                    RetryFork.Exhausted=>"换线 · 当前分支均已尝试，保留全部候选",
                    RetryFork.OffPath=>"换线 · 已偏离旧路线，保留全部候选",
                    RetryFork.TooFew=>"换线 · 尚无可替换的出牌，保留全部候选",
                    _=>"换线 · 局面或候选不匹配，保留全部候选"
                },turn,now);
                return;
            }
            var hit=CurrentThreat(player);
            if(!hit.Complete || hit.Level==Danger.Lethal || hit.Turn!=turn || hit.HP!=player.Creature.CurrentHp ||
               hit.Block!=player.Creature.Block || hit.Energy!=player.PlayerCombatState.Energy){
                RetryNotice(hit.Level==Danger.Lethal?"换线 · 致命风险，保留全部自救选项":
                    "换线 · 战况未核实，保留全部候选",turn,now);return;
            }
            // Compute all indices before modifying anything. Leave end turn,
            // potions, and every remaining candidate in their original order.
            int first=verifiedCards.FindIndex(x=>skip.Contains(x.Move));
            if(first<0 || !verifiedCards.Exists(x=>!skip.Contains(x.Move)))return;
            var removed=verifiedCards[first];
            string label=AvoidedLabel(d.Choices[removed.Index],removed.Move,player.PlayerCombatState);
            if(skip.Count>1)label+=$"等{skip.Count}招";
            string next=fork==RetryFork.Later?"后续再分岔":$"另有{alternatives.Count-skip.Count}招";
            // Step counts manually initiated cards and potions from fight
            // start, not autoplay or duplicated card effects.
            RetryNotice($"换线 · 第{turn}回合 · 总第{played.Count+1}步避开{label}，{next}",turn,now,true);
            for(int i=verifiedCards.Count-1;i>=0;i--)
                if(skip.Contains(verifiedCards[i].Move))d.Choices.RemoveAt(verifiedCards[i].Index);
            rerouted=d;
        }catch(Exception e){RetryFault(e);}
    }

    static AttemptFact DiffFact(ReplayMove move,MoveText text)=>new(move.Card,move.Upgrade,move.Target,move.Effects,
        new(move.Turn,text.Name,text.Target,move.Potion,move.Energy,move.Stars));

    // Opening this panel can pause control. Do not call ReadPlays, VisibleState
    // or any method that consumes a turn, branch, pending ticket or history entry.
    internal AttemptDiff ReadAttemptDiff()
    {
        try{
            if(PilotGuard.Moving || rematch.Opening is not FightKey key ||
               RunManager.Instance is not {NetService.Type:NetGameType.Singleplayer} manager ||
               RunSession.State is not {Players.Count:1,CurrentRoom:CombatRoom room} run ||
               room.CombatState is not {Players.Count:1} state || battle==null ||
               !battle.TryGetTarget(out var active) || !ReferenceEquals(active,state) ||
               !ReferenceEquals(state.RunState,run) || RunSession.TrySoloPlayer(run) is not { } player ||
               !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(state.Players[0],player) ||
               !ReferenceEquals(player.Creature.CombatState,state) || player.PlayerCombatState==null ||
               RunStarted?.GetValue(manager) is not long stamp || key.Started!=stamp || key.Seed!=run.Rng.Seed ||
               key.Floor!=run.TotalFloor || key.Act!=run.CurrentActIndex || run.CurrentMapCoord is not { } tile ||
               tile.col!=key.Col || tile.row!=key.Row || key.Hero!=player.Character.Id.Entry ||
               key.Encounter!=room.Encounter.Id.Entry || CombatManager.Instance is not
                   {IsInProgress:true,IsOverOrEnding:false} combat ||
               combat.History.Entries is not IReadOnlyList<CombatHistoryEntry> entries ||
               historyIndex!=entries.Count || historyIndex>0 && (!historyTail.TryGetTarget(out var tail) ||
                   !ReferenceEquals(entries[^1],tail)))return null;
            var previous=rematch.MatchedPlays;
            if(previous.Length!=matchedText.Length || played.Count!=moveText.Count)return null;
            var before=new AttemptFact[previous.Length];
            var current=new AttemptFact[played.Count];
            for(int i=0;i<before.Length;i++)before[i]=DiffFact(previous[i],matchedText[i]);
            for(int i=0;i<current.Length;i++)current[i]=DiffFact(played[i],moveText[i]);
            bool pending=rematch.PendingMatches(player.PlayerCombatState.TurnNumber,played,Time.GetTicksMsec());
            return AttemptDiff.Compare(before,current,pending);
        }catch(Exception e){Stats.Issue("换线对照暂不可用",e);return null;}
    }

    string RetryCaption(ulong now)
    {
        bool pending=rematch.CanRestart(now) && Forecast.Level==Danger.Lethal;
        if((!pending && now>=retryUntil) || battle==null || !battle.TryGetTarget(out var active) ||
           RunSession.State?.CurrentRoom is not CombatRoom room || !ReferenceEquals(active,room.CombatState))return "";
        var player=RunSession.TryAdvicePlayer(RunSession.State);
        if(!ReadyToRetry(player,room))return "";
        if(pending)return player.PlayerCombatState.TurnNumber==Forecast.Turn?
            "已记录本房路线 · 重启后尝试换牌":"";
        return player.PlayerCombatState.TurnNumber==retryTurn?retryNote:"";
    }

    internal bool RememberLethal(Player p,Threat live)
    {
        try{
            if(!rematch.Active || live.Level!=Danger.Lethal || RunSession.State?.CurrentRoom is not CombatRoom room ||
               !ReadyToRetry(p,room) || battle==null || !battle.TryGetTarget(out var current) ||
               !ReferenceEquals(current,room.CombatState) || live.Turn!=p.PlayerCombatState.TurnNumber ||
               live.HP!=p.Creature.CurrentHp ||
               live.Block!=p.Creature.Block || live.Energy!=p.PlayerCombatState.Energy)return false;
            if(!ReadPlays(p)){ForgetAttempt();return false;}
            rematch.Continued(p.PlayerCombatState.TurnNumber,played.Count);
            bool already=rematch.Armed;
            if(!rematch.Arm(live,true,p.PlayerCombatState.TurnNumber,played,Time.GetTicksMsec()))return false;
            if(!already)Stats.Log("已记下致命路线 · 手动重启同一房间后尝试换线");
            return true;
        }catch(Exception e){RetryFault(e);return false;}
    }
}
