using Godot;
using System;
using System.Collections.Generic;

namespace PrismHUD;

internal sealed partial class View
{
    enum Page { Home,Drive,Display,Monitor,Deck,Hub,Appearance,Study,Suite,Expedition,Versions,Mods,Compass }
    Page page;
    readonly Dictionary<int,Rect2> areas=new();
    readonly Dictionary<int,string> hints=new();
    static readonly string[] Pages={"接管策略","显示设置","运行监控","牌组雷达","全局运营"};
    static readonly string[] ShortPages={"接管","显示","监控","牌组","运营"};
    static readonly string[] DockNames={"智能避让","固定位置","极简条"};
    static readonly (int Id,string Name)[] Toggles={
        (50,"战况预测"),(51,"卡牌强提示"),(52,"结束回合强提示"),(53,"目标高光与箭头"),(54,"商店购买提示"),
        (63,"场景选择高光"),(64,"伤害统计美化"),(59,"顶栏胜率"),(55,"边缘磁吸"),(56,"接管时极简"),(57,"悬停淡化"),(58,"内容区穿透")};
    static readonly string[] DisplayHelp={
        "按敌人当前可见的攻击意图与格挡估算，不预测后续随机效果",
        "高亮推荐的实际手牌或选牌目标。只做提示，不会自动出牌。",
        "AI 建议结束时标记回合按钮；致命或看不到意图时改为警告。",
        "点亮本次出牌或用药指定的敌人，保留攻击箭头。群攻和随机目标不猜单体。",
        "普通商店标记 AI 首选货位与金币价格；极速商店标记规则首选。不会点击商品。",
        "标出营火、事件、奖励、遗物、卡包、地图和占卜首选。占卜时金色提示先切换工具，青色准星标出落点。",
        "在 B 布局下为 Skada 1.16.1 的精简窗口换肤。展开或关闭此开关即恢复原界面，不改统计。",
        "开启时避开 SpeedX 加速文字，放不下时只留入口。关闭不影响中枢内的胜率。",
        "拖到窗口边缘时自动贴边，不改变其他场景的位置",
        "自动驾驶时收起，需确认或出现风险时自动展开",
        "指针经过内容时淡化面板，标题和按钮保持可用",
        "内容区点击会传给游戏；请在标题栏滚轮缩放和打开设置"
    };
    static readonly Color Amber=new("FFD18B"),Red=new("FF867F"),Sky=new("97C8FF");
    Rect2 settingsBtn=>new(W-(strip?78:111),10,32,33);
    Rect2 monitorBtn=>new(W-78,10,30,33);
    static readonly string[] GlowNames={"经典","贴边","星轨","浮标"};
    static readonly string[] GlowTips={
        "遗物星环、手牌流光、商品金色菱形，按场景自动切换。",
        "沿图标轮廓或按钮边缘发光，无法读取轮廓时改用光环。",
        "遗物与小型目标使用星轨，宽按钮和卡牌保留沿边提示。",
        "只保留小浮标，目标箭头、危险警告与占卜范围仍可见。"};
    static readonly string[] GlowLevels={"柔和","标准","明亮"};
    static readonly string[] GlowRates={"静止","慢速","标准","快速"};
    float CenterHeight=>page switch{Page.Drive=>827,Page.Display=>806,Page.Deck or Page.Study=>750,Page.Suite or Page.Expedition or Page.Appearance=>814,Page.Monitor or Page.Mods=>816,Page.Versions=>676,Page.Compass=>790,_=>542};
    float bottomY=>CenterHeight-56;
    ActionStamp shownAction,pressedAction;
    bool settingsOpen=>page!=Page.Home;

    void LoadOptions()
    {
        int Int(string section,string key,int value)=>prefs.GetValue(section,key,value).AsInt32();
        bool Flag(string key,bool initial)=>prefs.GetValue("display",key,initial).AsBool();
        int preset=Int("policy","preset",0);
        b.Policy.Set(Enum.IsDefined((Preset)preset)?(Preset)preset:Preset.Assist);
        if(b.Policy.Mode==Preset.Custom)
            foreach(Channel ch in Enum.GetValues<Channel>()){
                // Old custom policies stored the use/discard pair under Potion.
                int prior=ch==Channel.Discard?Int("policy","Potion",0):0;
                b.Policy.Change(ch,(Rule)Int("policy",ch.ToString(),prior));
            }
        b.Policy.Guard=prefs.GetValue("policy","guard",true).AsBool();
        b.Policy.BlastPriority=Int("policy","blast_priority",0)==1;
        int tactics=Int("policy","tactics",2);
        b.Policy.Tactics=tactics is >=0 and <=2?tactics:0;
        int campaign=Int("policy","campaign",2),reserve=Int("policy","reserve",0);
        b.Policy.Campaign=campaign is >=0 and <=2?campaign:0;
        b.Policy.Reserve=reserve is 50 or 100?reserve:0;
        b.RouteStyle=Math.Clamp(Int("policy","route_style",1),0,2);
        int choice=Int("display","dock",0);
        mode=Enum.IsDefined((LayoutMode)choice)?(LayoutMode)choice:LayoutMode.Smart;
        showForecast=Flag("forecast",true);
        nativeLayout=Flag("fusion_b",true);
        cardCue=Flag("card_cue",true);
        turnCue=Flag("turn_cue",true);
        targetCue=Flag("target_cue",true);
        shopCue=Flag("shop_cue",true);
        optionCue=Flag("option_cue",true);
        potionCue=Flag("potion_cue",true);
        buildHints=Flag("build_hints",true);
        LoadAppearance();
        int style=Int("display","glow_style",0);
        // Keep the pre-E preference intact on rollback.
        glowStyle=Flag("glow_focus",true)?GlowStyle.Focus:
            style is >=0 and <4?(GlowStyle)style:GlowStyle.Fusion;
        glowLevel=Math.Clamp(Int("display","glow_level",1),0,2);
        glowSpeed=Math.Clamp(Int("display","glow_speed",2),0,3);
        b.MeterStyle=Flag("meter_style",true);
        counterMode=(CounterMode)Math.Clamp(Int("display","counter_mode",0),0,2);
        counterRight=Flag("counter_right",false);
        counterDetails=Flag("counter_details",false);
        LoadMeterLayout();
        b.TopWin=Flag("top_win",true);
        snap=Flag("snap",true);
        autoStrip=Flag("auto_strip",false);
        fade=Flag("fade",false);
        passThrough=Flag("pass",false);
        fontFactor=Setting("font",1,.88f,1.22f);
    }
    void SaveOptions()
    {
        prefs.SetValue("policy","preset",(int)b.Policy.Mode);
        prefs.SetValue("policy","guard",b.Policy.Guard);
        prefs.SetValue("policy","blast_priority",b.Policy.BlastPriority?1:0);
        prefs.SetValue("policy","tactics",b.Policy.Tactics);
        prefs.SetValue("policy","campaign",b.Policy.Campaign);
        prefs.SetValue("policy","reserve",b.Policy.Reserve);
        prefs.SetValue("policy","route_style",b.RouteStyle);
        foreach(Channel ch in Enum.GetValues<Channel>())prefs.SetValue("policy",ch.ToString(),(int)b.Policy[ch]);
        prefs.SetValue("display","dock",(int)mode);
        prefs.SetValue("display","fusion_b",nativeLayout);
        prefs.SetValue("display","forecast",showForecast);
        prefs.SetValue("display","card_cue",cardCue);
        prefs.SetValue("display","turn_cue",turnCue);
        prefs.SetValue("display","target_cue",targetCue);
        prefs.SetValue("display","shop_cue",shopCue);
        prefs.SetValue("display","option_cue",optionCue);
        prefs.SetValue("display","potion_cue",potionCue);
        prefs.SetValue("display","build_hints",buildHints);
        SaveAppearance();
        prefs.SetValue("display","glow_focus",glowStyle==GlowStyle.Focus);
        if(glowStyle!=GlowStyle.Focus)prefs.SetValue("display","glow_style",(int)glowStyle);
        prefs.SetValue("display","glow_level",glowLevel);
        prefs.SetValue("display","glow_speed",glowSpeed);
        prefs.SetValue("display","meter_style",b.MeterStyle);
        prefs.SetValue("display","counter_mode",(int)counterMode);
        prefs.SetValue("display","counter_right",counterRight);
        prefs.SetValue("display","counter_details",counterDetails);
        SaveMeterLayout();
        prefs.SetValue("display","top_win",b.TopWin);
        prefs.SetValue("display","snap",snap);
        prefs.SetValue("display","auto_strip",autoStrip);
        prefs.SetValue("display","fade",fade);
        prefs.SetValue("display","pass",passThrough);
        prefs.SetValue("view","font",fontFactor);
    }

    internal void Suspend()
    {
        if(page==Page.Compass)ClearCompass();
        b.DropCompatibility();
        CloseMeterEditor();
        counter.Hide();
        totals.Reset();
        cachedDamage=default;
        restart.Cancel();
        SuspendFusion();
        meters.Dispose();
        relicAura.Dispose();
        b.ClearOption();
        b.ClearBuild();
        b.ReadOperations(0,false);
        beacon.Visible=false;
        if(settingsOpen){page=Page.Home;PilotGuard.InSettings=false;}
        if(PilotGuard.Confirmation.Waiting)PilotGuard.Halt("");
        CancelDrag();
        nextScan=0;
        areas.Clear();hints.Clear();
    }

    void ShowPage(Page target)
    {
        if(page==Page.Compass || target==Page.Compass)ClearCompass();
        if(page==Page.Mods && target!=page)b.DropCompatibility();
        if(page==Page.Suite && target!=Page.Suite)CloseMeterEditor();
        if(target==Page.Expedition && page!=target)operationsTab=-1;
        if(page==Page.Suite || target==Page.Suite){
            restart.Cancel();suiteAt=0;
        }
        if(page==Page.Home && target!=Page.Home)
        {
            b.CancelHandoff();
            PilotGuard.InSettings=true;
            StopActorLight();
            beacon.Visible=false;
            PilotGuard.Halt(b.Driving?"打开控制中心，接管已暂停":"");
        }
        page=target;
        if(target==Page.Deck){buildTab=0;offerPage=0;}
        PilotGuard.InSettings=settingsOpen;
        Surface.TooltipText="";
        areas.Clear();hints.Clear();
        nextScan=0;
        Layout();
        if(target==Page.Suite)RefreshSuite(Time.GetTicksMsec());
    }

    int PageHit(Vector2 point)
    {
        foreach(var pair in areas) if(pair.Value.HasPoint(point))return pair.Key;
        return -1;
    }

    void Activate(int id)
    {
        if(id==310 && settingsOpen){OpenCompass();return;}
        if(page==Page.Compass && id is >=311 and <=550){CompassPress(id);return;}
        if(id==280 && (page==Page.Monitor || page==Page.Study && fieldTab==4)){EnterMods();return;}
        if(page==Page.Mods && id is 2 or 13 or >=281 and <=308){ModPress(id);return;}
        if(id==250 && page==Page.Monitor){ShowPage(Page.Versions);return;}
        if(page==Page.Versions && id is 2 or 13 or >=251 and <=253){ReleasePress(id);return;}
        if(id==162){ShowPage(Page.Expedition);return;}
        if(page==Page.Expedition && id>=163){OperationPress(id);return;}
        if(id==148){ShowPage(Page.Suite);return;}
        if(page==Page.Suite && id is >=149 and <=158 or >=200 and <=219 or 270){SuitePress(id);return;}
        if(id==118){EnterField();return;}
        if(page==Page.Study && id is >=120 and <=139 or >=159 and <=161 or >=220 and <=229 or >=260 and <=269){FieldPress(id);return;}
        if(page==Page.Deck && id is >=110 and <=115){
            if(id<=112){buildTab=id-110;offerPage=0;}
            else if(id==113){buildHints=!buildHints;Save();}
            else offerPage=Math.Max(0,offerPage+(id==114?-1:1));
            Surface.QueueRedraw();return;
        }
        if(page==Page.Appearance&&id is 2 or 13){ShowPage(Page.Display);return;}
        if(page==Page.Display&&id==92){ShowPage(Page.Appearance);return;}
        if(page==Page.Appearance&&id is >=93 and <=108 or 116 or 117 or >=230 and <=239){ChangeAppearance(id);return;}
        if(id is 70 or 71){ChangeLayout(id==70);return;}
        if(nativeSettings&&(id is 2 or 13 || id==3&&page==Page.Drive || id==4&&page==Page.Monitor))
        {HandleDesk(2);return;}
        if(id is 3 or 4)
        {
            var target=id==3?Page.Drive:Page.Monitor;
            ShowPage(page==target?Page.Home:target);
            return;
        }
        if(id==2)
        {
            if(settingsOpen){ShowPage(Page.Home);return;}
            if(gridDock){expandedHere=strip;Layout();return;}
            if(strip){compact=false;expandedHere=true;avoidFold=false;}
            else{compact=true;expandedHere=false;}
            nextScan=0;Layout();Save();return;
        }
        if(id is 6 or 7 or 8)
        {
            if(id==6)PilotGuard.Confirmation.Approve(pressedAction,Time.GetTicksMsec());
            else if(id==8)PilotGuard.KeepPotions(pressedAction);
            else PilotGuard.Halt("已交还控制，请手动选择");
            return;
        }
        if(!settingsOpen){if(id is 0 or 1)b.Toggle(id);return;}
        if(id is >=10 and <=12){ShowPage((Page)(id-9));return;}
        if(id==14){ShowPage(Page.Deck);return;}
        if(id==13){ShowPage(Page.Home);return;}
        if(id==80){b.Stats.VerifyModels();return;}
        if(id is >=20 and <=23)b.Policy.Set((Preset)(id-20));
        else if(id is >=30 and <=38)
        {
            var channel=(Channel)(id-30);
            b.Policy.Change(channel,(Rule)(((int)b.Policy[channel]+1)%3));
        }
        else if(id==39)b.Policy.Guard=!b.Policy.Guard;
        else if(id is >=141 and <=143)b.Policy.Tactics=id-141;
        else if(id is >=144 and <=146)b.Policy.Campaign=id-144;
        else if(id==147)b.Policy.Reserve=(b.Policy.Reserve+50)%150;
        else if(id==65)b.Policy.Change(Channel.Discard,(Rule)(((int)b.Policy[Channel.Discard]+1)%3));
        else if(id==66)b.Policy.SemiAuto();
        else if(id==109)potionCue=!potionCue;
        else if(id is >=40 and <=42){mode=(LayoutMode)(id-40);compact=false; FreshDock();}
        else if(id==50)showForecast=!showForecast;
        else if(id==51)cardCue=!cardCue;
        else if(id==52)turnCue=!turnCue;
        else if(id==53)targetCue=!targetCue;
        else if(id==54)shopCue=!shopCue;
        else if(id==63)optionCue=!optionCue;
        else if(id==64)b.MeterStyle=!b.MeterStyle;
        else if(id==140)glowStyle=GlowStyle.Focus;
        else if(id is >=81 and <=84)glowStyle=(GlowStyle)(id-81);
        else if(id is >=85 and <=87)glowLevel=id-85;
        else if(id is >=88 and <=91)glowSpeed=id-88;
        else if(id==55)snap=!snap;
        else if(id==56)autoStrip=!autoStrip;
        else if(id==57)fade=!fade;
        else if(id==58)passThrough=!passThrough;
        else if(id==59)b.TopWin=!b.TopWin;
        else if(id==60||id==61)fontFactor=Math.Clamp(fontFactor+(id==60?-.05f:.05f),.88f,1.22f);
        else if(id==62){fontFactor=1;ResetLayout();return;}
        else return;
        Layout();Save();
    }

    bool Hover(Rect2 r)=>r.HasPoint(mouse);
    void Chip(int id,Rect2 r,string text,bool selected=false,string tip="",Color? color=null)
    {
        areas[id]=r;hints[id]=tip;
        Box(r,selected?new Color("0A1C29").Lerp(Mint,.18f):Hover(r)?new("1B3948"):new("0F2332"),
            selected?Mint:Hover(r)?Aqua:Edge,5);
        Text(text,r.Position.X+3,r.GetCenter().Y,r.Size.X-6,15,color??(selected?Mint:White),
            selected?heavy:sans,HorizontalAlignment.Center);
    }

    void DrawCenter()
    {
        areas.Clear();hints.Clear();
        bool showCompass=W>=450;
        float top=Math.Min(105,(W-272)/(showCompass?3:2));
        Chip(118,new Rect2(151,11,top,31),top<67?"复盘":"推演复盘",page==Page.Study,"回合推演、路线规划和对局复盘。");
        Chip(148,new Rect2(156+top,11,top,31),top<67?"联动":"模组联动",page==Page.Suite,"本场伤害、游戏加速和手动重启房间。");
        if(showCompass)Chip(310,new Rect2(161+2*top,11,top,31),"指挥台",page==Page.Compass,"打法与换线、接管诊断、营火、商店和恐惧模式。",Amber);
        float tabWidth=(W-56)/5;
        for(int i=0;i<Pages.Length;i++)
            Chip(i switch {3=>14,4=>162,_=>i+10},new Rect2(16+i*(tabWidth+6),61,tabWidth,35),W<405?ShortPages[i]:Pages[i],
                i==4?page==Page.Expedition:(int)page==i+1||page==Page.Appearance&&i==1||
                    (page is Page.Versions or Page.Mods)&&i==2,Pages[i]);
        if(page==Page.Drive)DrivePage();
        if(page==Page.Display)DisplayPage();
        if(page==Page.Appearance)AppearancePage();
        if(page==Page.Monitor)MonitorPage();
        if(page==Page.Mods)DrawMods();
        if(page==Page.Versions)VersionsPage();
        if(page==Page.Deck)DeckPage();
        if(page==Page.Study)FieldPage();
        if(page==Page.Compass)DrawCompass();
        if(page==Page.Suite)DrawSuite();
        if(page==Page.Expedition)DrawOperations();
        Chip(13,new Rect2(16,bottomY,W-32,39),page==Page.Appearance?"返回显示设置":page==Page.Mods&&modReturn==Page.Study?"返回自适应":
            page is Page.Versions or Page.Mods?"返回运行监控":nativeSettings?"返回战术中枢":"返回分析   ·   接管需手动开启",true);
    }

    void DrawToolbar()
    {
        if(settingsOpen||Hover(settingsBtn))Box(settingsBtn,new("183A48"),Edge);
        float left=settingsBtn.Position.X+6;
        for(int i=0;i<3;i++)
        {
            float y=20+i*7;
            Line(left,y,left+19,y,Muted,1.5f);
            Surface.DrawCircle(new Vector2(left+(i==1?14:5),y),2.6f,Mint);
        }
        if(strip)return;
        if(page==Page.Monitor||Hover(monitorBtn))Box(monitorBtn,new("183A48"),Edge);
        Color signal=PilotGuard.Failed||b.Stats.BadModels||b.Stats.SaveProblem?Red:
            !b.Stats.Loaded||b.Manual.Length>0||b.Stats.LastIssue.Length>0?Amber:Mint;
        for(int i=0;i<4;i++)Rect(W-72+i*5,32-i*4,2.5f,4+i*4,signal);
    }

    void DrivePage()
    {
        Text("接管方案",17,117,W-145,16,White,heavy);
        bool semi=b.Policy.IsSemiAuto;
        Text((semi?"半托管":Policy.Profiles[(int)b.Policy.Mode])+"  /  本地",W-142,117,125,14,Mint,sans,HorizontalAlignment.Right);
        float width=(W-50)/4;
        for(int i=0;i<4;i++)Chip(20+i,new Rect2(16+i*(width+6),136,width,34),
            Policy.Profiles[i],(int)b.Policy.Mode==i);
        Text("自动  /  手动  /  询问",18,193,W-155,14,Muted);
        Chip(66,new Rect2(W-142,176,126,29),"一键半托管",semi,"战斗、用药和普通领奖自动，商店手动，弃药、事件、营火、选牌等询问。");
        width=(W-42)/2;
        for(int i=0;i<11;i++)
        {
            bool guard=i==10;
            var r=new Rect2(16+i%2*(width+10),210+(i/2)*45,width,38);
            int id=guard?39:i==9?65:30+i;
            areas[id]=r;
            hints[id]=guard?"可见攻击致命或意图不明时，不自动结束回合。不会阻止主动防御。\n关闭危险暂停也会停用稳健首步择优。":
                i is (int)Channel.Potion or (int)Channel.Discard?"设为询问且开启危险暂停时，有其他出牌选择的普通战斗确认可选「本回合留药」。":
                "自动：允许原接管流程；手动：交还控制；询问：复核本次决定后仅放行一次。";
            int v=guard?b.Policy.Guard?2:0:(int)b.Policy[(Channel)i];
            Color c=v==2?Mint:v==1?Amber:Muted;
            Box(r,new(Hover(r)?"1A3948":"0E2131"),Hover(r)?Aqua:Edge);
            Text(guard?"危险暂停":Policy.Channels[i],r.Position.X+10,r.Position.Y+19,width-67,15,White,heavy);
            Text(guard?(v==2?"开":"关"):Policy.States[v],r.End.X-55,r.Position.Y+19,43,14,c,heavy,HorizontalAlignment.Right);
        }
        var indicator=new Rect2(26+width,435,width,38);
        var lamp=new Color(b.Signal.Color);
        Box(indicator,new("0A1D29"),Edge,5);
        Surface.DrawCircle(new Vector2(indicator.Position.X+16,454),4,lamp);
        Text(b.Signal.Text,indicator.Position.X+30,454,width-36,15,lamp,heavy);
        string info=b.Policy.Mode switch {
            Preset.Careful=>"谨慎：关键选择逐次确认。",
            Preset.Learn=>b.ReviewEnabled && b.Stats.ReviewConnected?"学习：展示你的选择与 AI 首选。":"学习需启用原模组的单人评价报告。",
            Preset.Assist=>"辅助：仅给建议，禁用本 AI 自动操作。",
            _=>"仅控制本 AI，其他模组的自动操作不受影响。"
        };
        Text(info,17,501,W-34,14,Muted);
        Text("极速商店、未核验的宝箱始终手动。",17,525,W-34,14,Amber);
        Line(16,544,W-16,544,Edge);
        Text("战术寻优",17,564,125,16,White,heavy);
        bool usable=b.PlannerReady && b.Policy.Guard && b.Policy.Mode!=Preset.Learn;
        bool automatic=!b.Policy.NoDrive && b.Policy[Channel.Battle]==Rule.Auto;
        string keys=b.Keys[0]+"/"+b.Keys[1];
        Text(!b.PlannerReady?"接口未就绪":!usable?"当前仅模型":b.Policy.Tactics==0?"已关闭":
            b.Policy.Tactics==1?"单人 · 自救需确认":automatic?"含稳健首步":"稳健首步未启用",
            W-182,564,164,14,usable && (b.Policy.Tactics!=2 || automatic)?Aqua:Amber,heavy,HorizontalAlignment.Right);
        float third=(W-44)/3;
        Chip(141,new Rect2(16,581,third,35),"原模型",b.Policy.Tactics==0,"不做战斗二次排序。危险保护、模组限制和同房换线独立生效。");
        Chip(142,new Rect2(22+third,581,third,35),"自救复核",b.Policy.Tactics==1,"仅在可核验的致命局面寻找格挡或立即回复路线。首步必须确认。");
        Chip(143,new Rect2(28+2*third,581,third,35),"多步择优",b.Policy.Tactics==2,
            "含自救复核，致命自救的首步仍需确认。模型原始概率不变。\n"+
            $"稳健首步：单人开启危险暂停、战斗出牌设为自动，且已用 {keys} 接管时，才对核实过的近分出牌比较三档压力。\n"+
            "核对近分斩杀与威胁目标。恐惧普通战仅在领地与效果已核实时换牌，先防爆炸再击杀。\n"+
            "只调整首张牌，不代为用药或沿用指挥台预算。用药仍按原策略处理。");
        Text(!b.Policy.Guard?"开启危险暂停后才会参与比较。":b.Policy.Mode==Preset.Learn?"学习模式保留模型原始选择。":
            b.Policy.Tactics==0?"保留原模型顺序，不影响保护规则。":
            b.Policy.Tactics==1?"自救需确认首步，不自动结束或强制用药。":
            !b.PlannerReady?"等待战术接口，暂不择优。":!automatic?"稳健首步需将「战斗出牌」设为自动。":
            $"仅 {keys} 接管时比较近分出牌，用药另按设置。",17,636,W-34,14,Muted);
        Line(16,653,W-16,653,Edge);
        Text("远征规划",17,677,116,16,White,heavy);
        Chip(147,new Rect2(W-158,661,142,30),$"商店预留  {b.Policy.Reserve} 金",b.Policy.Reserve>0,
            "在 0、50、100 金之间轮换。改选询问模式下，动用预留金前需确认。");
        Chip(144,new Rect2(16,699,third,35),"原模型",b.Policy.Campaign==0,"保留原版地图、商店和卡牌奖励选择。");
        Chip(145,new Rect2(22+third,699,third,35),"仅比较",b.Policy.Campaign==1,"显示第二方案，仍按原模型提示和操作。");
        Chip(146,new Rect2(28+2*third,699,third,35),"改选询问",b.Policy.Campaign==2,"规划与模型不同时，单次确认后才提交；手动选项不会转为自动。");
        Text(!b.CampaignReady?"接口未就绪 · 保留原模型":b.Policy.Campaign==0?"已关闭选牌、购物和路线改荐。":b.Policy.Mode==Preset.Learn?"学习模式只比较，不改选。":
            b.Policy.Campaign==2?"改选先确认 · 购买一件后重新核价。":"只提供参考，不修改接管动作。",17,752,W-34,14,Muted);
    }

    void DisplayPage()
    {
        float half=(W-40)/2;
        Chip(70,new Rect2(16,112,half,35),"B · 原生融合",nativeLayout,"切换到顶栏入口和固定战术条，不自动恢复接管。");
        Chip(71,new Rect2(24+half,112,half,35),"经典悬浮窗",!nativeLayout,"恢复独立面板，保留原有大小和位置。");
        Chip(92,new Rect2(16,158,half,36),"外观与位置  ›",false,"主题、战术条位置和缩放、悬浮窗和分类高光。");
        Chip(109,new Rect2(24+half,158,half,36),potionCue?"药水高光 · 开":"药水高光 · 关",potionCue,
            "按瓶子实例定位；青色使用、珊瑚色丢弃。不会替你使用药水。");
        bool[] flags={showForecast,cardCue,turnCue,targetCue,shopCue,optionCue,b.MeterStyle,b.TopWin,snap,autoStrip,fade,passThrough};
        void Section(string name,float y){
            Rect(17,y-6,3,12,Mint);
            Text(name,29,y,120,14,Muted,heavy);
            Rect(109,y,W-126,1,Edge);
        }
        Section("行动指引",218);
        Section("窗口显示",379);
        for(int i=0;i<flags.Length;i++)
        {
            float x=16+(i%2)*(half+8);
            float y=(i<6?235:396)+i%6/2*42;
            var r=new Rect2(x,y,half,36);
            var (id,name)=Toggles[i];
            areas[id]=r;hints[id]=DisplayHelp[i];
            bool on=flags[i],inactive=id==53&&!cardCue;
            Box(r,new(Hover(r)?"19404A":on?"0E2E39":"0C1F2D"),Hover(r)?Aqua:new Color(on?"23505D":"203B4A"),6);
            Text(name,x+10,y+18,half-63,half<177?14:16,inactive?Muted:on?White:new Color("B1C8D5"));
            Box(new Rect2(r.End.X-45,y+9,35,18),on?new Color("0A1C29").Lerp(Mint,.29f):new("233543"),on?Aqua:Edge,9);
            Surface.DrawCircle(new Vector2(r.End.X-(on?19:36),y+18),6,on?Mint:Muted);
        }
        Section("高光样式",541);
        void Choices(int first,float y,string caption,string[] names,int selected,string tip){
            float x=first==81?121:16;
            if(caption.Length>0){
                Text(caption,21,y+17,72,15,White,heavy);
                x=96;
            }
            float w=(W-x-16-5*(names.Length-1))/names.Length;
            for(int j=0;j<names.Length;j++)
                Chip(first+j,new Rect2(x+(w+5)*j,y,w,34),names[j],j==selected,first==81?GlowTips[j]:tip);
        }
        Chip(140,new Rect2(16,558,100,34),"E · 无框融合",glowStyle==GlowStyle.Focus,
            "选择时，推荐项周围发光并带勾选标识。战斗用圣剑、光翼、星环和狐面；金色沙漏提示结束，红色碎晶警示致命风险。");
        Choices(81,558,"",GlowNames,(int)glowStyle,"");
        Choices(85,599,"高光亮度",GlowLevels,glowLevel,"调整推荐特效，不降低危险文字的对比度。");
        Choices(88,640,"动画速度",GlowRates,glowSpeed,"只调节提示动效。静止模式仍逐帧跟随卡牌和遗物。");
        Text($"字号   {fontFactor:P0}",21,699,W-218,15,White,heavy);
        Chip(60,new Rect2(W-198,681,41,35),"−");
        Chip(61,new Rect2(W-151,681,41,35),"+");
        Chip(62,new Rect2(W-104,681,88,35),"布局复位");
        string note=!cardCue&&targetCue?"开启卡牌强提示后，目标箭头生效":nativeSettings?"在「外观与位置」中移动或缩放战术条":passThrough?"穿透中：在标题栏滚轮缩放":"拖动标题定位 · 双击复位 · Ctrl + 滚轮微调";
        Text(note,19,733,W-38,14,Muted);
    }

    void MonitorPage()
    {
        var s=b.Stats;
        var latency=s.Timing;
        var links=LinkHealth.Inspect(b.Keys[0],b.Keys[1]);
        void Item(int i,string label,string value,Color ink)
        {
            float y=198+28*i;
            Text(label,21,y,111,15,Muted);
            Text(value,133,y,W-157,15,ink,heavy,HorizontalAlignment.Right);
            Rect(19,y+14,W-38,1,Edge);
        }
        void Metric(int i,string title,string value,Color color){
            float step=(W-26)/3,x=16+i*step;
            Box(new(x,110,step-6,61),new("0B2332"),Edge,5);
            Text(title,x+4,126,step-14,13,Muted,sans,HorizontalAlignment.Center);
            Text(value,x+4,150,step-14,20,color,heavy,HorizontalAlignment.Center);
        }
        Metric(0,"最近推理",latency.Count==0?"未采集":$"{latency.RecentMs} ms",Mint);
        Metric(1,"中位数",latency.Count==0?"—":$"{latency.MedianMs:0.#} ms",White);
        Metric(2,"P95 · "+latency.Count+" 次",latency.Count==0?"—":$"{latency.P95Ms} ms",Sky);
        bool ready=AdvisorCompat.Ready && PilotGuard.Installed && !PilotGuard.Failed;
        Item(0,"推理进程",b.ModelLoading?$"初始化 · {b.ModelWaitMs/1000d:0.0} 秒":b.Thinking?$"推理中 · {b.InferenceMs/1000d:0.0} 秒":
            s.Loaded?b.Family is "MANUAL" or "BLITZ" or "RULES"?"模型已加载":b.Family:s.Worker?"进程就绪":"未就绪",s.Loaded?Mint:Amber);
        Item(1,"接管保护",!ready?"异常 · 禁用接管":b.PulseRefreshing?"重读局面 · 未提交":"已挂接 · 重复动作最多重算一次",ready?Mint:Red);
        Item(2,"最近保护暂停",PilotGuard.LastPause.Length>0?PilotGuard.LastPause:"本局暂无",PilotGuard.LastPause.Length>0?Amber:Muted);
        Item(3,"存档保护",s.SaveProblem?"原模组告警":"未收到告警",s.SaveProblem?Red:Mint);
        Item(4,"当前界面",b.Guide!=null?"遗物规则 · 手动":b.Manual.Length>0?"需手动核验":b.Shop!=null?"极速商店 · 手动":AdvisorCompat.IsBoss?"Boss 宝箱 · 已校验":"常规界面",
            b.Manual.Length>0?Amber:White);
        Item(5,"本局记录",$"未知遗物 {s.UnknownCount} 次   ·   选择一致 "+(s.Compared>0?$"{s.Agreed} / {s.Compared}":"待记录"),White);
        float toolsWidth=Math.Min(177,(W-41)*.41f);
        Chip(80,new Rect2(17,365,W-41-toolsWidth,36),(W<460?"模型 · ":"本地模型核验  ·  ")+s.ModelStatus,
            !s.Checking,"仅校验本机六份 SpireNet 权重，不下载或改写文件",s.BadModels?Red:null);
        Chip(250,new Rect2(W-17-toolsWidth,365,toolsWidth,36),releaseFeed.State==ReleaseState.Newer?"发现新版":"版本与回退",true,
            "手动检查 GitHub 正式版本，查看离线回退说明。");
        Text("模组联动",18,429,112,16,White,heavy);
        if(W>=460)Text("已识别的快捷键",130,429,W-293,14,Muted,sans,HorizontalAlignment.Right);
        Chip(280,new Rect2(W-149,412,132,32),"模组适配中心  ›",true,"查看已加载清单、版本和按键冲突，分解物品效果，核对词表外候选。");
        float split=W*.41f;
        for(int i=0;i<links.Rows.Length;i++){
            var row=links.Rows[i];float y=463+31*i;
            if(row.Problem)Rect(17,y-14,W-34,28,new("35271E"));
            Text(W<460 && row.Name=="AlphaDefectAdvisor"?"AI 接管":row.Name,22,y,split-26,15,White,heavy);
            Text(row.Status,split,y,90,14,row.Problem?Amber:row.Status=="接口匹配"?Mint:Muted);
            Text(row.Keys,split+90,y,W-split-112,14,White,sans,HorizontalAlignment.Right);
        }
        bool conflict=links.Conflicts.Length>0;
        Box(new(17,581,W-34,53),new(conflict?"2F251E":"0C2330"),conflict?Amber:Edge,5);
        Text(conflict?"同键冲突  ·  "+links.Conflicts[0]:"已识别按键中没有重复绑定",26,597,W-52,15,conflict?Amber:Mint,heavy);
        Text(conflict?(links.Conflicts.Length>1?string.Join("；",links.Conflicts,1,links.Conflicts.Length-1):
            "可用战术条点按接管，或在对应模组内改键。"):"仅检查已知接口，不修改设置。",26,618,W-52,14,White);
        string[] items=s.Recent;
        Text("最近记录",18,657,W-36,14,Muted);
        for(int i=0;i<Math.Min(3,items.Length);i++)Text(items[i],19,680+i*23,W-38,14,White);
    }
}
