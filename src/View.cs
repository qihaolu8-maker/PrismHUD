using System;
using System.Globalization;
using System.IO;
using Godot;

namespace PrismHUD;

// One native Godot Control. All geometry lives in the same local coordinate system
// for drawing, dragging and hit testing (including letterboxed windows).
internal sealed partial class View
{
    const string Prefs = "user://prism_hud.cfg";
    const float Head=54, Hero=131, FirstY=230, RowGap=54;
    // A temporary shop rail must never overwrite the user's resized panel.
    float preferredWidth=368,railWidth;
    bool rail=>railWidth>0 && b.Shop!=null && !settingsOpen && !strip;
    float W { get=>nativeSettings?(page==Page.Compass?660:page is Page.Expedition or Page.Mods?636:page==Page.Study?612:page is Page.Suite or Page.Monitor or Page.Versions?566:page==Page.Deck?532:page is Page.Display or Page.Appearance?486:428):rail?railWidth:preferredWidth; set{preferredWidth=value;railWidth=0;} }
    bool nativeLayout=true;
    bool nativeSettings=>b.FusionActive&&settingsOpen&&page!=Page.Hub;
    static readonly Color White=new("F1FBFF"), Muted=new("A5C0CF"), Edge=new("315361");
    Color Mint,Aqua;
    readonly Color[] facets={new("13313D"), new("0A1F2C"), new("0B1D29"), new("0B1B29"), new("07111F"), new("0A1926")};
    readonly Color[] Rim=new Color[7];
    readonly Bridge b;
    readonly ConfigFile prefs = new();
    readonly Font sans, heavy, numbers;
    readonly ImageTexture core;
    readonly StyleBoxFlat box=new();
    Rect2 fold=>new(W-47,9,36,36);
    readonly Rect2[] buttons=new Rect2[2];
    readonly string[] labels={"全程接管","战斗接管"};
    internal readonly Control Surface;
    Vector2 normal, combat, start, origin, pixelOrigin, mouse=new(-1,-1);
    bool inBattle;
    Vector2 Anchor => inBattle ? combat : normal;
    // Active controls are pinned under the prism while the action list changes.
    float Offset => ControlsHeight+StatOffset+AskOffset;
    Rect2 slider;
    float sizeFactor, t, density;
    bool compact, moving, sliding;
    int down=-1;

    public View(Bridge source)
    {
        b=source;
        Surface=new Control {Name="PrismTacticalHUD",Visible=false,MouseFilter=Control.MouseFilterEnum.Stop,
            FocusMode=Control.FocusModeEnum.None,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
        b.Layer.AddChild(beacon);
        b.Layer.AddChild(Surface);
        sans=FontAt(450);
        heavy=FontAt(700);
        numbers=Face(600,"Bahnschrift","Arial");
        meters=new(b,sans,heavy,numbers);
        counter=new(b,sans,heavy,numbers);
        string asset=Path.Combine(Path.GetDirectoryName(typeof(View).Assembly.Location),"prism.png");
        using var png=Image.LoadFromFile(asset);
        if(png==null||png.IsEmpty())throw new InvalidDataException("Missing prism.png");
        png.GenerateMipmaps();
        core=ImageTexture.CreateFromImage(png);
        prefs.Load(Prefs);
        normal=prefs.GetValue("view","position",new Vector2(.986f,.118f)).AsVector2().Clamp(Vector2.Zero,Vector2.One);
        combat=prefs.GetValue("view","combat",new Vector2(.012f,.13f)).AsVector2().Clamp(Vector2.Zero,Vector2.One);
        sizeFactor=Setting("scale",.96f,MinFactor,MaxFactor);
        W=Setting("width",368,MinW,MaxW);
        compact=prefs.GetValue("view","collapsed",false).AsBool();
        LoadOptions();
        beacon.Draw+=DrawCue;
        beacon.VisibilityChanged+=()=>{if(!beacon.IsVisibleInTree())StopActorLight();};
        Surface.Draw+=SafeDraw;
        Surface.GuiInput+=OnInput;
        Surface.MouseExited+=()=>{mouse=new(-1,-1);Surface.TooltipText="";};
        Surface.VisibilityChanged+=CancelDrag;
        Surface.VisibilityChanged+=()=>{if(!Surface.Visible)beacon.Visible=false;};
        Surface.GetWindow().FocusExited+=CancelDrag;
    }

    static SystemFont FontAt(int weight)=>Face(weight,"Microsoft YaHei UI","Microsoft YaHei","DengXian");
    static SystemFont Face(int weight,params string[] names)=>new SystemFont{
        FontNames=names,FontWeight=weight,Oversampling=2f,GenerateMipmaps=true};
    void Save()
    {
        prefs.SetValue("view","position",normal);
        prefs.SetValue("view","combat",combat);
        prefs.SetValue("view","scale",sizeFactor);
        prefs.SetValue("view","width",preferredWidth);
        prefs.SetValue("view","collapsed",compact);
        SaveOptions();
        var err=prefs.Save(Prefs);
        if(err!=Error.Ok){GD.PushWarning("[PrismHUD] Cannot save layout: "+err);b.Stats.Log("无法保存面板设置");}
    }

    Vector2 Available()=> (Surface.GetViewportRect().Size - Surface.Size * Surface.Scale).Max(Vector2.Zero);
    Vector2 Axis()=>new Vector2(Available().X,Surface.GetViewportRect().Size.Y).Max(Vector2.One);
    void MoveTo(Vector2 screen)=>Surface.Position=Snap(origin+screen-start);
    public void Refresh(ulong now)
    {
        releaseFeed.Poll();
        t=now*.001f;
        if(!moving && !sliding && !resizing && down<0) inBattle=b.InCombat;
        bool native=nativeLayout&&b.Solo&&!fusionFailed;
        meters.Sync(b.MeterStyle&&native&&(b.Manual.Length==0||b.Guide!=null),true);
        b.Windows.Clear();
        externalShown=false;
        var viewport=Surface.GetViewportRect();
        foreach(var panel in meters.Panels){
            if(!GodotObject.IsInstanceValid(panel)||panel.IsQueuedForDeletion()||!panel.IsVisibleInTree()||panel.Modulate.A<=.05f)continue;
            var r=panel.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,panel.Size);
            externalShown|=DamageCounter.Readable(r,viewport);
            var visible=r.Intersection(viewport);
            if(visible.HasArea())b.Windows.Add(visible.Grow(8));
        }
        if(page==Page.Suite)RefreshSuite(now);
        b.UpdateField(now,page==Page.Study);
        UpdateCompass(now);
        UpdatePlanning(now);
        if(TryPresentFusion(now))return;
        Surface.Visible=true;
        Dock(now);
        Layout();
        RefreshCounter(now,Surface);
        // Keep high contrast glyphs at the default transparency. Body and backdrop
        // opacity are separate; a zero-alpha native panel still hides the entire HUD.
        PointerMode();
        RefreshCue();
        Surface.QueueRedraw();
    }

    int Hit(Vector2 p)
    {
        if(fold.HasPoint(p))return 2;
        if(settingsBtn.HasPoint(p))return 3;
        if(!strip && monitorBtn.HasPoint(p))return 4;
        if(settingsOpen)return PageHit(p);
        if(strip||b.Shop!=null||b.Manual.Length>0)return -1;
        if(PilotGuard.Confirmation.Waiting)
        {
            if(Yes.HasPoint(p))return 6;
            if(No.HasPoint(p))return 7;
            if(OfferHold && !PilotGuard.Confirmation.Armed && Keep.HasPoint(p))return 8;
        }
        for(int i=0;i<2;i++) if(buttons[i].HasPoint(p))return i;
        if(b.Full&&slider.Grow(6).HasPoint(p))return 5;
        return -1;
    }

    void SetSpeed(float x)
    {
        b.Speed.Value=Math.Clamp((x-slider.Position.X)/slider.Size.X,0,1)*29;
    }
    void OnInput(InputEvent e)
    {
        try
        {
            if(e is not InputEventMouse m)return;
            mouse=m.Position;
            int hit=Hit(mouse);
            var edge=nativeSettings?Vector2.Zero:EdgeAt(mouse);
            Surface.MouseDefaultCursorShape=resizing?EdgeCursor(resizeEdge):edge!=Vector2.Zero?EdgeCursor(edge):
                hit>=0?Control.CursorShape.PointingHand:
                mouse.Y<Head?Control.CursorShape.Move:Control.CursorShape.Arrow;
            if (e is InputEventMouseButton k)
            {
                if (k.Pressed && (k.ButtonIndex==MouseButton.WheelUp || k.ButtonIndex==MouseButton.WheelDown))
                {
                    if(page==Page.Suite && MeterWheel(k.ButtonIndex==MouseButton.WheelUp?1:-1)){
                        Surface.AcceptEvent();return;
                    }
                    if(!nativeSettings && !resizing && !moving && !sliding)
                        Zoom((k.ButtonIndex==MouseButton.WheelUp?1:-1)*(k.CtrlPressed?.01f:.05f));
                }
                if (k.ButtonIndex==MouseButton.Left)
                {
                    if(k.Pressed)
                    {
                        down=k.DoubleClick && page==Page.Suite?-1:hit;
                        if(down==201 && page==Page.Suite)BeginMeterDrag(mouse);
                        else if(edge!=Vector2.Zero) BeginResize(edge,m.GlobalPosition);
                        else if(hit==5){sliding=true;SetSpeed(mouse.X);}
                        else if(hit is 6 or 8)pressedAction=k.DoubleClick?null:shownAction;
                        else if(!nativeSettings && hit<0 && mouse.Y<Head && k.DoubleClick)ResetLayout();
                        else if(!nativeSettings&&hit<0&&mouse.Y<Head)
                        {
                            // The OS can buffer motion and release into the same game tick.
                            moving=true;origin=Surface.Position;start=m.GlobalPosition;
                        }
                    }
                    else
                    {
                        if(down==201 && page==Page.Suite)DragMeter(mouse,true);
                        else if(down==102&&page==Page.Appearance)
                        {
                            PlaceRail(mouse);Save();
                        }
                        else if(resizing)
                        {
                            ResizeTo(m.GlobalPosition);
                            resizing=false;
                            StoreAnchor();
                        }
                        else if(moving)
                        {
                            MoveTo(m.GlobalPosition);
                            StoreAnchor();
                        }
                        else if(sliding)
                        {
                            SetSpeed(mouse.X);
                            b.Speed.EmitSignal(Slider.SignalName.DragEnded,true);
                            GD.Print($"[PrismHUD] full-run interval {(30-b.Speed.Value)*100:F0} ms");
                        }
                        else if(hit>=0&&hit==down)
                        {
                            Activate(hit);
                        }
                        down=-1;
                        pressedAction=null;
                        moving=sliding=false;
                    }
                }
            }
            else if(e is InputEventMouseMotion)
            {
                if(down==201 && page==Page.Suite)DragMeter(mouse,false);
                else if(down==102&&page==Page.Appearance)PlaceRail(mouse);
                else if(resizing)ResizeTo(m.GlobalPosition);
                else if(moving)
                    MoveTo(m.GlobalPosition);
                else if(sliding) SetSpeed(mouse.X);
                else UpdateTip(hit,edge);
            }
            Surface.AcceptEvent();
            Surface.QueueRedraw();
        }
        catch(Exception ex){Plugin.Fail(ex);}
    }

    void UpdateTip(int hit,Vector2 edge)
    {
        if(!strip)
        {
            string tip=hit switch {
                2=>nativeSettings?"返回战术中枢":settingsOpen?"返回分析":"收起面板",3=>"接管策略和显示设置 · 打开时停止接管",
                4=>"运行监控 · 打开时停止接管",6=>"仅在界面、目标与操作不变时允许执行一次",
                8=>"保留所有药水，重新比较本回合的出牌。若直接结束回合，会再询问。",
                _=>!nativeSettings&&mouse.Y<Head?"拖动标题移动 · 双击复位 · 滚轮缩放 · 拖边框调尺寸":""};
            if(hit==1&&!b.CanUse(1))tip=b.Full?"请先关闭全程接管":"仅单人战斗可用";
            if(settingsOpen)
            {
                if(hints.TryGetValue(hit,out var hint))tip=hint;
            }
            else if(tactical && mouse.Y>Head+Hero && mouse.Y<Head+Hero+StatHeight)
                tip=ForecastTip(b.Forecast);
            else if(PilotGuard.Confirmation.Waiting && mouse.Y>AskY && mouse.Y<Yes.Position.Y){
                var prompt=PilotGuard.Confirmation;
                tip=prompt.Description;
                if(prompt.Pending?.Brief is { } note)
                    tip+=(note.Original.Length>0?"\n原模型 · "+note.Original:"")+"\n"+note.Why;
            }
            else if(b.Shop!=null)
            {
                for(int i=0;i<b.Shop.Goods.Length;i++)
                    if(GoodRect(i).HasPoint(mouse))tip=Describe(b.Shop.Goods[i]);
            }
            else if(b.Guide!=null)
            {
                for(int i=0;i<b.Guide.Items.Length;i++)
                    if(RelicAt(i).HasPoint(mouse))tip=b.Guide.Hint(i);
            }
            else for(int i=0;i<b.Rows.Count;i++)
                if(RowRect(i).HasPoint(mouse))tip=RowTip(i);
            if(edge!=Vector2.Zero)tip="拖动边框调整尺寸";
            if(Surface.TooltipText!=tip)Surface.TooltipText=tip;
        }
        else Surface.TooltipText=hit==3?"打开控制中心":"点击右侧 + 展开棱镜面板";
    }

    void Rect(float x,float y,float w,float h,Color color)=>Surface.DrawRect(new Rect2(x,y,w,h),color);
    void Line(float a,float b,float c,float d,Color color,float width=1)=>
        Surface.DrawLine(new(a,b),new(c,d),color,width,true);

    void Box(Rect2 r,Color fill,Color border,int radius=5)
    {
        box.BgColor=fill;box.BorderColor=border;
        box.SetBorderWidthAll(1);box.SetCornerRadiusAll(radius);
        Surface.DrawStyleBox(box,r);
    }
    static string Percent(double? p)=>p.HasValue?(100*p.Value).ToString("0.0",CultureInfo.InvariantCulture)+"%":"—";

    void Text(string text,float x,float middle,float width,int px,Color ink,Font face=null,HorizontalAlignment align=HorizontalAlignment.Left)
    {
        face??=sans;
        // Shape at final physical-pixel size. Undo only the glyph transform, not
        // Godot's input or global stretch, and snap the baseline to a device pixel.
        int size=Math.Max(1,(int)MathF.Round(px*density*(px<26&&!settingsOpen?fontFactor:1)));
        int min=Math.Max(1,(int)MathF.Round(Math.Min(px,14)*density));
        float room=MathF.Floor(width*density);
        float Measure(string s)=>face.GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
        while(size>min && Measure(text)>room)size--;
        if(Measure(text)>room)
        {
            while(text.Length>1 && Measure(text+"…")>room) text=text[..^1];
            text+="…";
        }
        float y=middle*density+(face.GetAscent(size)-face.GetDescent(size))*.5f;
        var xy=new Vector2(x*density,y)+pixelOrigin;
        Surface.DrawSetTransform(Vector2.Zero,0,Vector2.One/density);
        Surface.DrawString(face,xy.Round()-pixelOrigin,text,align,room,size,ink);
        Surface.DrawSetTransform(Vector2.Zero);
    }

    void Frame(float height)
    {
        Vector2[] Outline(float k)=>new Vector2[]{new(k,k),new(W-21,k),new(W-k,21),
            new(W-k,height-k),new(17,height-k),new(k,height-17)};
        float alpha=b.Native.Modulate.A/Math.Max(.001f,Math.Min(1,b.Native.Modulate.A*1.25f));
        alpha=PanelAlpha(alpha);
        for(int i=0;i<facets.Length;i++)facets[i].A=alpha;
        var outer=Outline(.8f);
        Surface.DrawPolygon(outer,facets);
        Surface.DrawPolylineColors(new Vector2[]{outer[0],outer[1],outer[2],outer[3],outer[4],outer[5],outer[0]},Rim,1.5f,true);
        for(int i=0;i<3;i++)
        {
            float d=6+i*4;
            Line(W-4,height-d,W-d,height-4,resizing?Mint:Aqua,1.4f);
        }
        Rect(15,0,83,2.8f,Mint);
        Line(18,37,30,13,Mint,2);
        Line(30,13,42,37,Mint,2);
        Line(18,37,30,30,Mint,2);
        Line(30,30,42,37,Mint,2);
        Line(30,15,30,30,Mint,1.5f);
        Line(22,40,30,36,Aqua,2);Line(30,36,38,40,Aqua,2);
        if(fold.HasPoint(mouse))Box(fold,new("193544"),Edge);
        if(settingsOpen)
        {
            Line(W-34,22,W-24,32,Muted,2);
            Line(W-24,22,W-34,32,Muted,2);
        }
        else
        {
            Line(W-36,27,W-22,27,Muted,2);
            if(strip)Line(W-29,20,W-29,34,Muted,2);
        }
    }

    void HeroArea()
    {
        Rect(2,Head,W-4,Hero,new("082332"));
        for(int i=1;i*23<W-2;i++)Line(i*23,Head,i*23,Head+Hero,new Color("315C6C44"));
        for(int i=1;i<6;i++)Line(2,Head+i*22,W-2,Head+i*22,new Color("315C6C44"));
        var glow=new Vector2(W-100,Head+63);
        for(int i=0;i<6;i++)Surface.DrawCircle(glow,64-i*7,new Color("23E9EC09"));
        float clip=Math.Max(0,368-W);
        Surface.DrawTextureRectRegion(core,new Rect2(W-367+clip,Head-6+MathF.Sin(t*1.8f)*2,366-clip,144),
            new Rect2(clip/366*core.GetWidth(),0,(366-clip)/366*core.GetWidth(),core.GetHeight()));
        var a=t*1.35f;
        var p=glow+new Vector2(MathF.Cos(a)*71,MathF.Sin(a)*22).Rotated(-.37f);
        Surface.DrawCircle(p,5,new Color("4EFDF156"));Surface.DrawCircle(p,2,White);
        Rect(2,Head,W-4,1,Edge);Rect(2,Head+Hero,W-4,1,Aqua);
        Rect(21,Head+27,3,15,Mint);
        if(b.Guide!=null){BossHero(b.Guide);return;}
        if(b.Bloom is {Manual:true} note)
        {
            Text(note.Site,33,Head+34,W-183,17,White,heavy);
            Text("接管已暂停",19,Head+73,W-167,23,Amber,heavy);
            if(note.Site!="局面核对")Text("绽放印记 · 禁疗",21,Head+108,W-175,14,Muted);
            return;
        }
        if(b.Shop!=null)
        {
            Text("极速商店",33,Head+34,W-209,18,White,heavy);
            Text($"还可选 {b.Shop.Left} 件",19,Head+80,W-187,27,Mint,heavy);
            return;
        }
        Text(b.ShowWin?"预计胜率":"当前局面",33,Head+34,145,16,Muted);
        if(b.ShowWin && b.Win.HasValue)
        {
            string win=(100*b.Win.Value).ToString("0.0",CultureInfo.InvariantCulture);
            int sz=win.Length>4?47:55;
            Text(win,19,Head+82,151,sz,White,numbers);
            float w=numbers.GetStringSize(win,HorizontalAlignment.Left,-1,sz).X;
            Text("%",23+w,Head+90,38,29,Mint,numbers);
        }
        else Text(b.ShowWin?"—":b.Context,20,Head+81,170,b.ShowWin?50:24,White,heavy);
    }

    Rect2 RowRect(int i)=>i==0?new(16,FirstY+Offset,W-32,62):new(16,FirstY+Offset+68+(i-1)*RowGap,W-32,RowGap-1);
    string RowTip(int i)
    {
        var row=b.Rows[i];
        if(row.Probability is not double p)return row.Text;
        string summary=$"{row.Text}\n动作概率 {Percent(p)}";
        if(i==0 && b.Rows.Count>1 && b.Rows[1].Probability is double second && p>=second)
            summary+=$" · 领先次选 {(p-second)*100:F1} 个百分点";
        return summary+"\n这是模型在当前候选中的选择倾向，不是执行后胜率。";
    }
    // Sample the original portrait directly. Atlas regions without mip levels
    // otherwise drop most of the source pixels when shrunk to an icon.
    void Portrait(Texture2D texture,Rect2 target)
    {
        var tex=texture.GetSize();
        float side=Math.Min(tex.X,tex.Y);
        if(side<=0)return;
        float ratio=side/Math.Max(1,target.Size.X*density);
        int taps=ratio>5?4:ratio>2?2:1;
        float inset=ratio*.5f;
        var crop=new Rect2((tex-Vector2.One*side)*.5f,Vector2.One*side).Grow(-inset);
        for(int j=0;j<taps;j++)for(int i=0;i<taps;i++)
        {
            var shift=(new Vector2(i+.5f,j+.5f)/taps-Vector2.One*.5f)*ratio;
            var weight=1f/(1+i+j*taps);
            Surface.DrawTextureRectRegion(texture,target,new Rect2(crop.Position+shift,crop.Size),new Color(1,1,1,weight));
        }
    }
    void DrawRow(Row row,int i)
    {
        bool first=i==0;
        var r=RowRect(i);
        var y=r.Position.Y;
        var h=r.Size.Y;
        var hover=r.HasPoint(mouse);
        if(first||hover)Box(r,new(hover?"174254":"0D333B"),first?new("25766F"):Edge);
        int side=first?44:38;
        var thumb=new Rect2(26,y+(h-side)/2,side,side);
        Box(thumb,new("112A39"),first?Mint:Edge);
        if(GodotObject.IsInstanceValid(row.Picture))Portrait(row.Picture,thumb.Grow(-1));
        else
        {
            Text($"0{i+1}",26,thumb.GetCenter().Y,side,first?20:17,first?Mint:Muted,numbers,HorizontalAlignment.Center);
        }
        float x=first?79:73;
        bool scored=row.Probability.HasValue;
        var ink=first?new Color("B2FFF2"):White;
        int arrow=row.Text.IndexOf('→');
        if(arrow>0 && row.Text.Length>10)
        {
            Text(row.Text[..arrow].Trim(),x,y+(first?15:12),W-107-x,first?18:16,ink,heavy);
            Text(row.Text[arrow..].Trim(),x,y+(first?36:32),W-107-x,14,new("CBE2EE"));
        }
        else Text(row.Text,x,y+h*.5f-(scored?4:0),W-(scored?106:26)-x,first?21:17,ink,first?heavy:sans);
        if(!scored)return;
        Text(Percent(row.Probability),W-105,y+h*.5f-3,77,first?21:18,first?Mint:Muted,numbers,HorizontalAlignment.Right);
        float lineY=y+h-(first?12:8);
        Rect(x,lineY,W-28-x,first?4:3,Edge);
        float width=(W-28-x)*Math.Clamp((float)row.Probability.Value,0,1);
        if(width>0)
        {
            Rect(x,lineY,width,first?4:3,first?Mint:new("75AEC8"));
            if(first)Rect(x+Math.Max(0,width-3),lineY,3,4,White);
        }
    }

    void DrawControls()
    {
        float top=buttons[0].Position.Y;
        Rect(16,ControlsHeight>0?Head+Hero+Offset:top-10,W-32,1,Edge);
        for(int i=0;i<2;i++)
        {
            var r=buttons[i];
            var x=r.Position.X;
            var state=i==0?b.Full:b.Combat;
            bool allowed=b.CanUse(i);
            var ink=state?new Color("061523"):allowed?White:Muted;
            Box(r,state?Mint:allowed&&r.HasPoint(mouse)?new("174455"):new("102331"),allowed?new("477180"):Edge);
            float keyW=Math.Clamp(heavy.GetStringSize(b.Keys[i],HorizontalAlignment.Left,-1,14).X+14,33,74);
            Box(new Rect2(x+12,top+10,keyW,26),new("102134"),Edge,4);
            Text(b.Keys[i],x+13,top+23,keyW-2,14,allowed?Mint:Muted,heavy,HorizontalAlignment.Center);
            Text(state?"停止接管":labels[i],x+keyW+16,top+23,r.Size.X-27-keyW,16,ink,heavy,HorizontalAlignment.Center);
        }
        if(b.Full)
        {
            float y=slider.GetCenter().Y;
            Text("操作间隔",20,y,80,15,Muted);
            Rect(106,y-2,slider.Size.X,4,Edge);
            float w=(float)b.Speed.Value/29*slider.Size.X;
            Rect(106,y-2,w,4,Mint);
            Surface.DrawCircle(new Vector2(106+w,y),7,White);
            Text(((30-b.Speed.Value)/10).ToString("0.0",CultureInfo.InvariantCulture)+" s",W-82,y,61,18,Mint,numbers,HorizontalAlignment.Right);
        }
        if(Banner.Length>0) Text(Banner,18,Surface.Size.Y-22,W-36,15,Amber);
        else if(SupplyFooter.Length>0)Text(SupplyFooter,18,Surface.Size.Y-22,W-36,15,Amber);
        else if(b.BuildHint.Length>0)Text("构筑 · "+b.BuildHint,18,Surface.Size.Y-22,W-36,15,Mint);
    }

    void SafeDraw()
    {
        try
        {
            if(!settingsOpen && b.Rows.Count==0)return;
            shownAction=null;
            // The game's root canvas uses a virtual resolution (e.g. 1728×1080
            // at 1600×1000); GetScreenTransform alone omits the final stretch.
            Vector2 physical=Surface.GetWindow().Size, canvas=Surface.GetViewportRect().Size;
            if(canvas.X<=0 || canvas.Y<=0 || physical.X<=0 || physical.Y<=0)return;
            float stretch=Math.Min(physical.X/canvas.X,physical.Y/canvas.Y);
            density=Math.Max(.1f,Surface.Scale.X*stretch);
            pixelOrigin=Surface.Position*stretch+(physical-canvas*stretch)*.5f;
            Frame(Surface.Size.Y);
            DrawToolbar();
            if(strip){DrawStrip();return;}
            if(rail){DrawRail(b.Shop);return;}
            Text(settingsOpen?"控制中心":"战术分析",52,27,94,20,White,heavy);
            bool sizing=resizing||Time.GetTicksMsec()<showSizeUntil;
            bool state=!sizing&&!settingsOpen&&b.Signal.Light!=PilotLight.Ready;
            Text(settingsOpen?"":sizing?$"{Surface.Scale.X/BaseZoom(Surface.GetViewportRect().Size):P0} · {W*density:F0}px":state?b.Signal.Text:b.Family,
                146,28,W-258,14,sizing?Mint:state?new Color(b.Signal.Color):Muted,state?heavy:numbers);
            if(settingsOpen){DrawCenter();return;}
            HeroArea();
            if(b.Shop!=null){DrawShop(b.Shop);return;}
            if(b.Guide!=null){DrawGuide(b.Guide);return;}
            if(b.Bloom is {Manual:true} note)
            {
                Box(new Rect2(15,199,W-30,49),new("382923"),new("946447"),6);
                Text(note.Reason,21,224,W-42,16,Amber,heavy,HorizontalAlignment.Center);
                Text(note.Advice,20,274,W-40,18,White,heavy);
                Text(note.Detail,20,306,W-40,15,Muted);
                return;
            }
            if(b.Manual.Length!=0)
            {
                Text(b.Manual,15,203,W-30,15,new("FFDA93"),heavy,HorizontalAlignment.Center);
                return;
            }
            if(tactical)DrawTelemetry();
            if(PilotGuard.Confirmation.Waiting)DrawConsent();
            var center=new Vector2(28,208+Offset);
            Surface.DrawArc(center,6,0,MathF.Tau,24,Mint,1.6f,true);
            for(int j=0;j<4;j++)
            {
                var dir=Vector2.Right.Rotated(j*MathF.PI/2);
                Surface.DrawLine(center+dir*4,center+dir*10,Mint,1.4f,true);
            }
            Text(b.Context.Length>0?b.Context:"决策分析",46,center.Y,W-160,16,White,heavy);
            Text(b.Solo?"动作概率":"联机建议",W-115,center.Y,90,14,Muted,sans,HorizontalAlignment.Right);
            for(int i=0;i<b.Rows.Count;i++)DrawRow(b.Rows[i],i);
            DrawControls();
        }
        catch(Exception e){Plugin.Fail(e);}
    }
}
