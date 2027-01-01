using System;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Powers;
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

    internal string BlastCaution(Player p,Decision menu,int index,out string signature)
    {
        signature="";
        if(menu?.Kind!=DecisionKind.Combat || (uint)index>=(uint)menu.Choices.Count ||
           RunSession.State is not {GameMode:GameMode.Dread,Players.Count:1} run ||
           !ReferenceEquals(p,RunSession.TrySoloPlayer(run)))return null;
        var input=BlastReader.Read(p,menu.Choices[index]);
        if(input==null)return null;
        var result=BlastRisk.Evaluate(input);
        signature=result?.Stale==true?null:BlastRisk.Signature(input);
        return result?.Caution;
    }
}
