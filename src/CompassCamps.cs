using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

// History only. A row may show several actions on one floor, but its totals
// belong to the whole floor. Neither opening a row nor paging calls the pilot.
internal sealed partial class View
{
    const int CampsPerPage=5;
    CampLedger campLedger;
    CampRow[] campRows=[];
    int campsPage,choicePage;
    int? campFloor;
    bool missingOnly;

    void ResetCamps(){
        campLedger=null;campRows=[];campFloor=null;missingOnly=false;
        campsPage=choicePage=0;
    }
    void FilterCamps(){
        campRows=campLedger==null?[]:missingOnly?
            campLedger.Rows.Where(c=>c.Complete && !c.Pending && !c.Recorded).ToArray():campLedger.Rows;
        campsPage=Math.Clamp(campsPage,0,Math.Max(0,(campRows.Length-1)/CampsPerPage));
    }
    void UpdateCamps(ulong now){
        if(!b.Solo || PilotGuard.Moving){
            ResetCamps();compassNext=0;return;
        }
        if(now<compassNext)return;
        compassNext=now+600;
        var fresh=b.ReadCampLedger();
        if(fresh==null){ResetCamps();return;}
        if(campLedger==null || fresh.Rows.Length!=campLedger.Rows.Length ||
           !fresh.Rows.Select(c=>(c.Act,c.Floor,c.Pending,c.Recorded,c.Complete))
                .SequenceEqual(campLedger.Rows.Select(c=>(c.Act,c.Floor,c.Pending,c.Recorded,c.Complete)))){
            campsPage=choicePage=0;campFloor=null;
            if(down is >=350 and <=354)down=-1;
        }
        campLedger=fresh;FilterCamps();
    }
    void CampPress(int id){
        if(id==319){campFloor=null;return;}
        if(id==318){
            missingOnly=!missingOnly;campsPage=choicePage=0;campFloor=null;FilterCamps();
        }else if(id is 316 or 317){
            int step=id==316?-1:1;
            if(campFloor.HasValue)choicePage+=step;
            else campsPage+=step;
        }else if(id is >=350 and <=354 && !campFloor.HasValue){
            int index=campsPage*CampsPerPage+id-350;
            if((uint)index<(uint)campRows.Length){campFloor=campRows[index].Floor;choicePage=0;}
        }
    }
    void CampNav(ref int index,int count){
        int pages=Math.Max(1,(count+CampsPerPage-1)/CampsPerPage);
        index=Math.Clamp(index,0,pages-1);
        if(pages<=1)return;
        if(index>0)Chip(316,new R(16,632,76,34),"上一页");
        if(index+1<pages)Chip(317,new R(W-92,632,76,34),"下一页");
        Text($"{index+1} / {pages}",95,649,W-190,15,White,heavy,HorizontalAlignment.Center);
    }
    void DrawCamps(){
        bool slim=W<475;
        if(campLedger==null){
            FieldEmpty(b.Solo?"等待本局营火记录":"仅支持单人对局","切换房间时暂不显示上一个房间的统计");
            return;
        }
        var detail=campFloor.HasValue?Array.Find(campRows,c=>c.Floor==campFloor):null;
        if(detail!=null){DrawCampDetail(detail);return;}
        campFloor=null;
        Box(new R(16,165,W-32,64),new("0C2131"),Edge,7);
        Text("本局营火",30,184,W-159,17,White,heavy);
        Text(campLedger.Summary,30,211,W-60,14,Sky);
        Chip(318,new R(W-135,170,109,29),missingOnly?"显示全部":"仅无记录",missingOnly,
            "仅看本人选择记录为空的历史营火。未结算或数据无法核实的楼层不计入。");
        if(campRows.Length==0){
            FieldEmpty(missingOnly?"没有匹配的历史营火":"本局尚无营火",
                missingOnly?"未结算或无法核实的楼层不计入":"到达营火后，可在这里核对结果");
        }
        CampNav(ref campsPage,campRows.Length);
        int start=campsPage*CampsPerPage;
        for(int i=0;i<CampsPerPage && start+i<campRows.Length;i++){
            var c=campRows[start+i];float y=239+i*78;
            var area=new R(16,y,W-32,70);
            var ink=c.Pending?Sky:c.Recorded && c.Complete?Mint:Amber;
            Box(area,Hover(area)?new("16394A"):new("0A1C2A"),Hover(area)?ink:Edge,6);
            Rect(16,y+8,3,54,ink);
            Text($"第 {c.Floor} 层",27,y+22,65,15,White,heavy);
            Text($"第 {c.Act} 幕",27,y+49,65,13,Muted);
            Rect(94,y+12,1,46,Edge);
            float statusWidth=slim?84:144;
            Text(c.Title,105,y+21,W-135-statusWidth,slim?15:17,White,heavy);
            Text(slim && c.Pending?"未结算":c.Status,W-28-statusWidth,y+21,statusWidth,14,ink,heavy,HorizontalAlignment.Right);
            Text(c.Detail,105,y+48,W-(slim?129:197),14,Muted);
            if(!slim)Text("明细  ›",W-91,y+48,62,14,ink,heavy,HorizontalAlignment.Right);
            areas[350+i]=area;
            hints[350+i]=c.Status+" · "+c.Title+"\n"+c.Detail+"\n点击查看本层操作顺序";
        }
        Rect(17,675,W-34,1,Edge);
        Text("无记录不代表跳过 · 只统计本人已记录的选择",16,700,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
    void DrawCampDetail(CampRow row){
        Text($"第 {row.Act} 幕  /  第 {row.Floor} 层",18,185,W-163,18,White,heavy);
        Chip(319,new R(W-122,165,106,36),"返回列表",true);
        Text("本层合计",19,223,W-139,14,Muted);
        Text(row.Status,W-191,223,172,14,row.Pending?Sky:row.Recorded && row.Complete?Mint:Amber,heavy,HorizontalAlignment.Right);
        float cell=(W-44)/3;
        void Metric(int i,string name,int? value,Color ink){
            float x=16+i*(cell+6);
            Box(new R(x,241,cell,67),new("0D2332"),Edge,6);
            Text(name,x+4,258,cell-8,14,Muted,sans,HorizontalAlignment.Center);
            Text(value?.ToString()??"—",x+4,288,cell-8,20,ink,heavy,HorizontalAlignment.Center);
        }
        Metric(0,"回复生命",row.Healed,Mint);Metric(1,"升级卡牌",row.Upgraded,Sky);Metric(2,"移除卡牌",row.Removed,Amber);
        Text("实际选择顺序",18,337,W-36,16,White,heavy);
        if(!row.Recorded){
            Text(row.Title,20,439,W-40,18,Amber,heavy,HorizontalAlignment.Center);
            Text("不以经过楼层或回血推断玩家的选择",20,475,W-40,14,Muted,sans,HorizontalAlignment.Center);
        }
        CampNav(ref choicePage,row.Choices.Length);
        int start=choicePage*CampsPerPage;
        for(int i=0;i<CampsPerPage && start+i<row.Choices.Length;i++){
            float y=359+i*52;
            Box(new R(16,y,W-32,45),new("0D2131"),Edge,5);
            Text($"{start+i+1:00}",29,y+22,43,15,Sky,numbers);
            Text(row.Choices[start+i],76,y+22,W-107,16,White,heavy);
            areas[350+i]=new R(16,y,W-32,45);
            hints[350+i]=row.Choices[start+i];
        }
        Rect(17,675,W-34,1,Edge);
        Text("整层变化不能直接归因于某一项操作",16,700,W-32,14,Muted,sans,HorizontalAlignment.Center);
    }
}
