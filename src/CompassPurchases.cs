using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

// Local history only. A purchase record is not a unit-price receipt, a
// timeline, or proof that the player still owns the item.
internal sealed partial class View
{
    const int PurchaseFloors=4,PurchaseItems=5;
    PurchaseLedger shownPurchases;
    int purchasePage,itemPage;
    int? purchaseFloor;

    void ResetPurchases(){
        if(down is >=400 and <=419)down=-1;
        shownPurchases=null;purchaseFloor=null;
        purchasePage=itemPage=0;
    }

    void PurchasePress(int id){
        if(shownPurchases==null || !ReferenceEquals(shownPurchases,purchases))return;
        if(id==402){purchaseFloor=null;itemPage=0;}
        else if(id is 400 or 401){
            int delta=id==400?-1:1;
            if(purchaseFloor.HasValue)itemPage+=delta;
            else purchasePage+=delta;
        }else if(id is >=405 and <=408 && !purchaseFloor.HasValue){
            int index=purchasePage*PurchaseFloors+id-405;
            if((uint)index>=(uint)purchases.Rows.Length)return;
            purchaseFloor=purchases.Rows[index].Floor;
            itemPage=0;
        }else return;
        Surface.QueueRedraw();
    }

    void PurchaseNav(ref int page,int total,int perPage){
        int pages=Math.Max(1,(total+perPage-1)/perPage);
        page=Math.Clamp(page,0,pages-1);
        if(pages==1)return;
        if(page>0)Chip(400,new R(16,640,75,33),"上一页");
        if(page+1<pages)Chip(401,new R(W-91,640,75,33),"下一页");
        Text($"{page+1} / {pages}",94,657,W-188,16,White,heavy,HorizontalAlignment.Center);
    }

    static string PurchaseValue(int? n)=>n?.ToString()??"—";
    Color PurchaseColor(PurchaseRow row)=>row.Pending?Sky:row.Recorded&&row.Complete?Mint:Amber;

    static bool SameReceipts(PurchaseRow[] previous,PurchaseRow[] current){
        if(previous==null || previous.Length!=current.Length)return false;
        for(int i=0;i<current.Length;i++){
            var a=previous[i];var b=current[i];
            if((a with{Items=b.Items})!=b || !a.Items.SequenceEqual(b.Items))return false;
        }
        return true;
    }

    void DrawPurchases(){
        if(purchases==null || !b.Solo || PilotGuard.Moving){
            ResetPurchases();
            FieldEmpty(b.Solo?"等待本局商店记录":"仅支持单人对局","切换房间时不沿用上一份记录");
            return;
        }
        var rows=purchases.Rows;
        if(!ReferenceEquals(purchases,shownPurchases)){
            // A refresh may reorder the list under a held mouse button.
            // Keep a settled detail open across identical samples only.
            if(!SameReceipts(shownPurchases?.Rows,rows))ResetPurchases();
            shownPurchases=purchases;
        }
        var detail=purchaseFloor is int floor?Array.Find(rows,r=>r.Floor==floor):null;
        if(detail!=null)DrawPurchaseDetail(detail);
        else{
            purchaseFloor=null;
            DrawPurchaseFloors(rows);
        }
        Rect(17,684,W-34,1,Edge);
        Text("金额与增删按整层统计，不推断单价或购买顺序",16,705,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }

    void DrawPurchaseFloors(PurchaseRow[] rows){
        if(rows.Length==0){
            FieldEmpty("本局尚无商店记录","进入商店后，可在这里核对本层记录");
            return;
        }
        var hero=new R(16,208,W-32,65);
        Box(hero,new("0C2331"),Edge,7);
        Rect(29,208,63,2,Amber);
        Text(purchases.Summary,29,229,W-58,18,Amber,heavy);
        Text("点击楼层查看购买记录 · 未结算不计入合计",29,256,W-58,14,Muted);
        PurchaseNav(ref purchasePage,rows.Length,PurchaseFloors);
        int start=purchasePage*PurchaseFloors;
        bool slim=W<480;
        for(int i=0;i<PurchaseFloors && start+i<rows.Length;i++){
            var row=rows[start+i];var ink=PurchaseColor(row);
            float y=285+i*88;
            var area=new R(16,y,W-32,80);
            Box(area,Hover(area)?new("16394A"):new("0A1C2A"),Hover(area)?ink:Edge,6);
            Rect(16,y+10,3,60,ink);
            Text($"第 {row.Floor} 层",26,y+26,66,16,White,heavy);
            Text($"第 {row.Act} 幕",26,y+55,66,14,Muted);
            Rect(94,y+14,1,52,Edge);
            float badge=slim?85:150;
            Text(row.Title,106,y+25,W-139-badge,slim?15:17,White,heavy);
            Text(slim&&row.Pending?"未结算":row.Status,W-28-badge,y+25,badge,14,ink,heavy,HorizontalAlignment.Right);
            var balance=row.Pending?"待结算":PurchaseValue(row.Balance);
            string amounts=slim?$"支出 {PurchaseValue(row.Spent)} · 余额 {balance}":
                $"整层支出 {PurchaseValue(row.Spent)}    /    余额 {balance}";
            Text(amounts,106,y+55,W-(slim?133:210),14,Muted);
            if(!slim)Text("查看记录  ›",W-111,y+55,83,14,ink,heavy,HorizontalAlignment.Right);
            areas[405+i]=area;
            hints[405+i]=row.Status+" · "+row.Title+"\n"+row.Detail+"\n"+row.CardNote;
        }
    }

    void DrawPurchaseDetail(PurchaseRow row){
        var ink=PurchaseColor(row);
        Text($"第 {row.Act} 幕  /  第 {row.Floor} 层",18,226,W-147,18,White,heavy);
        Chip(402,new R(W-122,208,106,35),"返回楼层",true);
        float cell=(W-44)/3;
        void Value(int i,string title,string value,Color tint){
            float x=16+i*(cell+6);
            Box(new R(x,255,cell,65),new("0C2331"),Edge,6);
            Text(title,x+4,273,cell-8,14,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+4,299,cell-8,20,tint,heavy,HorizontalAlignment.Center);
        }
        Value(0,"整层支出",PurchaseValue(row.Spent),Amber);
        Value(1,"结算余额",row.Pending?"待结算":PurchaseValue(row.Balance),Sky);
        Value(2,"已列记录",row.Recorded?$"{row.Items.Length} 条":"—",ink);
        Text($"整层获得 {PurchaseValue(row.Gained)}  ·  失去 {PurchaseValue(row.Lost)}  ·  {row.Theft}",
            18,342,W-36,14,White);
        Text(row.CardNote,18,366,W-36,14,Muted);
        Text("购买记录",18,396,124,17,White,heavy);
        Text(row.Status,147,396,W-165,14,ink,heavy,HorizontalAlignment.Right);
        if(!row.Recorded){
            Box(new R(16,431,W-32,134),new("0A1D2A"),Edge,7);
            Text(!row.Complete?"记录未核实":row.Pending?"本层尚未结算":"未见购买记录",
                26,476,W-52,18,ink,heavy,HorizontalAlignment.Center);
            Text("不根据支出或新增卡牌猜测购买内容",26,516,W-52,14,Muted,sans,HorizontalAlignment.Center);
            return;
        }
        PurchaseNav(ref itemPage,row.Items.Length,PurchaseItems);
        int start=itemPage*PurchaseItems;
        for(int i=0;i<PurchaseItems && start+i<row.Items.Length;i++){
            var item=row.Items[start+i];float y=417+i*44;
            var area=new R(16,y,W-32,39);
            var color=item.Kind switch{"遗物"=>Amber,"药水"=>Sky,_=>Mint};
            Box(area,new("0B1E2D"),Edge,5);
            Text(item.Kind,24,y+20,59,14,color,heavy,HorizontalAlignment.Center);
            Rect(89,y+9,1,21,Edge);
            Text(item.Name,103,y+20,W-(item.Known?134:215),16,White,heavy);
            if(!item.Known)Text("名称未核实",W-111,y+20,82,14,Amber,sans,HorizontalAlignment.Right);
            areas[410+i]=area;
            hints[410+i]=item.Label+(item.Known?"\nID: "+item.Id:"");
        }
    }
}
