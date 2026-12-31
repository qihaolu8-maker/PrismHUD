using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed record AdaptivePanel(BranchSearch Search,AdaptiveFacts Facts,
    string Checkpoint,string History,string Detail,string Resume);

internal sealed partial class Bridge
{
    internal AdaptivePanel Adaptive;
}

internal sealed partial class View
{
    int adaptiveTab,adaptivePage;
    static readonly string[] adaptiveNames={"六步推演","模组适配","换线记录"};
    void AdaptivePress(int id){
        if(id is >=261 and <=263){adaptiveTab=id-261;adaptivePage=0;}
        else if(id==264)adaptivePage=Math.Max(0,adaptivePage-1);
        else if(id==265)adaptivePage++;
        // Rows are inspection-only: never play a card or trigger a restart.
        Surface.QueueRedraw();
    }
    void DrawAdaptive(){
        float third=(W-44)/3;
        for(int i=0;i<3;i++)
            Chip(261+i,new R(16+i*(third+6),156,third,33),adaptiveNames[i],adaptiveTab==i);
        if(!b.Solo || b.Adaptive is not { } panel){
            FieldEmpty("等待单人局面","读取完成后再查看推演和适配情况");return;
        }
        if(adaptiveTab==0)DrawBranches(panel);
        else if(adaptiveTab==1)DrawAdaptiveFacts(panel.Facts??AdaptiveFacts.Unavailable);
        else DrawForks(panel);
    }
    int AdaptivePageStart(int total,int perPage){
        int pages=(total+perPage-1)/perPage;
        adaptivePage=Math.Clamp(adaptivePage,0,Math.Max(0,pages-1));
        if(pages>1){
            if(adaptivePage>0)Chip(264,new R(16,608,77,32),"上一页");
            if(adaptivePage+1<pages)Chip(265,new R(W-93,608,77,32),"下一页");
            Text($"{adaptivePage+1} / {pages}   ·   共 {total} 项",97,624,W-194,15,White,heavy,HorizontalAlignment.Center);
        }
        return adaptivePage*perPage;
    }
    void AdaptiveFooter(string text,Color ink){
        Rect(17,649,W-34,1,Edge);
        Text(text,16,671,W-32,14,ink,sans,HorizontalAlignment.Center);
    }
    void DrawBranches(AdaptivePanel panel){
        if(panel.Search is not {Count:>0} search){
            FieldEmpty(panel.Search?.Status??"等待可推演的战斗",
                panel.Facts?.CanDeepen==false?"可查看模组适配 · 不放行新增改荐":"仅在己方出牌阶段比较当前候选");
            if(panel.Search?.Truncated==true)AdaptiveFooter("搜索已截断 · 不作自动改荐",Amber);
            return;
        }
        var lines=search.Lines;
        bool restricted=panel.Facts?.CanDeepen!=true;
        string status=restricted?"适配受限 · 仅作预览":search.Status;
        Text($"最深 {search.Depth} 步  ·  {search.Count} 种首步",17,214,W-145,17,White,heavy);
        Text($"{search.Seen} 条序列",W-140,214,122,15,Mint,heavy,HorizontalAlignment.Right);
        Text(status,17,238,W-34,14,restricted||search.Truncated?Amber:Muted);
        int start=AdaptivePageStart(lines.Length,3);
        for(int i=0;i<3 && start+i<lines.Length;i++){
            int index=start+i;var line=lines[index];var first=line.Steps[0];
            float y=260+i*114;
            var frame=new R(16,y,W-32,105);
            var color=line.Remaining==0?Red:line.Loss>0?Amber:Mint;
            Box(frame,new("0B1F2E"),Edge,6);
            Rect(16,y+10,3,85,color);
            Text($"{index+1:00}",27,y+21,27,15,Sky,numbers);
            Text("先"+(first.Potion?"用":"出")+first.Label,57,y+21,W-202,16,White,heavy);
            string cost=$"{line.Cost} 费"+(line.Stars>0?$" · {line.Stars} 星":"")+(line.Potions>0?$" · {line.Potions} 瓶":"");
            Text(cost,W-146,y+21,118,14,Sky,sans,HorizontalAlignment.Right);
            Text(Steps(line),28,y+50,W-56,14,Muted);
            Text($"输出 {line.Damage}  ·  格挡 +{line.Block}",28,y+82,W-176,15,White,heavy);
            Text($"预计余血 {line.Remaining}",W-145,y+82,117,15,color,heavy,HorizontalAlignment.Right);
            areas[266+i]=frame;
            hints[266+i]=string.Join("\n",line.Steps.Select((step,n)=>
                $"{n+1}   {(step.Potion?"药水":"手牌")}{step.Slot+1} · {step.Label}"))+
                $"\n{cost} · 估损 {line.Loss} · 预计余血 {line.Remaining}";
        }
        AdaptiveFooter(search.Truncated?"搜索已截断 · 不代表最优解，不预测抽牌":"逐步复核 · 不预测抽牌，不抵扣预计击杀",search.Truncated?Amber:Muted);
    }
    void DrawAdaptiveFacts(AdaptiveFacts facts){
        Text(facts.Summary,17,214,W-154,17,White,heavy);
        Chip(280,new R(W-133,202,117,33),"适配中心  ›",true,"查看完整模组清单、物品效果与候选规则分。");
        Text($"冲突 {facts.ConflictCount} 项   /   未核实 {facts.UnknownCount} 项",17,238,W-34,14,
            facts.UnknownCount+facts.ConflictCount>0?Amber:Muted);
        if(facts.Rows.Length==0)FieldEmpty("未发现额外适配项","仍需按可见意图、目标和牌面逐步核对");
        int start=AdaptivePageStart(facts.Rows.Length,4);
        for(int i=0;i<4 && start+i<facts.Rows.Length;i++){
            var row=facts.Rows[start+i];var frame=new R(16,258+i*86,W-32,78);
            var (tag,ink)=row.Kind switch{
                AdaptiveKind.Unknown=>("未核实",Sky), AdaptiveKind.Conflict=>("冲突",Amber), _=>("已核对",Mint)};
            Box(frame,row.Kind==AdaptiveKind.Conflict?new("282124"):new("0B1F2E"),Edge,6);
            Rect(16,frame.Position.Y+9,3,60,ink);
            Text(row.Title,29,frame.Position.Y+21,W-133,16,White,heavy);
            Text(tag,W-105,frame.Position.Y+21,76,14,ink,heavy,HorizontalAlignment.Right);
            Text(row.Detail,29,frame.Position.Y+53,W-58,14,Muted);
            areas[266+i]=frame;hints[266+i]=row.Title+"\n"+row.Detail;
        }
        AdaptiveFooter(!facts.CanDeepen?"不启用新增深入改荐，保留原有保护":!facts.CanRetry?
            "可继续比较手牌 · 不授权自动续战":"仅检查已知机制，仍需逐步通过决策校验",facts.CanDeepen?Muted:Amber);
    }
    void DrawForks(AdaptivePanel panel){
        Text("同房换线",17,219,W-154,18,White,heavy);
        Text("不自动读档",W-138,219,119,15,Amber,heavy,HorizontalAlignment.Right);
        void Evidence(int i,string title,string detail,Color ink){
            var frame=new R(16,247+88*i,W-32,81);
            Box(frame,new("0B1F2E"),Edge,6);
            Text(title,30,frame.Position.Y+21,W-60,14,ink,heavy);
            string value=string.IsNullOrWhiteSpace(detail)?"暂无记录":detail;
            Text(value,30,frame.Position.Y+53,W-60,16,White);
            areas[266+i]=frame;hints[266+i]=title+"\n"+value;
        }
        Evidence(0,"检查点",panel.Checkpoint,Mint);
        Evidence(1,"本房尝试",panel.History,Sky);
        Evidence(2,"最近一次判断",panel.Detail,Sky);
        Evidence(3,"重开后",panel.Resume,Amber);
        AdaptiveFooter("重开房间需手动确认 · 此页不会执行重开",Amber);
    }
}
