using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed record CompassTurn(Threat Hit,StyleComparison Options,int? Lead,string Message,int Reserve=0,bool NoPotions=false);

internal sealed partial class Bridge
{
    internal CompassTurn Plans;
}

internal sealed partial class View
{
    int compassTab;
    ulong compassNext;
    AttemptDiff attempt;
    PilotDiagnosis diagnosis;
    bool auditOpen;
    bool planNoPotions;
    int planReserve;
    bool horizonMode;
    Horizon horizon;
    bool robustMode;
    Robust robust;
    bool finishMode;
    FinishSearch finish;
    DreadFacts dread;
    static readonly string[] compassNames={"打法对比","换线对照","接管诊断","营火复盘","商店","恐惧模式"};
    static readonly string[] shortCompass={"打法","换线","诊断","营火","商店","恐惧"};
    static readonly int[] compassIds={311,312,313,315,372,420};
    void ClearCompass(){
        ResetFinish();finishMode=false;
        ResetRobust();robustMode=false;
        ResetHorizon();horizon=null;horizonMode=false;
        ResetPlans();ResetDiff();
        ResetTrade();ResetDread();dread=null;
        ResetCamps();planReserve=0;planNoPotions=false;
        b.DropCompass();attempt=null;diagnosis=null;auditOpen=false;compassNext=0;
    }
    void OpenCompass(){
        compassTab=b.InCombat?0:CurrentScene is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false}?4:2;
        ShowPage(Page.Compass);
    }
    void UpdateCompass(ulong now){
        if(page!=Page.Compass)return;
        if(compassTab==0){
            if(finishMode)finish=b.ReadFinishPreview(now);
            else if(robustMode)robust=b.ReadRobust(now,robustReserve,robustNoPotions);
            else if(horizonMode)horizon=b.ReadHorizon(now);
            else b.ReadComparison(now,planReserve,planNoPotions);
            return;
        }
        if(compassTab==3){UpdateCamps(now);return;}
        if(compassTab==4){UpdateTrade(now);return;}
        if(compassTab==5){
            if(!b.Solo || PilotGuard.Moving){dread=null;board=null;compassNext=0;return;}
            if(!b.InCombat || b.AwaitingScreen || b.Thinking || b.UnsafeSave)board=null;
            if(now>=compassNext){
                compassNext=now+150;
                dread=b.ReadDread();
                board=compareDread && dread is {Uncertain:false,Boss:false} && b.InCombat &&
                    !b.AwaitingScreen && !b.Thinking && !b.UnsafeSave?b.ReadDreadBoard(now):null;
            }
            return;
        }
        if(compassTab==1 && (!b.InCombat || !b.Solo || PilotGuard.Moving)){
            attempt=null;ResetDiff();return;
        }
        if(now<compassNext)return;
        compassNext=now+350;
        if(compassTab==1)attempt=b.ReadAttemptDiff();
        else diagnosis=b.ReadPilotDiagnosis();
    }
    void CompassPress(int id){
        int tab=Array.IndexOf(compassIds,id);
        if(tab>=0){
            if(compassTab!=tab){ClearCompass();compassTab=tab;}
        }else if(compassTab==3)CampPress(id);
        else if(compassTab==4)TradePress(id);
        else if(compassTab==5)DreadPress(id);
        else if(compassTab==0 && finishMode)FinishPress(id);
        else if(compassTab==0 && robustMode && id==526){
            robust=robustSource=null;finishMode=true;
        }else if(compassTab==0 && robustMode)RobustPress(id);
        else if(compassTab==0 && horizonMode && id==480){
            robustMode=true;horizon=null;ResetHorizon(keepPressure:true);
        }else if(compassTab==0 && id is 450 or 451){
            if(horizonMode!=(id==451)){
                ResetHorizon();ResetPlans();horizon=null;
                horizonMode=id==451;
            }
        }else if(compassTab==0 && horizonMode)HorizonPress(id);
        else if(compassTab==0 && id is 338 or 339 or 346 or 347){
            if(id==338)planNoPotions=!planNoPotions;
            else planReserve=id==339?0:id-345;
            if(b.Plans?.Reserve!=planReserve || b.Plans.NoPotions!=planNoPotions){
                ResetPlans();b.DropCompass();
            }
        }else if(compassTab==0 && id is >=330 and <=359)PlanPress(id);
        else if(compassTab==1 && id is >=360 and <=371)DiffPress(id);
        else if(compassTab==2 && id==314)compassNext=0;
        else if(compassTab==2 && id is 520 or 521)auditOpen=id==520;
        Surface.QueueRedraw();
    }
    void DrawCompass(){
        float w=(W-32-6*(compassNames.Length-1))/compassNames.Length;
        for(int i=0;i<compassNames.Length;i++)
            Chip(compassIds[i],new R(16+i*(w+6),110,w,39),w<70?shortCompass[i]:compassNames[i],
                i==compassTab,compassNames[i],i==5&&b.Forecast.InDread?Amber:null);
        if(compassTab==0 && finishMode)DrawFinish();
        else if(compassTab==0 && robustMode)DrawRobust();
        else if(compassTab==0 && horizonMode){
            Chip(450,new R(16,165,SlimPlan?98:120,33),"‹ 本回合",false,"返回单回合对比，保留本页预算。");
            float entry=SlimPlan?96:132;
            Text(SlimPlan?"两回合推演":"两回合推演 · 独立试算",SlimPlan?124:150,181,W-entry-(SlimPlan?146:172),16,Mint,heavy);
            Chip(480,new R(W-entry-16,165,entry,33),"稳健首步 ›",false,
                "对比每个首步在三档压力下的余血、输出与用药。单独设置预算，不改变接管。",Mint);
            DrawHorizon();
        }else if(compassTab==0)DrawCompassPlans();
        else if(compassTab==1)DrawCompassDiff();
        else if(compassTab==2)DrawDiagnosis();
        else if(compassTab==3)DrawCamps();
        else if(compassTab==4)DrawTrade();
        else DrawDread();
    }
    void DrawDiagnosis(){
        var report=diagnosis??PilotDiagnosis.Unavailable();
        if(auditOpen){DrawAudit(report);return;}
        var tone=report.Warning?Amber:Mint;
        Box(new R(16,165,W-32,79),new("0C2131"),Edge,7);
        Rect(16,175,4,59,tone);
        Text(report.Headline,31,188,W-154,18,tone,heavy);
        Chip(314,new R(W-122,173,95,30),"重新核对",false,"刷新本页，不启动接管。");
        Text(report.Advice,31,221,W-62,15,White);
        float half=(W-38)/2;
        for(int i=0;i<2;i++){
            float x=16+i*(half+6);
            Box(new R(x,254,half,36),new("11293A"),Edge,5);
            Text(i==0?report.Full:report.Battle,x+7,272,half-14,14,i==0?Mint:Sky,heavy,HorizontalAlignment.Center);
        }
        for(int i=0;i<report.Rows.Length && i<6;i++){
            var row=report.Rows[i];float y=302+i*58;
            var ink=row.Level switch{
                PilotLevel.Ready=>Mint,PilotLevel.Info=>Sky,PilotLevel.Stop=>Red,_=>Amber};
            string status=row.Level switch{
                PilotLevel.Ready=>"正常",PilotLevel.Info=>"信息",PilotLevel.Stop=>"受限",PilotLevel.Review=>"确认",_=>"等待"};
            var area=new R(16,y,W-32,53);
            Box(area,new(i%2==0?"0C1E2C":"0A1927"),new("19364A"),4);
            Rect(16,y+5,3,43,ink);
            Text(row.Label,28,y+16,68,15,White,heavy);
            Text(status,28,y+37,68,13,ink);
            Text(row.Detail,103,y+16,W-134,15,ink,heavy);
            Text(row.Next,103,y+37,W-134,14,Muted);
            areas[320+i]=area;hints[320+i]=row.Label+" · "+row.Detail+"\n"+row.Next;
        }
        Rect(17,657,W-34,1,Edge);
        Text("上次暂停",19,677,76,15,Sky,heavy);
        Text(report.LastPause,98,677,W-116,14,White);
        areas[326]=new(16,660,W-32,32);hints[326]="历史提示，不代表当前故障。\n"+report.LastPause;
        Text(W<480?"关闭后手动恢复接管":"中枢打开时暂停接管 · 关闭后按需手动开启",17,710,W-162,14,Muted);
        Chip(520,new R(W-136,694,120,32),"出牌复盘 ›",false,"只统计与游戏出牌记录匹配的调整，不是放行次数。",Mint);
    }
    void DrawAudit(PilotDiagnosis report){
        var log=b.Audit;
        bool slim=W<490;
        Chip(521,new R(16,163,104,32),"‹ 接管诊断");
        Text("出牌复盘",134,179,W-150,18,Mint,heavy);
        float w=(W-44)/3;
        void Stat(int col,string label,string value,Color tone){
            float x=16+col*(w+6);
            Box(new R(x,205,w,56),new("0C2230"),Edge,6);
            Text(label,x+3,219,w-6,13,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+3,243,w-6,19,tone,heavy,HorizontalAlignment.Center);
        }
        Stat(0,"已匹配改牌",log.Changed+" 次",White);
        Stat(1,"稳健首步",log.RobustCount+" 次",Sky);
        Stat(2,slim?"预计增益":"预计最差余血增益","+"+log.Gain+" 血",Mint);
        Text($"稳健推演 {log.Searches}   ·   复用 {log.Reused}   ·   提交复核 {log.Rechecks}",17,280,W-34,14,Sky);
        if(log.Rows.Count==0){
            Text("暂无匹配的改牌",16,409,W-32,19,White,heavy,HorizontalAlignment.Center);
            Text("仅放行、取消或未出牌不计入",16,441,W-32,14,Muted,sans,HorizontalAlignment.Center);
        }
        for(int i=0;i<log.Rows.Count;i++){
            var row=log.Rows[i];var d=row.Detail;
            float y=300+76*i;
            var box=new R(16,y,W-32,70);
            Box(box,new("0B1F2E"),Edge,5);
            Text($"第 {d.Floor} 层 · 回合 {d.Turn} · "+(row.Full?"全程":"战斗"),26,y+14,W-136,13,Muted);
            Text(row.Robust?$"预计 +{row.Gain} 血":"已出牌",W-116,y+14,90,14,row.Robust?Mint:Sky,heavy,HorizontalAlignment.Right);
            float col=(W-84)/2;
            Text(d.Original,26,y+34,col,15,White);
            Text("→",W/2-12,y+34,24,15,Muted,sans,HorizontalAlignment.Center);
            Text(d.Action,W/2+16,y+34,col,15,Mint,heavy);
            Text(d.Why,26,y+55,W-52,13,Sky);
            areas[522+i]=box;hints[522+i]="模型 · "+d.Original+"\n实际 · "+d.Action+"\n"+d.Why;
        }
        Rect(16,606,W-32,1,Edge);
        Text("上次暂停 · "+report.LastPause,18,627,W-36,14,Amber);
        Text(TempoLog.Recovery(report.LastPause),18,652,W-36,15,White,heavy);
        Text("本次会话 · 最近四次改牌 · 不会自动恢复",16,684,W-32,14,Muted,sans,HorizontalAlignment.Center);
        Text("增益为各次稳健试算差值之和，不是实得生命",16,708,W-32,13,Muted,sans,HorizontalAlignment.Center);
    }
}
