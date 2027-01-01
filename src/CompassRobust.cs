using System;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    // Separate from the single-turn budget and Horizon's pressure selector.
    // The immutable report is the identity of every data-bound hit region.
    Robust robustSource;
    bool robustNoPotions;
    int robustReserve,robustPage,robustDetail=-1,robustAI=-1;
    const int RobustPageSize=4;
    bool SlimRobust=>W<510;

    void ResetRobust(){
        if(down is >=481 and <=519)down=-1;
        robust=robustSource=null;robustNoPotions=false;
        robustReserve=robustPage=0;robustDetail=robustAI=-1;
    }

    void RobustPress(int id){
        if(id==481){
            robustMode=false;ResetRobust();
            return;
        }
        if(id is >=482 and <=485){
            if(id==482)robustNoPotions=!robustNoPotions;
            else if(robustReserve==id-483)return;
            else robustReserve=id-483;
            robust=robustSource=null;robustDetail=robustAI=-1;robustPage=0;
            return;
        }
        if(robustSource==null || !ReferenceEquals(robustSource,robust))return;
        int n=robust.Rows.Length;
        if(robustDetail>=0){
            if(id==494)robustDetail=-1;
            else if(n>1 && id is 495 or 496){
                robustDetail=(robustDetail+n+(id==495?-1:1))%n;
                robustPage=robustDetail/RobustPageSize;
            }
            return;
        }
        if(id==488 && robustPage>0)robustPage--;
        else if(id==493 && (robustPage+1)*RobustPageSize<n)robustPage++;
        else{
            int index=id switch {
                486=>robustAI,487=>robust.Preferred,
                >=489 and <=492=>robustPage*RobustPageSize+id-489,_=>-1
            };
            if((uint)index<(uint)n){
                robustDetail=index;robustPage=index/RobustPageSize;
            }
        }
    }

    void DrawRobust(){
        bool slim=SlimRobust;
        Chip(481,new R(16,165,slim?91:110,33),"‹ 两回合",false,"返回原压力档，不改变另外两页的预算。");
        Text("稳健首步",slim?118:141,181,99,20,Mint,heavy);
        if(W>=590)Text("三档压力假设  /  只读试算",244,181,W-398,14,Sky,sans,HorizontalAlignment.Right);
        Chip(526,new R(W-(slim?116:140),165,slim?100:124,33),"斩杀对照 ›",false,
            "根据当前可出手牌核对伤害、攻击目标和消除的威胁，不继承本页预算。",Amber);
        var data=b.Solo && robust!=null && robust.Reserve==robustReserve && robust.NoPotions==robustNoPotions?
            robust:null;
        if(!ReferenceEquals(robustSource,data)){
            if(down is >=486 and <=519)down=-1;
            robustSource=data;robustPage=0;robustDetail=robustAI=-1;
            if(data?.Model!=null)robustAI=Array.FindIndex(data.Rows,r=>r.ChoiceIndex==data.Model.ChoiceIndex);
        }
        DrawRobustBudget(data?.Hit);
        if(data==null || data.Rows.Length==0){
            FieldEmpty(!b.Solo?"仅支持单人对局":data?.Status??"等待可核实的战况",
                data?.Reason is {Length:>0} why?why:"需要可见来袭、可用首步和稳定的手牌");
            if(robustNoPotions || robustReserve>0)
                Text("可重新允许用药或将留能调回 0",16,469,W-32,15,Amber,sans,HorizontalAlignment.Center);
        }else if(robustDetail<0)DrawRobustList(data);
        else DrawRobustDetail(data,data.Rows[robustDetail]);
        Rect(16,663,W-32,1,Edge);
        Text(slim?"不改变 AI 建议 · 接管不继承预算":"本页不改变 AI 建议 · 接管不继承试算预算，用药另按设置",
            16,676,W-32,14,Sky,sans,HorizontalAlignment.Center);
        string keys=b.Keys[0]+"/"+b.Keys[1];
        Text(slim?$"{keys} 稳健：多步择优＋危险暂停＋自动出牌":
            $"稳健择优仅比较出牌 · 需多步择优、危险暂停、战斗自动和 {keys} 接管",
            16,696,W-32,14,White,sans,HorizontalAlignment.Center);
        string limit=data?.Hit.InDread==true?"不外推恐惧效果":"不预测抽牌";
        Text(limit+" · 不继承格挡 · 下轮最多一瓶",16,716,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void DrawRobustBudget(Threat? hit){
        bool slim=SlimRobust;
        float w=slim?91:118,cell=slim?35:58,x=16+w+(slim?45:62);
        Chip(482,new R(16,207,w,32),robustNoPotions?"不用药 · 开":"不用药 · 关",robustNoPotions,
            "仅在本页的两回合试算中排除药水。稳健首步接管只比较出牌；如需禁用自动喝药，请把接管策略中的「使用药水」设为手动。");
        Text("留能",17+w,223,x-18-w,15,White,heavy,HorizontalAlignment.Center);
        for(int i=0;i<3;i++)
            Chip(483+i,new R(x+i*(cell+4),207,cell,32),slim?i.ToString():i+" 费",i==robustReserve,
                i==0?"允许本轮花完当前能量。":"只限制本轮模拟花费，多留的能量不带到下轮。");
        float left=x+3*(cell+4);
        string energy=hit is {Complete:true,Energy:>=0} h?
            (slim?"":"原能量 "+h.Energy+" → ")+"可用 "+Math.Max(0,h.Energy-robustReserve):"待核实";
        Text(energy,left,223,W-17-left,14,robustReserve>0?Amber:Muted,sans,HorizontalAlignment.Right);
    }

    static string RobustMove(RobustRow row,bool shortName){
        var step=row.First.Steps[0];
        return shortName?step.Name+(step.Target>=0?$" → #{step.Target}":""):step.Label;
    }
    static string RobustQuality(RobustRow row)=>row.First.Remaining==0?"本轮致命":
        !row.Verified?"仅估算":row.Tied?"同分示例":"基础值已核";
    static string RobustTip(RobustRow row)=>PlanSlot(row.First.Steps[0])+" · "+row.First.Route+
        $"\n{RobustQuality(row)} · 存活 {row.Survived}/3 档 · 最差余 {row.Worst} 血 · 最多耗 {row.Spent} 瓶"+
        (ImpactNote(row.First) is {Length:>0} impact?"\n"+impact:"")+
        "\n点击查看各档的用药、余血与依据。";

    void DrawRobustList(Robust data){
        bool slim=SlimRobust;
        float width=(W-40)/2;
        void Feature(bool ai,int index){
            float x=ai?24+width:16;
            var tile=new R(x,248,width,74);
            var tint=ai?Sky:index<0?Amber:Mint;
            bool active=index>=0;
            Box(tile,new Color("091D2B").Lerp(tint,active && Hover(tile)?.15f:.055f),
                active && Hover(tile)?tint:new Color("173548").Lerp(tint,.24f),7);
            string label=ai?"AI 首步":active?"试算优先":"不作推举";
            Text(label,x+10,265,width-20,15,tint,heavy);
            if(!active){
                Text(ai?"未纳入本次比较":data.Truncated?"比较范围已截断":"查看下方依据",x+10,295,width-20,14,Muted);
                return;
            }
            var row=data.Rows[index];
            Text($"最差 {row.Worst} 血",x+width-(slim?75:107),265,slim?66:96,14,row.Worst>0?tint:Red,heavy,HorizontalAlignment.Right);
            Text(RobustMove(row,slim),x+10,288,width-31,slim?15:17,White,heavy);
            Text("›",x+width-20,288,12,18,tint,heavy);
            Text(slim?$"活 {row.Survived}/3 档 · 耗药≤{row.Spent}":$"存活 {row.Survived}/3 档  ·  最多耗 {row.Spent} 瓶  ·  {RobustQuality(row)}",
                x+10,308,width-20,13,Muted);
            int id=ai?486:487;areas[id]=tile;hints[id]=label+" · "+RobustTip(row);
        }
        Feature(false,data.Preferred);Feature(true,robustAI);

        float col=slim?Math.Min(183,W*.38f):W*.35f;
        float cell=(W-col-36)/4;
        Text(slim?"首步  /  余血":"首步  /  预计余血",24,341,col-28,14,Muted,heavy);
        for(int k=0;k<4;k++){
            string name=k switch{0=>"本轮",1=>slim?"同档":"同来袭",2=>"+5",_=>"+10"};
            Text(name,col+k*cell,341,cell,14,k==0?White:k==1?Sky:Amber,heavy,HorizontalAlignment.Center);
        }
        int start=robustPage*RobustPageSize;
        for(int i=0;i<RobustPageSize && start+i<data.Rows.Length;i++){
            int index=start+i;
            var r=data.Rows[index];var step=r.First.Steps[0];
            bool lead=index==data.Preferred,ai=index==robustAI;
            var tone=lead?Mint:ai?Sky:Muted;
            float y=356+i*60;
            var box=new R(16,y,W-32,55);
            Box(box,new Color("0B1E2C").Lerp(tone,Hover(box)?.13f:lead?.05f:0),Hover(box)?tone:Edge,6);
            if(lead || ai)Rect(16,y+7,3,41,tone);
            Text(RobustMove(r,slim),25,y+17,col-31,16,White,heavy);
            string label=(ai?"AI · ":"")+PlanSlot(step);
            if(!r.Verified || r.Tied || !slim)label+=" · "+(slim?(!r.Verified?"估":"同分"):RobustQuality(r));
            Text(label,25,y+38,col-29,13,!r.Verified?Amber:tone);
            for(int k=0;k<4;k++){
                int? hp=k==0?r.First.Remaining:r.Replies[k-1]?.Remaining;
                float x=col+cell*k;
                if(k<=1)Rect(x,y+8,1,39,Edge);
                var ink=!hp.HasValue?Muted:hp==0?Red:!r.Verified?Amber:k==0?White:k==3?Mint:Sky;
                Text(hp?.ToString()??"—",x+2,y+20,cell-4,slim?17:19,ink,numbers,HorizontalAlignment.Center);
                float span=cell*.66f;
                Rect(x+cell*.17f,y+37,span,4,Edge);
                if(hp>0)Rect(x+cell*.17f,y+37,span*hp.Value/data.Hit.MaxHP,4,ink);
            }
            Text("›",W-34,y+26,14,19,tone,heavy);
            areas[489+i]=box;hints[489+i]=RobustTip(r);
        }
        int pages=(data.Rows.Length+RobustPageSize-1)/RobustPageSize;
        if(robustPage>0)Chip(488,new R(16,600,34,30),"‹",false,"上一页首步");
        if(robustPage+1<pages)Chip(493,new R(W-50,600,34,30),"›",false,"下一页首步");
        string page=$"{robustPage+1} / {pages}  ·  来袭 {data.Hit.Incoming}  ·  {data.Rows.Length} 首步";
        if(!slim)page+=$"  ·  {data.Routes} 条后续  ·  点行查看";
        Text(page,54,615,W-108,14,Muted,sans,HorizontalAlignment.Center);
        Text(data.Reason,17,646,W-34,15,data.Preferred<0?Amber:White,sans,HorizontalAlignment.Center);
    }

    void DrawRobustDetail(Robust data,RobustRow row){
        bool slim=SlimRobust;
        var first=row.First;
        bool multiple=data.Rows.Length>1;
        if(multiple){
            Chip(495,new R(16,249,32,31),"‹",false,"上一种首步");
            Chip(496,new R(100,249,32,31),"›",false,"下一种首步");
            Text($"{robustDetail+1}/{data.Rows.Length}",49,265,50,14,White,sans,HorizontalAlignment.Center);
        }
        Chip(494,new R(W-111,249,95,31),"返回列表",true);
        float label=multiple?140:18;
        string title=robustDetail==robustAI?"AI 首步":robustDetail==data.Preferred?"试算优先":"首步详情";
        Text(title+(slim?"":"  ·  "+RobustMove(row,false)),label,265,W-label-117,16,Sky,heavy);
        Text($"本轮 {data.Hit.HP} → {first.Remaining} 血",17,300,W*.49f-20,17,first.Remaining==0?Red:White,heavy);
        Text(PlanPrice(first.Cost,first.Stars,first.Potions),W*.49f,300,W*.51f-18,15,Sky,sans,HorizontalAlignment.Right);
        bool whole=first.Steps.Length<=2,roomy=first.Steps.Length<=4;
        float side=whole?W-32:(W-38)/2,pitch=roomy?47:32;
        for(int i=0;i<first.Steps.Length;i++){
            var step=first.Steps[i];
            float x=16+(whole?0:i%2*(side+6)),y=318+(whole?i:i/2)*pitch;
            var tile=new R(x,y,side,pitch-3);
            Box(tile,new(i==0?"123448":"0D2332"),i==0?Sky:Edge,5);
            float mid=tile.GetCenter().Y;
            string name=step.Name+(step.Target<0?"":" → #"+step.Target);
            string cost=PlanSlot(step)+(step.Potion?"":$" · {step.Cost} 费"+(step.Stars>0?$" · {step.Stars} 星":""));
            string effect=(step.Damage>0?$"伤害 {step.Damage}"+(step.Hits>1?"×"+step.Hits:"")+"  ":"")+
                (step.Heal>0?$"回复 {step.Heal}  ":"")+(step.Block>0?$"格挡 {step.Block}  ":"")+
                (step.HpCost>0?$"失血 {step.HpCost}  ":"")+(step.AppliesVulnerable?"易伤":"");
            Text((i+1).ToString("00"),x+7,mid,24,14,step.Potion?Amber:Sky,numbers);
            if(whole){
                Text(name,x+35,mid,side*.42f-38,15,White,heavy);
                Text(cost,x+side*.42f,mid,side*.34f,14,step.Potion?Amber:Sky);
                Text(effect.Trim(),x+side*.76f,mid,side*.24f-10,14,White,sans,HorizontalAlignment.Right);
            }else{
                Text(name,x+35,mid-(roomy?9:0),side-40,14,White);
                if(roomy)Text(slim?cost:cost+"  /  "+effect.Trim(),x+35,mid+10,side-40,13,Muted);
            }
            areas[497+i]=tile;hints[497+i]=step.Label+"\n"+cost+" · "+effect.Trim();
        }
        string output=$"输出 {row.Damage}  ·  加挡 {first.Block}  ·  估损 {first.Loss}";
        Text(output,18,430,W-36,15,White);
        string quality=data.Truncated?"搜索已截断":RobustQuality(row);
        string extra=first.Reached>0?$"达线 {first.Reached}/{data.Hit.EnemyCount}，不扣来袭":
            first.Remaining==0?"本轮有致命风险，不续算":row.Tied?"同分，仅列一种后续":"三档共用本轮牌序";
        Text(quality+" · "+extra,18,453,W-36,14,first.Remaining==0?Red:!row.Verified || data.Truncated?Amber:Muted);
        for(int i=0;i<3;i++){
            float y=475+i*44;
            var tile=new R(16,y,W-32,40);
            Box(tile,new("0C2231"),Edge,5);
            var next=row.Replies[i];
            string pressureName=i==0?"同档":"+"+i*5;
            Text(pressureName,24,y+20,40,15,i==0?Sky:Amber,heavy);
            Text((slim?"":"来袭 ")+(data.Hit.Incoming+i*5),66,y+20,slim?34:88,15,White,heavy);
            float left=slim?101:151;
            if(next==null){
                Text("本轮致命风险 · 不续算",left,y+20,W-left-25,14,Red);
                continue;
            }
            string bottle=next.Bottle is HandStep s?slim?"药 "+(s.Slot+1):PlanSlot(s)+" · "+s.Name:"不喝药";
            string gain=next.Block>0?"挡 "+next.Block:next.Restored>0?"回 "+next.Restored:"—";
            float life=slim?W-80:W-111;
            float loss=life-(slim?45:69),bonus=loss-(slim?44:72);
            Text(bottle,left,y+20,bonus-left-2,14,next.Bottle.HasValue?Sky:Muted);
            Text(gain,bonus,y+20,loss-bonus-2,14,White);
            Text("−"+next.Loss,loss,y+20,life-loss-3,15,next.Loss>0?Amber:Muted);
            Text("余 "+next.Remaining,life,y+20,W-life-25,17,next.Remaining==0?Red:!row.Verified?Amber:Mint,heavy,HorizontalAlignment.Right);
            areas[503+i]=tile;hints[503+i]=$"假设来袭 {data.Hit.Incoming+i*5} · {ReplyName(next)}\n"+
                $"预计回复 {next.Restored} · 加挡 {next.Block} · 估损 {next.Loss} · 余 {next.Remaining} 血";
        }
        Text($"存活 {row.Survived}/3 档  ·  最差 {row.Worst} 血  ·  最多耗 {row.Spent} 瓶",16,627,W-32,15,
            row.Worst==0?Amber:White,heavy,HorizontalAlignment.Center);
        Text("三档是独立假设，药水不在三档间连用",16,649,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
}
