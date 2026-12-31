using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    readonly DamageCounter counter;
    readonly CombatTotals totals=new();
    readonly SpeedPanel acceleration=new();
    readonly RoomRestart restart=new();
    DamageSummary cachedDamage;
    SpeedStatus speedStatus;
    RestartStatus restartStatus;
    CounterMode counterMode;
    bool counterRight,externalShown,counterDetails;
    ulong damageAt,suiteAt;
    string speedNotice="";
    ulong speedNoticeUntil;

    void RefreshCounter(ulong now,Control classic)
    {
        if(!b.Solo || !b.InCombat){
            if(damageAt!=0)totals.Reset();
            cachedDamage=default;damageAt=0;counter.Hide();return;
        }
        bool draw=!settingsOpen && CurrentScene is NCombatRoom && !b.NativeRequired &&
            (counterMode==CounterMode.Always || counterMode==CounterMode.Automatic && !externalShown);
        if(!draw)counter.Hide();
        if(!draw && page!=Page.Suite)return;
        try{
            if(now>=damageAt){
                damageAt=now+120;
                cachedDamage=totals.Read(RunSession.TryAdvicePlayer(RunSession.State));
            }
            if(draw)counter.Present(cachedDamage,counterRight,counterDetails,classic);
        }catch(Exception ex){
            counter.Hide();totals.Reset();cachedDamage=default;
            damageAt=now+2000;b.Stats.Issue("本场统计暂不可用",ex);
        }
    }

    void RefreshSuite(ulong now)
    {
        if(now<suiteAt)return;
        suiteAt=now+250;
        speedStatus=acceleration.Read(b);
        restartStatus=restart.Read(b);
    }

    void CloseSuite()
    {
        page=Page.Home;PilotGuard.InSettings=false;
        areas.Clear();hints.Clear();nextScan=0;
        stage?.Hide();
        if(GodotObject.IsInstanceValid(Surface))Surface.Hide();
    }

    void SuitePress(int id)
    {
        if(page!=Page.Suite || !PilotGuard.InSettings || !Surface.Visible)return;
        if(id!=156)restart.Cancel();
        if(id is >=149 and <=152 or 157 or 158){
            if(id==158)b.Display.RailButtons=!b.Display.RailButtons;
            else if(id==157)counterDetails=!counterDetails;
            else if(id==152)counterRight=!counterRight;
            else counterMode=(CounterMode)(id-149);
            Save();
        }else if(id==153 && speedStatus.Ready){
            CloseSuite();
            speedNoticeUntil=0;
            if(!acceleration.Open(b)){
                speedNotice="未确认打开，请检查 SpeedX 菜单键 "+speedStatus.Shortcut;
                b.Stats.Log(speedNotice);speedNoticeUntil=Time.GetTicksMsec()+5000;
            }
            return;
        }else if(id==154 && restartStatus.Ready && !restartStatus.Armed){
            restart.Arm(b);
        }else if(id==156 && restartStatus.Armed){
            if(restart.Confirm(b)){CloseSuite();return;}
        }
        suiteAt=0;RefreshSuite(Time.GetTicksMsec());
        Surface.QueueRedraw();
    }

    void DrawSuite()
    {
        var damage=cachedDamage;
        bool narrow=W<440;
        float x=16,w=W-32;
        void Heading(string name,string caption,float y,Color accent){
            Rect(x+1,y-7,3,14,accent);
            Text(name,x+11,y,134,17,White,heavy);
            Text(caption,x+148,y,w-150,15,accent,sans,HorizontalAlignment.Right);
        }
        void Readout(int i,string label,string value,Color tint){
            float unit=(w-18)/4,start=x+(unit+6)*i;
            Box(new R(start,145,unit,70),new("0B2031"),Edge,6);
            Text(label,start+2,163,unit-4,14,Muted,sans,HorizontalAlignment.Center);
            Text(value,start+3,191,unit-6,23,tint,numbers,HorizontalAlignment.Center);
        }
        void ButtonOrNote(int id,R rect,string text,bool enabled,Color tint){
            if(enabled)Chip(id,rect,text,false,"",tint);
            else{
                Box(rect,new("0A1723"),Edge);
                Text(text,rect.Position.X+4,rect.GetCenter().Y,rect.Size.X-8,15,Muted,sans,HorizontalAlignment.Center);
            }
        }
        Heading("伤害统计",!b.InCombat?"等待战斗":!damage.Ready?"正在同步":
            $"第 {damage.Turns} 回合 · 输出 {damage.ThisTurn}",124,Mint);
        Readout(0,"实际输出",damage.Amount(damage.Dealt),Mint);
        Readout(1,"回均输出",damage.Mean,White);
        Readout(2,"本人受伤",damage.Amount(damage.Taken),Red);
        Readout(3,"格挡吸收",damage.Amount(damage.Blocked),Sky);
        Color pet=new("BFAAFF");
        Text("本人输出  "+damage.Amount(damage.PlayerDealt),x+1,236,w/2-2,15,Mint,heavy);
        Text("宠物输出  "+damage.Amount(damage.PetDealt),x+w/2,236,w/2-1,15,pet,heavy,HorizontalAlignment.Right);
        Rect(x,254,w,5,damage.Ready&&damage.Dealt>0?pet:Edge);
        if(damage.DirectShare>0)Rect(x,254,w*damage.DirectShare,5,Mint);
        float toggle=narrow?88:132;
        float statWidth=(w-toggle-14)/2;
        Text("最高单击  "+damage.Amount(damage.PeakHit),x+1,289,statWidth,15,Amber,heavy);
        Text("过量  "+damage.Amount(damage.Overkill),x+statWidth+5,289,statWidth,15,White,heavy);
        Chip(157,new R(W-toggle-16,272,toggle,34),counterDetails?"明细窗 · 开":"明细窗 · 关",counterDetails,
            "内置窗附加本人和宠物的输出占比、最高单击和过量伤害。空间不足时自动缩回精简版。");
        Text("过量不计入输出 · 受伤含自伤 · 非行动阶段回合值留空",x+1,328,w-2,14,Muted);
        float quarter=(w-18)/4;
        Chip(149,new R(x,346,quarter,35),"自动补位",counterMode==CounterMode.Automatic,"Skada 未显示或超出画面时，自动显示棱镜的本场统计。");
        Chip(150,new R(x+quarter+6,346,quarter,35),"内置常显",counterMode==CounterMode.Always,"即使外部窗口存在，也显示内置统计。");
        Chip(151,new R(x+2*quarter+12,346,quarter,35),"关闭内置",counterMode==CounterMode.Off,"仅关闭棱镜统计窗，不修改其他模组。");
        Chip(152,new R(x+3*quarter+18,346,quarter,35),counterRight?"靠右  ⇄":"靠左  ⇄",false,"切换内置统计窗的首选位置。");
        bool collision=meters.ToggleKey.Length>0 && Array.IndexOf(b.Keys,meters.ToggleKey)>=0;
        var state=externalShown?"Skada 窗口可见":meters.Available||collision?"Skada 窗口未显示":"未连接 Skada";
        var mode=counterMode==CounterMode.Off?"内置已关闭":counterMode==CounterMode.Always?"内置常显":
            externalShown?"使用外部统计":"使用内置统计";
        float quick=narrow?103:132;
        Text(state+"  ·  "+mode,x+1,401,w-quick-10,14,White);
        Chip(158,new R(W-quick-16,386,quick,31),b.Display.RailButtons?"点按接管 · 开":"点按接管 · 关",b.Display.RailButtons,
            "原生融合布局中，左键点击战术条的快捷键区域可启停对应接管。其余区域仍穿透，不会发送系统按键。");
        string tip=b.Display.RailButtons && (!nativeLayout || b.Display.HintsOnly)?
            "点按接管需使用原生融合布局并显示战术条。":
            collision?$"{meters.ToggleKey} 与接管冲突，"+(b.Display.RailButtons?"可直接点按战术条":"可开启点按接管或在 ModConfig 改键"):
            b.Display.RailButtons?"原生战术条：点按快捷键区域启停接管。":"默认鼠标穿透，开启后仅接管按钮响应点击。";
        Text(tip,x+1,429,w-2,14,collision?Amber:Muted);
        Line(x,443,W-16,443,Edge);
        Heading("游戏加速",speedStatus.Caption??"—",469,Sky);
        bool failed=Time.GetTicksMsec()<speedNoticeUntil;
        Text(failed?speedNotice:speedStatus.Hint??"",x+1,497,w-2,14,failed?Amber:Muted);
        float side=narrow?108:156;
        Text("菜单键  "+speedStatus.Shortcut,x+1,535,w-side-12,15,White,heavy);
        ButtonOrNote(153,new R(W-16-side,516,side,38),speedStatus.Ready?"打开 SpeedX":"暂不可用",speedStatus.Ready,Sky);
        Line(x,575,W-16,575,Edge);
        var status=restartStatus;
        Heading("重启房间",status.Armed?"等待确认":status.Busy?"处理中":status.Ready?"可用":"不可用",603,status.Armed?Red:Amber);
        Text(status.Hint??"",x+1,635,w-2,15,status.Armed?Red:White,heavy);
        if(status.Armed){
            Chip(156,new R(x,657,(w-9)/2,42),"确认重开",false,"读取现有检查点，将丢失之后的操作。",Red);
            Chip(155,new R(x+(w+9)/2,657,(w-9)/2,42),"取消",true);
        }else{
            Text(status.Shortcut??"",x+1,678,w-side-12,15,Muted);
            ButtonOrNote(154,new R(W-16-side,657,side,42),"重启房间…",status.Ready,Amber);
        }
        Text(status.Armed?"6 秒内未确认则取消 · 不会自动重开":"仅限单人 · 面板重开需再次确认",
             x,728,w,14,Muted,sans,HorizontalAlignment.Center);
    }
}
