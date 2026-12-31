using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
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
            NModalContainer.Instance.OpenModal=null;SaveManager.Instance.CurrentRunSaveTask=null;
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

        void Deny(string why,Action change){
            Reset();
            Check(gate.Arm(ui),"initial state: "+why);
            Time.Now+=500;change();
            Check(!gate.Confirm(ui) && !gate.Read(ui).Armed && !gate.Confirm(ui) && Restarter.Calls==0,why);
        }
        Deny("outside hub",()=>PilotGuard.InSettings=false);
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
        return count;
    }
}
