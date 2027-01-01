using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    FinishSearch finishSource;
    FinishLine[] finishRows=[];
    int finishPage,finishDetail=-1;
    const int FinishPerPage=4;

    void ResetFinish(){
        if(down is >=527 and <=549)down=-1;
        finish=finishSource=null;finishRows=[];
        finishPage=0;finishDetail=-1;
    }
    void FinishPress(int id){
        if(id==527){finishMode=false;ResetFinish();return;}
        if(finishSource==null || !ReferenceEquals(finishSource,finish))return;
        int count=finishRows.Length;
        if(finishDetail>=0){
            if(id==534)finishDetail=-1;
            else if(count>1 && id is 535 or 536){
                finishDetail=(finishDetail+count+(id==535?-1:1))%count;
                finishPage=finishDetail/FinishPerPage;
            }
        }else if(id==528 && finishPage>0)finishPage--;
        else if(id==529 && (finishPage+1)*FinishPerPage<count)finishPage++;
        else if(id is >=530 and <=533){
            int index=finishPage*FinishPerPage+id-530;
            if(index<count)finishDetail=index;
        }
    }

    static string FinishMove(HandStep step,bool compact=false){
        if(step.Target<0)return step.Name+(step.Enemy=="全体"?" → 全体":"");
        return step.Name+" → "+(compact?"":step.Enemy+" ")+"#"+step.Target;
    }
    static string FinishRoute(TurnLine line)=>string.Join("  ›  ",line.Steps.Select(s=>FinishMove(s)));
    string FinishLabel(FinishLine row){
        if(row.Line.Remaining==0)return "致命风险";
        if(!row.Verified || !finishSource.Complete || finishSource.Truncated)return "仅估算";
        return row.Full?"全灭达线":row.ThreatRemoved>0?"威胁达线":row.Line.Reached>0?"部分达线":"未达线";
    }
    Color FinishInk(FinishLine row)=>row.Line.Remaining==0?Red:
        !row.Verified || !finishSource.Complete || finishSource.Truncated?Amber:
        row.Full?Mint:row.ThreatRemoved>0?Sky:Muted;

    void DrawFinish(){
        bool slim=SlimPlan;
        Chip(527,new R(16,165,slim?108:127,33),"‹ 稳健首步",false,"返回稳健首步，保留原试算预算。");
        Text("斩杀对照",slim?134:158,181,100,20,White,heavy);
        Text(slim?"只读试算":"本轮可见出牌  /  只读试算",slim?231:265,181,W-(slim?249:283),14,Sky,sans,HorizontalAlignment.Right);
        var data=b.Solo?finish:null;
        if(!ReferenceEquals(data,finishSource)){
            if(down is >=528 and <=549)down=-1;
            finishSource=data;finishRows=data?.Rows??[];finishDetail=-1;finishPage=0;
        }
        if(finishRows.Length==0){
            FieldEmpty(!b.Solo?"仅支持单人对局":data?.Status??"等待可核实的战况",
                "需要当前可出的牌、可见意图和明确目标");
        }else{
            var top=finishRows[0];
            var ink=top.Line.Remaining==0?Red:!data.Complete || data.Truncated || data.Tied?Amber:Sky;
            Box(new R(16,208,W-32,57),new("0D2332"),Edge,7);
            Rect(16,216,3,41,ink);
            Text(data.Status,28,225,W-55,17,ink,heavy);
            string counts=$"{finishRows.Length} 个首步 · {data.Seen} 条序列 · 最深 {data.Depth} 步";
            Text(counts,28,248,W-55,14,Muted);
            if(finishDetail<0)DrawFinishRows();
            else DrawFinishSteps(finishRows[finishDetail]);
        }
        Rect(16,665,W-32,1,Edge);
        Text(slim?"威胁为达线目标的来袭，估损未扣除":"威胁 = 达线目标原有的来袭；估损不扣除来袭，也不保证击杀",
            16,685,W-32,14,Amber,sans,HorizontalAlignment.Center);
        Text(slim?"独立试算 · 不继承预算，不改变接管":"独立试算 · 不继承稳健页的预算，不用药，不改变接管",
            16,708,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void DrawFinishRows(){
        bool slim=SlimPlan;
        int start=finishPage*FinishPerPage;
        for(int i=0;i<FinishPerPage && start+i<finishRows.Length;i++){
            var row=finishRows[start+i];var line=row.Line;var ink=FinishInk(row);
            float y=275+i*81;
            var tile=new R(16,y,W-32,76);
            Box(tile,new Color("0A1D2B").Lerp(ink,Hover(tile)?.14f:.035f),Hover(tile)?ink:Edge,6);
            Text((start+i+1).ToString("00"),25,y+17,25,15,ink,numbers);
            Text(FinishMove(line.Steps[0],slim),54,y+17,W-167,17,White,heavy);
            Text(FinishLabel(row)+"  ›",W-108,y+17,82,15,ink,heavy,HorizontalAlignment.Right);
            string how=line.Steps.Length==1?PlanSlot(line.Steps[0])+" · 单步":
                "后续 · "+string.Join("  ›  ",line.Steps.Skip(1).Select(s=>FinishMove(s,slim)));
            Text(how,26,y+39,W-52,14,Muted);
            string points=slim?$"{line.Cost}费 · 输出 {line.Damage} · 达线 {line.Reached}":
                $"耗 {line.Cost} 费  ·  输出 {line.Damage}  ·  {line.Reached} 敌达线  ·  估损 {line.Loss}";
            float tail=slim?134:208;
            Text(points,26,y+60,W-tail-30,14,White);
            Text($"威胁 {row.ThreatRemoved}  ·  余 {line.Remaining} 血",W-tail,y+60,tail-26,14,
                line.Remaining==0?Red:ink,heavy,HorizontalAlignment.Right);
            areas[530+i]=tile;
            hints[530+i]=FinishLabel(row)+" · "+FinishRoute(line)+
                $"\n{PlanPrice(line.Cost,line.Stars,0)} · 挡 {line.Block} · 估损 {line.Loss} · 点击看步骤";
        }
        int pages=(finishRows.Length+FinishPerPage-1)/FinishPerPage;
        if(finishPage>0)Chip(528,new R(16,600,37,30),"‹",false,"上一页首步");
        if(finishPage+1<pages)Chip(529,new R(W-53,600,37,30),"›",false,"下一页首步");
        Text($"{finishPage+1} / {pages}   ·   点路线查看步骤",56,615,W-112,14,Sky,sans,HorizontalAlignment.Center);
        string scope=finishSource.Truncated?"限深或截断 · 不代表完整搜索":!finishSource.Complete?"部分效果未核实，不据此改荐":
            finishSource.Tied?"首步并列，排列顺序不代表优劣":"输出含破盾 · 达线按本轮可见效果估算";
        Text(scope,16,647,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void DrawFinishSteps(FinishLine row){
        var line=row.Line;var ink=FinishInk(row);
        bool slim=SlimPlan,many=finishRows.Length>1;
        if(many){
            Chip(535,new R(16,274,31,31),"‹",false,"上一个首步");
            Text($"{finishDetail+1}/{finishRows.Length}",47,290,51,14,White,sans,HorizontalAlignment.Center);
            Chip(536,new R(98,274,31,31),"›",false,"下一个首步");
        }
        float x=many?137:18;
        Text(FinishLabel(row)+(slim?"":" · "+PlanSlot(line.Steps[0])),x,290,W-x-116,16,ink,heavy);
        Chip(534,new R(W-110,274,94,31),"返回列表",true);
        float cell=(W-32)/4;
        void Stat(int i,string name,int value,Color tone){
            float sx=16+i*cell;
            if(i>0)Rect(sx,315,1,41,Edge);
            Text(name,sx+2,325,cell-4,13,Muted,sans,HorizontalAlignment.Center);
            Text(value.ToString(),sx+2,347,cell-4,19,tone,numbers,HorizontalAlignment.Center);
        }
        Stat(0,"输出含挡",line.Damage,White);Stat(1,"达线数",line.Reached,ink);
        Stat(2,"威胁",row.ThreatRemoved,Amber);Stat(3,"预计余血",line.Remaining,line.Remaining==0?Red:White);
        float pitch=Math.Min(116,252/line.Steps.Length);
        bool expanded=pitch>=84;
        for(int i=0;i<line.Steps.Length;i++){
            var s=line.Steps[i];
            float y=365+i*pitch;
            var tile=new R(16,y,W-32,pitch-(expanded?7:3));
            Box(tile,new(i==0?"113347":"0A1E2C"),i==0?Sky:Edge,5);
            float head=y+(expanded?18:11),info=y+(expanded?40:29);
            Text((i+1).ToString("00"),24,head,24,14,Sky,numbers);
            Text(FinishMove(s),54,head,W-156,expanded?17:15,White,heavy);
            string before=s.Target>=0?$"击前 {s.Endurance-s.TargetBlock} 血 / {s.TargetBlock} 挡":"";
            string effect=s.Block>0?$"加挡 {s.Block}":s.Damage>0?$"基数 {s.Damage}"+(s.Hits>1?"×"+s.Hits:""):
                s.AppliesVulnerable?"":"自身效果";
            string detail=string.Join(" · ",new[]{before,effect,s.Vulnerable?"已有易伤":"",
                s.AppliesVulnerable?"尝试施加易伤":"",s.Slippery>0?"滑溜 "+s.Slippery:"",
                s.Cap>0?"单次上限 "+s.Cap:"",s.Explosive>0?"爆炸 "+s.Explosive:""}.Where(t=>t.Length>0));
            Text(detail,54,info,W-81,expanded?14:13,Muted);
            string price=s.Cost+" 费"+(s.Stars>0?$" · {s.Stars} 星":"");
            Text(price,W-100,head,73,14,Amber,heavy,HorizontalAlignment.Right);
            if(expanded){
                bool single=s.Target>=0 && s.Endurance>0 && row.Verified && finishSource.Complete && !finishSource.Truncated;
                string note=PlanSlot(s)+" · "+(s.Target>=0?"单体":"全体"==s.Enemy?"全体":"自身");
                if(single){
                    int left=s.Endurance-s.HitTarget(true,s.Endurance,s.Vulnerable,out _);
                    note+=$" · 血盾 {s.Endurance} → {left}";
                    if(pitch>100){
                        Rect(54,y+87,W-84,4,Edge);
                        if(left>0)Rect(54,y+87,(W-84)*left/s.Endurance,4,Sky);
                    }
                }
                Text(note,54,y+(pitch>100?65:61),W-81,14,Sky,heavy);
            }
            areas[537+i]=tile;hints[537+i]=PlanSlot(s)+" · "+FinishMove(s)+"\n"+detail+" · "+price;
        }
        Text($"耗 {line.Cost} 费 · {line.Stars} 星  /  加挡 {line.Block} · 估损 {line.Loss}",17,626,W-34,
            15,White,heavy,HorizontalAlignment.Center);
        string impact=ImpactNote(line);
        Text(impact.Length>0?impact:"基数不含目标易伤，非最终伤害",17,649,W-34,14,
            impact.Length>0?Amber:Muted,sans,HorizontalAlignment.Center);
    }
}
