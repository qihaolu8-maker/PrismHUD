using System;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    const int DiffRows=4;
    int diffPage,diffSelection=-1;

    void ResetDiff()
    {
        diffPage=0;diffSelection=-1;
    }

    // This table never holds an action ticket. All controls navigate only
    // within the caller's snapshot; expanding a step cannot replay it.
    void DiffPress(int id)
    {
        if(attempt is not {Rows.Length:>0} data)return;
        int count=data.Rows.Length;
        if(id==360 && data.Matched && data.FirstDifference>0 && data.FirstDifference<=count){
            diffSelection=data.FirstDifference-1;
            diffPage=diffSelection/DiffRows;
        }else if(id==361 && diffPage>0){
            diffPage--;diffSelection=-1;
        }else if(id==362 && (diffPage+1)*DiffRows<count){
            diffPage++;diffSelection=-1;
        }else if(id is >=363 and <=366){
            int index=diffPage*DiffRows+id-363;
            if(index>=count)return;
            diffSelection=diffSelection==index?-1:index;
        }
    }

    static string DiffCost(AttemptAction action)
    {
        if(action.Potion)return "药水 · 不计手牌费用";
        static string Amount(int n)=>n<0?"—":n.ToString();
        return $"能量 {Amount(action.Energy)}   ·   星辰 {Amount(action.Stars)}";
    }

    static string DiffTurn(AttemptAction action)=>action.Turn>0?$"第 {action.Turn} 回合":"回合未核实";

    static string DiffTip(AttemptAction action,string missing)=>action==null?missing:
        $"{DiffTurn(action)}  {action.Label}  /  {DiffCost(action)}";

    void DrawCompassDiff()
    {
        if(attempt is not {Rows.Length:>0} data){
            ResetDiff();
            Box(new R(16,279,W-32,148),new("0B202E"),Edge,8);
            Text("暂无可核对的出牌记录",26,332,W-52,19,Mint,heavy,HorizontalAlignment.Center);
            Text("仅记录本场实际出牌和用药，不计入建议",26,375,W-52,14,Muted,sans,HorizontalAlignment.Center);
            return;
        }
        int count=data.Rows.Length,pages=(count+DiffRows-1)/DiffRows;
        diffPage=Math.Clamp(diffPage,0,pages-1);
        if(diffSelection>=count || diffSelection/DiffRows!=diffPage)diffSelection=-1;
        bool jump=data.Matched && data.FirstDifference>0 && data.FirstDifference<=count;
        bool narrow=W<470;
        float middle=W/2,span=Math.Clamp(W*.20f,80,126),cell=middle-span/2-35;
        float left=27,right=middle+span/2+8;
        var header=new R(16,165,W-32,63);
        var accent=jump||data.Pending?Amber:Mint;
        Box(header,new Color("0A1926").Lerp(accent,.065f),Edge,7);
        Rect(29,165,57,2,accent);
        float space=W-56-(jump?95:0);
        int previous=0,current=0;
        foreach(var item in data.Rows){
            if(item.Previous!=null)previous++;
            if(item.Current!=null)current++;
        }
        string status=data.Matched?$"上次 {previous} 步":"尚未匹配";
        status+=$"  ·  本次 {current} 步";
        if(data.Pending && data.Matched)
            status=narrow?$"已记致命风险 · 本次 {current} 步":status+"   /   已记录本次致命风险";
        Text(data.Summary,29,185,space,18,accent,heavy);
        Text(status,29,211,space,14,Muted);
        if(jump)Chip(360,new R(W-111,179,83,35),"首个不同",false,"定位并展开："+data.Summary,Amber);

        Text("上次实际",left,246,cell,15,Sky,heavy);
        Text("步骤 / 变化",middle-span/2,246,span,14,Muted,sans,HorizontalAlignment.Center);
        Text("本次实际",right,246,cell,15,Mint,heavy);
        string absent=data.Matched?"无对应步骤":"尚未匹配";
        void ActionCell(AttemptAction action,string missing,float x,float y,Color tint){
            if(action==null){
                Text(missing,x,y+35,cell,15,Muted);return;
            }
            string turn=DiffTurn(action);
            if(narrow && action.Potion && action.Turn>0)turn=action.Turn+" 回合";
            Text(turn+(action.Potion?" · 药水":narrow?"":" · 出牌"),x,y+14,cell,14,action.Potion?Amber:Muted);
            Text(action.Name,x,y+35,cell,17,White,heavy);
            string target=action.Target;
            // Keep the encounter slot visible even if a long name is clipped.
            int slot=narrow?target.LastIndexOf(" · 位",StringComparison.Ordinal):-1;
            if(slot>0)target=target[(slot+3)..]+" "+target[..slot];
            Text(target.Length==0?"目标 —":narrow?target:"→ "+target,x,y+56,cell,14,target.Length>0?tint:Muted);
        }
        for(int i=0;i<DiffRows;i++){
            int at=diffPage*DiffRows+i;
            if(at>=count)break;
            var row=data.Rows[at];
            float y=263+i*79;
            var r=new R(16,y,W-32,71);
            bool selected=at==diffSelection,first=jump && at==data.FirstDifference-1;
            var tone=first?Amber:selected?Mint:row.Current==null||row.Change=="一致"?Muted:Sky;
            areas[363+i]=r;
            hints[363+i]=$"第 {row.Step} 步 · {row.Change}\n上次：{DiffTip(row.Previous,absent)}\n本次：{DiffTip(row.Current,"尚未执行")}";
            Box(r,new Color("091D2C").Lerp(tone,selected?.115f:Hover(r)?.09f:first?.06f:0),
                first||selected?tone:Hover(r)?Aqua:Edge,6);
            if(first||selected)Rect(16,y+10,3,51,tone);
            ActionCell(row.Previous,absent,left,y,Sky);
            ActionCell(row.Current,"尚未执行",right,y,Mint);
            float col=middle-span/2;
            Rect(col,y+10,1,51,Edge);Rect(col+span-1,y+10,1,51,Edge);
            Text($"第 {row.Step} 步",col+2,y+16,span-4,14,Muted,sans,HorizontalAlignment.Center);
            string kind=narrow && row.Change.Length>5?row.Change.Replace("变化",""):row.Change;
            Text(kind,col+2,y+37,span-4,15,tone,heavy,HorizontalAlignment.Center);
            float dy=selected?-3:3;
            Line(middle-5,y+57-dy/2,middle,y+57+dy/2,tone,1.6f);
            Line(middle,y+57+dy/2,middle+5,y+57-dy/2,tone,1.6f);
        }
        if(diffSelection>=0){
            var entry=data.Rows[diffSelection];
            Box(new R(16,588,W-32,78),new("0A2730"),Aqua,6);
            Text($"第 {entry.Step} 步 · 消耗对照",29,605,W-58,15,Mint,heavy);
            Rect(middle,619,1,36,Edge);
            void Cost(AttemptAction action,string side,string missing,float x,Color tint){
                Text(side+" · "+(action?.Name??missing),x,628,middle-34,14,tint);
                Text(action==null?"—":DiffCost(action),x,649,middle-34,15,White,heavy);
            }
            Cost(entry.Previous,"上次",absent,left,Sky);
            Cost(entry.Current,"本次","尚未执行",middle+10,Mint);
        }else{
            Text("点击任一步，展开实际消耗",18,613,W-36,15,White,heavy,HorizontalAlignment.Center);
            Text("位次按首次记录排序，ID 表示名称未核实",18,641,W-36,14,Muted,sans,HorizontalAlignment.Center);
        }
        if(diffPage>0)Chip(361,new R(16,682,76,34),"上一页");
        if(diffPage+1<pages)Chip(362,new R(W-92,682,76,34),"下一页");
        Text($"{diffPage+1} / {pages}",94,699,W-188,16,White,heavy,HorizontalAlignment.Center);
    }
}
