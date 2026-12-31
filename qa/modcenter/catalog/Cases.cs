using System;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace PrismHUD;

public static class CatalogCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var hud=new Bridge();
        Mod Add(string id,string name,params Assembly[] dlls){
            var mod=new Mod{manifest=new(){id=id,name=name,version="1.2.3",hasDll=dlls.Length>0},
                assemblies=dlls.ToList()};
            ModManager.Mods.Add(mod);
            return mod;
        }
        ModCatalog Scan()=>hud.ReadModCatalog(true);
        ModRow Row(string id)=>Scan().Rows.Single(x=>x.Id==id);
        ModManager.State=ModManagerState.None;
        Check(Scan().Rows.Length==0&&ModManager.Reads==0,"no premature scans");
        ModManager.State=ModManagerState.Initialized;
        foreach(var state in Enum.GetValues<ModLoadState>()){
            if(state!=ModLoadState.Loaded)Add("ignored","ignored").state=state;
        }
        Check(Scan().Rows.Length==0,"only officially loaded");
        var ai=new Sample("AlphaDefectAdvisor");
        var skada=new Sample("DamageMeter");var aux=new Sample("Support");
        var speed=new Sample("SpeedX");var reset=new Sample("QuickRestart");
        var another=new Sample("Unregistered");
        var me=typeof(Bridge).Assembly;
        AppDomain.CurrentDomain.Loaded=[me,ai,skada,speed,reset,aux,another];
        var own=Add("hud","Prism",me);
        own.manifest.version=me.GetName().Version.ToString(3);
        var advisor=Add("a","AI",ai);
        var meter=Add("b","Skada",aux,skada);
        Add("c","SpeedX",speed);Add("d","Restart",reset);
        Add("pack","Resources");
        Add("x","SpeedX",another);
        LinkHealth.Report=new([
            new("AlphaDefectAdvisor","接口匹配","Ctrl+F8 / F9",false),
            new("Skada","按键冲突","F8",true),
            new("SpeedX","版本未核对","—",true),
            new("QuickRestart","接口不符","—",true)],["F8：快捷键重复"]);
        var initial=Scan();
        Check(initial.Rows.Length==7&&initial.Summary.Contains("已加载 7"),"all loaded rows");
        Check(initial.Rows[0] is {Status:"本模组",Problem:false},"self by instance");
        Check(initial.Rows[1].Verified && initial.Rows[1].Detail.Contains("Ctrl+F8"),"live binding");
        Check(initial.Rows[2] is {Status:"按键冲突",Problem:true,Verified:true}&&initial.Conflicts.Length==1,
            "known version and collision");
        Check(initial.Rows[3] is {Status:"版本未核对",Problem:true,Verified:false},"unknown MVID");
        Check(initial.Rows[4].Status=="接口不符"&&!initial.Rows[4].Verified,"broken interface");
        Check(initial.Rows[5].Detail.Contains("资源")&&!initial.Rows[5].Verified,"pck only");
        Check(!initial.Rows[6].Verified&&initial.Rows[6].Status=="未验证","name not identity");
        int reads=ModManager.Reads,links=LinkHealth.Reads;
        Time.Now+=999;
        Check(ReferenceEquals(initial,hud.ReadModCatalog())&&reads==ModManager.Reads&&links==LinkHealth.Reads,"cache");
        var forced=Scan();
        Check(!ReferenceEquals(initial,forced)&&reads+1==ModManager.Reads&&links+1==LinkHealth.Reads,"force refresh");
        Time.Now+=1000;
        var expired=hud.ReadModCatalog();
        Check(!ReferenceEquals(forced,expired),"expiry");
        Time.Now=0;
        Check(!ReferenceEquals(expired,hud.ReadModCatalog()),"clock reset");
        meter.assemblies.Reverse();
        Check(!Row("b").Changed,"order not mistaken for a version");
        var original=skada.Build;
        skada.Build=Guid.NewGuid();
        Check(Row("b") is {Changed:true,Problem:true,Verified:false},"changed dll with same label");
        Check(Row("b").Changed,"change persists across rechecks");
        skada.Build=original;Check(!Row("b").Changed,"restored build");
        advisor.manifest.version="2.0.0";
        Check(Row("a").Changed && Row("a").Detail.Contains("1.2.3 → 2.0.0"),"manifest changed");
        Check(!new Bridge().ReadModCatalog(true).Rows.Single(x=>x.Id=="a").Changed,"per-session baseline");
        advisor.manifest.version="1.2.3";
        var second=Add("A","other");
        Check(Scan().Rows.Where(x=>x.Id is "A" or "a").All(x=>x.Problem&&!x.Verified),"duplicate id");
        second.state=ModLoadState.Disabled;
        Check(Row("a").Verified,"disabled duplicate ignored");
        var shared=Add("shared","also claims AI",ai);
        Check(!Row("shared").Verified&&!Row("a").Verified,"ambiguous owner");
        shared.assemblies=[me];
        Check(Row("shared").Status=="关联不明" && Row("hud").Status=="关联不明","ambiguous self owner");
        shared.state=ModLoadState.Disabled;
        Check(Row("hud").Status=="本模组","own assembly attribution restored");
        Add("fake","AI",new Sample("AlphaDefectAdvisor"));
        Check(!Row("fake").Verified && Row("fake").Problem,"assembly not in process");
        another.Dynamic=true;Check(Row("x").Problem,"dynamic assembly");another.Dynamic=false;
        another.Fail=true;Check(Row("x").Problem && Row("a").Verified,"bad metadata isolated");another.Fail=false;
        Add("missing","No DLL").manifest.hasDll=true;
        Check(Row("missing").Problem,"missing assembly not resource");
        Add("none","").manifest=null;
        Check(Scan().Rows.Last().Problem,"missing manifest");
        Add("safe","a\nb\u202ec");
        Check(Row("safe").Name=="abc","line and direction controls");
        Add("long",new string('a',200));
        Check(Row("long").Name.Length<=129,"limit display work");
        LinkHealth.Fail=true;
        Check(!Row("a").Verified&&Scan().Conflicts.Length==0,"no stale links after failure");
        LinkHealth.Fail=false;ModManager.Fail=true;
        Check(Scan().Rows.Length==0&&Scan().Summary.Contains("失败"),"registry failure not empty success");
        ModManager.Fail=false;
        Check(Row("a").Verified&&hud.Errors>0,"reader recovered");
        var extra=new Sample("BetterExperience"){Supported=true};
        AppDomain.CurrentDomain.Loaded=[..AppDomain.CurrentDomain.Loaded,extra];
        Add("extra","示例",extra);
        Check(Row("extra").Verified && ModFacts.Refreshes>0,"known read interface");
        extra.Supported=false;
        Check(!Row("extra").Verified,"matching name is not enough");
        extra.Supported=true;
        AppDomain.CurrentDomain.Loaded=[..AppDomain.CurrentDomain.Loaded,new Sample("BetterExperience")];
        Check(!Row("extra").Verified,"ambiguous extra interface");
        return n;
    }
}
