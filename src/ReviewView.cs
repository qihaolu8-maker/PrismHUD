using Godot;
using System;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;
internal sealed partial class View
{
    int reviewPage;
    bool showPicks,highlights,showVictory;
    bool showReport,showLoss;
    void ReportPress(int id){
        if(id==220){showReport=true;showLoss=false;showPicks=showVictory=highlights=false;reviewPage=0;}
        else if(id==221 && showReport)showLoss=!showLoss;
        Surface.QueueRedraw();
    }

    void ReportPage()
    {
        var report=showLoss?b.LastLoss:RunReport.Read(b.Book.Floors,b.Book.Picks);
        Text(showLoss?"本次会话 · 最近失利":"本局 · 已结算楼层",18,221,W-153,17,showLoss?Red:Mint,heavy);
        Text(showLoss?"仅已核实结算":"不含未结算楼层",W-130,221,111,14,Muted,sans,HorizontalAlignment.Right);
        if(report==null){
            FieldEmpty(showLoss?"未捕获已确认的失利":"等待已结算的楼层",
                showLoss?"放弃、重开和未观察到的结算不计入":"不把进行中的战斗当作战败");
            return;
        }
        var last=report.Last;
        float tile=(W-44)/3;
        void Metric(int i,string title,string value,Color ink){
            float x=16+i*(tile+6);
            Box(new R(x,251,tile,64),new("0B1D2B"),Edge,5);
            Text(title,x+3,268,tile-6,14,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+3,294,tile-6,21,ink,heavy,HorizontalAlignment.Center);
        }
        Metric(0,"战斗层受伤",report.FightDamage.ToString(),Red);
        Metric(1,"其他层受伤",report.OtherDamage.ToString(),Amber);
        Metric(2,"累计恢复",report.Recovered.ToString(),Mint);
        Box(new R(16,327,W-32,108),new("0A1F2C"),Edge,6);
        Rect(16,338,3,86,showLoss?Red:Mint);
        Text($"第 {last.Floor} 层  ·  {last.Kind}"+(showLoss?"  /  失利":"  /  最近结算"),29,348,W-149,16,White,heavy);
        Text($"生命 {last.HP}/{last.MaxHP}",W-117,348,88,14,showLoss?Red:Mint,heavy,HorizontalAlignment.Right);
        Text($"本层受伤 {last.Hurt}   ·   用药 {last.Potions} 次   ·   结束持有 {last.Gold} 金",29,374,W-58,15,White);
        string peak=report.Peak is { } at?$"战损峰值  ·  第 {at.Floor} 层 {at.Kind}  /  受伤 {at.Hurt}":
            report.Fights>0?"已结算的战斗层无受伤记录":"没有已结算的战斗层";
        Text(peak,29,398,W-58,15,Amber,heavy);
        Text($"{report.Floors} 层  /  {report.Fights} 战    ·    累计消费 {report.Spent} 金    ·    用药 {report.Used} 次",
            29,420,W-58,14,Muted);
        Box(new R(16,447,W-32,113),new("0B1D2A"),Edge,6);
        Text("AI 选择对照",29,468,104,16,Sky,heavy);
        Text($"手动 {report.Manual}   /   接管 {report.Automatic}   /   分歧 {report.Different}",
            135,468,W-164,14,White,sans,HorizontalAlignment.Right);
        if(report.Gap is ReviewPick pick){
            Text($"最大分歧 · 第 {pick.Floor} 层 · "+(pick.Auto?"接管":"手动")+" · "+pick.Gap,29,493,W-58,14,Amber);
            Text("实际  "+pick.Actual,29,518,W-58,15,White);
            Text("模型  "+pick.First,29,541,W-58,15,Mint);
        }else{
            Text(report.Manual+report.Automatic==0?"没有可归属的已结算选择记录":"所选均获最高分，包含并列",
                29,512,W-58,16,Muted);
        }
        Box(new R(16,572,W-32,77),new("0A2730"),Aqua,6);
        Text("下次可尝试",29,593,W-58,15,Mint,heavy);
        Text(report.Next(showLoss),29,625,W-58,16,White,heavy);
        Text("按记录归纳 · 最近 256 条选择 · 分歧不等于失误",17,670,W-34,14,Muted,sans,HorizontalAlignment.Center);
    }
    void ReviewPage()
    {
        var book=b.Book;
        float w=(W-44)/3;
        float tab=(W-56)/5;
        Chip(131,new R(16,160,tab,33),"楼层轨迹",!showPicks&&!showVictory&&!showReport);
        Chip(132,new R(22+tab,160,tab,33),"AI 对照",showPicks,"仅显示原模组已报告的选择，不开启额外记录。");
        Chip(139,new R(28+tab*2,160,tab,33),"上场战斗",showVictory,"本局最近一次确认获胜的单人战斗，重开和放弃不计入。");
        Chip(220,new R(34+tab*3,160,tab,33),"AI 报告",showReport,"查看本局或最近单人失利的战损、资源和实际选择差异。");
        if(showReport){
            Chip(221,new R(40+tab*4,160,tab,33),showLoss?"返回本局":"最近失利",showLoss,
                "仅保留本次游戏会话捕获的最近一次单人死亡结算；不读取存档，放弃和重开不算。");
            ReportPage();return;
        }
        if(showVictory){VictoryPage();return;}
        Chip(133,new R(40+tab*4,160,tab,33),showPicks?"仅分歧":"关键楼层",highlights,
            showPicks?"仅显示手动选择低于模型最高分的记录。并列最高不算分歧。":"受伤至少 10、精英、首领、花金币、删牌或升级的楼层。");
        void Stat(int index,string tag,string value,Color color){
            var left=16+(w+6)*index;
            Box(new R(left,207,w,61),new("0B1D2B"),Edge,6);
            Text(tag,left+3,224,w-6,14,Muted,sans,HorizontalAlignment.Center);
            Text(value,left+3,250,w-6,21,color,heavy,HorizontalAlignment.Center);
        }
        if(showPicks){
            Stat(0,"手动选最高分",book.Manual>0?$"{book.Agreed} / {book.Manual}":"—",Mint);
            Stat(1,"接管选最高分",book.Automatic>0?$"{book.AutoAgreed} / {book.Automatic}":"—",Sky);
            Stat(2,"手动分歧",book.Manual>0?book.Different.Length.ToString():"—",White);
        }else{
            Stat(0,"累计受伤",book.Damage.ToString(),Red);
            Stat(1,"累计恢复",book.Healed.ToString(),Mint);
            Stat(2,"金币消费",book.Cost.ToString(),Amber);
        }
        var floors=highlights?book.KeyFloors:book.Floors;
        var picks=highlights?book.Different:book.Picks;
        int count=showPicks?picks.Length:floors.Length;
        if(!showPicks && book.Floors.Length>0){
            float caption=W<430?158:218;
            Text(W<430?"生命比例":"生命轨迹  /  占上限比例",18,293,W-caption-44,15,White,heavy);
            string note=book.PeakFloor>0?$"受伤最多 · 第 {book.PeakFloor} 层":"暂无受伤记录";
            if(book.PeakFloor>0 && W>=430)note+=$" · {book.PeakHurt} 点";
            Text(note,W-caption-20,293,caption,14,book.PeakFloor>0?Amber:Mint,sans,HorizontalAlignment.Right);
            var rect=new R(16,310,W-32,72);
            Box(rect,new("081A27"),Edge,5);
            Line(23,346,W-23,346,Edge,1);
            var history=book.Floors;
            V? prior=null;
            for(int i=0;i<history.Length;i++){
                var at=history[i];
                if(at.MaxHP<=0){prior=null;continue;}
                float x=26+(W-52)*(history.Length==1?.5f:(float)i/(history.Length-1));
                float pct=Math.Clamp((float)at.HP/at.MaxHP,0,1);
                var point=new V(x,372-pct*52);
                if(prior is V a)Surface.DrawLine(a,point,Mint,2,true);
                if(i==history.Length-1||at.HighLoss||history.Length<18)
                    Surface.DrawCircle(point,i==history.Length-1?4:2.8f,at.HighLoss?Amber:Mint);
                prior=point;
            }
        }
        if(count==0){
            string reason=highlights?"暂无符合条件的记录":showPicks?
                b.ReviewEnabled?"等待原模组提供本局评价":"原模组未开启评价，楼层轨迹仍可查看":"本局还没有可读取的楼层";
            Text(reason,20,472,W-40,17,Muted,heavy,HorizontalAlignment.Center);
        }
        int limit=showPicks?4:3,pages=Math.Max(1,(count+limit-1)/limit);
        reviewPage=Math.Clamp(reviewPage,0,pages-1);
        for(int i=0;i<limit;i++){
            int index=reviewPage*limit+i;
            if(index>=count)break;
            if(showPicks){
                var a=picks[index];
                float y=284+i*79;
                Box(new R(16,y,W-32,73),new("0B1F2C"),Edge,5);
                Text($"第 {a.Floor} 层  ·  "+(a.Auto?"接管":"手动"),28,y+16,W-232,14,a.Auto?Sky:Muted);
                Text(a.Comparison,W-203,y+16,176,14,a.Match?Mint:Amber,heavy,HorizontalAlignment.Right);
                Text("实际  "+a.Actual,28,y+38,W-128,16,White,heavy);
                Text("首选  "+a.First,28,y+59,W-128,15,Mint);
                Text(Percent(a.Selected),W-96,y+38,69,15,White,heavy,HorizontalAlignment.Right);
                Text(Percent(a.Top),W-96,y+59,69,15,Mint,sans,HorizontalAlignment.Right);
            }else{
                var entry=floors[count-1-index];
                float y=396+i*67;
                Box(new R(16,y,W-32,60),new("0B1F2C"),Edge,5);
                if(entry.HighLoss)Rect(16,y+8,3,44,Amber);
                Text($"第 {entry.Floor} 层  ·  {entry.Kind}"+(entry.Current?" · 未结算":""),27,y+18,W-198,16,White,heavy);
                Text($"生命 {entry.HP}/{entry.MaxHP}",W-181,y+18,152,15,Mint,heavy,HorizontalAlignment.Right);
                Text(entry.Summary,27,y+42,W-135,14,Muted);
                Text($"受伤 {entry.Hurt}",W-108,y+42,80,14,entry.Hurt>0?Red:Muted,heavy,HorizontalAlignment.Right);
            }
        }
        if(reviewPage>0)Chip(134,new R(16,606,67,31),"上一页");
        if(reviewPage+1<pages)Chip(135,new R(W-83,606,67,31),"下一页");
        Text($"{reviewPage+1} / {pages}   ·   {count} 条",84,621,W-168,15,White,heavy,HorizontalAlignment.Center);
        Box(new R(16,643,W-32,44),new("081A27"),Edge,5);
        if(showPicks){
            string info=book.LargestGap is { } pick?$"手动最大分歧 · 第 {pick.Floor} 层 · 相差 {pick.Gap}":
                book.Manual>0?"手动选择均获最高分 · 含并列":"暂无手动选择记录";
            Text(info,21,655,W-42,14,book.LargestGap.HasValue?Amber:Mint,heavy,HorizontalAlignment.Center);
            Text("最近 256 条 · 倾向差不是胜率差",21,675,W-42,14,Muted,sans,HorizontalAlignment.Center);
        }else{
            var recent=book.Recent;
            Text("战损洞察  /  "+recent.Caption,21,655,W-42,15,White,heavy,HorizontalAlignment.Center);
            string detail=recent.Count==0?"仅计已结算的战斗、精英和首领":
                $"受伤 ≥ 10 点：{recent.HighLoss} 场    ·    用药 {recent.Potions} 次";
            Text(detail,21,675,W-42,14,recent.HighLoss>0?Amber:Muted,sans,HorizontalAlignment.Center);
        }
    }

    void VictoryPage()
    {
        if(b.PriorFight is not {Totals.Ready:true} last){
            FieldEmpty("暂时没有完整的胜场记录","单人战斗获胜后在此查看 · 重开不计入");
            return;
        }
        var d=last.Totals;
        Text("本局最近胜场",17,224,W-202,18,Mint,heavy);
        Text($"第 {last.Floor} 层   ·   {d.Turns} 回合",W-190,224,173,16,White,heavy,HorizontalAlignment.Right);
        Box(new R(16,250,W-32,157),new("081F2A"),Aqua,8);
        Text("实际输出",33,276,W/2-34,15,Muted);
        Text(d.Amount(d.Dealt),31,317,W/2-33,38,Mint,numbers);
        Text("回均输出",W/2,276,W/2-33,15,Muted,sans,HorizontalAlignment.Right);
        Text(d.Mean,W/2,317,W/2-33,30,White,numbers,HorizontalAlignment.Right);
        Color violet=new("C3ADFF");
        Rect(33,352,W-66,6,d.Dealt>0?violet:Edge);
        if(d.DirectShare>0)Rect(33,352,(W-66)*d.DirectShare,6,Mint);
        Text("本人  "+d.Amount(d.PlayerDealt),33,380,W/2-38,16,Mint,heavy);
        Text("宠物  "+d.Amount(d.PetDealt),W/2,380,W/2-33,16,violet,heavy,HorizontalAlignment.Right);
        void Tile(int col,int row,string label,long value,Color color){
            float w=(W-42)/2,x=16+col*(w+10),y=423+row*93;
            Box(new R(x,y,w,83),new("0A1D29"),Edge,6);
            Text(label,x+13,y+22,w-26,15,Muted);
            Text(d.Amount(value),x+13,y+55,w-26,25,color,numbers);
        }
        Tile(0,0,"最高单击",d.PeakHit,Amber);
        Tile(1,0,"过量伤害",d.Overkill,White);
        Tile(0,1,"本人受伤",d.Taken,Red);
        Tile(1,1,"格挡吸收",d.Blocked,Sky);
        Text("实际输出不含过量；受伤包含自伤。",18,632,W-36,14,Muted,sans,HorizontalAlignment.Center);
        Text("仅保留本局最近胜场，不写入存档。",18,657,W-36,14,Muted,sans,HorizontalAlignment.Center);
    }
}
