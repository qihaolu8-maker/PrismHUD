using Godot;
using System;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;
internal sealed partial class View
{
    int reviewPage;
    bool showPicks,highlights;
    void ReviewPage()
    {
        var book=b.Book;
        float w=(W-44)/3;
        Chip(131,new R(16,160,w,33),"楼层轨迹",!showPicks);
        Chip(132,new R(22+w,160,w,33),"AI 对照",showPicks,"仅显示原模组已报告的选择，不开启额外记录。");
        Chip(133,new R(28+w*2,160,w,33),showPicks?"仅分歧":"关键楼层",highlights,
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
}
