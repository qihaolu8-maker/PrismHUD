using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace PrismHUD;

internal static class CombatReadout
{
    // Reading the rendered label avoids rerunning game damage hooks or peeking at
    // a hidden move. Missing/ambiguous targets are not interpreted as zero.
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly FieldInfo Kind=typeof(NIntent).GetField("_intent",Fields);
    static readonly FieldInfo Label=typeof(NIntent).GetField("_valueLabel",Fields);
    static readonly FieldInfo Owner=typeof(NIntent).GetField("_owner",Fields);
    static readonly FieldInfo Targets=typeof(NIntent).GetField("_targets",Fields);
    static bool Visible(CanvasItem c)=>GodotObject.IsInstanceValid(c) && c.IsVisibleInTree() &&
        c.Modulate.A>.1f && c.SelfModulate.A>.1f;

    // Adaptable keeps Test Subject on the board at zero HP. Count this as a
    // known non-attack only when the two visible icons are the current move's
    // actual instances. A stale, partial or hidden animation stays unknown.
    static bool VisibleRespawn(Creature enemy,Control container)
    {
        var move=enemy.Monster.NextMove;
        if(move?.StateId!="RESPAWN_MOVE" || move.Intents is not [HealIntent heal,BuffIntent buff])return false;
        bool seenHeal=false,seenBuff=false;
        foreach(var child in container.GetChildren()){
            if(child is not NIntent icon || !Visible(icon))continue;
            if(icon.IsQueuedForDeletion() || !ReferenceEquals(Owner?.GetValue(icon),enemy))return false;
            var intent=Kind?.GetValue(icon);
            if(!seenHeal && ReferenceEquals(intent,heal))seenHeal=true;
            else if(!seenBuff && ReferenceEquals(intent,buff))seenBuff=true;
            else return false;
        }
        return seenHeal&&seenBuff;
    }

    // These three timed encounters deliberately have no intent sprites.
    // Don't extend this exception to invisible intents or other idle monsters.
    static int PracticeClock(Player player,Creature enemy,Control icons)
    {
        var combat=player.Creature.CombatState;
        if(combat.Enemies.Count!=1 || (enemy.Monster,combat.Encounter) is not
           ((BattleFriendV1,BattlewornDummyEventV1Encounter) or
            (BattleFriendV2,BattlewornDummyEventV2Encounter) or
            (BattleFriendV3,BattlewornDummyEventV3Encounter)))return 0;
        if(enemy.Monster.NextMove is not {StateId:"NOTHING_MOVE",Intents.Count:0} ||
           enemy.GetPower<BattlewornDummyTimeLimitPower>() is not {Amount:>0 and <=3} timer ||
           ModFacts.Has(player,"RUNIC_DOME") || icons.GetChildren().Any(x=>x is NIntent))return 0;
        return timer.Amount;
    }

    public static Threat Read(Player player)=>ReadCore(player,null);

    // Reuse the same verified icon pass; neither the planner nor the end-turn
    // gate needs a sorted report. Don't keep game objects in the result.
    internal static Threat ReadWithOrder(Player player,out ThreatOrder order)
    {
        var rows=new List<EnemyThreat>();
        var result=ReadCore(player,rows);
        order=result.PlayerTurn && result.HP>0?ThreatOrder.Create(result.Turn,result.Incoming,rows):null;
        return result;
    }

    static Threat ReadCore(Player player,List<EnemyThreat> rows)
    {
        var actor=player?.Creature;
        var combat=actor?.CombatState;
        var hand=player?.PlayerCombatState;
        if(actor==null||combat==null||hand==null||!CombatManager.Instance.IsInProgress)return Threat.Waiting;
        bool active=combat.CurrentSide==CombatSide.Player && hand.Phase==PlayerTurnPhase.Play &&
            !CombatManager.Instance.IsOverOrEnding && !CombatManager.Instance.IsEnemyTurnStarted;
        int unknown=0, enemies=0, attacks=0, total=0, practice=0;
        bool fading=false,transient=false,blocked=false;
        var visibleHits=new List<string>();
        var room=NCombatRoom.Instance;
        if(active)
        {
            foreach(var enemy in combat.Enemies)
            {
                bool down=!enemy.IsAlive;
                if(down && (enemy.CurrentHp!=0 || enemy.Monster is not TestSubject || !enemy.HasPower<AdaptablePower>()))continue;
                enemies++;
                var node=room?.GetCreatureNode(enemy);
                var icons=node?.IntentContainer;
                if(combat.Players.Count!=1 || NCombatUi.IsDebugHidingIntent){
                    rows?.Add(new("敌方",null,0,"意图不可核实",Unknown:true));
                    blocked=true;unknown++;continue;
                }
                if(!Visible(node) || node.IsQueuedForDeletion() || !ReferenceEquals(node.Entity,enemy) ||
                   !GodotObject.IsInstanceValid(icons) || icons.IsQueuedForDeletion()){
                    rows?.Add(new("敌方",null,0,"等待界面刷新",Unknown:true));
                    transient=true;unknown++;continue;
                }
                if(!down && (practice=PracticeClock(player,enemy,icons))>0){
                    rows?.Add(new("限时木桩",enemy.CombatId,0,$"剩 {practice} 回合",NoAttack:true));
                    visibleHits.Add($"限时木桩 · 剩 {practice} 回合 · 无直接攻击");
                    continue;
                }
                if(!Visible(icons)){
                    rows?.Add(new(Bridge.Clean(enemy.Name),enemy.CombatId,0,"等待意图显示",Unknown:true));
                    // The game installs the new icons before their parent has
                    // faded in. This can delay a decision, NEVER authorize it.
                    fading=down && icons.IsVisibleInTree() && !icons.IsQueuedForDeletion() &&
                        icons.Modulate.A<=.1f && icons.SelfModulate.A>.1f && VisibleRespawn(enemy,icons);
                    if(!down)transient=true;
                    else if(!fading)blocked=true;
                    unknown++;continue;
                }
                if(down){
                    if(!VisibleRespawn(enemy,icons)){
                        rows?.Add(new(Bridge.Clean(enemy.Name),enemy.CombatId,0,"意图未核实",Unknown:true));
                        unknown++;blocked=true;
                    }else{
                        rows?.Add(new(Bridge.Clean(enemy.Name),enemy.CombatId,0,"复活与强化",NoAttack:true));
                        visibleHits.Add($"{Bridge.Clean(enemy.Name)}  复活与强化 · 无直接攻击");
                    }
                    continue;
                }
                int read=0,priorTotal=total,priorUnknown=unknown;
                string hits=null,passive="无直接攻击";
                bool multi=false;
                var move=enemy.Monster?.NextMove;
                var seen=new HashSet<AbstractIntent>(ReferenceEqualityComparer.Instance);
                foreach(var child in icons.GetChildren())
                {
                    if(child is not NIntent icon || !Visible(icon))continue;
                    read++;
                    if(icon.IsQueuedForDeletion() || !ReferenceEquals(Owner?.GetValue(icon),enemy) ||
                       Kind?.GetValue(icon) is not AbstractIntent intent || move==null ||
                       !move.Intents.Any(i=>ReferenceEquals(i,intent)) || !seen.Add(intent))
                    {transient=true;unknown++;continue;}
                    if(intent.IntentType is IntentType.Hidden or IntentType.Unknown ||
                       intent.GetType().Assembly!=typeof(AttackIntent).Assembly)
                    {blocked=true;unknown++;continue;}
                    if(intent is not AttackIntent)
                    {
                        if(intent.IntentType is IntentType.Attack or IntentType.DeathBlow){blocked=true;unknown++;}
                        else if(intent is StunIntent){
                            passive="眩晕";
                            visibleHits.Add($"{Bridge.Clean(enemy.Name)}  眩晕 · 无直接攻击");
                        }
                        continue;
                    }
                    if(Label?.GetValue(icon) is not RichTextLabel label || !Visible(label) ||
                       Targets?.GetValue(icon) is not IEnumerable<Creature> targets ||
                       !targets.Any(target=>ReferenceEquals(target,actor))){transient=true;unknown++;continue;}
                    string shown=label.GetParsedText().Trim();
                    int? damage=Threat.Attack(shown,intent is MultiAttackIntent);
                    if(!damage.HasValue || total>int.MaxValue-damage.Value){transient=true;unknown++;continue;}
                    attacks++;
                    total+=damage.Value;
                    if(rows!=null){
                        multi|=hits!=null || intent is MultiAttackIntent || shown.AsSpan().IndexOfAny("xX×*＊")>=0;
                        hits=hits==null?shown:hits+" + "+shown;
                    }
                    visibleHits.Add($"{Bridge.Clean(enemy.Name)}  {shown}");
                }
                if(read==0 || read!=move?.Intents.Count){transient=true;unknown++;}
                if(rows!=null){
                    bool partial=unknown!=priorUnknown;
                    string detail=partial?(hits==null?"意图未核实":hits+" + ?"):hits??passive;
                    rows.Add(new(Bridge.Clean(enemy.Name),enemy.CombatId,total-priorTotal,detail,
                        multi,partial,!partial && hits==null));
                }
            }
        }
        return new Threat(actor.CurrentHp,actor.MaxHp,actor.Block,hand.Energy,total,enemies,attacks,unknown,active)
            {Sources=string.Join("\n",visibleHits),RespawnFading=fading && enemies==1 && unknown==1,
                Turn=hand.TurnNumber,PracticeTurns=practice,UpdatingIntent=transient&&!blocked&&unknown>0};
    }
}
