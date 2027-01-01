using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

// A release at the guard is not a receipt from the game. Keep these rows
// separate from actual move reviews. No frame, player object or file is kept.
internal sealed class ControlJournal
{
    internal sealed record Entry(string Result,DecisionBrief Detail,string Reason);
    readonly List<Entry> records=new();
    internal IReadOnlyList<Entry> Rows=>records;
    internal void Clear()=>records.Clear();
    internal void Note(string result,DecisionBrief detail,string reason=null)
    {
        if(records.Count==32)records.RemoveAt(31);
        records.Insert(0,new(result,detail,reason??detail.Why));
    }
}

internal sealed partial class Bridge
{
    internal readonly ControlJournal Journal=new();
    internal readonly TempoLog Audit=new();
    internal TurnStudy Turn;
    internal ThreatOrder Enemies;
    internal RouteCompare BattleOptions;
    internal RouteStudy Routes;
    internal int RouteStyle=1;
    internal readonly ReviewBook Book=new();
}

internal sealed partial class View
{
    int fieldTab,turnStyle,routePage,journalPage;
    static readonly string[] fieldNames={"回合推演","路线规划","对局复盘","接管记录","自适应"};
    static int FieldId(int tab)=>tab switch{3=>136,4=>260,_=>120+tab};
    void EnterField()
    {
        fieldTab=b.Routes!=null?1:b.InCombat?0:2;routePage=reviewPage=journalPage=enemyPage=0;
        compareTurn=true;
        ShowPage(Page.Study);
    }
    void FieldPress(int id)
    {
        if(id==260){fieldTab=4;Surface.QueueRedraw();return;}
        if(id is >=261 and <=269){if(fieldTab==4)AdaptivePress(id);return;}
        if(id is >=220 and <=229){ReportPress(id);return;}
        if(id==159)compareTurn=!compareTurn;
        else if(id==160)enemyPage=Math.Max(0,enemyPage-1);
        else if(id==161)enemyPage++;
        else if(id is >=120 and <=122)fieldTab=id-120;
        else if(id==136){fieldTab=3;journalPage=0;}
        else if(id is 137 or 138)journalPage=Math.Max(0,journalPage+(id==137?-1:1));
        else if(id is >=123 and <=125)turnStyle=id-123;
        else if(id is >=126 and <=128){b.RouteStyle=id-126;routePage=0;Save();}
        else if(id==129||id==130)routePage=Math.Max(0,routePage+(id==129?-1:1));
        else if(id is 131 or 132 or 139){showReport=false;showPicks=id==132;showVictory=id==139;highlights=false;reviewPage=0;}
        else if(id==133){highlights=!highlights;reviewPage=0;}
        else if(id==134||id==135)reviewPage=Math.Max(0,reviewPage+(id==134?-1:1));
        Surface.QueueRedraw();
    }
    void FieldPage()
    {
        bool compactNav=W<450;
        int count=fieldNames.Length+(compactNav?1:0);
        float span=(W-32-6*(count-1))/count;
        for(int i=0;i<fieldNames.Length;i++)
            Chip(FieldId(i),new R(16+i*(span+6),111,span,35),compactNav?fieldNames[i][..2]:fieldNames[i],fieldTab==i,fieldNames[i]);
        if(compactNav)Chip(310,new R(W-16-span,111,span,35),"指挥",false,"战术指挥台",Amber);
        if(fieldTab==0)TurnPage();
        if(fieldTab==1)RoutePage();
        if(fieldTab==2)ReviewPage();
        if(fieldTab==3)JournalPage();
        if(fieldTab==4)DrawAdaptive();
    }

    void JournalPage()
    {
        var rows=b.Journal.Rows;
        if(rows.Count==0){
            FieldEmpty("还没有接管记录","显示改荐、确认、木桩过回合及风险暂停");return;
        }
        int pages=(rows.Count+3)/4;
        journalPage=Math.Clamp(journalPage,0,pages-1);
        Text("接管判断",17,173,114,18,White,heavy);
        Text($"本次会话 · 最近 {rows.Count} 条",134,173,W-152,14,Muted,sans,HorizontalAlignment.Right);
        for(int i=0;i<4 && journalPage*4+i<rows.Count;i++){
            var row=rows[journalPage*4+i];var note=row.Detail;
            float y=197+i*102;
            var color=row.Result switch {"确认放行"=>Mint,"自动放行"=>Sky,_=>Amber};
            Box(new R(16,y,W-32,96),new("0A1E2C"),Edge,6);
            string position=$"第 {note.Floor} 层"+(note.Turn>0?$" · 第 {note.Turn} 回合":"");
            Text(position,27,y+16,W-149,14,Muted);
            Text(row.Result,W-121,y+16,94,14,color,heavy,HorizontalAlignment.Right);
            Text(note.Subject+"  ·  "+note.Action,27,y+39,W-54,16,White,heavy);
            if(note.Original.Length>0)Text("原模型 · "+note.Original,27,y+60,W-54,14,Muted);
            Text(row.Reason,27,y+(note.Original.Length>0?81:70),W-54,14,color);
        }
        if(journalPage>0)Chip(137,new R(16,613,70,30),"上一页");
        if(journalPage+1<pages)Chip(138,new R(W-86,613,70,30),"下一页");
        Text($"{journalPage+1} / {pages}",86,628,W-172,15,White,heavy,HorizontalAlignment.Center);
        Text("放行不等于执行成功 · 实际选择请看对局复盘",16,666,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
    void RoutePage()
    {
        var plan=b.Routes;
        if(plan==null||plan.Routes[b.RouteStyle].Length==0){
            FieldEmpty("等待地图可选路线","可移动时比较各入口及之后最多三站");return;
        }
        var list=plan.Routes[b.RouteStyle];
        string budget=plan.Facts.Blitz?"极速商店":$"金币 {plan.Gold}";
        Text($"生命 {plan.HP}/{plan.MaxHP}  ·  {budget}",18,173,W-124,17,plan.Pressure?Amber:White,heavy);
        Text(plan.Restores?"可休息":"不计回血",W-121,173,100,15,plan.Restores?Mint:Amber,heavy,HorizontalAlignment.Right);
        float third=(W-44)/3;
        for(int i=0;i<3;i++)Chip(126+i,new R(16+i*(third+6),197,third,36),RouteStudy.Styles[i],b.RouteStyle==i);
        int pages=(list.Length+2)/3;routePage=Math.Clamp(routePage,0,pages-1);
        for(int j=0;j<3;j++){
            int index=routePage*3+j;
            if(index>=list.Length)break;
            var path=list[index];
            bool lead=index==0,model=path.First==plan.Model;
            float y=249+j*115;
            Box(new R(16,y,W-32,106),lead?new Color("0B1C29").Lerp(Mint,.09f):new("0A1F2C"),lead?Aqua:Edge,6);
            Text($"第 {path.Stops[0].Col+1} 列   /   规则分 {path.Value}",27,y+20,W-172,15,White,heavy);
            Text(model&&lead?"AI + 规则":model?"AI 首选":lead?"规则优先":"备选",W-142,y+20,111,15,model?Mint:lead?Sky:Muted,heavy,HorizontalAlignment.Right);
            float span=(W-57)/4;
            for(int i=0;i<path.Stops.Length;i++){
                var node=path.Stops[i];
                float x=29+i*span;
                Color ink=node.Kind is StopKind.Elite or StopKind.Boss?Red:
                    node.Kind is StopKind.Camp or StopKind.Treasure?Mint:node.Kind==StopKind.Shop?Amber:White;
                Box(new R(x,y+39,span-14,30),new Color("091723").Lerp(ink,.085f),Edge,5);
                Text(node.Label,x,y+54,span-14,15,ink,heavy,HorizontalAlignment.Center);
                if(i+1<path.Stops.Length)Text("›",x+span-14,y+54,14,18,Muted,sans,HorizontalAlignment.Center);
            }
            Text(path.Reason,28,y+87,W-56,15,Muted);
        }
        if(routePage>0)Chip(129,new R(16,600,64,32),"上一页");
        if(routePage+1<pages)Chip(130,new R(W-80,600,64,32),"下一页");
        Text($"{routePage+1} / {pages}   ·   {list.Length} 个入口",81,617,W-162,14,Mint,heavy,HorizontalAlignment.Center);
        var pick=plan.Recommend(b.RouteStyle);
        string compare=pick!=null&&pick.Index!=pick.Model?
            $"规则第 {list[0].Stops[0].Col+1} 列 · 原模型第 {list.First(x=>x.First==plan.Model).Stops[0].Col+1} 列 · 相差 {pick.Margin} 分":
            "只比较可见节点 · 未知房间不猜内容";
        Text(compare,18,650,W-36,14,pick?.Urgent==true?Amber:Muted);
        Text("偏好参与规划；联动改选需确认。",18,673,W-36,14,Muted);
    }
    void FieldEmpty(string title,string detail)
    {
        Box(new R(16,279,W-32,155),new("0B202E"),Edge,8);
        Text(title,27,334,W-54,21,Mint,heavy,HorizontalAlignment.Center);
        Text(detail,25,380,W-50,15,Muted,sans,HorizontalAlignment.Center);
    }
    void TurnPage()
    {
        if(compareTurn){ComparePage();return;}
        Chip(159,new R(W-112,158,96,32),"战局对比",false,"对比出牌路线、斩杀条件和可见威胁。");
        var sim=b.Turn;
        if(sim==null || !sim.Hit.Complete){
            FieldEmpty("等待可推演的手牌","仅在单人出牌阶段、敌方意图可核对时计算");return;
        }
        var hit=sim.Hit;
        Text($"第 {sim.Turn} 回合  ·  顺序推演",18,175,W-246,18,White,heavy);
        Text($"能量 {hit.Energy}  ·  星辰 {sim.Stars}",W-235,175,115,14,Mint,sans,HorizontalAlignment.Right);
        Box(new R(16,198,W-32,66),new("0B1E2A"),Aqua,6);
        float cell=(W-32)/3;
        void Number(int i,string name,int value,Color ink){
            float x=16+i*cell;
            Text(name,x,216,cell,14,Muted,sans,HorizontalAlignment.Center);
            Text(value.ToString(),x,243,cell,22,ink,numbers,HorizontalAlignment.Center);
            if(i>0)Rect(x,210,1,42,Edge);
        }
        Number(0,"敌方来袭",hit.Incoming,Amber);Number(1,"已有格挡",hit.Block,Sky);Number(2,"当前生命",hit.HP,Mint);
        float third=(W-44)/3;
        for(int i=0;i<3;i++)Chip(123+i,new R(16+i*(third+6),281,third,34),TurnStudy.Styles[i],turnStyle==i,
            i==0?"优先保留生命，再看伤害":i==1?"先避开致命线，再优先输出":"至少保留 1 点能量");
        var line=sim.Results[turnStyle];
        if(line==null){
            Text(turnStyle==2?"没有能保留能量的已知组合":"没有可核对基础数值的合法出牌",
                18,411,W-36,17,Amber,heavy,HorizontalAlignment.Center);
        }else{
            for(int i=0;i<line.Steps.Length;i++){
                var step=line.Steps[i];
                float y=334+60*i;
                Box(new R(16,y,W-32,53),i==0?new Color("081928").Lerp(Mint,.11f):new("0C202D"),i==0?Aqua:Edge,6);
                Text($"0{i+1}",26,y+26,29,18,Mint,numbers,HorizontalAlignment.Center);
                Text(step.Label,68,y+16,W-167,17,White,heavy);
                string effect=(step.Damage>0?$"伤害 {step.Damage}"+(step.Hits>1?$"×{step.Hits}":"")+"  ":"")+
                    (step.Block>0?$"格挡 {step.Block}  ":"")+(step.Heal>0?$"回复 {step.Heal}  ":"")+
                    (step.HpCost>0?$"失血 {step.HpCost}  ":"")+(step.AppliesVulnerable?"施加易伤":"");
                Text(effect,68,y+37,W-165,14,Muted);
                Text((step.Potion?"药水 ":"手牌 ")+(step.Slot+1),W-105,y+16,76,15,step.Potion?Amber:Mint,heavy,HorizontalAlignment.Right);
                Text(step.Cost+" 费"+(step.Stars>0?$" · {step.Stars} 星":""),W-116,y+37,87,14,Muted,sans,HorizontalAlignment.Right);
            }
            int remaining=line.Remaining;
            Box(new R(16,521,W-32,69),new("091B2B"),Edge,6);
            Text($"估损 {line.Loss}  ·  生命 {hit.HP} → {remaining}",28,542,W-155,17,remaining==0?Red:line.Loss>0?Amber:Mint,heavy);
            Text($"余 {hit.Energy-line.Cost} 能量",W-121,542,94,16,Sky,heavy,HorizontalAlignment.Right);
            bool vulnerable=line.Steps.Any(a=>a.Vulnerable||a.AppliesVulnerable);
            Text((vulnerable?"估算输出 ":"基础输出 ")+$"{line.Damage}   /   新增格挡 {line.Block}   /   预计达线 {line.Reached}",28,571,W-55,15,White);
        }
        Text($"{sim.Count} 张牌  ·  {sim.Bottles} 瓶药  ·  比较 {sim.Seen} 条序列"+(sim.Truncated?"（截断）":""),19,614,W-38,15,Mint,heavy);
        Text("最多 3 步 · 易伤按 1.5 倍估算，不预测抽牌或击杀减伤。",19,641,W-38,14,Muted);
        Text(sim.Rescue is TurnLine safe?$"自救参考：先{(safe.Steps[0].Potion?"用":"出")}{safe.Steps[0].Label} · 逐步核对":
            "推演不保证生存，实际结果受遗物和状态影响。",19,663,W-38,14,sim.Rescue==null?Muted:Amber);
    }

    bool compareTurn;
    int enemyPage;
    static string Steps(TurnLine line)=>string.Join("   ›   ",line.Steps.Select(s=>
        (s.Potion?"药":"")+(s.Slot+1)+" "+s.Name+(s.Target>=0?" → #"+s.Target:"")));

    void ComparePage()
    {
        var order=b.InCombat && b.Solo && !b.AwaitingScreen?b.Enemies:null;
        var sim=b.Turn;
        var plan=order is {Unknown:0} && sim!=null && sim.Turn==order.Turn &&
            order.Incoming==sim.Hit.Incoming && order.Rows.Length==sim.Hit.EnemyCount && !b.Thinking
            ?b.BattleOptions:null;
        string status=order==null?"等待可见战况":$"回合 {order.Turn}   ·   "+(order.Unknown>0?"来袭未核实":$"来袭 {order.Incoming}");
        Text(status,18,175,W-130,17,White,heavy);
        Chip(159,new R(W-112,158,96,32),"逐步详情",false,"按稳防、进攻或留能查看每一步的基础效果。");
        bool known=plan?.Finish==FinishState.BaseCovered;
        var color=known?Mint:plan?.Finish==FinishState.Estimate?Amber:Sky;
        Box(new R(16,200,W-32,68),known?new("0B302D"):new("0A2030"),color,6);
        Text("斩杀核对",28,220,73,15,color,heavy);
        Text(plan?.Caption??"待核实 · 不判断斩杀",108,220,W-136,15,White,heavy);
        string line=plan?.FinishLine is TurnLine finish?Steps(finish):
            order?.Unknown>0?"意图未明，先核对下方敌人":plan!=null?
                $"最多三步 · 已比较 {sim.Seen} 条序列"+(sim.Truncated?" · 候选已截断":""):"等待手牌、目标与当前局面一致";
        Text(line,28,247,W-54,14,color);
        if(plan is {Routes.Length:>0}){
            for(int i=0;i<plan.Routes.Length;i++){
                var option=plan.Routes[i];var r=option.Line;
                float y=280+i*70;
                Color accent=option.Style.StartsWith("稳防",StringComparison.Ordinal)?Mint:
                    option.Style.StartsWith("强攻",StringComparison.Ordinal)?Amber:Sky;
                Box(new R(16,y,W-32,63),new("0A1E2C"),Edge,5);
                Rect(16,y+8,3,47,accent);
                Text(option.Style,28,y+17,W-220,15,accent,heavy);
                Text($"输出 {r.Damage}   格挡 +{r.Block}   余血 {r.Remaining}",W-218,y+17,189,14,
                    r.Remaining==0?Red:White,heavy,HorizontalAlignment.Right);
                Text(Steps(r),28,y+43,W-136,15,White);
                Text($"{r.Cost} 费"+(r.Stars>0?$" {r.Stars} 星":"")+(r.Potions>0?$" {r.Potions} 瓶":""),W-102,y+43,74,14,Muted,sans,HorizontalAlignment.Right);
            }
            if(plan.Routes.Length<3)Text("相同方案已合并，仅显示有效路线",20,285+70*plan.Routes.Length+12,W-40,14,Muted);
        }else{
            Text("暂不比较路线",17,363,W-34,19,White,heavy,HorizontalAlignment.Center);
            Text(order?.Unknown>0?"未知意图不按零伤害计算":"仅推演本回合可核对的手牌和药水",
                17,399,W-34,15,Muted,sans,HorizontalAlignment.Center);
        }
        if(order==null || order.Rows.Length==0)return;
        int pages=(order.Rows.Length+2)/3;
        enemyPage=Math.Clamp(enemyPage,0,pages-1);
        Text(order.Headline,18,516,W-(pages>1?134:34),16,order.Unknown>0?Amber:White,heavy);
        if(pages>1){
            if(enemyPage>0)Chip(160,new R(W-124,501,34,30),"‹");
            if(enemyPage+1<pages)Chip(161,new R(W-50,501,34,30),"›");
            Text($"{enemyPage+1}/{pages}",W-90,516,40,13,Muted,sans,HorizontalAlignment.Center);
        }
        int max=Math.Max(1,order.Rows.Max(e=>e.Seen));
        for(int i=0;i<3 && enemyPage*3+i<order.Rows.Length;i++){
            int k=enemyPage*3+i;
            var row=order.Rows[k];float y=550+38*i;
            var ink=row.Unknown?Amber:row.NoAttack?Muted:row.Seen==max?new Color("FF9976"):Sky;
            Text((k+1).ToString("00"),18,y,28,14,ink,numbers);
            Text(row.Label,49,y,W*.52f-54,15,White,heavy);
            Text(row.Detail,W*.52f,y,W*.48f-92,14,Muted,sans,HorizontalAlignment.Right);
            Text(row.Amount,W-87,y,66,16,ink,heavy,HorizontalAlignment.Right);
            Rect(49,y+16,W-71,2,Edge);
            if(row.Seen>0)Rect(49,y+16,(W-71)*row.Seen/max,2,ink);
        }
        Text("仅作估算 · 不预测抽牌，不因预计击杀扣减来袭",16,667,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
}
