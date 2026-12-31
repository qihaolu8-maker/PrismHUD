using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Purely observational: do not call HasRunSave, CanRestart, ToSave,
    // LoadRunSave or any game/adapter filesystem or restart API here.
    internal CheckpointProof CheckpointStatus(Player player)
    {
        try{
            if(!Solo || player==null ||
               RunManager.Instance is not {NetService.Type:NetGameType.Singleplayer} manager ||
               RunSession.State is not {Players.Count:1} run ||
               !ReferenceEquals(player.RunState,run) || !ReferenceEquals(run.Players[0],player) ||
               !ReferenceEquals(player,RunSession.TrySoloPlayer(run)))return new(false,"仅核对单人对局");
            if(UnsafeSave || Stats.SaveProblem || SaveManager.Instance is not {IsProfileInitialized:true} saves)
                return new(false,"存档状态未核实");
            if(saves.CurrentRunSaveTask is {IsCompletedSuccessfully:false} saving)
                return new(false,saving.IsCompleted?"存档未成功，禁止重开":"存档处理中");
            if(!manager.IsInProgress || manager.IsGameOver || manager.HasRunEnded || manager.IsAbandoned ||
               manager.IsChangingRooms || manager.IsCleaningUp || manager.NetService.IsGameLoading ||
               PilotGuard.Moving || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding ||
               run.CurrentRoom is not CombatRoom {CombatState:{Players.Count:1} state} room ||
               !ReferenceEquals(state.RunState,run) || !ReferenceEquals(state.Players[0],player) ||
               !ReferenceEquals(player.Creature.CombatState,state) || !player.Creature.IsAlive)
                return new(false,"等待单人战斗稳定");

            // Rematch.Enter accepts an opening only on a new combat instance
            // at turn 1, before the first player move. Never recapture a
            // mid-battle state and call it the opening.
            if(battle==null || !battle.TryGetTarget(out var tracked) || !ReferenceEquals(state,tracked) ||
               rematch.Opening is not FightKey key || string.IsNullOrEmpty(key.Opening))
                return new(false,"未记录本场首回合");
            if(RunStarted?.GetValue(manager) is not long started || started<=0 || key.Started!=started ||
               run.CurrentMapCoord is not { } tile || tile.row!=key.Row || tile.col!=key.Col ||
               key.Seed!=run.Rng.Seed || key.Act!=run.CurrentActIndex || key.Floor!=run.TotalFloor ||
               string.IsNullOrEmpty(key.Hero) || key.Hero!=player.Character.Id.Entry ||
               string.IsNullOrEmpty(key.Encounter) || key.Encounter!=room.Encounter.Id.Entry)
                return new(false,"对局、坐标或遭遇已变化");
            Guid? module=null;
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
                if(assembly.IsDynamic || assembly.GetName().Name!="QuickRestart")continue;
                if(module!=null)return CheckpointProof.Compared(null,true);
                module=assembly.ManifestModule.ModuleVersionId;
            }
            return CheckpointProof.Compared(module,false);
        }catch(Exception e){
            Stats.Issue("开场核验不可用",e);
            return new(false,"开场核验不可用");
        }
    }
}
