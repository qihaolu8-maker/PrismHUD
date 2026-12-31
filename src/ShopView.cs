using Godot;
using System.Linq;

namespace PrismHUD;

internal sealed partial class View
{
    static readonly Color ShopMint=new("42FFE2"),ShopGold=new("FFDB72"),ShopNight=new("061724");
    void ShopBeacon(ActionCue cue,Vector2 area,float z)
    {
        var r=cue.Target;
        var tip=new Vector2(r.GetCenter().X,r.Position.Y-3*z);
        bool offer=cue.Tone==CueTone.Offer;
        string action=offer?"首选货物":cue.Removal?"建议删牌":"首选购买";
        string price=!offer && cue.Price is int cost?$"{cost} 金币":"";
        float w=(price.Length==0?122:price.Length<=5?201:222)*z;
        float x=Mathf.Clamp(tip.X-w*.5f,6*z,Mathf.Max(6*z,area.X-w-6*z));
        var tag=new Rect2(x,tip.Y-59*z,w,37*z);
        bool Space(Rect2 box)=>ClearForFocus(cue,box.Grow(3*z),area);
        void Tile(Rect2 box,Color back,Color stroke,float corner,int edge){
            beaconBox.BgColor=back;beaconBox.BorderColor=stroke;
            beaconBox.SetCornerRadiusAll(Mathf.RoundToInt(corner*z));
            beaconBox.SetBorderWidthAll(edge);
            beacon.DrawStyleBox(beaconBox,box);
        }
        // The label is always above the merchandise. Below it the game
        // draws a price and may already be showing the next row of stock.
        if(!cue.Quiet && !b.Display.HintsOnly && Space(tag)){
            Tile(tag.Grow(5*z),glow.Tint(ShopGold,.13f+.12f*glow.Pulse),Colors.Transparent,13,0);
            Tile(tag.Grow(2*z),ShopNight,Colors.Transparent,11,0);
            Tile(tag,ShopNight,ShopGold,9,Mathf.Max(2,Mathf.RoundToInt(2*z)));
            Tile(new Rect2(tag.Position,new Vector2(120*z,tag.Size.Y)),ShopGold,Colors.Transparent,8,0);
            var p=new Vector2(x+20*z,tag.GetCenter().Y);
            beacon.DrawCircle(p,10*z,ShopNight,true,-1,true);
            var elbow=p+new Vector2(-1,3)*z;
            beacon.DrawLine(p-new Vector2(5,1)*z,elbow,ShopGold,2.6f*z,true);
            beacon.DrawLine(elbow,p+new Vector2(6,-4)*z,ShopGold,2.6f*z,true);
            FocusCaption(action,new Rect2(x+32*z,tag.Position.Y,83*z,tag.Size.Y),ShopNight,z*1.14f,false);
            if(price.Length>0){
                FocusCaption(price,new Rect2(x+121*z,tag.Position.Y,w-125*z,tag.Size.Y),ShopGold,z*1.08f);
            }
        }
        void Chevron(Vector2 end,Vector2 axis,float k,Color ink){
            Vector2 tail=end-axis*7*k,side=axis.Orthogonal()*10*k;
            if(!Space(new Rect2(end-Vector2.One*12*k,Vector2.One*24*k)))return;
            for(int i=-1;i<=1;i+=2){
                var v=tail+side*i;
                beacon.DrawLine(v,end,ShopNight,7*k,true);
                beacon.DrawLine(v,end,glow.Tint(ink,1.22f),3.8f*k,true);
            }
        }
        float k=z*(cue.Quiet?.92f:1.13f);
        Chevron(tip-Vector2.Down*4*k,Vector2.Down,k,ShopGold);
        float travel=(cue.Quiet?5:4+4*glow.Pulse)*z;
        for(int side=-1;side<=1;side+=2){
            var edge=r.GetCenter()+new Vector2(side*(r.Size.X*.5f+travel),0);
            Chevron(edge,new Vector2(-side,0),k,ShopMint);
            if(!cue.Quiet)Chevron(edge+new Vector2(side*8*z,0),new Vector2(-side,0),k*.84f,ShopGold);
        }
    }

    const int GoodsGap=62;
    float GoodsY=>rail?132:FirstY;
    Rect2 GoodRect(int i)=>new(rail?9:14,GoodsY+GoodsGap*i,W-(rail?18:28),GoodsGap-4);
    static string Describe(Good g)=>$"{g.Place} {g.Name} · {g.Badge}\n{g.Detail}\n规则提示：{g.Score.Why}\n规则分不是 AI 概率，选后会重新评分。";

    void DrawRail(ShopSheet shop)
    {
        Text("极速商店",51,27,W-165,18,White,heavy);
        Rect(2,Head,W-4,46,new("0A313C"));
        Rect(2,Head,W-4,1,Aqua);
        Text($"还可选 {shop.Left} 件",15,Head+23,W-109,20,Mint,heavy);
        Text($"第 {shop.Facts.Act} 幕",W-100,Head+23,83,15,White,heavy,HorizontalAlignment.Right);
        Text($"牌组 {shop.Facts.Cards} 张",15,116,W-129,14,Muted);
        Text("规则分 / 100",W-111,116,96,14,Muted,sans,HorizontalAlignment.Right);
        DrawShop(shop);
    }

    void DrawShop(ShopSheet shop)
    {
        if(!rail)
        {
            Text($"第 {shop.Facts.Act} 幕 · 牌组 {shop.Facts.Cards} 张",20,208,W-151,15,White,heavy);
            Text("规则分 / 100",W-136,208,114,14,Muted,sans,HorizontalAlignment.Right);
        }
        for(int i=0;i<shop.Goods.Length;i++)
        {
            var g=shop.Goods[i];
            var r=GoodRect(i);
            var y=r.Position.Y;
            bool best=shop.Order.Length>0 && i==shop.Order[0],
                active=shop.Left>0 && g.Status==(int)MegaCrit.Sts2.Core.Entities.Merchant.BlitzMerchantEntry.BlitzEntryStatus.Available;
            var ink=!active?new Color("728897"):best?Mint:White;
            var status=g.Badge=="诅咒"?new Color("FF9B93"):g.Badge=="稀有"?new Color("F7CF89"):Muted;
            Box(r,new(r.HasPoint(mouse)?"18384D":best?"103B41":"0E202F"),best?Mint:Edge);
            if(!rail)Text($"{i+1:00}",17,y+(g.Place==null?29:19),28,15,best?Mint:Muted,numbers,HorizontalAlignment.Center);
            if(rail||g.Place!=null)Text(g.Place??$"{i+1:00}",rail?13:16,y+(rail?44:39),31,13,best?Mint:Muted,sans,HorizontalAlignment.Center);
            if(GodotObject.IsInstanceValid(g.Icon))
            {
                var size=g.Icon.GetSize();
                var fit=size*((rail?25f:40f)/Mathf.Max(1,Mathf.Max(size.X,size.Y)));
                var center=rail?new Vector2(29,y+18):new Vector2(67,y+29);
                Surface.DrawTextureRect(g.Icon,new Rect2(center-fit/2,fit),false,
                    active?Colors.White:new Color("FFFFFF77"));
            }
            float tx=rail?49:95, end=rail?W-18:W-26;
            Text(g.Name,tx,y+17,end-tx-(rail?51:60),rail?16:17,ink,heavy);
            var points=g.Score.Points;
            string score=active&&points.HasValue?$"{g.Score.Letter} {points}":"—";
            Text(score,end-48,y+17,48,18,best?Mint:ink,numbers,HorizontalAlignment.Right);
            string badge=!active?shop.Left==0 && g.Badge!="已选"?"结束":g.Badge:
                g.Badge=="诅咒"?"诅咒":points==0?"暂缓":best?"优先":g.Badge;
            Text(active?g.Score.Why:"",tx,y+38,end-tx-(rail?37:58),14,Muted);
            Text(badge,end-35,y+38,35,14,best && g.Badge!="诅咒"?Mint:status,sans,HorizontalAlignment.Right);
            if(active && points is int value && value>0)
                Rect(tx,y+52,(end-tx)*value/100f,2,best?Mint:Aqua);
        }
        Rect(17,Surface.Size.Y-53,W-34,1,Edge);
        string priority=shop.Order.Length==0?"暂无优先项":"优先  "+string.Join(" › ",shop.Order.Take(rail?3:6).Select(i=>shop.Goods[i].Place??(i+1).ToString("00")));
        Text(shop.Left==0?"已选完 · 请返回并前进":priority,16,Surface.Size.Y-36,W-32,16,new("FFDA93"),heavy);
        Text(rail?"手动选择 · 离店按 "+b.Keys[0]+" 恢复":"手动选择 · 选后重算 · 离店按 "+b.Keys[0]+" 恢复",16,Surface.Size.Y-15,W-32,14,Muted);
    }
}
