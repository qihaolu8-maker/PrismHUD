using Godot;
using System;
using System.Linq;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    static readonly string[] AxisLabels={"攻击","技能","能力","低费","升级","附魔"};
    static readonly string[] FeeLabels={"0 费","1 费","2 费","3+ 费","X 费","其他"};
    static readonly string[] BuildTabs={"构筑诊断","候选对比","组成雷达"};
    int buildTab,offerPage;
    bool buildHints=true;
    void DeckPage()
    {
        var deck=b.Profile;
        float third=(W-44)/3;
        for(int i=0;i<3;i++)Chip(110+i,new R(16+i*(third+6),112,third,32),BuildTabs[i],buildTab==i);
        var offers=b.Comparison;
        if(deck==null || deck.Count<=0)
            Text("等待可读取的单人牌组",18,345,W-36,17,Muted,sans,HorizontalAlignment.Center);
        else{
            Text($"{deck.Name}   /   {deck.Count} 张",18,169,W-175,17,White,heavy);
            Text($"能量 {deck.Energy}  ·  遗物 {deck.Relics}",W-166,169,147,15,Muted,sans,HorizontalAlignment.Right);
            if(buildTab==2)Radar(deck);
            else if(buildTab==1)OfferList(offers);
            else Diagnosis(deck);
        }
        Rect(17,620,W-34,1,Edge);
        Chip(113,new R(16,635,145,37),buildHints?"随场提示 · 开":"随场提示 · 关",buildHints,
            "选牌、锻造、普通商店中为已核对的当前建议加一行说明。仅高光模式不显示。");
        Text("规则参考，非 AI 概率",170,653,W-188,14,Muted,sans,HorizontalAlignment.Right);
    }

    void Diagnosis(DeckProfile d)
    {
        bool wide=W>=438;
        Box(new R(16,192,W-32,92),new Color("081928").Lerp(Mint,.06f),Aqua,7);
        Rect(29,192,59,2,Mint);
        if(wide){
            float right=W-73;
            var pos=new V(right,238);
            Surface.DrawArc(pos,38,0,MathF.Tau,58,Aqua,1,true);
            Surface.DrawArc(pos,38,-2.4f,-1.32f,14,Mint,2,true);
            Diagram(d,pos,31,true);
        }
        Text(d.Components==0?"流派线索":$"依据 {d.Components} 种组件",32,213,110,14,Muted);
        if(d.Secondary.Length>0)Text("次线 · "+d.Secondary,141,214,W-(wide?274:171),14,Muted,sans,HorizontalAlignment.Right);
        Text(d.Main.Name,31,240,W-61,23,Mint,heavy);
        Text(d.Main.Why,32,267,W-(wide?167:62),14,White);
        Text("能量曲线",18,311,114,16,White,heavy);
        Text(d.Heavy?"高费集中 · 留意卡手":"原费 · 不含星辰",133,311,W-151,14,d.Heavy?Amber:Muted,sans,HorizontalAlignment.Right);
        float cell=(W-38)/6;
        int max=Math.Max(1,d.Fees.Max());
        for(int i=0;i<3;i++)Line(19,350+i*14,W-19,350+i*14,new("193346"),1);
        for(int i=0;i<6;i++){
            float x=19+cell*i,mid=x+cell/2,top=393-43f*d.Fees[i]/max;
            var shade=i>=4?Muted:d.Heavy&&i>=2?Amber:Mint;
            float size=Math.Min(34,cell*.52f);
            if(d.Fees[i]>0){
                for(int band=0;band<4;band++){
                    float step=(393-top)/4;
                    Rect(mid-size/2,top+band*step,size,step,new Color("0B2231").Lerp(shade,.57f-band*.11f));
                }
                Rect(mid-size/2,top,size,2,shade);
            }
            Text(d.Fees[i].ToString(),x,top-12,cell,16,shade,numbers,HorizontalAlignment.Center);
            Text(FeeLabels[i],x,411,cell,14,Muted,sans,HorizontalAlignment.Center);
        }
        Rect(19,393,W-38,1,Edge);
        void Plan(int index,string badge,DeckPlan plan,Color ink){
            float y=436+index*53;
            Box(new R(16,y,W-32,48),new("0B1D2B"),Edge,5);
            Box(new R(24,y+8,53,32),new Color("081828").Lerp(ink,.14f),new Color("122433").Lerp(ink,.38f),5);
            Text(badge,24,y+24,53,15,ink,heavy,HorizontalAlignment.Center);
            Text(plan.Name,89,y+15,W-118,16,White,heavy);
            Text(plan.Why,89,y+34,W-113,14,Muted);
        }
        Plan(0,"瓶颈",d.Need,Mint);
        Plan(1,"锻造",d.Forge,Sky);
        Plan(2,"精简",d.Remove,Amber);
        Text(d.Special>0?$"{d.Special} 张效果未核实，仅统计属性":"锻造与精简仅供预选，以实际选项为准",
            17,604,W-34,13,Muted,sans,HorizontalAlignment.Center);
    }

    void OfferList(DeckOffers offers)
    {
        if(offers==null || offers.Items.Length==0){
            Text("暂无可核对的候选牌",18,341,W-36,20,White,heavy,HorizontalAlignment.Center);
            Text("在卡牌奖励、普通商店或锻造时查看",18,384,W-36,15,Mint,sans,HorizontalAlignment.Center);
            Text("不把战斗选牌、变形或附魔当成拿牌",18,415,W-36,14,Muted,sans,HorizontalAlignment.Center);
            return;
        }
        const int rows=4;
        int pages=(offers.Items.Length+rows-1)/rows;
        offerPage=Math.Clamp(offerPage,0,pages-1);
        Text($"{offers.Title}  /  {offers.Items.Length} 张",17,206,W-174,17,White,heavy);
        if(pages>1){
            if(offerPage>0)Chip(114,new R(W-156,190,40,32),"‹");
            Text($"{offerPage+1}/{pages}",W-115,206,58,15,Mint,numbers,HorizontalAlignment.Center);
            if(offerPage+1<pages)Chip(115,new R(W-56,190,40,32),"›");
        }
        for(int j=0;j<rows;j++){
            int i=offerPage*rows+j;
            if(i>=offers.Items.Length)break;
            var o=offers.Items[i];var card=o.Card;
            bool poor=o.Price>offers.Gold;
            int points=o.Gain?.Points??o.Fit.Level;
            var color=poor?Red:points>=2?Mint:points<0?Amber:Muted;
            float y=234+84*j;
            Box(new R(16,y,W-32,76),o.Model?new Color("082332").Lerp(Mint,.10f):new("0D2130"),o.Model?Aqua:Edge,6);
            if(o.Model)Rect(16,y+12,3,52,Mint);
            float x=W>=426?84:28;
            if(W>=426){
                var tint=o.Model?Mint:Sky;
                Box(new R(28,y+13,43,50),new("071725"),Aqua,6);
                Text(card.Fee,29,y+38,41,15,tint,heavy,HorizontalAlignment.Center);
            }
            Text((o.Model?"首选  ·  ":"")+card.Name,x,y+18,W-x-116,18,o.Model?Mint:White,heavy);
            Box(new R(W-106,y+8,79,25),new Color("091725").Lerp(color,.12f),new Color("112438").Lerp(color,.37f),5);
            Text(poor?"金币不足":o.Gain?.Label??o.Fit.Tag,W-106,y+20,79,14,color,heavy,HorizontalAlignment.Center);
            string note=o.Price is int price?$"{price} 金币  ·  "+(poor?$"差 {price-offers.Gold}":$"买后余 {offers.Gold-price}"):
                o.Upgrade.Length>0?o.Upgrade:card.Upgraded?"已升级":card.Blocks?"可提供格挡":"";
            string desc=W<426?card.Fee+(note.Length==0?"":"   /   "+note):note.Length!=0?note:card.Kind switch{
                DeckKind.Attack=>"攻击牌",DeckKind.Power=>"能力牌",DeckKind.Skill=>"技能牌",_=>"其他牌"};
            Text(desc,x,y+40,W-x-28,14,poor?Red:Muted);
            Text(o.Gain?.Reason??o.Fit.Reason,x,y+61,W-x-28,15,White);
        }
        Text(offers.Items.Any(x=>x.Model)?"首选为当前建议 · 改荐需确认":"按构筑规则排列 · 暂无当前建议",
            17,586,W-34,14,Muted,sans,HorizontalAlignment.Center);
    }

    void Diagram(DeckProfile deck,V center,float radius,bool miniature)
    {
        V Point(int i,float distance)=>center+V.Up.Rotated(i*MathF.Tau/6)*distance;
        for(int i=0;i<6;i++){
            for(int r=1;r<=4;r++)Surface.DrawLine(Point(i,radius*r/4),Point(i+1,radius*r/4),Edge,1,true);
            Surface.DrawLine(center,Point(i,radius),Edge,1,true);
        }
        var values=new V[6];
        for(int i=0;i<6;i++){
            values[i]=Point(i,radius*deck.Axes[i]/deck.Count);
            if(miniature)continue;
            var at=Point(i,120);
            Text(AxisLabels[i]+" "+deck.Axes[i],at.X-49,at.Y,98,15,White,heavy,HorizontalAlignment.Center);
        }
        var fill=Mint;fill.A=.21f;
        for(int i=0;i<6;i++){
            var a=values[i];var c=values[(i+1)%6];
            if(a!=center && c!=center)Surface.DrawPolygon(new[]{center,a,c},new[]{fill,fill,fill});
            if(a!=c)Surface.DrawLine(a,c,Mint,miniature?1.5f:2,true);
            Surface.DrawCircle(a,miniature?1.8f:3,Mint);
        }
    }
    void Radar(DeckProfile deck)
    {
        Diagram(deck,new V(W/2,349),92,false);
        Text("各轴为牌组占比 · 低费为基础 0–1 费",17,511,W-34,14,Muted,sans,HorizontalAlignment.Center);
        Box(new R(16,537,W-32,50),new("0D2332"),Aqua,5);
        Text($"格挡 {deck.Blocks} 张   /   已识别过牌 {deck.Draws} 张",25,562,W-50,16,Mint,heavy,HorizontalAlignment.Center);
    }
}
