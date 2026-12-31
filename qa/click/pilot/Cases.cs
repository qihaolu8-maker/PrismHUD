using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

public static class RailCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);n++;}
        var screen=ActiveScreenContext.Instance;
        var b=new Bridge();
        var m=RunManager.Instance;
        var cm=CombatManager.Instance;
        var battle=NCombatRoom.Instance;
        var room=new CombatRoom();
        Player p=null;
        void Reset(){
            b=PilotGuard.Active=new();
            m=RunManager.Instance=new();
            cm=CombatManager.Instance=new();
            battle=NCombatRoom.Instance=new();
            screen.Current=battle;
            room=new CombatRoom();
            p=new Player{CombatState=room.CombatState};
            RunSession.State=new RunState{CurrentRoom=room,Players=[p]};
            NDevConsole.IsConsoleVisible=NTargetManager.Instance.IsInSelection=false;
            NRun.Instance=new();
            NModalContainer.Instance.OpenModal=null;
            PilotGuard.InSettings=PilotGuard.Moving=PilotGuard.Watch.Waiting=PilotGuard.Confirmation.Waiting=false;
            SaveManager.Instance=new();
        }
        Reset();
        Check(b.RailPermit(-1)==null&&b.RailPermit(2)==null&&!b.RailAct(default),"invalid mode");
        foreach(int i in new[]{0,1}){
            Reset();
            var start=b.RailPermit(i).Value;
            Check(!start.Stop && b.RailAct(start) && b.Starts==1 && b.Driving && b.FullActive==(i==0),"start");
            Check(!b.RailAct(start)&&b.Starts==1&&b.Stops==0,"stale start cannot toggle off");
            Check(b.RailPermit(1-i)==null,"cannot switch pilots");
            var stop=b.RailPermit(i).Value;
            b.Ready=b.Usable=false;cm.IsEnemyTurnStarted=b.SaveProblem=b.Thinking=true;
            Check(stop.Stop && b.RailAct(stop) && !b.Driving && b.Stops==1,"stop remains possible during risk");
            Check(!b.RailAct(stop)&&b.Starts==1&&b.Stops==1,"stale stop cannot toggle on");
            Reset();
            b.Refuse=true;
            Check(!b.RailAct(b.RailPermit(i).Value)&&b.Starts==1,"upstream rejection is final");
            b.Driving=true;b.FullActive=b.Full=i==0;b.Combat=i==1;
            Check(!b.RailAct(b.RailPermit(i).Value)&&b.Stops==1&&b.Driving,"unconfirmed stop is not success");
        }
        Reset();
        b.Driving=b.FullActive=b.Full=true;
        var old=b.RailPermit(0).Value;
        b.FullActive=b.Full=false;b.Combat=true;
        Check(!b.RailAct(old)&&b.Driving&&b.Stops==0,"previous full stop cannot stop a different pilot");
        Reset();
        for(int i=0;i<100;i++){b.RailPermit(0);b.RailPermit(1);}
        Check(b.Starts==0 && b.Stops==0&&!b.Driving,"paint does not trigger or stop control");
        void Refuse(Action change,string name){
            Reset();
            var first=b.RailPermit(0).Value;var second=b.RailPermit(1).Value;
            change();
            Check(!b.RailAct(first)&&!b.RailAct(second)&&b.Starts==0&&b.Stops==0,name);
        }
        Refuse(()=>b.Layer.Visible=false,"hidden");
        Refuse(()=>b.Layer.Focused=false,"alt-tab");
        Refuse(()=>b.Layer.FocusOwner=new LineEdit(),"line edit");
        Refuse(()=>b.Layer.FocusOwner=new TextEdit(),"text edit");
        Refuse(()=>NDevConsole.IsConsoleVisible=true,"console");
        Refuse(()=>NModalContainer.Instance.OpenModal=new object(),"modal");
        Refuse(()=>b.Ready=false,"policy");
        Refuse(()=>b.Usable=false,"guard");
        Refuse(()=>b.AnalysisEnabled=false,"analysis off");
        Refuse(()=>b.Solo=false,"not solo");
        Refuse(()=>m.Type=NetGameType.Multiplayer,"net type");
        Refuse(()=>RunSession.State.Players.Add(new Player()),"another player");
        Refuse(()=>RunSession.State.CurrentRoom=new object(),"room");
        Refuse(()=>RunSession.State=null,"between runs");
        Refuse(()=>NRun.Instance=null,"run node absent");
        Refuse(()=>RunSession.State=new(){CurrentRoom=room,Players=[p]},"new run");
        Refuse(()=>RunSession.State.Players[0]=new Player{CombatState=p.CombatState},"actor");
        Refuse(()=>p.TurnNumber++,"turn");
        Refuse(()=>p.Phase=PlayerTurnPhase.Other,"other phase");
        Refuse(()=>p.IsAlive=false,"dead");
        Refuse(()=>p.CombatState=new CombatState(),"battle");
        Refuse(()=>p.CombatState.CurrentSide=CombatSide.Enemy,"enemy");
        Refuse(()=>battle.Hidden=true,"hidden screen");
        Refuse(()=>battle.Queued=true,"queued screen");
        Refuse(()=>screen.Current=new CanvasItem(),"unknown screen");
        Refuse(()=>battle.InCardPlay=true,"drag");
        Refuse(()=>battle.IsInCardSelection=true,"selection");
        Refuse(()=>NTargetManager.Instance.IsInSelection=true,"target");
        Refuse(()=>m.IsRunning=true,"executor");
        Refuse(()=>m.IsEmpty=false,"queue");
        Refuse(()=>m.IsPaused=true,"paused run");
        Refuse(()=>m.IsGameOver=true,"game over");
        Refuse(()=>m.IsCleaningUp=true,"cleanup");
        Refuse(()=>m.HasRunEnded=true,"run ended");
        Refuse(()=>m.IsChangingRooms=true,"transition");
        Refuse(()=>m.IsGameLoading=true,"loading");
        Refuse(()=>cm.IsPaused=true,"paused combat");
        Refuse(()=>cm.IsStarting=true,"starting combat");
        Refuse(()=>cm.IsOverOrEnding=true,"ending");
        Refuse(()=>cm.PlayerActionsDisabled=true,"input locked");
        Refuse(()=>cm.IsEnemyTurnStarted=true,"enemy started");
        Refuse(()=>cm.EndingPlayerTurnPhaseOne=true,"ending phase one");
        Refuse(()=>cm.EndingPlayerTurnPhaseTwo=true,"ending phase two");
        Refuse(()=>b.SaveProblem=true,"save warning");
        Refuse(()=>SaveManager.Instance.CurrentRunSaveTask=new TaskCompletionSource().Task,"saving");
        Refuse(()=>SaveManager.Instance.CurrentRunSaveTask=Task.FromException(new Exception()),"save error");
        Refuse(()=>b.AwaitingScreen=true,"unstable");
        Refuse(()=>b.Thinking=true,"inference");
        Refuse(()=>b.ModelLoading=true,"model loading");
        Refuse(()=>PilotGuard.Confirmation.Waiting=true,"consent");
        Refuse(()=>PilotGuard.InSettings=true,"settings");
        Refuse(()=>PilotGuard.Moving=true,"transition");
        Refuse(()=>PilotGuard.Watch.Waiting=true,"missing observation");
        Refuse(()=>b.FullActive=b.Driving=true,"actual pilot changed before next draw");
        Refuse(()=>b.Combat=true,"stale combat flag");
        Refuse(()=>b.settings[0]=(int)Key.F9,"changed settings");
        Refuse(()=>b.settings[0]=b.chords[0]=b.chords[1],"ambiguous key");
        Reset();
        var clicked=b.RailPermit(0).Value;
        b.settings[0]=b.chords[0]=(int)Key.F9|(int)KeyModifierMask.MaskShift;
        Check(!b.RailAct(clicked)&&b.Starts==0,"updated shortcut after press");
        Check(b.RailAct(b.RailPermit(0).Value)&&b.Starts==1,"custom modifier key");
        foreach(var k in new[]{0,(int)Key.Unknown,(int)Key.Shift,(int)KeyModifierMask.MaskCtrl,unchecked((int)0x80000001)}){
            Reset();b.settings[0]=b.chords[0]=k;
            Check(b.RailPermit(0)==null,"unusable key");
        }
        Reset();cm.IsInProgress=b.InCombat=false;p.CombatState=null;
        RunSession.State.CurrentRoom=new object();
        foreach(var node in new CanvasItem[]{new NMapScreen(),new NEventRoom(),new NRewardsScreen(),
            new NMerchantRoom(),new NMerchantInventory(),new NRestSiteRoom(),new NTreasureRoom()}){
            screen.Current=node;
            Check(b.RailPermit(0) is {Stop:false} && b.RailPermit(1)==null,"only full outside combat");
        }
        foreach(var node in new CanvasItem[]{new NMapScreen{IsTravelEnabled=false},new NMapScreen{IsDebugTravelEnabled=true},
            new NRewardsScreen{IsComplete=true},new NMerchantInventory{IsOpen=false},new CanvasItem()}){
            screen.Current=node;
            Check(b.RailPermit(0)==null && b.RailPermit(1)==null,"unsupported state");
        }
        return n;
    }
}
