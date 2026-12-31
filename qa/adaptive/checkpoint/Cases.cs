using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

public static class CheckpointCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string detail){if(!ok)throw new Exception(detail);n++;}
        var known=new Guid("726d9381-e101-4663-82cf-2131b6ec3fdb");
        var present=CheckpointProof.Compared(known,false);
        Check(present.CanCompare && present.QuickCompatible && !present.CanAuto,"matching plugin cannot pin later reload");
        foreach(var status in new[]{CheckpointProof.Compared(null,false),CheckpointProof.Compared(known,true),
            CheckpointProof.Compared(Guid.Empty,false),default(CheckpointProof)})
            Check(!status.CanAuto&&!status.QuickCompatible,"unknown or duplicate assembly");
        var hud=new Bridge();var p=hud.Start();
        Check(hud.CheckpointStatus(p) is {CanCompare:true,CanAuto:false,QuickCompatible:false},"no plugin loaded");
        SaveManager.Instance.CurrentRunSaveTask=Task.CompletedTask;
        Check(hud.CheckpointStatus(p) is {CanCompare:true,CanAuto:false},"completed save not a receipt of target");
        void Reject(Action<Bridge,Player> change,string name){
            var b=new Bridge();var player=b.Start();
            change(b,player);
            Check(b.CheckpointStatus(player) is {CanCompare:false,CanAuto:false,Reason.Length:>0},name);
        }
        Reject((b,x)=>b.Solo=false,"solo");
        Reject((b,x)=>RunManager.Instance.NetService.Type=NetGameType.Client,"network");
        Reject((b,x)=>RunManager.Instance.IsGameOver=true,"game over");
        Reject((b,x)=>RunManager.Instance.IsChangingRooms=true,"room transition");
        Reject((b,x)=>RunManager.Instance.NetService.IsGameLoading=true,"loading");
        Reject((b,x)=>RunSession.State.Players.Add(new()),"two players");
        Reject((b,x)=>RunSession.State.Players[0]=new(),"wrong owner");
        Reject((b,x)=>x.RunState=new(),"wrong run");
        Reject((b,x)=>x.CombatState.Players[0]=new(),"foreign combat seat");
        Reject((b,x)=>x.CombatState.RunState=new(),"foreign combat");
        Reject((b,x)=>x.IsAlive=false,"dead actor");
        Reject((b,x)=>b.battle=new(new CombatState()),"old opening");
        Reject((b,x)=>CombatManager.Instance.IsOverOrEnding=true,"closing combat");
        Reject((b,x)=>PilotGuard.Moving=true,"moving");
        Reject((b,x)=>b.UnsafeSave=true,"unsafe");
        Reject((b,x)=>b.SaveProblem=true,"advisor warning");
        Reject((b,x)=>SaveManager.Instance=null,"missing service");
        Reject((b,x)=>SaveManager.Instance.IsProfileInitialized=false,"uninitialized profile");
        Reject((b,x)=>SaveManager.Instance.CurrentRunSaveTask=new TaskCompletionSource().Task,"pending");
        Reject((b,x)=>SaveManager.Instance.CurrentRunSaveTask=Task.FromException(new Exception()),"fault");
        Reject((b,x)=>SaveManager.Instance.CurrentRunSaveTask=Task.FromCanceled(new(true)),"cancelled");
        Reject((b,x)=>b.rematch.Enter(null,2),"no first turn");
        Reject((b,x)=>x.RunState.CurrentMapCoord=null,"missing coord");
        Reject((b,x)=>RunManager.Instance.Started=0,"missing start");
        var key=Bridge.Key;
        foreach(var other in new[]{key with{Started=77},key with{Seed=78},key with{Act=0},
            key with{Floor=18},key with{Row=7},key with{Col=11},key with{Hero="other"},
            key with{Encounter="different"},key with{Opening=""}})
            Reject((b,x)=>b.rematch.Enter(other,3),"mismatched room");
        return n;
    }
}
