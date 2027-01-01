using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

internal sealed partial class View
{
    // Bind navigation to a particular immutable snapshot, not the position
    // of a card in the previous hand. No action or consent token lives here.
    StyleComparison planSnapshot;
    HandStep[] planRoots=[];
    StyleRoute[] planRows=[];
    int? shownLead;
    int planRoot=-1,planDetail=-1;
    bool SlimPlan=>W<480;

    void ResetPlans(){
        if(down is >=330 and <=359)down=-1;
        planSnapshot=null;planRoots=[];planRows=[];
        planRoot=planDetail=-1;shownLead=null;
    }

    void PlanPress(int id){
        if(planSnapshot==null || !ReferenceEquals(planSnapshot,b.Plans?.Options)){
            ResetPlans();Surface.QueueRedraw();return;
        }
        int count=planRoots.Length;
        if(count==0)return;
        if(id is >=330 and <=333){
            if(id==331 && (!shownLead.HasValue || shownLead!=b.Plans.Lead))return;
            int next=id switch{
                331=>Array.FindIndex(planRoots,c=>c.ChoiceIndex==shownLead),
                332=>planRoot<=0?count-1:planRoot-1,
                333=>(planRoot+1)%count,
                _=>-1
            };
            if(id==331 && next<0)return;
            planRoot=next;
            planRows=planSnapshot.Lines(next<0?null:planRoots[next].ChoiceIndex);
            planDetail=-1;
        }else if(id is >=334 and <=336 && planDetail<0 && id-334<planRows.Length)
            planDetail=id-334;
        else if(id==337)planDetail=-1;
        Surface.QueueRedraw();
    }

    void DrawCompassPlans(){
        var report=b.Plans;
        var options=report?.Options;
        if(!b.Solo || report==null || !report.Hit.Complete || options is not {Count:>0}){
            ResetPlans();
            FieldEmpty(!b.Solo?"仅支持单人对局":report!=null && !report.Hit.Complete?
                "当前战况待核实":options?.Status??"等待可比较的局面",
                report?.Message is {Length:>0} text?text:"需要当前手牌、可见意图与可核对的行动");
            return;
        }
        if(!ReferenceEquals(options,planSnapshot)){
            ResetPlans();planSnapshot=options;
            planRoots=options.Openings;
            planRows=options.Lines();
        }
        if(down==331 && shownLead!=report.Lead)down=-1;
        shownLead=report.Lead;
        var hit=report.Hit;
        // An unresolved lethal projection may disagree with the numeric HP.
        // Never turn such a contradiction into a promised positive HP swing.
        int? baseline=hit.Level==Danger.Lethal && hit.Remaining>0?null:hit.Remaining;
        Box(new R(16,165,W-32,62),new("0B202F"),Edge,6);
        float cell=(W-32)/4;
        void Stat(int i,string label,string value,Color ink){
            float x=16+i*cell;
            if(i>0)Rect(x,178,1,36,Edge);
            Text(label,x+3,181,cell-6,13,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+3,206,cell-6,SlimPlan?17:20,ink,heavy,HorizontalAlignment.Center);
        }
        Stat(0,"当前生命",$"{hit.HP}/{hit.MaxHP}",White);
        Stat(1,"来袭 / 格挡",$"{hit.Incoming} / {hit.Block}",Sky);
        Stat(2,"可用能量",hit.Energy.ToString(),Amber);
        Stat(3,"直接结束",baseline.HasValue?$"余 {baseline} 血":"致命风险",hit.Level==Danger.Lethal?Red:White);
        PlanSelector();
        bool narrow=SlimPlan;
        string scope=options.Truncated?"搜索截断 · 仅作参考":options.Status;
        float stats=narrow?122:236;
        Text(scope,18,290,W-stats-38,14,options.Truncated?Amber:Muted);
        Text(narrow?$"{options.Seen} 条 · {options.Depth} 步":$"{options.Count} 种首步  ·  {options.Seen} 条序列  ·  最深 {options.Depth} 步",
            W-stats-18,290,stats,14,Muted,sans,HorizontalAlignment.Right);
        if(planDetail>=0)DrawPlanDetail(planRows[planDetail],baseline);
        else for(int i=0;i<planRows.Length;i++)DrawPlanRow(i,planRows[i],hit.MaxHP,baseline);
        Rect(17,669,W-34,1,Edge);
        Text(report.Message is {Length:>0}?report.Message:planDetail<0?
            "点击路线查看步骤 · 生命差以直接结束为准":"牌序仅作参考，每次操作后重新核对",
            16,686,W-32,14,report.Message is {Length:>0}?Amber:White,sans,HorizontalAlignment.Center);
        Text("只比较可见效果 · 不预测抽牌或击杀减伤",16,710,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void PlanSelector(){
        float full=SlimPlan?50:80;
        Chip(330,new R(16,237,full,36),"全局",planRoot<0,"允许每种打法自行选择首步。");
        float x=22+full;
        int ai=Array.FindIndex(planRoots,c=>c.ChoiceIndex==shownLead);
        if(ai>=0){
            float w=SlimPlan?67:95;
            Chip(331,new R(x,237,w,36),"AI 首步",planRoot==ai,"固定为当前已核实的 AI 首步："+planRoots[ai].Label);
            x+=w+6;
        }
        const float arrow=33;
        Chip(332,new R(x,237,arrow,36),"‹",false,"上一个首步或目标");
        Chip(333,new R(W-16-arrow,237,arrow,36),"›",false,"下一个首步或目标");
        float left=x+arrow+4,width=W-20-arrow-left;
        string label="切换首步";
        if(planRoot>=0){
            var first=planRoots[planRoot];
            var target=first.Target>=0?" → #"+first.Target:"";
            label=PlanSlot(first)+target+(SlimPlan?"":" · "+first.Name);
        }else if(!SlimPlan)label=$"按首步比较  ·  共 {planRoots.Length} 项";
        Text(label,left,255,width,15,planRoot<0?Muted:Mint,heavy,HorizontalAlignment.Center);
    }

    static string PlanSlot(HandStep step)=>(step.Potion?"药水 ":"手牌 ")+(step.Slot+1);
    static string PlanPrice(int energy,int stars,int potions)=>$"{energy} 费"+
        (stars>0?$" · {stars} 星":"")+$" · {potions} 药";
    Color PlanInk(int style)=>style==0?Mint:style==1?Amber:Sky;
    static string PlanDelta(TurnLine line,int? baseline)=>baseline.HasValue?
        (line.Remaining-baseline.Value).ToString("+0;-0;±0"):"—";

    void PlanGlyph(int i,V p,Color ink){
        void Path(params V[] points){
            for(int n=1;n<points.Length;n++)Surface.DrawLine(p+points[n-1],p+points[n],ink,1.7f,true);
        }
        if(i==0){
            Path(new(-8,-6),new(0,-9),new(8,-6),new(7,3),new(0,10),new(-7,3),new(-8,-6));
            Path(new(-4,0),new(-1,3),new(4,-3));
        }else if(i==1){
            Path(new(-8,8),new(7,-7),new(1,-7));Path(new(7,-7),new(7,-1));
            Path(new(-8,2),new(-2,8));
        }else{
            Path(new(-4,-9),new(4,-9));Path(new(-3,-9),new(-3,-3),new(-8,4),new(-5,9),
                new(5,9),new(8,4),new(3,-3),new(3,-9));Path(new(-6,3),new(6,3));
        }
    }

    void DrawPlanRow(int i,StyleRoute route,int maxHP,int? baseline){
        var line=route.Line;
        float y=306+i*121;
        var row=new R(16,y,W-32,113);
        var ink=PlanInk(i);
        var life=!route.Survives?Red:line.Remaining>baseline?Mint:line.Remaining<baseline?Amber:White;
        bool slim=SlimPlan;
        Box(row,new Color("0A1D2A").Lerp(ink,Hover(row)?.12f:.035f),Hover(row)?ink:Edge,7);
        Rect(16,y+12,3,89,ink);
        if(!slim)PlanGlyph(i,new V(41,y+23),ink);
        Text(route.Style,slim?28:60,y+23,48,19,ink,heavy);
        float gap=slim?74:121;
        Text(route.Status,gap,y+23,W-gap-(slim?166:212),14,!route.Survives?Red:route.Verified?Muted:Amber);
        Text($"预计余血 {line.Remaining}",W-207,y+23,121,slim?15:18,life,heavy,HorizontalAlignment.Right);
        Box(new R(W-79,y+9,51,28),new Color("071624").Lerp(life,.12f),new Color("183546").Lerp(life,.3f),5);
        Text(PlanDelta(line,baseline),W-77,y+23,47,15,life,numbers,HorizontalAlignment.Center);
        string text=route.EquivalentTo>=0?$"与{planRows[route.EquivalentTo].Style}相同  ·  "+Steps(line):Steps(line);
        Text(text,29,y+51,W-58,15,route.EquivalentTo>=0?Muted:White);
        float bar=W-60;
        Rect(30,y+69,bar,4,new("234254"));
        if(line.Remaining>0)Rect(30,y+69,bar*line.Remaining/Math.Max(1,maxHP),4,ink);
        if(baseline is >0)Rect(29+bar*baseline.Value/Math.Max(1,maxHP),y+66,2,10,White);
        string effect=slim?$"输出 {line.Damage} · 挡 {line.Block}":$"输出 {line.Damage}   ·   格挡 +{line.Block}   ·   估损 {line.Loss}";
        float split=slim?W*.46f:W*.55f;
        Text(effect,29,y+92,split-34,14,White);
        Text(PlanPrice(line.Cost,line.Stars,line.Potions),split,y+92,W-split-(slim?45:120),14,Muted,sans,HorizontalAlignment.Right);
        Text(slim?"›":"查看步骤  ›",W-(slim?44:112),y+92,slim?16:84,14,ink,heavy,HorizontalAlignment.Right);
        areas[334+i]=row;
        hints[334+i]=route.Style+" · "+route.Status+"\n"+line.Route+
            "\n相对直接结束："+PlanDelta(line,baseline)+" 血 · "+PlanPrice(line.Cost,line.Stars,line.Potions);
    }

    void DrawPlanDetail(StyleRoute route,int? baseline){
        var ink=PlanInk(planDetail);var line=route.Line;
        bool slim=SlimPlan;
        Text(route.Style+" · "+route.Status,18,323,W-145,17,route.Survives?ink:Red,heavy);
        Chip(337,new R(W-120,306,104,34),"返回对比",true);
        Text($"预计余血 {line.Remaining}  ( {PlanDelta(line,baseline)} )",18,360,W*.54f-22,16,route.Survives?White:Red,heavy);
        Text(PlanPrice(line.Cost,line.Stars,line.Potions),W*.54f,360,W*.46f-17,15,ink,sans,HorizontalAlignment.Right);
        for(int n=0;n<line.Steps.Length;n++){
            var step=line.Steps[n];
            var row=new R(16,381+n*47,W-32,43);
            float y=row.GetCenter().Y;
            Box(row,new("0B202E"),Edge,5);
            Text((n+1).ToString("00"),24,y,25,15,ink,numbers);
            string title=PlanSlot(step)+" · "+step.Label;
            string price=step.Potion?"药水":step.Cost+" 费"+(step.Stars>0?$" {step.Stars} 星":"");
            string effect=(step.Damage>0?$"伤害 {step.Damage}"+(step.Hits>1?$"×{step.Hits}":"")+"  ":"")+
                (step.Block>0?$"格挡 {step.Block}  ":"")+(step.Heal>0?$"回复 {step.Heal}  ":"")+
                (step.HpCost>0?$"失血 {step.HpCost}  ":"")+(step.AppliesVulnerable?"施加易伤":"");
            Text(title,56,y-(slim?9:0),slim?W-155:W*.56f-60,15,White,heavy);
            Text(effect.Trim(),slim?56:W*.56f,y+(slim?9:0),slim?W-155:W*.44f-105,14,Muted);
            Text(price,W-98,y,68,14,Sky,heavy,HorizontalAlignment.Right);
            areas[340+n]=row;hints[340+n]=title+"\n"+price+" · 基础效果："+effect.Trim();
        }
    }
}
