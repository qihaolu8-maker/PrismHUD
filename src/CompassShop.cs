using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    const int ShelfSize=5;
    readonly QuoteBasket basket=new();
    static readonly string[] groups={"全部","卡牌","遗物","药水","删牌"};
    BasketRow[] shelf=[];
    BasketStock drawnStock;
    PurchaseLedger purchases;
    int group,shelfPage;
    bool historyTab,quoteChanged;

    void ResetTrade(){
        if(down is >=372 and <=419)down=-1;
        ResetPurchases();purchases=null;historyTab=quoteChanged=false;
        basket.Bind(null);basket.SetReserve(0);b.ClearBasket();
        drawnStock=null;shelf=[];group=shelfPage=0;
    }
    void FilterShelf(){
        shelf=basket.Stock?.Rows??[];
        if(group!=0)shelf=shelf.Where(x=>(int)x.Kind==group-1).ToArray();
        shelfPage=0;
    }
    void RefreshBasket(){
        bool hadPicks=basket.Picks.Count!=0;
        if(!basket.Bind(b.ReadBasket()))return;
        if(down is >=375 and <=399)down=-1;
        drawnStock=null;quoteChanged|=hadPicks;FilterShelf();
    }
    void UpdateTrade(ulong now){
        if(!b.Solo || PilotGuard.Moving){
            bool history=historyTab;
            ResetTrade();historyTab=history;compassNext=0;return;
        }
        if(now<compassNext)return;
        compassNext=now+(historyTab?600UL:300UL);
        if(historyTab)purchases=b.ReadPurchases();
        else RefreshBasket();
    }
    void TradePress(int id){
        if(id is 373 or 374){
            if(historyTab!=(id==374)){ResetTrade();historyTab=id==374;compassNext=0;}
            return;
        }
        if(historyTab){PurchasePress(id);return;}
        if(id is <375 or >394 || drawnStock==null || !b.Solo || PilotGuard.Moving)return;
        // Verify the visible item and quote again at mouse-up. An identical
        // name or index cannot carry a click across discounts or a refill.
        var before=drawnStock;
        RefreshBasket();
        if(!ReferenceEquals(before,basket.Stock))return;
        quoteChanged=false;
        switch(id){
            case >=375 and <=377:basket.SetReserve((id-375)*50);break;
            case 378:basket.Clear();break;
            case 379:if(shelfPage>0)shelfPage--;break;
            case 380:if((shelfPage+1)*ShelfSize<shelf.Length)shelfPage++;break;
            case >=381 and <=385:group=id-381;FilterShelf();break;
            case >=386 and <=388:
                if(id-386<basket.Picks.Count)basket.Toggle(basket.Picks[id-386]);break;
            case >=390 and <=394:
                int index=shelfPage*ShelfSize+id-390;
                if(index<shelf.Length)basket.Toggle(shelf[index]);break;
        }
    }

    void DrawTrade(){
        float half=(W-38)/2;
        Chip(373,new R(16,163,half,33),"试算篮",!historyTab,"只按当前标价试算，不会下单。");
        Chip(374,new R(22+half,163,half,33),"消费复盘",historyTab,"查看本局商店记录；切换后清空试算篮。");
        if(historyTab){DrawPurchases();return;}
        drawnStock=basket.Stock;
        if(drawnStock==null || !b.Solo || PilotGuard.Moving){
            FieldEmpty(b.Solo?"请打开普通商店货架":"仅支持单人对局",
                "仅核对可见货位 · 不支持极速商店");return;
        }
        var stock=drawnStock;
        bool slim=W<495;
        Box(new R(16,208,W-32,63),new("0C2231"),Edge,6);
        float cell=(W-32)/4;
        void Metric(int i,string name,string value,Color ink){
            float x=16+i*cell;
            if(i>0)Rect(x,221,1,37,Edge);
            Text(name,x+2,224,cell-4,14,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+2,250,cell-4,19,ink,heavy,HorizontalAlignment.Center);
        }
        Metric(0,"持有金币",stock.Gold.ToString(),Amber);
        Metric(1,"合计",basket.Total.ToString(),White);
        Metric(2,basket.Balance>=0?"预计余额":"金币缺口",Math.Abs(basket.Balance).ToString(),
            basket.Balance<0?Red:basket.AfterReserve<0?Amber:Mint);
        Metric(3,"可用药槽",stock.NoPotions?"禁药":(stock.FreeSlots-basket.Bottles).ToString(),Sky);
        Text("留金",17,295,36,15,White,heavy);
        float chip=slim?39:52;
        for(int i=0;i<3;i++)
            Chip(375+i,new R(55+i*(chip+5),279,chip,31),(i*50).ToString(),basket.Reserve==i*50,
                "仅用于本页比较，不改变自动接管的商店预留。");
        float left=55+3*(chip+5);
        string budget=basket.Balance<0?$"还差 {-basket.Balance} 金":
            basket.AfterReserve<0?$"留金差 {-basket.AfterReserve} 金":$"还可用 {basket.AfterReserve} 金";
        Text(budget,left,295,W-18-left,15,basket.Balance<0?Red:basket.AfterReserve<0?Amber:Mint,heavy,HorizontalAlignment.Right);
        float slot=(W-44)/3;
        for(int i=0;i<QuoteBasket.Limit;i++){
            var r=new R(16+i*(slot+6),319,slot,34);
            if(i>=basket.Picks.Count){
                Box(r,new("081A2A"),Edge,5);
                Text("空位 "+(i+1),r.Position.X,336,slot,14,Muted,sans,HorizontalAlignment.Center);
            }else{
                var picked=basket.Picks[i];
                Chip(386+i,r,"×  "+picked.Name,true,$"移出试算：{picked.Name} · {picked.Price} 金");
            }
        }
        float filter=(W-(slim?109:141))/5;
        for(int i=0;i<groups.Length;i++)
            Chip(381+i,new R(16+i*(filter+5),362,filter,31),groups[i],group==i);
        if(basket.Picks.Count!=0)Chip(378,new R(W-(slim?72:104),362,slim?56:88,31),"清空",false,"仅清空试算，不会影响商店。");
        int start=shelfPage*ShelfSize;
        if(shelf.Length==0)Text("这类商品暂无可见报价",20,510,W-40,16,Muted,sans,HorizontalAlignment.Center);
        for(int i=0;i<ShelfSize && i+start<shelf.Length;i++)DrawShelfItem(i,shelf[i+start]);
        if(start>0)Chip(379,new R(16,650,79,30),"上一页");
        if(start+ShelfSize<shelf.Length)Chip(380,new R(W-95,650,79,30),"下一页");
        int pages=Math.Max(1,(shelf.Length+ShelfSize-1)/ShelfSize);
        Text($"{shelfPage+1} / {pages}  ·  已选 {basket.Picks.Count}/3",95,665,W-190,14,White,heavy,HorizontalAlignment.Center);
        string tip=quoteChanged?"报价或物品已变 · 已清空旧试算":basket.Reprice?
            "按当前标价合计 · 购买折扣遗物后需重新核价":"仅按当前标价试算 · 不会自动购买或丢弃药水";
        Text(tip,16,706,W-32,14,quoteChanged||basket.Reprice?Amber:Muted,sans,HorizontalAlignment.Center);
    }

    void DrawShelfItem(int i,BasketRow row){
        float y=401+i*49;
        var area=new R(16,y,W-32,45);
        bool chosen=basket.Selected(row);
        string block=basket.Blocked(row);
        bool available=block.Length==0;
        Color ink=chosen?Mint:!available?Amber:Sky;
        Box(area,new(chosen?"0C302F":available&&Hover(area)?"16364A":"091B29"),chosen?Mint:Edge,5);
        Text(groups[1+(int)row.Kind],26,y+22,37,14,ink,heavy);
        Text(row.Name,68,y+13,W-220,15,available?White:Muted,heavy);
        string detail=block.Length!=0?block:row.Note;
        if(string.IsNullOrEmpty(detail)){
            long delta=basket.Balance+(chosen?1L:-1L)*row.Price.Value;
            detail=(chosen?"移出后":"加入后")+(delta<0?$"差 {-delta} 金":$"余 {delta} 金");
        }
        Text(detail,68,y+32,W-144,13,!available?Amber:Muted);
        Text(row.Price is >=0?$"{row.Price} 金":"—",W-152,y+14,65,15,Amber,heavy,HorizontalAlignment.Right);
        Text(chosen?"移出":available?"+ 试算":"受限",W-79,y+22,54,14,ink,heavy,HorizontalAlignment.Center);
        areas[390+i]=area;
        hints[390+i]=row.Name+" · "+(row.Price is >=0?$"{row.Price} 金":"价格未核实")+"\n"+detail;
    }
}
