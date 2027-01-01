using System;
using System.Collections.Generic;
using System.Reflection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Dread.Dominions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// Snapshot only. No future encounters, draw order, rule callbacks or state changes.
internal static class DreadReader
{
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    // The public DynamicVars getters can create and initialise a mutable set.
    static readonly FieldInfo CardVars=typeof(CardModel).GetField("_dynamicVars",Instance);
    static readonly FieldInfo PowerVars=typeof(PowerModel).GetField("_dynamicVars",Instance);
    static readonly HashSet<Type> Known=[
        typeof(AeonglassDominion),typeof(CeremonialBeastDominion),typeof(InsatiableDominion),
        typeof(KaiserCrabDominion),typeof(KinDominion),typeof(KnowledgeDemonDominion),
        typeof(LagavulinMatriarchDominion),typeof(QueenDominion),typeof(SoulFyshDominion),
        typeof(TestSubjectDominion),typeof(VantomDominion),typeof(WaterfallGiantDominion)];

    static bool AddBase(FieldInfo field,object model,bool piercing,ref int total)
    {
        if(field?.GetValue(model) is not DynamicVarSet vars ||
           !vars.TryGetValue(piercing?"HpLoss":"Damage",out var value) ||
           (piercing?value is not HpLossVar:value is not DamageVar))return false;
        decimal n=value.BaseValue;
        if(n<0 || n>int.MaxValue-total || decimal.Truncate(n)!=n)return false;
        total+=(int)n;
        return true;
    }

    static bool Ready()=>!PilotGuard.Moving && RunManager.Instance is
        {IsInProgress:true,HasRunEnded:false,IsCleaningUp:false,IsChangingRooms:false,
         NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false}};

    internal static DreadFacts Read(Player p)
    {
        if(p==null || RunSession.State is not {GameMode:GameMode.Dread,Players.Count:1} run ||
           !Ready() || !ReferenceEquals(p.RunState,run) || !ReferenceEquals(run.Players[0],p) ||
           !ReferenceEquals(RunSession.TrySoloPlayer(run),p) || run.CurrentRoom is not { } room)return null;
        int act=run.CurrentActIndex+1;
        bool boss=false;
        DreadFacts Unknown()=>new("",act,boss,true,0,0,0,null,[]);
        try{
            var domain=run.Dominion;
            bool uncertain=domain!=null && (!Known.Contains(domain.GetType()) || domain.IsCanonical ||
                !ReferenceEquals(domain.RunState,run));
            string name=domain==null || uncertain?"":domain.GetType().Name;
            var manager=CombatManager.Instance;
            if(room is not CombatRoom battle)
                return manager?.IsInProgress==true?null:new(name,act,false,uncertain,0,0,0,null,[]);
            if(manager is not {IsInProgress:true,IsStarting:false,IsAboutToLose:false} ||
               p.PlayerCombatState is not {TurnNumber:>0} hand || !p.Creature.IsAlive)return null;
            int turn=hand.TurnNumber;
            if(battle.CombatState is not { } state || !ReferenceEquals(manager.DebugOnlyGetState(),state) ||
               !ReferenceEquals(state.RunState,run) || state.Players is not {Count:1} members || !ReferenceEquals(members[0],p) ||
               !ReferenceEquals(p.Creature.CombatState,state) || !ReferenceEquals(p.Creature.Player,p))return Unknown();
            boss=battle.RoomType==RoomType.Boss;
            if(!ReferenceEquals(state.Dominion,domain))return Unknown();
            // Real act bosses clear both slots. A null dominion is not a
            // missing power: do not reuse the previous room's modifiers.
            int hunger=0,wither=0,beckon=0;
            bool hasHunger=false;
            int? sloth=null;
            foreach(var power in p.Creature.Powers){
                if(power is InsatiableDominionPower or SlothPower){
                    if(power.IsCanonical || !ReferenceEquals(power.Owner,p.Creature)){uncertain=true;continue;}
                    if(power is InsatiableDominionPower){
                        if(hasHunger || !AddBase(PowerVars,power,false,ref hunger))uncertain=true;
                        hasHunger=true;
                    }else{
                        int used=power.DisplayAmount;
                        if(sloth.HasValue || power.Amount<0 || used<0)uncertain=true;
                        else sloth=Math.Max(0,power.Amount-used);
                    }
                }else if(power?.GetType().Name is nameof(InsatiableDominionPower) or nameof(SlothPower))uncertain=true;
            }
            var cards=hand.Hand.Cards;
            for(int i=0;i<cards.Count;i++){
                var card=cards[i];
                if(card is Wither or Beckon){
                    if(card.IsCanonical || !ReferenceEquals(card.Owner,p)){uncertain=true;continue;}
                    bool duplicate=false;
                    for(int j=0;j<i;j++)if(ReferenceEquals(cards[j],card)){duplicate=true;break;}
                    if(duplicate){uncertain=true;continue;}
                    if(card is Wither)uncertain|=!AddBase(CardVars,card,false,ref wither);
                    else uncertain|=!AddBase(CardVars,card,true,ref beckon);
                }else if(card?.GetType().Name is nameof(Wither) or nameof(Beckon))uncertain=true;
            }
            var enemies=new List<DreadEnemy>(state.Enemies.Count);
            foreach(var foe in state.Enemies){
                if(!foe.IsAlive)continue;
                if(!foe.IsEnemy || !ReferenceEquals(foe.CombatState,state))return Unknown();
                int explosive=0,slippery=0;
                bool hasBlast=false,hasSlip=false;
                foreach(var power in foe.Powers){
                    if(power?.GetType().Name==nameof(ExplosivePower)){
                        explosive=!hasBlast && power is ExplosivePower && !power.IsCanonical &&
                            ReferenceEquals(power.Owner,foe) && power.Amount>=0?power.Amount:-1;
                        hasBlast=true;
                    }else if(power?.GetType().Name==nameof(SlipperyPower)){
                        slippery=!hasSlip && power is SlipperyPower && !power.IsCanonical &&
                            ReferenceEquals(power.Owner,foe) && power.Amount>=0?power.Amount:-1;
                        hasSlip=true;
                    }
                }
                uncertain|=explosive<0 || slippery<0;
                string enemy="敌人";
                if(foe.Monster?.GetType().Assembly==typeof(MonsterModel).Assembly){
                    try{enemy=Bridge.Clean(foe.Name);}
                    catch(Exception){enemy="敌人";} // Cosmetic only: the live combat ID is sufficient.
                }
                enemies.Add(new(enemy+" #"+(foe.CombatId?.ToString()??"?"),explosive,slippery));
            }
            if(!Ready() || !ReferenceEquals(run,RunSession.State) || !ReferenceEquals(run.CurrentRoom,room) ||
               run.GameMode!=GameMode.Dread || run.CurrentActIndex+1!=act ||
               !ReferenceEquals(RunSession.TrySoloPlayer(run),p) || !ReferenceEquals(p.PlayerCombatState,hand) ||
               turn!=hand.TurnNumber || !manager.IsInProgress || manager.IsStarting || manager.IsAboutToLose)return null;
            if(!ReferenceEquals(manager.DebugOnlyGetState(),state) || !ReferenceEquals(p.Creature.CombatState,state) ||
               !ReferenceEquals(p.RunState,run) || !ReferenceEquals(p.Creature.Player,p) ||
               !ReferenceEquals(battle.CombatState,state) || !ReferenceEquals(run.Dominion,domain) ||
               !ReferenceEquals(state.Dominion,domain))return Unknown();
            return new(boss?"":name,act,boss,uncertain,hunger,wither,beckon,sloth,enemies.ToArray());
        }catch(Exception){return Unknown();}
    }
}
