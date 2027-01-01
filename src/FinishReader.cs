using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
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

// Read only already-populated base values. Never rerun playability / cost
// hooks, infer effects from titles, or generate legal targets ourselves.
internal static class FinishBindings
{
    const BindingFlags Field=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly FieldInfo Energy=typeof(CardModel).GetField("_energyCost",Field);
    static readonly FieldInfo Price=typeof(CardEnergyCost).GetField("_base",Field);
    static readonly FieldInfo StarSet=typeof(CardModel).GetField("_starCostSet",Field);
    static readonly FieldInfo Stars=typeof(CardModel).GetField("_baseStarCost",Field);
    static readonly FieldInfo Vars=typeof(CardModel).GetField("_dynamicVars",Field);
    static readonly FieldInfo PowerVars=typeof(PowerModel).GetField("_dynamicVars",Field);
    static bool Native(object v)=>v?.GetType().Assembly==typeof(CardModel).Assembly;

    // Action counts, on-kill triggers and side effects matter even for
    // relics that do not alter the number printed on an attack.
    internal static bool Gear(Player player){
        foreach(var relic in player.Relics){
            if(relic==null)return false;
            if(relic.IsMelted)continue;
            if(!Native(relic) || relic.IsCanonical || !ReferenceEquals(relic.Owner,player) ||
                relic is not (BurningBlood or BlackBlood or BloodVial or
                RingOfTheSnake or BagOfPreparation or BagOfMarbles or Anchor or HornCleat or
                Lantern or Vajra or OddlySmoothStone or Strawberry or Pear or Mango or
                PotionBelt or OldCoin or MembershipCard or MawBank or VelvetChoker or
                MoltenEgg or ToxicEgg or FrozenEgg))return false;
        }
        return true;
    }

    // Require a native encounter/monster pair, not merely a familiar ID or
    // a visible health bar. Unsupported deaths remain display-only.
    static bool Ordinary(EncounterModel encounter,MonsterModel monster)=>(encounter,monster) is
        (ToadpolesWeak,Toadpole) or (TurretOperatorWeak,TurretOperator) or
        (FuzzyWurmCrawlerWeak,FuzzyWurmCrawler) or (ShrinkerBeetleWeak,ShrinkerBeetle) or
        (HunterKillerNormal,HunterKiller) or (SludgeSpinnerWeak,SludgeSpinner) or
        (TunnelerWeak or TunnelerNormal,Tunneler) or (NibbitsWeak or NibbitsNormal,Nibbit) or
        (MytesNormal,Myte) or (DevotedSculptorWeak,DevotedSculptor) or
        (ExoskeletonsWeak or ExoskeletonsNormal,Exoskeleton);

    internal sealed class Effects
    {
        internal int Strength,Dexterity,Artifact,Slippery,Cap,Blast;
        internal bool Weak,Vulnerable,NoBlock,Frail,Revives,Known=true;

        internal Effects(Creature actor,bool hero,DominionModel domain=null){
            var seen=new HashSet<Type>();
            foreach(var power in actor.Powers){
                if(!Native(power) || power.IsCanonical || !ReferenceEquals(actor,power.Owner) ||
                   !power.IsVisible || !seen.Add(power.GetType()) || power.Amount is <-100000 or >100000){
                    Known=false;continue;
                }
                int n=power.Amount;
                switch(power){
                    case StrengthPower:Strength=n;break;
                    case DexterityPower when hero:Dexterity=n;break;
                    case WeakPower when n>0:Weak=true;break;
                    case VulnerablePower when n>0:Vulnerable=true;break;
                    case ArtifactPower when n>0:Artifact=n;break;
                    case FrailPower when hero && n>0:Frail=true;break;
                    case NoBlockPower when hero && n>0:NoBlock=true;break;
                    // These are only candidates for the Dread-only check below.
                    // No allowance is made in standard mode or on another owner.
                    case SlothPower when hero && domain is KnowledgeDemonDominion && n>0:break;
                    case InsatiableDominionPower when hero && domain is InsatiableDominion:break;
                    case AeonglassDominionPower when hero && domain is AeonglassDominion:break;
                    case SlipperyPower when !hero && n>0:Slippery=n;break;
                    case HardToKillPower when !hero && n>0:Cap=n;break;
                    case ExplosivePower when !hero && n>0:Blast=n;break;
                    case AdaptablePower:Revives=true;Known=false;break;
                    default:Known=false;break;
                }
            }
        }
    }

    // DreadReader checks ownership and reads only previously populated values.
    // The ordinary-room planner additionally requires a positive, observed
    // effect of exactly this domain, with no conflicting cross-domain markers.
    internal static bool MatchesDread(Player player,NCombatRoom room,Threat hit,DominionModel domain,
        List<FinishEnemy> enemies,Dictionary<Creature,int> ids){
        var run=player.RunState;
        if(run.CurrentRoom is not CombatRoom {CombatState:{ } battle})return false;
        // A single-player Dread run can include the native scaling model.
        // These are run models, not permission to accept arbitrary modifiers.
        if(!hit.InDread || hit.UnclearDread || run.GameMode!=GameMode.Dread ||
           run.Modifiers.Count!=0 || run.RunModels is not [DreadRunModel] and not [MultiplayerScalingModel,DreadRunModel] ||
           !run.RunModels.All(m=>m.GetType()==typeof(MultiplayerScalingModel) || m.GetType()==typeof(DreadRunModel)) ||
           !ReferenceEquals(run.Dominion,domain) || !ReferenceEquals(battle.Dominion,domain) ||
           DreadReader.Read(player) is not {Uncertain:false,Boss:false} facts ||
           facts.Dominion!=domain.GetType().Name || facts.Act!=run.CurrentActIndex+1 ||
           facts.Sloth!=hit.DreadLimit || (long)facts.Hunger+facts.Wither!=hit.EndDamage ||
           facts.Beckon!=hit.EndLoss || facts.Enemies.Length!=enemies.Count ||
           battle.Enemies.Count!=enemies.Count)return false;

        int blast=0,slip=0;
        for(int i=0;i<enemies.Count;i++){
            var foe=battle.Enemies[i];
            var e=enemies[i];var visible=facts.Enemies[i];
            if(!ids.TryGetValue(foe,out int id) || id!=e.Id || foe.CombatId!=id ||
               !foe.IsAlive || !foe.IsHittable || !e.Verified || e.Revives ||
               foe.CurrentHp!=e.HP || foe.Block!=e.Block ||
               visible.Explosive!=e.Explosive || visible.Slippery!=e.Slippery)return false;
            blast=Math.Max(blast,e.Explosive);
            slip=Math.Max(slip,e.Slippery);
        }
        if(hit.MaxBlast!=blast || hit.Slippery!=(slip>0) ||
           (blast>0)!=(domain is WaterfallGiantDominion) ||
           (slip>0)!=(domain is VantomDominion) ||
           facts.Sloth.HasValue!=(domain is KnowledgeDemonDominion) ||
           (facts.Hunger>0)!=(domain is InsatiableDominion) ||
           (facts.Wither>0)!=(domain is AeonglassDominion) ||
           (facts.Beckon>0)!=(domain is SoulFyshDominion))return false;

        // An unoffered card can still charge an end-of-turn cost. Check the
        // actual held instance, not a copy, localized name or presumed draw.
        var hand=room.Ui.Hand;
        foreach(var c in player.PlayerCombatState.Hand.Cards){
            if(!Native(c))return false;
            if(c is not (Wither or Beckon)){
                if(c.HasTurnEndInHandEffect)return false;
                continue;
            }
            if(!c.HasTurnEndInHandEffect || c is Wither && domain is not AeonglassDominion ||
               c is Beckon && domain is not SoulFyshDominion || c.HasBeenRemovedFromState ||
               c.Affliction!=null || c.Enchantment!=null || c.BaseReplayCount!=0 || c.ExtraReplayThisTurn!=0 ||
               ModFacts.EnchantmentKey(c)!="" || Vars?.GetValue(c) is not DynamicVarSet {Count:1} vars ||
               vars.Values.Single() is not {BaseValue:>0} value ||
               value.GetType()!=(c is Wither?typeof(DamageVar):typeof(HpLossVar)) ||
               value is DamageVar damage && damage.Props!=ValueProp.Unpowered)return false;
            int slot=ActionCue.FindSlot(hand.ActiveHolders,c,h=>GodotObject.IsInstanceValid(h) &&
                !h.IsQueuedForDeletion() && h.IsVisibleInTree()?h.CardModel:null);
            if(slot<0 || hand.IsAwaitingPlay(hand.ActiveHolders[slot]))return false;
        }
        var powers=player.Creature.Powers;
        return domain switch{
            WaterfallGiantDominion=>enemies.All(e=>e.Explosive>0),
            VantomDominion=>true, // A second enemy may have spent its own layers.
            KnowledgeDemonDominion=>powers.OfType<SlothPower>().SingleOrDefault() is { } slow &&
                slow.DisplayAmount>=0 && slow.DisplayAmount<=slow.Amount &&
                slow.Amount-slow.DisplayAmount==facts.Sloth,
            InsatiableDominion=>powers.OfType<InsatiableDominionPower>().SingleOrDefault() is { } loss &&
                PowerVars?.GetValue(loss) is DynamicVarSet vars && vars.TryGetValue("Damage",out var value) &&
                value?.GetType()==typeof(DamageVar) && loss.DisplayAmount==facts.Hunger,
            AeonglassDominion=>powers.OfType<AeonglassDominionPower>().Count()==1,
            SoulFyshDominion=>true,
            _=>false
        };
    }

    internal static FinishEnemy Enemy(EncounterModel encounter,Creature foe,EnemyThreat read){
        var fx=new Effects(foe,false);
        var monster=foe.Monster;
        bool revives=fx.Revives || monster is TestSubject;
        bool verified=fx.Known && !revives && Native(encounter) && Native(monster) &&
            !monster.IsCanonical && ReferenceEquals(monster.Creature,foe) && Ordinary(encounter,monster);
        return new((int)read.Id.Value,read.Name,foe.CurrentHp,foe.Block,read.Seen,fx.Vulnerable,
            fx.Slippery,fx.Cap,fx.Blast,revives,fx.Artifact,verified);
    }

    internal static FinishCard Card(CardModel card,int index,int slot,int energy,int target,Effects hero){
        if(!Native(card) || card.IsCanonical || card.HasBeenRemovedFromState ||
            card.CurrentUpgradeLevel is <0 or >1 || card.Affliction!=null || card.Enchantment!=null ||
            card.BaseReplayCount!=0 || card.ExtraReplayThisTurn!=0 || card.TemporaryStarCost!=null ||
            StarSet?.GetValue(card) is not bool set ||
            (set?Stars?.GetValue(card) as int?:card.CanonicalStarCost)!=-1 ||
            Energy?.GetValue(card) is not CardEnergyCost {CostsX:false,HasLocalModifiers:false} cost ||
            Price?.GetValue(cost) is not int price || price!=cost.Canonical || price>energy ||
            Vars?.GetValue(card) is not DynamicVarSet vars || ModFacts.EnchantmentKey(card)!="")return null;
        bool plus=card.CurrentUpgradeLevel==1;
        int fee=1,damage=0,hits=1,guard=0,strength=0,vulnerable=0;
        bool all=false;
        switch(card){
            case StrikeDefect or StrikeFool or StrikeIronclad or StrikeNecrobinder or StrikeRegent or StrikeSilent:
                damage=plus?9:6;break;
            case DefendDefect or DefendFool or DefendIronclad or DefendNecrobinder or DefendRegent or DefendSilent:
                guard=plus?8:5;break;
            case Deflect:fee=0;guard=plus?7:4;break;
            case Leap:guard=plus?12:9;break;
            case Inflame:strength=plus?3:2;break;
            case TwinStrike:damage=plus?7:5;hits=2;break;
            case Bludgeon:fee=3;damage=plus?42:32;break;
            case Bash:fee=2;damage=plus?10:8;vulnerable=plus?3:2;break;
            case DaggerSpray:damage=plus?6:4;hits=2;all=true;break;
            case Thunderclap:damage=plus?7:4;vulnerable=1;all=true;break;
            default:return null;
        }
        var aim=all?TargetType.AllEnemies:damage>0?TargetType.AnyEnemy:TargetType.Self;
        if(card.TargetType!=aim || (target>=0)!=(aim==TargetType.AnyEnemy) || price!=fee ||
            vars.Count!=1+(hits>1 || vulnerable>0?1:0))return null;
        bool Has<T>(int amount) where T:DynamicVar=>
            vars.Values.Any(v=>v?.GetType()==typeof(T) && v.BaseValue==amount);
        if(damage>0 && (!vars.TryGetValue("Damage",out var hit) || hit?.GetType()!=typeof(DamageVar) ||
            hit.BaseValue!=damage || vars.Damage.Props!=ValueProp.Move) ||
            hits>1 && (!vars.TryGetValue("HitCount",out var count) ||
                count?.GetType()!=typeof(HitCountVar) || count.BaseValue!=hits) ||
            vulnerable>0 && !Has<PowerVar<VulnerablePower>>(vulnerable) ||
            strength>0 && !Has<PowerVar<StrengthPower>>(strength))return null;
        if(guard>0){
            if(hero.NoBlock || !vars.TryGetValue("Block",out var block) || block?.GetType()!=typeof(BlockVar) ||
                block.BaseValue!=guard || vars.Block.Props!=ValueProp.Move)return null;
            guard=Math.Max(0,guard+hero.Dexterity);
            if(hero.Frail)guard=guard*3/4;
            if(guard==0)return null;
        }
        return new(index,slot,Bridge.Clean(card.Title),price,0,target,damage,hits,guard,strength,vulnerable>0,all);
    }
}

internal sealed partial class Bridge
{
    internal FinishInput ReadFinish(Player p,NCombatRoom room,Decision d,Threat live)
    {
        try{
            if(!Solo || !live.Complete || live.UpdatingIntent || live.RespawnFading || live.PracticeTurns!=0 ||
                d is not {Kind:DecisionKind.Combat} || !GodotObject.IsInstanceValid(room) ||
                room.IsQueuedForDeletion() || !room.IsVisibleInTree() || !ReferenceEquals(room,NCombatRoom.Instance) ||
                room.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} ui ||
                RunManager.Instance is not {IsInProgress:true,IsChangingRooms:false,
                    NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false},ActionQueueSet:{IsEmpty:true} queue} mgr ||
                CombatManager.Instance is not {IsInProgress:true,IsStarting:false,PlayerActionsDisabled:false,
                    IsOverOrEnding:false,IsEnemyTurnStarted:false} cm ||
                RunSession.State is not {Players.Count:1,CurrentRoom:CombatRoom battle} run ||
                p?.PlayerCombatState is not {Phase:PlayerTurnPhase.Play,TurnNumber:>0} hand ||
                live.Turn!=hand.TurnNumber || !ReferenceEquals(run,p.RunState) || !ReferenceEquals(run.Players[0],p) ||
                !ReferenceEquals(RunSession.TrySoloPlayer(run),p) || p.Creature is not {IsAlive:true} hero ||
                hero.CombatState is not {Players.Count:1,CurrentSide:CombatSide.Player} state ||
                !ReferenceEquals(state.Players[0],p) || !ReferenceEquals(cm.DebugOnlyGetState(),state) ||
                !ReferenceEquals(battle.CombatState,state) || !ReferenceEquals(state.RunState,run) ||
                live.HP!=hero.CurrentHp || live.MaxHP!=hero.MaxHp || live.Block!=hero.Block ||
                live.Energy!=hand.Energy || ModFacts.Has(p,"RUNIC_DOME"))return null;
            var at=PilotGuard.Sample(p);
            if(!ReferenceEquals(at.Screen,room) || !ReferenceEquals(PilotGuard.Watch.Peek(at),d))return null;
            uint serial=queue.NextActionId;
            var menu=d.Choices.ToArray();
            int stars=hand.Stars,limit=ModFacts.CardPlaysLeft(p);
            if(live.DreadLimit is int cap)limit=Math.Min(limit,cap);
            if(limit<0 || stars<0 || live.Energy<0 || live.Block<0 || live.HP>live.MaxHP)return null;
            var domain=live.InDread && run.GameMode==GameMode.Dread?run.Dominion:null;
            var fx=new FinishBindings.Effects(hero,true,domain);
            bool complete=fx.Known && (domain!=null ||
                !live.InDread && !live.HasEndCost && run.GameMode==GameMode.Standard) &&
                run.Modifiers.Count==0 && battle.RoomType==RoomType.Monster &&
                state.Allies.All(actor=>ReferenceEquals(actor,hero)) && FinishBindings.Gear(p) &&
                (domain!=null || ReadAdaptive(p).CanDeepen);

            // Re-read actual visible intent sprites. The report is sorted
            // by threat, not by enemy slot. Bind using the unique combat ID.
            var read=CombatReadout.ReadWithOrder(p,out var order);
            if(!read.Complete || read.UpdatingIntent || read.RespawnFading || read.PracticeTurns!=0 ||
               read.Turn!=live.Turn || read.Attacks!=live.Attacks ||
               read.Incoming!=live.Incoming || read.EnemyCount!=live.EnemyCount ||
               read.HP!=live.HP || read.MaxHP!=live.MaxHP || read.Energy!=live.Energy ||
               read.Block!=live.Block || order?.Rows.Length!=live.EnemyCount || order.Turn!=live.Turn ||
               order.Incoming!=live.Incoming || order.Unknown!=0)return null;
            var enemies=new List<FinishEnemy>();
            var ids=new Dictionary<Creature,int>(ReferenceEqualityComparer.Instance);
            long incoming=0;
            foreach(var foe in state.Enemies){
                if(!foe.IsAlive){complete=false;continue;}
                if(!foe.IsEnemy || !foe.IsHittable || foe.CurrentHp<=0 || foe.Block<0 ||
                    foe.CurrentHp>int.MaxValue-foe.Block ||
                    foe.CombatId is not uint key || key>int.MaxValue || ids.ContainsValue((int)key) ||
                    !ReferenceEquals(foe.CombatState,state))return null;
                int index=Array.FindIndex(order.Rows,r=>r.Id==key);
                if(index<0 || order.Rows[index].Seen<0)return null;
                var enemy=FinishBindings.Enemy(battle.Encounter,foe,order.Rows[index]);
                complete&=enemy.Verified;
                incoming+=enemy.Incoming;
                ids.Add(foe,(int)key);enemies.Add(enemy);
            }
            if(enemies.Count!=live.EnemyCount || incoming!=live.Incoming)return null;
            var cards=new List<FinishCard>();
            var targets=new HashSet<(int,int)>();
            for(int i=0;i<menu.Length;i++){
                var move=menu[i];
                if(move.Kind!=ActionKind.PlayCard){
                    if(move.Kind is not (ActionKind.EndTurn or ActionKind.UsePotion or ActionKind.DiscardPotion))
                        complete=false;
                    continue;
                }
                if(move.A is not CardModel card || card.IsCanonical || !ReferenceEquals(card.Owner,p) ||
                    hand.Hand.Cards.Count(c=>ReferenceEquals(c,card))!=1)return null;
                int slot=ActionCue.FindSlot(ui.ActiveHolders,card,h=>GodotObject.IsInstanceValid(h) &&
                    !h.IsQueuedForDeletion() && h.IsVisibleInTree()?h.CardModel:null);
                if(slot<0 || ui.IsAwaitingPlay(ui.ActiveHolders[slot]))return null;
                int target=-1;
                if(move.B!=null && !ReferenceEquals(move.B,hero)){
                    if(move.B is not Creature victim || !ids.TryGetValue(victim,out target))return null;
                }
                var bound=FinishBindings.Card(card,i,slot,live.Energy,target,fx);
                if(bound==null || limit==0){complete=false;continue;}
                if(bound.All && move.B!=null || !targets.Add((slot,target)))return null;
                cards.Add(bound);
            }
            if(domain!=null && complete)
                complete=cards.Count>0 && FinishBindings.MatchesDread(p,room,live,domain,enemies,ids) && CanCheckFinishDread(p) &&
                    ReferenceEquals(run.Dominion,domain) && ReferenceEquals(battle.CombatState.Dominion,domain);
            var fresh=PilotGuard.Sample(p);
            if(!at.Same(fresh) || !ReferenceEquals(PilotGuard.Watch.Peek(fresh),d) ||
                !ReferenceEquals(run,RunSession.State) || !ReferenceEquals(run.CurrentRoom,battle) ||
                !ReferenceEquals(mgr.ActionQueueSet,queue) || !queue.IsEmpty || queue.NextActionId!=serial ||
                !ReferenceEquals(p.PlayerCombatState,hand) || hand.Stars!=stars || hand.Energy!=live.Energy ||
                hero.CurrentHp!=live.HP || hero.Block!=live.Block || hand.TurnNumber!=live.Turn ||
                mgr.IsChangingRooms || cm.PlayerActionsDisabled || cm.IsOverOrEnding || cm.IsEnemyTurnStarted ||
                !ReferenceEquals(room,NCombatRoom.Instance) || !ReferenceEquals(room.Ui?.Hand,ui) ||
                hand.Phase!=PlayerTurnPhase.Play || state.CurrentSide!=CombatSide.Player ||
                ui.InCardPlay || ui.IsInCardSelection || menu.Length!=d.Choices.Count)return null;
            for(int i=0;i<menu.Length;i++){
                var current=d.Choices[i];
                if(menu[i].Kind!=current.Kind || !ReferenceEquals(menu[i].A,current.A) ||
                    !ReferenceEquals(menu[i].B,current.B))return null;
            }
            return new(live,stars,limit,fx.Strength,enemies.ToArray(),cards.ToArray(),complete,fx.Weak,
                complete && domain!=null?domain.GetType().Name:"");
        }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or MemberAccessException or
            IndexOutOfRangeException or KeyNotFoundException or NullReferenceException){
            return null; // A detached UI node or unavailable binding cannot authorize a change.
        }
    }
}
