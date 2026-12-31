using System;
using System.Linq;
using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal ModCatalog Catalog;
    internal EffectLens Effects;
    internal OfferReview Offers;
}

internal sealed partial class View
{
    static readonly string[] modPages={"载入清单","效果分解","候选核对"};
    static readonly string[] modFilters={"全部","卡牌","药水","遗物","待核实"};
    Page modReturn;
    int modTab,modIndex,modFilter;
    bool problemsOnly;
    ulong recheckUntil;

    void EnterMods(){
        modReturn=page;
        modTab=page==Page.Study?1:0;
        modIndex=modFilter=0;problemsOnly=false;recheckUntil=0;
        ShowPage(Page.Mods);
    }

    void ModPress(int id){
        if(id is 2 or 13){ShowPage(modReturn);return;}
        if(id is >=281 and <=283){modTab=id-281;modIndex=modFilter=0;recheckUntil=0;}
        else if(id==284){
            var now=Time.GetTicksMsec();
            if(now<recheckUntil)return;
            if(modTab==2){b.ClearBuild();b.ReadBuild(now,true,false,true);}
            b.ReadCompatibility(now,modTab,true);
            recheckUntil=now+900;
        }
        else if(id==285){problemsOnly=!problemsOnly;modIndex=0;}
        else if(id==286)modIndex=Math.Max(0,modIndex-1);
        else if(id==287)modIndex++;
        else if(id is >=288 and <=292){modFilter=id-288;modIndex=0;}
        else return; // Rows only expose text. Never forward clicks to the game.
        areas.Clear();hints.Clear();Surface.TooltipText="";
        Surface.QueueRedraw();
    }

    void DrawMods(){
        float step=(W-44)/3;
        for(int i=0;i<3;i++)Chip(281+i,new(16+i*(step+6),111,step,34),modPages[i],modTab==i);
        Text("模组适配中心",18,176,W-172,19,White,heavy);
        Chip(284,new R(W-138,159,121,34),Time.GetTicksMsec()<recheckUntil?"已请求重核":"重新核对",false,
            "重新读取当前进程已加载的模组、接口和本页内容。不扫描磁盘，不下载或启停模组。",Mint);
        if(modTab==0)ModList();
        if(modTab==1)EffectList();
        if(modTab==2)OfferList();
    }

    int ModPaging(int total,int size,string hint){
        int pages=Math.Max(1,(total+size-1)/size);
        modIndex=Math.Clamp(modIndex,0,pages-1);
        if(modIndex>0)Chip(286,new R(16,668,76,32),"上一页");
        if(modIndex+1<pages)Chip(287,new R(W-92,668,76,32),"下一页");
        Text(total==0?"暂无条目":$"{modIndex+1} / {pages}    ·    共 {total} 项",96,684,W-192,14,
            White,heavy,HorizontalAlignment.Center);
        Rect(17,711,W-34,1,Edge);
        Text(hint,16,733,W-32,14,Muted,sans,HorizontalAlignment.Center);
        return modIndex*size;
    }

    void ModList(){
        var catalog=b.Catalog;
        if(catalog==null){FieldEmpty("等待模组列表","仅核对当前进程中已加载的模组");return;}
        var rows=problemsOnly?catalog.Rows.Where(r=>r.Problem || r.Changed).ToArray():catalog.Rows;
        Text(catalog.Summary,18,218,W-157,16,Mint,heavy);
        Chip(285,new R(W-136,202,119,31),problemsOnly?"显示全部":"仅看异常",problemsOnly,
            "筛选已确认的冲突、版本变化与信息异常。未验证不等于不兼容。");
        string conflict=string.Join("；",catalog.Conflicts);
        bool warn=conflict.Length>0;
        var strip=new R(16,243,W-32,36);
        Box(strip,new(warn?"32251D":"0C202B"),warn?new("74583E"):Edge,5);
        Text(warn?"同键冲突  ·  "+conflict:"已识别的快捷键未发现冲突",26,261,W-52,14,warn?Amber:Muted);
        if(warn)OpHint(120,strip,conflict);
        int start=ModPaging(rows.Length,5,"仅比较本次会话中的版本变化 · 未验证不等于不兼容");
        if(rows.Length==0){
            Text(problemsOnly?"当前筛选下没有异常":"没有可显示的加载项",18,430,W-36,17,Muted,heavy,HorizontalAlignment.Center);return;
        }
        for(int i=0;i<5 && start+i<rows.Length;i++){
            var r=rows[start+i];float y=290+73*i;
            Color ink=r.Changed?Red:r.Problem?Amber:r.Verified?Mint:Muted;
            var box=new R(16,y,W-32,66);
            Box(box,new(r.Problem?"252125":"0C202D"),Edge,6);
            Rect(16,y+10,3,46,ink);
            Text(r.Name,29,y+19,W-232,16,White,heavy);
            Text(r.Version,W-200,y+19,76,14,Sky,numbers,HorizontalAlignment.Right);
            Text(r.Status,W-116,y+19,87,14,ink,heavy,HorizontalAlignment.Right);
            Text(r.Detail,29,y+45,W-58,14,Muted);
            OpHint(i+121,box,$"{r.Name}   {r.Version}\n{r.Id}\n{r.Status} · {r.Detail}");
        }
    }

    void Filters(){
        float col=(W-56)/5;
        for(int i=0;i<5;i++)
            Chip(288+i,new R(16+i*(col+6),239,col,31),
                i==4 && modTab==2?"词表外":modFilters[i],modFilter==i);
    }
    bool MatchCategory(string group,bool unresolved)=>modFilter switch {
        1=>group is "卡牌" or "手牌" or "牌组",2=>group=="药水",3=>group=="遗物",4=>unresolved,_=>true
    };
    void ModItem(int i,string title,string tag,string main,string note,Color ink,bool caution){
        float y=282+i*95;
        var frame=new R(16,y,W-32,88);
        Box(frame,new(caution?"282124":"0C202D"),Edge,6);
        Rect(16,y+10,3,68,ink);
        float tail=Math.Min(241,(W-54)*.46f);
        Text(title,29,y+18,W-67-tail,16,White,heavy);
        Text(tag,W-tail-28,y+18,tail,14,ink,heavy,HorizontalAlignment.Right);
        Text(main,29,y+45,W-58,15,ink,heavy);
        Text(note,29,y+69,W-58,14,Muted);
        OpHint(i+121,frame,title+"\n"+tag+"\n"+main+"\n"+note);
    }

    void EffectList(){
        var effects=b.Effects??EffectLens.Unavailable;
        Text(effects.Summary,18,215,W-36,15,Sky,heavy);
        Filters();
        var rows=effects.Rows.Where(r=>MatchCategory(r.Group,r.Unknown||r.Conflict)).ToArray();
        int start=ModPaging(rows.Length,4,"仅列基础数值与已核实增量 · 不等于实战伤害或最终费用");
        if(rows.Length==0){FieldEmpty("当前没有匹配项","战斗中看手牌，战斗外看牌组；另列药水和生效遗物");return;}
        for(int i=0;i<4 && start+i<rows.Length;i++){
            var r=rows[start+i];
            var status=r.Conflict?"冲突":r.Unknown?"待核实":"";
            ModItem(i,r.Group+"  ·  "+r.Name,(status.Length>0?status+"  /  ":"")+r.Source,r.Detail,r.Note,
                r.Conflict?Amber:r.Unknown?Sky:Mint,r.Conflict);
        }
    }

    void OfferList(){
        var offers=b.Offers;
        Text(offers==null?"等待当前可见候选":$"{offers.Source}  ·  {offers.Gold} 金    /    规则分不是模型概率",
            18,215,W-36,15,Sky,heavy);
        Filters();
        if(offers==null){
            FieldEmpty("等待商店、选牌或奖励页面","只分析已经展示的物品，未打开的宝箱不会提前读取");
            return;
        }
        var rows=offers.Rows.Where(r=>MatchCategory(r.Category,r.Known==false)).ToArray();
        int start=ModPaging(rows.Length,4,"词表命中只说明 ID 存在 · 不代表效果已核实，不参与接管");
        if(rows.Length==0){FieldEmpty("当前筛选下没有候选","未取得词表的条目不会被当作词表外");return;}
        for(int i=0;i<4 && start+i<rows.Length;i++){
            var r=rows[start+i];
            var state=r.State switch{
                OfferState.Conflict=>"受限",OfferState.Unknown=>"待核实",
                OfferState.Rated when r.Score is int score=>$"规则 {score} 分",_=>"参考"};
            string tag=(r.Known switch{true=>"已收录",false=>"词表外",_=>"词表未知"})+"  /  "+state;
            string price=r.Price is int cost?$"{cost} 金  ·  ":"";
            ModItem(i,r.Category+"  ·  "+r.Name,tag,price+r.Reason,r.Detail,
                r.State==OfferState.Conflict?Amber:r.State==OfferState.Rated?Mint:Sky,r.State==OfferState.Conflict);
        }
    }
}
