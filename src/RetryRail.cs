using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // The hub and the rail must never race separate restart requests.
    internal readonly RoomRestart RoomReload=new();
    sealed record RetryTicket(object Route,object Scene,Threat Hit,int Stopped);
    sealed record Reload(object Route,Task Request,ulong Started,int Profile);
    RetryTicket retryTicket;
    Reload railReload;
    bool sendingRetry;
    ulong offerAt;
    internal string RetryReason {get;private set;}="";

    object NoRetry(string reason)
    {
        retryTicket=null;
        RoomReload.ClearRail();
        RetryReason=reason;
        return null;
    }

    // Called even when the rail has disappeared. A successful task alone
    // never confirms the opening or authorizes another reload.
    internal void PollRailRestart(ulong now)
    {
        if(retryTicket!=null && (now<offerAt || now-offerAt>1500 || PilotGuard.InSettings || !Layer.Visible))
            NoRetry("");
        if(railReload is not { } sent)return;
        if(now>=sent.Started && now-sent.Started<15000 &&
           SaveManager.Instance is {IsProfileInitialized:true} saves && saves.CurrentProfileId==sent.Profile &&
           !sent.Request.IsFaulted && !sent.Request.IsCanceled){
            if(!sent.Request.IsCompleted)return;
            if(ReferenceEquals(rematch.MatchedTicket,sent.Route)){
                railReload=null;
                return;
            }
            // The task may finish before the first hand has been read. Wait
            // for that receipt, not indefinitely for a subsequent manual load.
            if(ReferenceEquals(rematch.PendingTicket,sent.Route) && (PilotGuard.Moving ||
               RunSession.State is { } run && RunSession.TrySoloPlayer(run) is { } p &&
               (battle==null || !battle.TryGetTarget(out var prior) || !ReferenceEquals(prior,p.Creature.CombatState))))return;
        }
        railReload=null;
        rematch.CancelReorder(sent.Route);
        if(ReferenceEquals(handoff?.Pending,sent.Route))CancelHandoff();
        NoRetry("未核实房间重启，请检查现场");
    }

    static bool LethalEnd(Threat hit,Player p)=>hit is {Complete:true,Level:Danger.Lethal,
        UpdatingIntent:false,RespawnFading:false} && hit.Turn==p.PlayerCombatState?.TurnNumber &&
        hit.HP==p.Creature.CurrentHp && hit.Block==p.Creature.Block && hit.Energy==p.PlayerCombatState.Energy;

    // Display is read-only. Never request a restart from a render or input poll.
    internal object RetryOffer()
    {
        try{
            if(sendingRetry || railReload!=null || handoff!=null)return NoRetry("正在核对重启结果");
            if(!Solo || !InCombat || !Layer.Visible || PilotGuard.InSettings || NativeRequired ||
               !Policy.Guard || Driving || Thinking || ModelLoading || AwaitingScreen ||
               PilotGuard.Moving || PilotGuard.Confirmation.Waiting || NDevConsole.IsConsoleVisible ||
               !Layer.GetWindow().HasFocus())return NoRetry("");
            if(RunSession.State is not {Players.Count:1} run ||
               RunSession.TrySoloPlayer(run) is not { } p || !LethalEnd(Forecast,p) ||
               CurrentAdvice()?.Kind!=ActionKind.EndTurn)return NoRetry("");
            var now=Time.GetTicksMsec();
            var at=PilotGuard.Sample(p);
            if(PilotGuard.Watch.Peek(at) is not Decision {Kind:DecisionKind.Combat} menu ||
               !menu.Choices.Any(c=>c.Kind==ActionKind.EndTurn) || !HistoryIntact())
                return NoRetry("等待战况核对");
            if(!rematch.CanRestart(now) || rematch.PendingTicket is not { } route)
                return NoRetry("未记录可重试路线");
            if(!ReferenceEquals(retryTicket?.Route,route) && !rematch.CanReorder)return NoRetry("没有未试过的出牌顺序");
            if(RoomReload.RailOffer(this,route,out var reason) is not { } scene)return NoRetry(reason);
            if(retryTicket is not { } old || !ReferenceEquals(scene,old.Scene) || !ReferenceEquals(route,old.Route) ||
               old.Hit!=Forecast || old.Stopped!=StoppedMode){
                var checkpoint=CheckpointStatus(p);
                if(!checkpoint.CanCompare || !checkpoint.QuickCompatible)return NoRetry(checkpoint.Reason);
                retryTicket=new(route,scene,Forecast,StoppedMode);
            }
            offerAt=now;
            RetryReason="";
            return retryTicket;
        }catch(Exception e){
            Stats.Issue("重启换线预检",e);
            return NoRetry("无法核对当前房间");
        }
    }

    // The only rail dispatch site: a left-button release on the exact
    // previously drawn control. Recheck the live threat, not just its caption.
    internal bool RestartNow(object ticket)
    {
        if(ticket is not RetryTicket seen || !ReferenceEquals(seen,retryTicket) ||
           !ReferenceEquals(seen,RetryOffer()))return false;
        retryTicket=null;
        sendingRetry=true;
        bool sent=false;
        try{
            if(RunSession.State is not { } run || RunSession.TrySoloPlayer(run) is not { } p ||
               SaveManager.Instance is not {IsProfileInitialized:true} saves ||
               CheckpointStatus(p) is not {CanCompare:true,QuickCompatible:true} ||
               !HistoryIntact())return false;
            int profile=saves.CurrentProfileId;
            var live=CurrentThreat(p);
            if(!LethalEnd(live,p) || live.Incoming!=seen.Hit.Incoming || live.Loss!=seen.Hit.Loss ||
               live.EnemyCount!=seen.Hit.EnemyCount || !rematch.CanRestart(Time.GetTicksMsec()) ||
               !rematch.PreferReorder(seen.Route))return false;
            bool resume=seen.Stopped is 1 or 2 && ResumePolicy() && ReadAdaptive(p).CanRetry && AttachHandoff();
            if(!RoomReload.RailSend(this,seen.Route,seen.Scene,out var reason)){
                RetryReason=reason;
                return false;
            }
            sent=true;
            railReload=new(seen.Route,RoomReload.LastRequest,Time.GetTicksMsec(),profile);
            if(resume)BeginHandoff(railReload.Request);
            return true;
        }catch(Exception e){
            Stats.Issue("重启换线未完成",e);
            return false;
        }finally{
            sendingRetry=false;
            RoomReload.ClearRail();
            if(!sent){
                rematch.CancelReorder(seen.Route);
                CancelHandoff();
                if(RetryReason=="")RetryReason="战况已变化，请重新核对";
            }
        }
    }
}
