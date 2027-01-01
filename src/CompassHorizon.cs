using System;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    Horizon horizonSource;
    HorizonScenario scenario;
    int pressure,horizonDetail=-1,horizonChoice;

    void ResetHorizon(bool keepPressure=false){
        if(down is >=452 and <=479)down=-1;
        horizonSource=null;scenario=null;
        if(!keepPressure)pressure=0;
        horizonChoice=0;horizonDetail=-1;
    }

    void HorizonPress(int id){
        if(scenario==null || !ReferenceEquals(horizonSource,horizon))return;
        if(id is >=452 and <=454){
            int extra=5*(id-452);
            if(extra==pressure)return;
            pressure=extra;scenario=horizonSource.Project(pressure);
            // The representative potion opening may change with pressure.
            horizonDetail=-1;
        }else if(id is >=455 and <=459 && horizonDetail<0 && id-455<scenario.Rows.Length){
            horizonDetail=id-455;
            var row=scenario.Rows[horizonDetail];
            horizonChoice=Array.IndexOf(row.Choices,row.Best);
        }else if(id==460)horizonDetail=-1;
        else if(id is 461 or 462 && horizonDetail>=0){
            int n=scenario.Rows[horizonDetail].Choices.Length;
            if(n>1)horizonChoice=(horizonChoice+n+(id==461?-1:1))%n;
        }
    }

    void DrawHorizon(){
        if(!b.Solo || horizon==null){
            // A redraw may precede the first sample after returning from
            // Robust. Invalidate the rows, not the user's pressure setting.
            ResetHorizon(keepPressure:b.Solo);
            FieldEmpty(!b.Solo?"仅支持单人对局":"等待可核实的回合","需要稳定的手牌、行动与可见来袭");
            return;
        }
        if(!ReferenceEquals(horizonSource,horizon)){
            if(down is >=452 and <=479)down=-1;
            horizonSource=horizon;horizonDetail=-1;
            scenario=horizon.Project(pressure);
        }
        if(scenario.Rows.Length==0){
            FieldEmpty(scenario.Status,scenario.Reason);
            return;
        }
        bool slim=SlimPlan;
        float x=slim?82:120,w=slim?43:73;
        Text(slim?"下轮假设":"下轮压力假设",17,223,x-20,16,Sky,heavy);
        for(int i=0;i<3;i++){
            int delta=i*5;
            string text=i==0?(slim?"同值":"来袭不变"):"+"+delta;
            Chip(452+i,new R(x+i*(w+5),206,w,34),text,pressure==delta,
                $"仅试算敌袭 {horizon.Hit.Incoming} + {delta}，不读取下回合意图，不改变接管。");
        }
        float right=x+3*(w+5);
        Text((slim?"来袭 ":"假设来袭 ")+scenario.Incoming,right,223,W-18-right,18,Amber,heavy,HorizontalAlignment.Right);
        var hit=horizon.Hit;
        Text($"当前 {hit.HP} 血  ·  格挡 {hit.Block}  ·  来袭 {hit.Incoming}",18,257,slim?W-36:W-226,15,White);
        if(!slim)Text($"{horizon.Seen} 条序列  ·  最深 {horizon.Depth} 步",W-218,257,200,14,Muted,sans,HorizontalAlignment.Right);
        if(horizonDetail<0)DrawHorizonRows();
        else DrawHorizonDetail(scenario.Rows[horizonDetail]);
        Rect(17,668,W-34,1,Edge);
        Text(slim?"压力试算，不代表下轮真实意图":"仅作压力试算 · 不是下轮真实意图，不预测抽牌，不自动出牌",
            16,686,W-32,14,Sky,sans,HorizontalAlignment.Center);
        Text((hit.InDread?"恐惧效果不外推":"不带入本轮格挡")+" · 下轮最多试一瓶"+(slim?"":" · 不计击杀减伤"),
            16,709,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    static string ReplyName(HorizonReply reply)=>reply==null?"本轮致命风险":
        reply.Bottle is HandStep step?step.Name:"不喝药";

    void DrawHorizonRows(){
        var rows=scenario.Rows;
        bool slim=SlimPlan;
        float pitch=rows.Length==4?84:67;
        for(int i=0;i<rows.Length;i++){
            var r=rows[i];var first=r.First;var next=r.Best;
            float y=274+i*pitch,h=pitch-5,mid=y+h/2;
            var tile=new R(16,y,W-32,h);
            bool lead=i==scenario.Preferred;
            var ink=next==null || next.Remaining==0?Red:lead?Mint:!r.Verified?Amber:Sky;
            var fill=new Color("0B1F2E").Lerp(ink,Hover(tile)?.16f:lead?.1f:.012f);
            Box(tile,fill,lead || Hover(tile)?ink:Edge,6);
            Rect(16,y+7,3,h-14,ink);
            float col=slim?94:121;
            Text(r.Style,26,mid-10,col-32,slim?16:18,lead?Mint:White,heavy,HorizontalAlignment.Center);
            string tag=next==null?"不续算":first.Reached>0?$"达线 {first.Reached}/{horizon.Hit.EnemyCount}":
                r.EquivalentTo>=0?"同"+rows[r.EquivalentTo].Style:!r.Verified?"估算":lead?"试算优先":"基础值";
            Text(tag,25,mid+11,col-30,13,ink,sans,HorizontalAlignment.Center);
            Rect(col,mid-18,1,36,Edge);
            string firstStep=first.Steps.Length==0?"不再行动":first.Steps[0].Label;
            string follow=next==null?"不续算":$"下轮余 {next.Remaining}";
            float left=col+12;
            if(slim){
                Text($"本轮余 {first.Remaining}   →   {follow}",left,mid-11,W-left-42,16,ink,heavy);
                Text(firstStep+"  /  "+ReplyName(next),left,mid+11,W-left-42,14,Muted);
            }else{
                float half=(W-left-70)/2;
                void Phase(float at,string life,int hp,string move,Color tint){
                    Text(life,at,mid-13,half,17,tint,heavy);
                    Text(move,at,mid+8,half,14,Muted);
                    Rect(at,mid+22,half,3,Edge);
                    if(hp>0)Rect(at,mid+22,half*hp/horizon.Hit.MaxHP,3,tint);
                }
                Phase(left,$"本轮余 {first.Remaining} 血",first.Remaining,"首步 · "+firstStep,first.Remaining==0?Red:White);
                Text("→",left+half,mid,28,17,Sky,heavy,HorizontalAlignment.Center);
                Phase(left+half+28,follow+(next==null?"":" 血"),next?.Remaining??0,
                    ReplyName(next)+(next!=null?$" · 共耗 {r.Spent} 瓶":""),ink);
            }
            Text("›",W-39,mid,17,22,ink,heavy);
            areas[455+i]=tile;
            hints[455+i]=r.Style+" · "+r.Note+"\n"+first.Route+"\n下轮试算："+ReplyName(next)+" · 点击查看依据";
        }
        var color=scenario.Preferred>=0?Mint:Amber;
        string title=horizon.Truncated?"搜索截断":scenario.Preferred>=0?"试算优先 · "+rows[scenario.Preferred].Style:"不作推举";
        Text(title,18,626,W-147,16,color,heavy);
        Text("点路线看详情 ›",W-138,626,120,14,Muted,sans,HorizontalAlignment.Right);
        Text(scenario.Reason,18,650,W-36,15,White);
    }

    void DrawHorizonDetail(HorizonLine row){
        bool slim=SlimPlan;
        var line=row.First;
        Text(row.Style+"  /  "+(horizon.Truncated?"搜索截断":line.Verified?"基础值已核":"仅为估算"),
            18,291,W-136,18,horizon.Truncated || !line.Verified?Amber:Sky,heavy);
        Chip(460,new R(W-114,275,98,32),"返回对比",true);
        string hp=$"本轮 {horizon.Hit.HP} → {line.Remaining} 血";
        Text(hp,18,328,W*.49f-20,17,line.Remaining==0?Red:White,heavy);
        Text(PlanPrice(line.Cost,line.Stars,line.Potions),W*.49f,328,W*.51f-18,15,Sky,sans,HorizontalAlignment.Right);
        float cell=(W-38)/2;
        for(int i=0;i<line.Steps.Length;i++){
            var s=line.Steps[i];
            float x=16+i%2*(cell+6),y=346+i/2*32;
            var tile=new R(x,y,cell,29);
            Box(tile,new("0D2637"),Edge,4);
            Text((i+1).ToString("00"),x+7,y+14,24,14,s.Potion?Amber:Sky,numbers);
            Text(s.Name+(s.Target>=0?" → #"+s.Target:""),x+36,y+14,cell-41,14,White);
            areas[463+i]=tile;
            hints[463+i]=PlanSlot(s)+" · "+s.Label+"\n"+PlanPrice(s.Cost,s.Stars,s.Potion?1:0);
        }
        if(line.Steps.Length==0)Text("假设现在直接结束，不再行动",16,380,W-32,16,Muted,sans,HorizontalAlignment.Center);
        Text($"本轮输出 {line.Damage}  ·  加挡 {line.Block}  ·  估损 {line.Loss}",18,454,W-36,15,White);
        string effect=ImpactNote(line);
        string warning=line.Reached>0?$"达线 {line.Reached}/{horizon.Hit.EnemyCount} · 不保证斩杀，未扣来袭":
            effect.Length>0?effect:row.Note;
        Text(warning,18,477,W-36,14,line.Reached>0 || !line.Verified?Amber:Muted);
        var body=new R(16,497,W-32,160);
        Box(body,new("0B2130"),Edge,7);
        if(row.Best==null){
            Text("本轮致命风险 · 不再推演下轮",25,557,W-50,17,Red,heavy,HorizontalAlignment.Center);
            Text("不能用下回合的药水挽回本轮",25,591,W-50,14,Muted,sans,HorizontalAlignment.Center);
            return;
        }
        var choice=row.Choices[horizonChoice];
        string name=choice.Bottle is HandStep s2?$"药水 {s2.Slot+1} · {s2.Name}":"不喝药";
        Text("下轮 · "+name,28,520,W-(row.Choices.Length>1?164:58),16,Sky,heavy);
        if(row.Choices.Length>1){
            Chip(461,new R(W-136,506,30,29),"‹",false,"上一种下轮假设，不会使用药水");
            Text($"{horizonChoice+1}/{row.Choices.Length}",W-105,520,49,14,White,sans,HorizontalAlignment.Center);
            Chip(462,new R(W-55,506,30,29),"›",false,"下一种下轮假设，不会使用药水");
        }
        Text($"回复 +{choice.Restored}   ·   加挡 {choice.Block}   ·   估损 {choice.Loss}",28,553,W-56,15,White);
        string change=$"下轮 {line.Remaining} → {choice.Remaining} 血";
        Text(change,28,583,W*.55f-30,19,choice.Remaining==0?Red:Mint,heavy);
        Text("不喝药余 "+row.Choices[0].Remaining,W*.55f,583,W*.45f-28,14,Muted,sans,HorizontalAlignment.Right);
        Rect(28,602,W-56,1,Edge);
        bool best=choice==row.Best;
        string note=!choice.Verified?"药效未核实 · 仅条件试算":row.Tied && choice.Remaining==row.Best.Remaining?
            "多瓶效果并列 · 仅示例":best?"本路线试算最高余血":"备选假设 · 不改变对比";
        Text(note,28,628,W-(slim?125:180),14,choice.Verified?Sky:Amber);
        int spent=line.Potions+(choice.Bottle!=null?1:0);
        Text((slim?"共耗 ":"两轮合计耗 ")+spent+" 瓶",W-(slim?94:149),628,slim?66:121,14,White,heavy,HorizontalAlignment.Right);
    }
}
