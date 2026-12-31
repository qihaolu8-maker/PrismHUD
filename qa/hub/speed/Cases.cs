using System;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using SpeedX.Scripts;
using Sts2Headless;

namespace PrismHUD;

public static class SpeedCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var b=new Bridge();
        var panel=new SpeedPanel();
        var domain=AppDomain.CurrentDomain;
        var mod=new AppDomain();
        var menu=TurboMenu.Instance;
        Check(!panel.Read(b).Ready && !panel.Open(b),"missing mod");
        domain.Modules=[new(){ModuleVersionId=Guid.Empty}];
        Check(panel.Read(b) is {Ready:false,Shortcut:"—"} && !panel.Open(b),"wrong build");
        domain.Modules=[mod,mod];
        Check(!panel.Read(b).Ready,"ambiguous modules");
        domain.Modules=[mod];
        mod.Missing="SpeedX.Scripts.TurboMenu";
        Check(panel.Read(b) is {Ready:false,Shortcut:"F10"},"missing menu API keeps real key");
        mod.Missing=null;
        TurboMenu.Instance=null;
        Check(panel.Read(b) is {Ready:false,Shortcut:"F10"},"missing instance");
        TurboMenu.Instance=menu;
        TurboSettings.Enabled=false;
        Check(panel.Read(b) is {Ready:true,Caption:"已关闭"},"disabled speed can open settings");
        TurboSettings.Enabled=true;TurboSettings.Shortcut=Key.None;
        Check(panel.Read(b).Shortcut=="未绑定","unbound key never presented as F9");
        TurboSettings.Shortcut=Key.F10;
        TurboSettings.Multiplier=float.NaN;
        Check(!panel.Read(b).Ready,"non-finite multiplier");
        TurboSettings.Multiplier=2.5f;
        Check(panel.Read(b) is {Ready:true,Caption:"已启用 · 2.5×",Shortcut:"F10"} && menu.Calls==0,
            "actual multiplier and remapped key, display is read only");
        TurboSettings.Fail=true;
        Check(panel.Read(b) is {Ready:false,Shortcut:"F10"} && !panel.Open(b) && b.Errors>0,
            "getter failure clears opportunity");
        TurboSettings.Fail=false;

        void Refuse(Action change,Action restore,string reason){
            if(!panel.Read(b).Ready)throw new Exception("bad fixture before "+reason);
            change();
            Check(!panel.Open(b) && menu.Calls==0,reason);
            restore();
        }
        var run=RunManager.Instance;
        var screen=ActiveScreenContext.Instance;
        var modal=NModalContainer.Instance;
        foreach(var type in new[]{NetGameType.Host,NetGameType.Client,NetGameType.Replay})
            Refuse(()=>run.NetService.Type=type,()=>run.NetService.Type=NetGameType.Singleplayer,type.ToString());
        Refuse(()=>b.Solo=false,()=>b.Solo=true,"solo flag");
        Refuse(()=>run.IsGameOver=true,()=>run.IsGameOver=false,"game ended");
        Refuse(()=>RunSession.State.Players.Add(1),()=>RunSession.State.Players.Remove(1),"second player");
        Refuse(()=>RunSession.State.CurrentRoom=null,()=>RunSession.State.CurrentRoom=new(),"room left");
        Refuse(()=>run.NetService.IsGameLoading=true,()=>run.NetService.IsGameLoading=false,"game loading");
        Refuse(()=>PilotGuard.Moving=true,()=>PilotGuard.Moving=false,"transition");
        Refuse(()=>PilotGuard.InSettings=true,()=>PilotGuard.InSettings=false,"hub still open");
        Refuse(()=>PilotGuard.Confirmation.Waiting=true,()=>PilotGuard.Confirmation.Waiting=false,"pending consent");
        Refuse(()=>PilotGuard.Failed=true,()=>PilotGuard.Failed=false,"guard failure");
        Refuse(()=>b.Driving=true,()=>b.Driving=false,"pilot");
        Refuse(()=>b.SaveProblem=true,()=>b.SaveProblem=false,"save warning");
        Refuse(()=>b.NativeRequired=true,()=>b.NativeRequired=false,"native warning");
        Refuse(()=>modal.OpenModal=new(),()=>modal.OpenModal=null,"different modal");
        Refuse(()=>screen.Current=new(),()=>{},"screen replaced");
        Refuse(()=>menu.Valid=false,()=>menu.Valid=true,"freed menu");
        Refuse(()=>menu.Root.Queued=true,()=>menu.Root.Queued=false,"queued for deletion");
        Refuse(()=>menu.Root.Inside=false,()=>menu.Root.Inside=true,"orphan");
        Refuse(()=>menu.Root.Parent=new(),()=>menu.Root.Parent=menu,"unrelated subtree");
        Refuse(()=>menu.Root.Visible=true,()=>menu.Root.Visible=false,"visible menu");
        Refuse(()=>menu.OpenFlag(true),()=>menu.OpenFlag(false),"opening in progress");
        Refuse(menu.Replace,()=>{},"root rebuilt");
        var other=new TurboMenu();
        Refuse(()=>TurboMenu.Instance=other,()=>TurboMenu.Instance=menu,"menu replaced");
        Check(other.Calls==0 && !panel.Open(b),"do not toggle replacement or replay refused click");
        menu.Ignore=true;
        Check(panel.Read(b).Ready && !panel.Open(b) && menu.Calls==1,"no false success");
        menu.Ignore=false;menu.Fail=true;
        Check(panel.Read(b).Ready && !panel.Open(b) && !panel.Open(b) && menu.Calls==2,"no retry on exception");
        menu.Fail=false;PilotGuard.InSettings=true;
        Check(panel.Read(b).Ready,"can inspect while hub open");
        PilotGuard.InSettings=false;
        Check(panel.Open(b) && menu.Root.Visible && menu.Calls==3,"one explicit open");
        Check(!panel.Open(b) && !panel.Read(b).Ready && menu.Calls==3 && menu.Root.Visible,"never toggle closed");
        return n;
    }
}
