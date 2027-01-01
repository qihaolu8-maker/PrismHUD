using System;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    const int DreadPageSize=3;
    int dreadIndex,dreadPage;
    bool dreadGuide,compareDread;
    DreadBoard board;

    void ResetDread(){
        if(down is >=421 and <=449 or 550)down=-1;
        dreadIndex=dreadPage=0;dreadGuide=compareDread=false;board=null;
    }
    void DreadPress(int id){
        int count=DreadRules.All.Length;
        if(id==550 && !dreadGuide && compareDread && !b.Driving && !PilotGuard.Confirmation.Waiting){
            b.Policy.BlastPriority=!b.Policy.BlastPriority;
            Save();
        }else if(id is 421 or 422 or 447){
            dreadGuide=id==422;compareDread=id==447;dreadPage=0;
            compassNext=0;board=null;b.DropCompass();
        }
        else if(!dreadGuide && id is 423 or 424)dreadPage=Math.Max(0,dreadPage+(id==423?-1:1));
        else if(dreadGuide && count>0){
            if(id is 425 or 426)dreadIndex=(dreadIndex+count+(id==425?-1:1))%count;
            else if(id>=430 && id<430+count)dreadIndex=id-430;
        }
        Surface.QueueRedraw();
    }

    void DrawDread(){
        float third=(W-44)/3;
        Chip(421,new R(16,165,third,34),"当前领地",!dreadGuide&&!compareDread);
        Chip(447,new R(22+third,165,third,34),"打法对照",compareDread,
            "比较同一局面的模型首步与领地试算，单列爆炸扣血。不进行操作。");
        Chip(422,new R(28+third*2,165,third,34),W<450?"领地图鉴":$"领地图鉴 · {DreadRules.All.Length}",dreadGuide,
            "浏览静态规则示例，不修改当前领地。");
        if(dreadGuide){DrawDominions();return;}
        if(compareDread){DrawDreadBoard();return;}
        if(!b.Solo || PilotGuard.Moving || dread==null){
            dreadPage=0;
            FieldEmpty("未确认当前恐惧领地","非恐惧模式也可查看上方领地图鉴");
            return;
        }
        var rule=dread.Boss||string.IsNullOrWhiteSpace(dread.Dominion)?null:DreadRules.Find(dread.Dominion);
        bool unclear=dread.Uncertain || !dread.Boss&&rule==null;
        var ink=unclear?Amber:dread.Boss?Sky:Mint;
        Box(new R(16,211,W-32,140),new Color("091D2A").Lerp(ink,.055f),Edge,7);
        Rect(30,211,68,2,ink);
        Text(dread.Boss?"首领战 · 不沿用领地":rule?.Name??"领地未识别",29,234,W-149,19,White,heavy);
        Text(unclear||dread.Act<1?"待核实":$"第 {dread.Act} 幕",W-112,234,83,14,ink,heavy,HorizontalAlignment.Right);
        DreadText(274,"机制",dread.Boss?"不套用普通战斗领地；仍核对本场实际状态。":
            rule?.Effect??"当前效果未收录，不能按其他领地规则估算。",ink);
        DreadText(319,"对策",dread.Boss?"核对首领自身意图、能力与回合末代价。":
            rule?.Advice??"请查看游戏中的领地说明，逐项确认后再行动。",Sky);
        if(!b.InCombat){
            dreadPage=0;
            Text("战斗外仅显示领地规则",18,414,W-36,18,Sky,heavy,HorizontalAlignment.Center);
            Text("进入战斗后，按可见状态核对回合末代价",18,449,W-36,14,Muted,sans,HorizontalAlignment.Center);
            return;
        }
        DrawDreadCosts(dread,b.Forecast,unclear);
        DrawDreadEnemies(dread.Enemies,unclear);
    }

    // Allow a second line on narrow panels. The complete text remains
    // available on hover; these inspection rows never activate anything.
    void DreadText(float y,string label,string text,Color ink){
        float x=82,width=W-x-29;
        Text(label,29,y,46,15,ink,heavy);
        Rect(70,y-10,1,20,Edge);
        int px=Math.Max(1,(int)MathF.Round(14*density));
        bool Fits(string s)=>sans.GetStringSize(s,HorizontalAlignment.Left,-1,px).X<=width*density;
        if(Fits(text))Text(text,x,y,width,14,White);
        else{
            int n=1;
            while(n<text.Length && Fits(text[..(n+1)]))n++;
            if(n>1&&char.IsHighSurrogate(text[n-1]))n--;
            Text(text[..n],x,y-9,width,14,White);
            Text(text[n..],x,y+9,width,14,White);
        }
        int id=label=="机制"?442:443;
        areas[id]=new R(21,y-20,W-42,40);hints[id]=label+" · "+text;
    }

    void DrawDreadCosts(DreadFacts data,Threat hit,bool unclear){
        // Samples are independent. Never reuse HP from a different phase or
        // add the same turn-end effects to the projection a second time.
        bool sync=hit.InDread && hit.PlayerTurn && hit.Turn>0 && !b.AwaitingScreen &&
            !hit.UpdatingIntent && !hit.RespawnFading && hit.DreadLimit==data.Sloth &&
            (long)data.Hunger+data.Wither==hit.EndDamage && data.Beckon==hit.EndLoss;
        bool known=sync && hit.Complete && !unclear;
        Text("回合末代价",18,375,110,16,White,heavy);
        Text(known?$"敌袭 {hit.Incoming}  ·  格挡 {hit.Block}":"来袭与代价待复核",127,375,W-146,14,
            known?Sky:Amber,sans,HorizontalAlignment.Right);
        int columns=data.Sloth.HasValue?3:2;
        float cell=(W-32-6*(columns-1))/columns;
        void Metric(int i,string label,int value,Color tint){
            float x=16+i*(cell+6);
            Box(new R(x,394,cell,62),new("0C2231"),Edge,6);
            Text(label,x+4,411,cell-8,14,Muted,sans,HorizontalAlignment.Center);
            Text(sync&&!data.Uncertain&&value>=0?value.ToString():"—",x+4,437,cell-8,20,tint,heavy,HorizontalAlignment.Center);
        }
        Metric(0,"可挡伤害",hit.EndDamage,Sky);
        Metric(1,"穿盾失血",hit.EndLoss,hit.EndLoss>0?Red:White);
        if(data.Sloth is int remaining)Metric(2,"还能出牌",remaining,remaining==0?Amber:Mint);
        string summary=!known?"信息不全 · 暂不合算余血":
            hit.Level==Danger.Lethal?"预计致命 · 先别结束回合":
            $"合并估损 {hit.LossText}   ·   生命 {hit.HP} → {hit.Remaining}";
        Text(summary,18,481,W-36,16,!known?Amber:hit.Level==Danger.Lethal?Red:White,heavy,HorizontalAlignment.Center);
    }

    void DrawDreadEnemies(DreadEnemy[] enemies,bool unclear){
        string Value(int n)=>n<0?"?":n>0?n.ToString():unclear?"—":"无";
        int pages=Math.Max(1,(enemies.Length+DreadPageSize-1)/DreadPageSize);
        dreadPage=Math.Clamp(dreadPage,0,pages-1);
        Text("敌方状态",18,523,94,16,White,heavy);
        if(pages>1){
            if(dreadPage>0)Chip(423,new R(W-147,506,37,31),"‹");
            if(dreadPage+1<pages)Chip(424,new R(W-53,506,37,31),"›");
            Text($"{dreadPage+1}/{pages}",W-110,522,57,14,Sky,heavy,HorizontalAlignment.Center);
        }
        if(enemies.Length==0)Text("暂无可列出的敌方状态",17,595,W-34,15,Muted,sans,HorizontalAlignment.Center);
        int first=dreadPage*DreadPageSize;
        for(int i=0;i<DreadPageSize && first+i<enemies.Length;i++){
            var foe=enemies[first+i];float y=547+i*40;
            var frame=new R(16,y,W-32,34);
            Box(frame,new("0B1D2B"),Edge,5);
            Text(foe.Name,28,y+17,W-219,15,White,heavy);
            Text("爆炸 "+Value(foe.Explosive),W-193,y+17,80,14,foe.Explosive!=0?Amber:Muted,heavy,HorizontalAlignment.Center);
            Text("滑溜 "+Value(foe.Slippery),W-106,y+17,80,14,foe.Slippery<0?Amber:foe.Slippery>0?Sky:Muted,heavy,HorizontalAlignment.Center);
            areas[444+i]=frame;hints[444+i]=foe.Name+$"\n爆炸 {Value(foe.Explosive)} · 滑溜 {Value(foe.Slippery)}"+
                (foe.Explosive<0||foe.Slippery<0?"\n? 表示这项数值未核实。":"");
        }
        Rect(17,680,W-34,1,Edge);
        Text("击杀前另核对爆炸 · 不预测后续触发效果",16,704,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void DrawDominions(){
        var all=DreadRules.All;
        dreadIndex=Math.Clamp(dreadIndex,0,all.Length-1);
        Text("规则示例 · 不代表当前生效",17,225,W-34,15,Amber,heavy,HorizontalAlignment.Center);
        float w=(W-44)/3;
        for(int i=0;i<all.Length;i++)
            Chip(430+i,new R(16+i%3*(w+6),248+i/3*43,w,36),all[i].Name,
                i==dreadIndex,all[i].Name+"\n"+all[i].Effect+"\n"+all[i].Advice);
        var item=all[dreadIndex];
        Box(new R(16,436,W-32,204),new("0D2232"),Edge,7);
        Rect(30,436,66,2,Mint);
        Text(item.Name,29,468,W-121,20,Mint,heavy);
        Text($"{dreadIndex+1:00} / {all.Length}",W-108,468,79,15,Sky,numbers,HorizontalAlignment.Right);
        Rect(29,494,W-58,1,Edge);
        DreadText(529,"机制",item.Effect,Mint);
        DreadText(593,"对策",item.Advice,Sky);
        Chip(425,new R(16,659,93,37),"上一种");
        Chip(426,new R(W-109,659,93,37),"下一种");
        Text("图鉴模式",111,677,W-222,14,Muted,sans,HorizontalAlignment.Center);
    }
}
