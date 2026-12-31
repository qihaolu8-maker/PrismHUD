using System;
using System.Linq;
using Godot;
using DamageMeter.Scripts;
using SpeedX.Scripts;
using QuickRestart.QuickRestartCode;

namespace PrismHUD;

public static class LinkCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);n++;}
        var advisor=new FakeAssembly("AlphaDefectAdvisor",PlayableEnergy.Adapter);
        var skada=new FakeAssembly("DamageMeter",new("b99bb4d7-0da8-41bd-9423-8415bf115224"));
        var speed=new FakeAssembly("SpeedX",new("86d3198a-1ebd-42da-ad84-1f66c7094376"));
        var restart=new FakeAssembly("QuickRestart",new("726d9381-e101-4663-82cf-2131b6ec3fdb"));
        LinkReport Next(string full="F7",string battle="F8"){
            Time.Now+=1000;
            return LinkHealth.Inspect(full,battle);
        }
        AppDomain.CurrentDomain.Loaded=[];
        var report=Next();
        Check(report.Rows.Length==4 && report.Rows[0].Problem && report.Rows.Count(r=>r.Problem)==1,
            "only missing required module is a problem");
        AppDomain.CurrentDomain.Loaded=[advisor];
        report=Next();
        Check(report.Rows.All(r=>!r.Problem)&&report.Conflicts.Length==0,"optional modules absent");
        Check(report.Rows[0].Keys=="F7 / F8","actual caller bindings");
        AppDomain.CurrentDomain.Loaded=[restart,speed,skada,advisor];
        InputHandler.ToggleKey=Key.F7;
        report=Next();
        Check(report.Conflicts.SequenceEqual(new[]{"F7：全程接管 / Skada 显示"}),"common collision");
        Check(report.Rows[0].Problem&&report.Rows[1].Problem&&!report.Rows[2].Problem&&!report.Rows[3].Problem,
            "only participants highlighted");
        Check(report.Rows[2].Keys=="F9"&&report.Rows[3].Keys=="R","optional keys");
        Check(TurboSettings.Reads==0,"ignore disabled shortcut");
        int reads=AppDomain.CurrentDomain.Reads;
        for(int i=0;i<999;i++){
            Time.Now++;
            if(!ReferenceEquals(report,LinkHealth.Inspect("F10","F11")))throw new Exception("early scan");
        }
        Check(reads==AppDomain.CurrentDomain.Reads,"one-second throttle");
        Time.Now++;
        report=LinkHealth.Inspect("F10","F11");
        Check(report.Conflicts.Length==0&&AppDomain.CurrentDomain.Reads==reads+1,"rebind clears cached conflict");
        Check(Next("Ctrl+F7","F8").Conflicts.Length==0,"modifiers matter");
        Check(Next(" f7 ","F8").Conflicts.Length==1,"key spelling");
        TurboSettings.QuickPlayEnabled=true;
        Check(Next("Space","F8").Conflicts.Single().Contains("快速出牌"),"quick play");
        InputHandler.RecoverWindowsKey=Key.F8;
        TurboSettings.SpeedDirectKey=Key.F7;
        TurboSettings.HitStopDirectKey=Key.F9;
        TurboSettings.AutoEndDirectKey=Key.R;
        report=Next();
        Check(report.Conflicts.Length==4&&report.Rows.All(r=>r.Problem),"all modules detect overlapping keys");
        Check(report.Conflicts[0].Contains("Skada 显示 / 速度切换")&&report.Conflicts[1].Contains("找回"),
            "group related actions");
        Check(report.Conflicts.Any(s=>s.Contains("自动结束 / 重启房间")),"unrelated to advisor");
        Config.HoldDur=-1;InputHandler.ToggleKey=Key.None;InputHandler.RecoverWindowsKey=Key.Unknown;
        report=Next("None","—");
        Check(report.Conflicts.Length==1&&report.Conflicts[0].Contains("加速菜单 / 顿帧切换"),
            "within-module conflict while ignoring unbound");
        Check(report.Rows[1].Keys=="—"&&report.Rows[3].Keys=="—","unbound keys not displayed");
        Config.HoldDur=2000;TurboSettings.MenuKey=Key.R;TurboSettings.Fail=true;
        report=Next("F11","F11");
        Check(report.Rows[2].Problem && report.Rows[2].Keys=="—" && report.Conflicts.Length==1 &&
            report.Conflicts[0]=="F11：全程接管 / 战斗接管","failed getter cannot leak partial bindings");
        TurboSettings.Fail=false;
        foreach(var module in new[]{advisor,skada,speed,restart}){
            var id=module.Id;module.Id=Guid.Empty;
            int before=module.TypesRead;
            report=Next("F12","F10");
            Check(!report.Rows.First(r=>r.Name==(module==skada?"Skada":module.GetName().Name)).Status.Contains("匹配") &&
                before==module.TypesRead,"reject unknown build "+module.GetName());
            module.Id=id;
        }
        AppDomain.CurrentDomain.Loaded=[advisor,skada,speed,speed,restart];
        Check(Next().Rows[2].Status=="重复加载","duplicate assembly");
        speed.Dynamic=true;
        Check(!Next().Rows[2].Problem,"dynamic assembly skipped");
        speed.Dynamic=false;
        AppDomain.CurrentDomain.Loaded=[advisor,skada,speed,restart];
        restart.Missing="QuickRestart.QuickRestartCode.Config";
        speed.Incomplete="SpeedX.Scripts.TurboMenu";
        skada.Incomplete="DamageMeter.Networking.LogicalClient";
        advisor.Incomplete="AlphaDefectAdvisor.Controller";
        report=Next();
        Check(report.Rows.All(r=>r.Problem&&r.Status=="接口不符")&&report.Conflicts.Length==0,
            "missing API cannot be marked healthy");
        Check(Writes.Count==0,"never read unrelated settings or trigger actions");
        return n;
    }
}
