using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using QuickRestart.QuickRestartCode;
using Sts2Headless;

namespace PrismHUD;

public static class RestartCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);count++;}
        Bridge ui=null;RoomRestart gate=null;Player p=null;CombatRoom room=null;RunManager manager=null;
        NCombatRoom screen=null;CombatManager combat=null;
        void Reset(){
            Restarter.Available=true;Restarter.Calls=Restarter.Probes=0;Restarter.Busy=false;
            Restarter.Reply=()=>throw new Exception("unexpected call");
            Restarter.Probing=null;
            Keybind.IsHolding=Keybind.Triggered=false;
            AppDomain.CurrentDomain.Loaded=[new FixtureAssembly()];
            gate=new();ui=new();
            p=new();room=new();RunSession.State=new RunState{CurrentRoom=room,Players={p}};
            room.CombatState.Players.Add(p);room.CombatState.RunState=RunSession.State;p.CombatState=room.CombatState;
            manager=RunManager.Instance=new();
            combat=CombatManager.Instance=new();
            PilotGuard.Screen=screen=NCombatRoom.Instance=new();
            PilotGuard.InSettings=PilotGuard.Installed=AdvisorCompat.Ready=true;
            PilotGuard.Failed=PilotGuard.Moving=PilotGuard.Confirmation.Waiting=false;
            PilotGuard.Watch.Reset();
            NTargetManager.Instance.IsInSelection=false;
            NModalContainer.Instance.OpenModal=null;SaveManager.Instance=new();
            NDevConsole.IsConsoleVisible=PilotGuard.KeepingPotions=false;
        }
        Reset();
        AppDomain.CurrentDomain.Loaded=[];
        Check(!gate.Read(ui).Ready && !gate.Arm(ui) && !gate.Confirm(ui),"absent plugin");
        Reset();AppDomain.CurrentDomain.Loaded=[new FixtureAssembly(false)];
        Check(!gate.Arm(ui) && gate.Read(ui).Hint.Contains("不兼容"),"unknown plugin revision");
        Reset();AppDomain.CurrentDomain.Loaded=[new FixtureAssembly(),new FixtureAssembly()];
        Check(!gate.Arm(ui) && !gate.Read(ui).Ready && Restarter.Probes==0,"ambiguous plugin instance");
        Reset();ui.UnsafeSave=true;
        Check(!gate.Read(ui).Ready && !gate.Arm(ui) && Restarter.Probes==0,"no plugin call during save alert");
        Reset();
        Check(gate.Read(ui) is {Ready:true,Armed:false,Busy:false,Shortcut:"长按 R 2 秒"},"real-time keyboard settings");
        Config.RestartKey=Key.F3;Config.HoldDur=1500;
        Check(gate.Read(ui).Shortcut=="长按 F3 1.5 秒","updated keyboard settings");
        Config.RestartKey=Key.None;
        Check(!gate.Read(ui).Shortcut.Contains("F3"),"no stale shortcut");
        Config.RestartKey=Key.R;Config.HoldDur=2000;
        Check(!gate.Confirm(ui) && gate.Arm(ui) && !gate.Arm(ui),"a first click never invokes");
        Time.Now+=349;
        Check(!gate.Confirm(ui) && Restarter.Calls==0,"double-click protection");
        gate.Cancel();Time.Now+=400;
        Check(!gate.Confirm(ui) && !gate.Read(ui).Armed && Restarter.Calls==0,"cancel revokes pending click");
        Check(gate.Arm(ui),"can arm after explicit cancel");
        Time.Now+=6000;
        Check(!gate.Confirm(ui) && gate.Read(ui).Hint.Contains("超时") && Restarter.Calls==0,"timeout");

        var route=new object();
        object Offer(){
            var ticket=gate.RailOffer(ui,route,out string reason);
            Check(ticket!=null && reason=="" && Restarter.Calls==0,"rail offered, no restart");
            return ticket;
        }
        void DenyRail(string why,Action change){
            Reset();PilotGuard.InSettings=false;
            var ticket=Offer();
            change();
            Check(!gate.RailSend(ui,route,ticket,out string reason) && !string.IsNullOrWhiteSpace(reason) &&
                !gate.RailSend(ui,route,ticket,out _) && Restarter.Calls==0,"rail revocation: "+why);
        }
        void Deny(string why,Action change,bool hubOnly=false){
            Reset();
            Check(gate.Arm(ui),"initial state: "+why);
            Time.Now+=500;change();
            Check(!gate.Confirm(ui) && !gate.Read(ui).Armed && !gate.Confirm(ui) && Restarter.Calls==0,why);
            if(!hubOnly)DenyRail(why,change);
        }
        Deny("outside hub",()=>PilotGuard.InSettings=false,true);
        Deny("not solo",()=>ui.Solo=false);
        foreach(var mode in new[]{NetGameType.Fake,NetGameType.Host,NetGameType.Client})
            Deny("not true single-player "+mode,()=>manager.Type=mode);
        Deny("second player",()=>RunSession.State.Players.Add(new()));
        Deny("another player instance",()=>RunSession.State.Players[0]=new());
        Deny("not in progress",()=>manager.IsInProgress=false);
        Deny("game over",()=>manager.IsGameOver=true);
        Deny("cleaning up",()=>manager.IsCleaningUp=true);
        Deny("room change",()=>manager.IsChangingRooms=true);
        Deny("paused",()=>manager.IsPaused=true);
        Deny("diagnostic",()=>ui.NativeRequired=true);
        Deny("save conflict",()=>ui.UnsafeSave=true);
        Deny("save problem",()=>ui.SaveProblem=true);
        Deny("saving",()=>SaveManager.Instance.CurrentRunSaveTask=new TaskCompletionSource().Task);
        Deny("save cancelled",()=>SaveManager.Instance.CurrentRunSaveTask=Task.FromCanceled(new System.Threading.CancellationToken(true)));
        Deny("auto pilot",()=>ui.Driving=true);
        Deny("pilot fault",()=>PilotGuard.Failed=true);
        Deny("moving",()=>PilotGuard.Moving=true);
        Deny("pending consent",()=>PilotGuard.Confirmation.Waiting=true);
        Deny("awaiting screen",()=>ui.AwaitingScreen=true);
        Deny("calculating",()=>ui.Thinking=true);
        Deny("failed observation",()=>PilotGuard.Watch.Invalidate());
        Deny("modal",()=>NModalContainer.Instance.OpenModal=new());
        Deny("room replaced",()=>RunSession.State.CurrentRoom=new CombatRoom{CombatState=room.CombatState});
        Deny("screen replaced",()=>PilotGuard.Screen=NCombatRoom.Instance=new());
        Deny("different combat",()=>p.CombatState=room.CombatState=new CombatState{RunState=RunSession.State,Players={p}});
        Deny("different run",()=>room.CombatState.RunState=RunSession.State=new RunState{CurrentRoom=room,Players={p}});
        Deny("different turn",()=>p.TurnNumber++);
        Deny("HP changed",()=>p.CurrentHp--);
        Deny("energy changed",()=>p.Energy--);
        Deny("actions changed",()=>manager.NextActionId++);
        Deny("enemy turn",()=>room.CombatState.CurrentSide=CombatSide.Enemy);
        Deny("not playing",()=>p.Phase=PlayerTurnPhase.Wait);
        Deny("already dead",()=>p.IsAlive=false);
        Deny("ending combat",()=>combat.IsOverOrEnding=true);
        Deny("settling",()=>combat.EndingPlayerTurnPhaseOne=true);
        Deny("defeat",()=>combat.IsAboutToLose=true);
        Deny("inputs disabled",()=>combat.PlayerActionsDisabled=true);
        Deny("target selection",()=>NTargetManager.Instance.IsInSelection=true);
        Deny("dragging",()=>screen.InCardPlay=true);
        Deny("card selection",()=>screen.IsInCardSelection=true);
        Deny("hidden screen",()=>screen.Hidden=true);
        Deny("deleting",()=>screen.Deleting=true);
        Deny("queue busy",()=>manager.IsEmpty=false);
        Deny("action in flight",()=>manager.IsRunning=true);
        Deny("already restarting",()=>Restarter.Busy=true);
        Deny("holding restart key",()=>Keybind.IsHolding=true);
        Deny("binding triggered",()=>Keybind.Triggered=true);
        Deny("plugin rejected",()=>Restarter.Available=false);

        Reset();
        var result=new TaskCompletionSource();
        bool blocked=false;
        Restarter.Reply=()=>{blocked=gate.Read(ui).Busy && !gate.Arm(ui) && !gate.Confirm(ui);return result.Task;};
        Check(gate.Arm(ui),"valid request");
        Time.Now+=350;
        Check(gate.Confirm(ui) && Restarter.Calls==1 && blocked,"one confirmed request, reentrancy blocked");
        gate.Cancel();Time.Now+=10000;
        Check(gate.Read(ui).Busy&&!gate.Arm(ui)&&!gate.Confirm(ui)&&Restarter.Calls==1,"cancel cannot release an active request");
        int probes=Restarter.Probes;
        for(int i=0;i<3;i++){
            PilotGuard.InSettings=false;gate.Cancel();
            PilotGuard.InSettings=true;Time.Now+=250;
            Check(gate.Read(ui) is {Ready:false,Armed:false,Busy:true} && !gate.Arm(ui) && !gate.Confirm(ui),
                "reopening the hub does not reset the request");
        }
        Check(Restarter.Probes==probes&&Restarter.Calls==1,"no plugin eligibility I/O or retransmission while busy");
        result.SetResult();
        Check(!gate.Read(ui).Ready&&gate.Read(ui).Hint.Contains("未检测到"),"completed task did not change the room");
        Check(!ui.Driving && Restarter.Calls==1,"no automatic retry or takeover");
        Reset();
        Restarter.Reply=()=>Task.CompletedTask;
        Check(gate.Arm(ui),"initial valid confirmation");
        Time.Now+=500;
        Check(gate.Confirm(ui)&&Restarter.Probes==2,"fresh plugin check on confirmation");
        room.CombatState=p.CombatState=new CombatState{RunState=RunSession.State,Players={p}};
        Check(gate.Read(ui) is {Ready:true,Armed:false,Busy:false} && !gate.Confirm(ui) &&
            Restarter.Calls==1&&!ui.Driving,"new combat inherits neither consent nor pilot");
        foreach(var mode in new[]{"throw","fault","cancel","null","later"}){
            Reset();
            var failed=new TaskCompletionSource();
            Restarter.Reply=()=>mode switch{
                "throw"=>throw new Exception("test"),
                "fault"=>Task.FromException(new Exception("test")),
                "cancel"=>Task.FromCanceled(new System.Threading.CancellationToken(true)),
                "null"=>null,
                _=>failed.Task};
            Check(gate.Arm(ui),"failure can be armed "+mode);Time.Now+=500;
            Check(gate.Confirm(ui)==(mode=="later"),"immediate rejection "+mode);
            if(mode=="later")failed.SetException(new Exception("test"));
            Check(gate.Read(ui).Hint.Contains("失败")&&!gate.Arm(ui)&&Restarter.Calls==1,"failure visible, never repeated "+mode);
        }
        DenyRail("opened hub",()=>PilotGuard.InSettings=true);
        DenyRail("lost focus",()=>ui.Layer.Focused=false);
        DenyRail("changed window",()=>ui.Layer=new());
        DenyRail("hidden layer",()=>ui.Layer.Visible=false);
        DenyRail("text editing",()=>ui.Layer.Editor=new TextEdit());
        DenyRail("line editing",()=>ui.Layer.Editor=new LineEdit());
        DenyRail("console",()=>NDevConsole.IsConsoleVisible=true);
        DenyRail("peeking",()=>screen.IsPeeking=true);
        DenyRail("game loading",()=>manager.IsGameLoading=true);
        DenyRail("abandoned",()=>manager.IsAbandoned=true);
        DenyRail("pending model",()=>ui.ModelLoading=true);
        DenyRail("re-read",()=>ui.PulseRefreshing=true);
        DenyRail("reserve",()=>PilotGuard.KeepingPotions=true);
        DenyRail("block",()=>p.Block++);
        DenyRail("stars",()=>p.Stars++);
        DenyRail("lost profile",()=>SaveManager.Instance.IsProfileInitialized=false);
        DenyRail("switched profile",()=>SaveManager.Instance.CurrentProfileId++);
        DenyRail("switched save manager",()=>SaveManager.Instance=new());
        DenyRail("completed new save",()=>SaveManager.Instance.CurrentRunSaveTask=Task.CompletedTask);
        DenyRail("duplicate plugin",()=>AppDomain.CurrentDomain.Loaded=[new FixtureAssembly(),new FixtureAssembly()]);
        DenyRail("same revision, different module",()=>AppDomain.CurrentDomain.Loaded=[new FixtureAssembly()]);
        DenyRail("profile changed in plugin probe",()=>Restarter.Probing=()=>SaveManager.Instance.CurrentProfileId++);
        DenyRail("focus changed in plugin probe",()=>Restarter.Probing=()=>ui.Layer.Focused=false);
        DenyRail("ticket canceled in plugin probe",()=>Restarter.Probing=gate.ClearRail);

        Reset();PilotGuard.InSettings=false;
        Check(gate.RailOffer(ui,null,out _) ==null && Restarter.Probes==0,"no route, no plugin probe");
        var seen=Offer();
        for(int i=0;i<50;i++){
            Time.Now+=50;
            if(!ReferenceEquals(seen,gate.RailOffer(ui,route,out _)))throw new Exception("unstable token");
        }
        Check(Restarter.Probes==1 && Restarter.Calls==0,"no repeated plugin queries while painting");
        Check(!gate.RailSend(ui,route,null,out _)&&!gate.RailSend(ui,route,new(),out _) &&
              !gate.RailSend(ui,new(),seen,out _)&&!gate.RailSend(ui,route,seen,out _) &&
              Restarter.Calls==0,"no guessed tickets or borrowed route");
        seen=Offer();gate.ClearRail();
        Check(!gate.RailSend(ui,route,seen,out _),"explicit clear");
        seen=Offer();gate.Cancel();
        Check(!gate.RailSend(ui,route,seen,out _),"focus cancel");
        seen=Offer();var firstRoute=route;route=new();
        var second=Offer();
        Check(!ReferenceEquals(seen,second) && !gate.RailSend(ui,firstRoute,seen,out _),"offering another route invalidates first");
        p.CurrentHp++;
        var fresh=Offer();
        Check(!ReferenceEquals(fresh,second) && !gate.RailSend(ui,route,second,out _),"changed scene issues new token");
        SaveManager.Instance.CurrentRunSaveTask=Task.CompletedTask;
        seen=Offer();SaveManager.Instance.CurrentRunSaveTask=Task.FromResult(13);
        second=Offer();
        Check(!ReferenceEquals(seen,second) && !gate.RailSend(ui,route,seen,out _),"completed task identity matters");
        Check(!gate.RailSend(new Bridge(),route,second,out _) && Restarter.Calls==0,"another HUD cannot reuse authorization");
        Reset();
        Check(gate.Arm(ui) && gate.RailOffer(ui,route,out _)==null,"cannot arm the rail while hub open");
        Time.Now+=400;Restarter.Reply=()=>Task.CompletedTask;
        Check(gate.Confirm(ui)&&Restarter.Calls==1,"failed rail offer did not cancel explicit hub consent");
        PilotGuard.InSettings=false;
        Check(gate.RailOffer(ui,route,out _)==null,"hub request cannot spill into rail");
        Time.Now+=8000;
        Check(gate.RailOffer(ui,route,out _)==null && Restarter.Calls==1,"same battle still cannot be restarted by rail");

        Reset();PilotGuard.InSettings=false;seen=Offer();
        var wait=new TaskCompletionSource();
        Restarter.Reply=()=>{
            blocked=!gate.RailSend(ui,route,seen,out _) && gate.RailOffer(ui,route,out _)==null;
            return wait.Task;
        };
        blocked=false;
        Check(gate.RailSend(ui,route,seen,out _) && Restarter.Calls==1 && Restarter.Probes==2 &&
            blocked&&ReferenceEquals(gate.LastRequest,wait.Task),"single click dispatch, fresh validation, exact receipt");
        gate.ClearRail();
        Check(!gate.RailSend(ui,route,seen,out _)&&gate.RailOffer(ui,new(),out _)==null &&
            Restarter.Calls==1&&Restarter.Probes==2,"one-shot even across a route change");
        PilotGuard.InSettings=true;
        Check(!gate.Arm(ui)&&!gate.Confirm(ui)&&gate.Read(ui).Busy,"rail request shares hub exclusion");
        PilotGuard.InSettings=false;wait.SetResult();
        Check(gate.RailOffer(ui,new(),out var warning)==null && warning.Contains("未检测到"),"completion is not proof");
        Time.Now+=10000;
        Check(gate.RailOffer(ui,new(),out _)==null && Restarter.Calls==1,"no automatic retry after notice expires");
        room.CombatState=p.CombatState=new CombatState{RunState=RunSession.State,Players={p}};
        route=new();
        Check(gate.RailOffer(ui,route,out _) is object token && !ReferenceEquals(token,seen) &&
            !gate.RailSend(ui,route,seen,out _) && Restarter.Calls==1,"new battle needs another click");
        foreach(var mode in new[]{"throw","fault","cancel","null","later"}){
            Reset();PilotGuard.InSettings=false;
            var ticket=Offer();
            var failed=new TaskCompletionSource();
            Restarter.Reply=()=>mode switch{
                "throw"=>throw new Exception("test"),
                "fault"=>Task.FromException(new Exception("test")),
                "cancel"=>Task.FromCanceled(new System.Threading.CancellationToken(true)),
                "null"=>null,_=>failed.Task};
            Check(gate.RailSend(ui,route,ticket,out _)==(mode=="later"),"rail failure delivery "+mode);
            if(mode=="later")failed.SetException(new Exception("test"));
            Check(gate.RailOffer(ui,route,out string why)==null && why.Contains("失败"),"rail failure reported "+mode);
            Time.Now+=10000;
            Check(gate.RailOffer(ui,new(),out _)==null && !gate.RailSend(ui,route,ticket,out _) &&
                Restarter.Calls==1,"failed dispatch not repeated "+mode);
        }
        return count;
    }
}
