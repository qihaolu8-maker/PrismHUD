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
    bool planNoPotions;
    int planReserve;
    bool horizonMode;
    Horizon horizon;
    bool robustMode;
    Robust robust;
    DreadFacts dread;
    static readonly string[] compassNames={"打法对比","换线对照","接管诊断","营火复盘","商店","恐惧模式"};
    static readonly string[] shortCompass={"打法","换线","诊断","营火","商店","恐惧"};
    static readonly int[] compassIds={311,312,313,315,372,420};
    void ClearCompass(){
        ResetRobust();robustMode=false;
        ResetHorizon();horizon=null;horizonMode=false;
        ResetPlans();ResetDiff();
        ResetTrade();ResetDread();dread=null;
        ResetCamps();planReserve=0;planNoPotions=false;
        b.DropCompass();attempt=null;diagnosis=null;compassNext=0;
    }
    void OpenCompass(){
        compassTab=b.InCombat?0:CurrentScene is NMerchantInventory {IsOpen:true,Inventory.IsBlitzShop:false}?4:2;
        ShowPage(Page.Compass);
    }
    void UpdateCompass(ulong now){
        if(page!=Page.Compass)return;
        if(compassTab==0){
            if(robustMode)robust=b.ReadRobust(now,robustReserve,robustNoPotions);
            else if(horizonMode)horizon=b.ReadHorizon(now);
            else b.ReadComparison(now,planReserve,planNoPotions);
            return;
        }
        if(compassTab==3){UpdateCamps(now);return;}
        if(compassTab==4){UpdateTrade(now);return;}
        if(compassTab==5){
            if(!b.Solo || PilotGuard.Moving){dread=null;compassNext=0;return;}
            if(now>=compassNext){
                compassNext=now+150;
                dread=b.ReadDread();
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
        else if(compassTab==0 && robustMode)RobustPress(id);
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
        Surface.QueueRedraw();
    }
    void DrawCompass(){
        float w=(W-32-6*(compassNames.Length-1))/compassNames.Length;
        for(int i=0;i<compassNames.Length;i++)
            Chip(compassIds[i],new R(16+i*(w+6),110,w,39),w<70?shortCompass[i]:compassNames[i],
                i==compassTab,compassNames[i],i==5&&b.Forecast.InDread?Amber:null);
        if(compassTab==0 && robustMode)DrawRobust();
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
        Text("中枢打开时暂停接管 · 关闭后按需手动开启",16,709,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
}
