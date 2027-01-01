using System;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal DreadFacts ReadDread(){
        if(!Solo || PilotGuard.Moving || RunSession.State is not {GameMode:GameMode.Dread} run ||
           RunSession.TrySoloPlayer(run) is not { } p)return null;
        return DreadReader.Read(p);
    }

    Threat WithDread(Player p,Threat hit){
        if(!hit.PlayerTurn || RunSession.State is not {GameMode:GameMode.Dread,Players.Count:1} run ||
           !ReferenceEquals(p,RunSession.TrySoloPlayer(run)))return hit;
        var data=DreadReader.Read(p);
        if(data==null || !ReferenceEquals(RunSession.State,run) ||
           p.PlayerCombatState?.TurnNumber!=hit.Turn || p.Creature.CurrentHp!=hit.HP || p.Creature.Block!=hit.Block)
            return hit with{InDread=true,UnclearDread=true};
        return DreadRules.Apply(hit,data);
    }

    internal bool SlothLimitReached(Player p)=>
        RunSession.State is {GameMode:GameMode.Dread,Players.Count:1} run &&
        ReferenceEquals(RunSession.TrySoloPlayer(run),p) && p.Creature.GetPower<SlothPower>() is { } sloth &&
        sloth.DisplayAmount>=sloth.Amount;

    internal string BlastCaution(Player p,Decision menu,int index)
    {
        if(menu.Kind!=DecisionKind.Combat || menu.Choices[index] is not
           {Kind:ActionKind.PlayCard,B:Creature {IsEnemy:true,IsAlive:true} enemy} ||
           RunSession.State is not {GameMode:GameMode.Dread,Players.Count:1} run ||
           !ReferenceEquals(p,RunSession.TrySoloPlayer(run)) ||
           !ReferenceEquals(enemy.CombatState,p.Creature.CombatState) ||
           enemy.GetPower<ExplosivePower>() is not {Amount:>0} blast ||
           PilotGuard.Sample(p).Screen is not NCombatRoom room)return null;
        var hit=CurrentThreat(p);
        if(!hit.Complete || hit.UnclearDread || !hit.InDread)
            return "恐惧 · 爆炸伤害待核实，请先确认目标";
        var input=ReadTurn(p,room,menu,hit,true,index);
        if(input!=null)foreach(var step in input.Actions){
            if(step.ChoiceIndex!=index)continue;
            return DreadRules.ReviewKill(hit,step)?$"恐惧 · 击杀可能触发 {step.Explosive} 点致命爆炸，请先确认":null;
        }
        return blast.Amount>=(long)hit.HP+hit.Block?"恐惧 · 爆炸可能致命，当前伤害未核实":null;
    }
}
