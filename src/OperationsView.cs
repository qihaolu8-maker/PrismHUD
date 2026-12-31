using System;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

internal sealed record OperationsReport(BuildRoadmap Build,ExpeditionRoutes Travel,RelicSheet Gear,EventLedger Ledger)
{
    internal int SuggestedTab=>Ledger!=null?3:Travel!=null?1:Gear is {Offers.Length:>0}?2:0;
}

internal sealed partial class Bridge
{
    internal OperationsReport Operations;
}

internal sealed partial class View
{
    int operationsTab=-1,operationsIndex;
    bool ownedGear;
    static readonly string[] operationsNames={"构筑备战","路线预算","遗物联动","事件代价"};

    void UpdatePlanning(ulong now){
        bool open=page==Page.Expedition;
        bool offers=page==Page.Mods && modTab==2;
        b.ReadBuild(now,open||page==Page.Deck||offers,!settingsOpen&&buildHints,offers);
        if(page==Page.Mods)b.ReadCompatibility(now,modTab,false);
        b.ReadOperations(now,open);
        b.UpdateAdaptive(now,page==Page.Study && fieldTab==4);
        if(!open){operationsIndex=0;ownedGear=false;}
    }
    void OperationPress(int id){
        switch(id){
            case >=163 and <=166:
                operationsTab=id-163;operationsIndex=0;ownedGear=false;break;
            case 167:operationsIndex=Math.Max(0,operationsIndex-1);break;
            case 168:operationsIndex++;break;
            case 169:ownedGear=!ownedGear;operationsIndex=0;break;
            default:return; // Information rows expose tooltips, never game actions.
        }
        Surface.QueueRedraw();
    }
    void DrawOperations(){
        var report=b.Operations;
        int tab=operationsTab>=0?operationsTab:report?.SuggestedTab??0;
        float w=(W-50)/4;
        for(int i=0;i<4;i++)Chip(163+i,new R(16+i*(w+6),111,w,35),operationsNames[i],tab==i);
        if(report==null){FieldEmpty("等待单人对局","切换房间时不会沿用上个界面的建议");return;}
        switch(tab){
            case 0:DrawRoadmap(report.Build);break;
            case 1:DrawTravel(report.Travel);break;
            case 2:DrawGear(report.Gear);break;
            case 3:DrawLedger(report.Ledger);break;
        }
    }
    void OpHint(int id,R r,string text){
        areas[180+id]=r;hints[180+id]=text;
    }
    void OpFooter(string text){
        Rect(18,706,W-36,1,Edge);
        Text(text,17,729,W-34,14,Muted,sans,HorizontalAlignment.Center);
    }
    int OpPage(int count,int size){
        int pages=Math.Max(1,(count+size-1)/size);
        operationsIndex=Math.Clamp(operationsIndex,0,pages-1);
        if(pages>1){
            if(operationsIndex>0)Chip(167,new R(17,659,77,32),"上一页");
            if(operationsIndex+1<pages)Chip(168,new R(W-94,659,77,32),"下一页");
            Text($"{operationsIndex+1} / {pages}    ·    共 {count} 项",100,675,W-200,14,White,heavy,HorizontalAlignment.Center);
        }
        return operationsIndex*size;
    }
    void DrawRoadmap(BuildRoadmap plan){
        if(plan==null || b.Profile is not { } d){FieldEmpty("等待牌组信息","读取当前角色、牌组和已公开的首领");return;}
        Text(plan.Stage,18,176,W-165,18,Mint,heavy);
        Text($"{d.Name} · {d.Count} 张",W-155,176,136,15,White,heavy,HorizontalAlignment.Right);
        Box(new R(16,201,W-32,120),new("0D2B35"),Aqua,8);
        Rect(28,201,67,2,Mint);
        float space=W-(W>=510?160:60);
        Text("构筑方向",32,225,space,14,Mint);
        Text(plan.Goal,32,259,space,22,White,heavy);
        Text(plan.Gap,32,295,space,16,Amber,heavy);
        if(W>=510)Diagram(d,new V(W-86,261),42,true);
        OpHint(0,new R(16,201,W-32,120),plan.Goal+"\n"+plan.Gap+"\n"+d.Main.Why);
        float cell=(W-48)/3;
        void Stat(int i,string title,int count,Color color){
            float x=16+i*(cell+8);
            Box(new R(x,335,cell,74),new("0B1E2C"),Edge);
            Text(title,x+10,353,cell-20,14,Muted);
            Text($"{count} / {d.Count}",x+10,379,cell-20,18,White,heavy);
            Rect(x+10,397,cell-20,3,Edge);
            if(count>0)Rect(x+10,397,(cell-20)*count/Math.Max(d.Count,1),3,color);
        }
        Stat(0,"攻击牌",d.Axes[0],Amber);Stat(1,"格挡牌",d.Blocks,Sky);Stat(2,"过牌组件",d.Draws,Mint);
        bool candidate=plan.Candidate.Length>0;
        Box(new R(16,424,W-32,90),new("0B1E2C"),Edge,6);
        Text(candidate?"当前候选  /  构筑补强":"下一步  /  牌组调整",30,449,W-60,14,Sky,heavy);
        string next=candidate?plan.Candidate:d.Need.Name+" · "+d.Need.Why;
        Text(next,30,484,W-60,17,White,heavy);
        OpHint(1,new R(16,424,W-32,90),next);
        Box(new R(16,529,W-32,120),new("221F24"),new("74583E"),7);
        Rect(28,529,67,2,Amber);
        Text("首领备战",32,555,space,14,Amber);
        Text(plan.Boss,32,586,W-64,21,White,heavy);
        Text(plan.Preparation,32,622,W-64,16,Amber);
        OpHint(2,new R(16,529,W-32,120),plan.Boss+"\n"+plan.Preparation);
        Text(d.Special>0?$"{d.Special} 张牌效果待核实，部分联动未计入":"依据现有牌组与当前候选，不预设后续掉落",17,678,W-34,14,Muted);
        OpFooter("按阶段给出方向，不修改模型分数或自动接管策略");
    }
    void DrawTravel(ExpeditionRoutes plan){
        if(plan==null){FieldEmpty("等待可比较的路线","在可移动的地图或普通商店中查看");return;}
        Text(plan.Shopping?"跨层预算":"路线比较",17,175,112,18,White,heavy);
        Text(plan.Headline,135,175,W-154,15,Mint,heavy,HorizontalAlignment.Right);
        var budget=new R(16,199,W-32,82);
        Box(budget,new("0A2833"),Aqua,6);
        Text(plan.Price is int cost?$"持有 {plan.Gold} 金   −   建议商品 {cost} 金":plan.Compare,29,222,W-58,15,White);
        Text(plan.Budget,29,255,W-58,17,Amber,heavy);
        OpHint(0,budget,plan.Headline+"\n"+plan.Compare+"\n"+plan.Budget);
        int start=OpPage(plan.Paths.Length,3);
        if(plan.Paths.Length==0)Text("没有可核实的后续路线",20,410,W-40,17,Muted,sans,HorizontalAlignment.Center);
        for(int i=0;i<3 && i+start<plan.Paths.Length;i++){
            var p=plan.Paths[i+start];float y=293+i*119;
            var ink=p.Score<0?Amber:Mint;
            var frame=new R(16,y,W-32,111);
            Box(frame,new("0A1F2C"),Edge,6);
            Text($"第 {p.Column} 列"+(p.Model?" · 原模型":""),28,y+19,W-140,16,White,heavy);
            Text($"{p.Score} 分",W-108,y+19,79,17,ink,heavy,HorizontalAlignment.Right);
            Text(p.Line,28,y+45,W-55,15,Sky,heavy);
            Text(p.Benefit+"    /    "+p.Risk,28,y+70,W-55,14,White);
            Text(p.Shop,28,y+94,W-55,14,p.ShopIn!=null?Mint:Muted);
            OpHint(i+1,frame,p.Line+"\n"+p.Benefit+"\n"+p.Risk+"\n"+p.Shop);
        }
        if(plan.Paths.Length<=3)Text("每列展示一条路线 · 分数只用于同屏比较",17,674,W-34,14,Muted);
        OpFooter((plan.Truncated?"仅比较前 8 站内的可见分支":"按可见路线比较")+" · 未知房间不猜测，不自动扣留金币");
    }
    void DrawGear(RelicSheet gear){
        if(gear==null){FieldEmpty("等待遗物信息","仅分析可见候选与当前持有的有效遗物");return;}
        bool owned=ownedGear||gear.Offers.Length==0;
        var rows=owned?gear.Owned:gear.Offers;
        Text((owned?"当前持有":"获取预览")+"   /   "+rows.Length+" 件",18,175,W-160,18,White,heavy);
        if(gear.Offers.Length>0)Chip(169,new R(W-134,159,118,32),owned?"查看候选":"查看已持有",false);
        if(rows.Length==0){FieldEmpty("没有可见遗物","宝箱开启后再查看可选遗物");return;}
        int start=OpPage(rows.Length,4);
        for(int i=0;i<4 && start+i<rows.Length;i++){
            var r=rows[start+i];var f=new R(16,202+i*112,W-32,104);
            float y=f.Position.Y;
            var ink=r.Kind switch{Pairing.Conflict=>Amber,Pairing.Link=>Mint,Pairing.Context=>Sky,_=>Muted};
            Box(f,r.Kind==Pairing.Conflict?new("282124"):new("0B1E2C"),Edge,6);
            Rect(16,y+10,3,84,ink);
            Text(r.Item.Name,30,y+22,W-192,18,White,heavy);
            string status=r.Item.Price is int price?price>gear.Gold?$"{price} 金 · 差 {price-gear.Gold}":$"{price} 金 · 余 {gear.Gold-price}":
                owned?"持有":"候选";
            Text(status,W-165,y+22,134,14,r.Item.Price>gear.Gold?Red:Muted,heavy,HorizontalAlignment.Right);
            Text(r.Summary,30,y+53,W-60,16,ink,heavy);
            Text(r.Detail,30,y+81,W-60,14,White);
            OpHint(i,f,r.Item.Name+" · "+status+"\n"+r.Summary+"\n"+r.Detail);
        }
        OpFooter("候选逐件与当前配置比较，不假设可同时取得");
    }
    void DrawLedger(EventLedger ledger){
        if(ledger==null){FieldEmpty("等待事件选项","仅列出当前已显示的选择，不预测隐藏结果");return;}
        Text(ledger.Title,18,176,W-200,18,White,heavy);
        Text($"生命 {ledger.HP}   ·   金币 {ledger.Gold}",W-187,176,168,15,Mint,heavy,HorizontalAlignment.Right);
        int start=OpPage(ledger.Rows.Length,4);
        for(int i=0;i<4 && start+i<ledger.Rows.Length;i++){
            var row=ledger.Rows[i];var frame=new R(16,202+i*112,W-32,104);
            float y=frame.Position.Y;
            var ink=row.Danger?Red:row.Locked?Muted:row.Unknown?Amber:Sky;
            Box(frame,row.Danger?new("311F24"):new("0B1F2D"),row.Danger?Red:Edge,6);
            Rect(16,y+10,3,84,ink);
            string label=row.Danger?"风险":row.Unknown?"待核对":"文字预览";
            if(row.Locked)label="已锁定"+(row.Danger?" · 风险":"");
            Text(row.Title,30,y+22,W-156,18,White,heavy);
            Text(label,W-134,y+22,104,14,ink,heavy,HorizontalAlignment.Right);
            Text(row.Description.Replace('\n',' '),30,y+50,W-60,14,Muted);
            Text(row.Summary,30,y+80,W-60,16,ink,heavy);
            OpHint(i,frame,row.Title+"\n"+row.Description+"\n"+row.Summary);
        }
        if(ledger.Rows.Length<=4)Text("悬停查看完整文字 · 此处不能点击事件选项",17,673,W-34,14,Muted);
        OpFooter("按当前选项文字估算 · 实际结算以游戏为准");
    }
}
