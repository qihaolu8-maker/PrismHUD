using System;
using System.Linq;

namespace PrismHUD;
public static class DiagnosisCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var hit=new Threat(40,70,6,2,12,2,2,0,true){Turn=4};
        var ready=new PilotFacts{Session=PilotSession.Ready,Storage=PilotStorage.Clear,Ready=true,
            Analysis=true,Guard=true,FullKey="F7",BattleKey="F8",Desk=true,Mode=Preset.Auto,
            ActionRule=Rule.Auto,Action=Channel.Battle,InCombat=true,Acting=true,Forecast=hit,Loaded=true};
        PilotDiagnosis Read(PilotFacts f)=>PilotDiagnosis.From(f);
        var idle=Read(ready);
        Check(!idle.Warning && idle.Headline=="未发现持续阻塞" && idle.Advice.Contains("关闭中枢"),"desk is not a failed guard");
        Check(idle.Rows.Length==6 && idle.Rows.All(x=>x.Next.Length>0 && x.Detail.Length>0),"all checks and next actions");
        var history=Read(ready with{Previous="先前危险"});
        Check(history.LastPause=="先前危险" && history.Headline==idle.Headline &&
            history.Rows.SequenceEqual(idle.Rows),"history never used as live evidence");
        Check(Read(ready with{Previous="打开控制中心，接管已暂停"}).LastPause=="暂无记录","ignore desk's own message");
        var keys=Read(ready with{FullKey="Ctrl+K",BattleKey="F4",InCombat=false});
        Check(keys.Full.Contains("Ctrl+K") && keys.Battle.Contains("F4") && keys.Battle.Contains("仅战斗内"),"custom keys, outside combat");
        Check(Read(ready with{Desk=false,Full=true,Combat=true}).Full.Contains("接管中") &&
            !Read(ready with{Desk=false,Full=true,Combat=true}).Battle.Contains("接管中"),"one active mode");
        Check(Read(ready with{Combat=true,Desk=false}).Battle.Contains("接管中"),"F8 active");
        Check(Read(ready with{Ready=false}).Headline.Contains("保护未就绪"),"adapter disabled");
        Check(Read(ready with{Analysis=false}).Headline.Contains("分析已关闭"),"analysis disabled");
        Check(Read(ready with{NativeAlert=true}).Rows[1].Level==PilotLevel.Review,"native UI");
        Check(Read(ready with{Manual=true}).Headline.Contains("手动"),"manual scene");
        Check(Read(ready with{Consent=true}).Headline.Contains("确认"),"pending consent");
        foreach(var mode in new[]{Preset.Assist,Preset.Learn})
            Check(Read(ready with{Mode=mode}).Rows[1].Level==PilotLevel.Stop,"no-drive policy");
        Check(Read(ready with{Action=Channel.Camp,ActionRule=Rule.Manual}).Headline.Contains("营火操作"),"manual camp");
        Check(!Read(ready with{Action=Channel.Potion,ActionRule=Rule.Ask}).Warning,"ask policy isn't an open prompt");
        foreach(var input in Enum.GetValues<PilotInput>().Where(i=>i!=PilotInput.Clear))
            Check(Read(ready with{Input=input}).Rows[2].Level!=PilotLevel.Ready,"input "+input);
        Check(Read(ready with{FullKey=""}).Headline.Contains("未绑定"),"unbound");
        Check(Read(ready with{FullKey="F8"}).Headline.Contains("相同"),"same chord");
        Check(Read(ready with{Collision="F7：全程 / Skada"}).Rows[2].Detail.Contains("Skada"),"collision is explained");
        Check(Read(ready with{KeysUnknown=true}).Rows[2].Level==PilotLevel.Info,"unverified bindings");
        foreach(var state in new[]{PilotSession.Missing,PilotSession.Network,PilotSession.Transition,PilotSession.Finished})
            Check(Read(ready with{Session=state}).Rows[0].Level!=PilotLevel.Ready,"session "+state);
        foreach(var save in new[]{PilotStorage.Failed,PilotStorage.Conflict}){
            var f=Read(ready with{Session=PilotSession.Network,Storage=save,Collision="F7",Loading=true,Consent=true});
            Check(f.Warning && f.Headline==f.Rows[3].Detail,"save outranks other conditions");
        }
        Check(Read(ready with{Storage=PilotStorage.Saving}).Rows[3].Level==PilotLevel.Wait,"save running");
        Check(Read(ready with{Storage=PilotStorage.Unavailable}).Rows[3].Level==PilotLevel.Wait,"save API unavailable");
        Check(Read(ready with{Loading=true,Thinking=true,WaitMs=7200}).Headline.Contains("初始化 · 7.2"),"loading before inference");
        Check(Read(ready with{Thinking=true,WaitMs=400}).Headline.Contains("推理中 · 0.4"),"inference clock");
        Check(Read(ready with{Reading=true}).Rows[4].Level==PilotLevel.Wait,"screen recovery");
        Check(!Read(ready with{Loaded=false,Worker=false}).Warning,"on-demand worker not an error");
        Check(Read(ready with{ModelCheckFailed=true}).Rows[4].Detail.StartsWith("上次"),"model check not a live error");
        var lethal=ready with{Forecast=hit with{Incoming=46},End=true,Collision="F7",Thinking=true};
        Check(Read(lethal).Headline.Contains("致命") && !Read(lethal).Headline.Contains("已暂停"),"risk not a fabricated stop");
        Check(Read(lethal with{Stopped=2}).Battle.Contains("保护暂停"),"actual stop");
        Check(Read(ready with{Stopped=1}).Headline.Contains("已更新"),"risk was resolved");
        Check(Read(lethal with{Acting=false}).Rows[5].Level==PilotLevel.Wait,"old forecast at turn transition");
        var hidden=ready with{Forecast=hit with{Unreadable=1},End=true};
        Check(Read(hidden).Headline.Contains("未核实"),"unknown is not zero");
        Check(Read(hidden with{Guard=false}).Advice.Contains("已关"),"disabled optional guard");
        Check(Read(hidden with{CheckingIntent=true}).Rows[5].Level==PilotLevel.Wait,"bounded re-read");
        Check(Read(ready with{SelfHit="污浊药水"}).Advice=="污浊药水","protect against self hit");
        Check(PilotDiagnosis.Unavailable() is {Warning:true,Rows.Length:6},"missing data never ready");
        return n;
    }
}
