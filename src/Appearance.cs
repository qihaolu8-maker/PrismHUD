using Godot;
using System;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    static readonly string[] Groups={"手牌","目标","药水","商店","场景"};
    static readonly string[] Strengths={"跟随","柔和","标准","明亮"};
    static readonly string[] IntensityKeys={"cards","enemy","potion","shop","scene"};
    R MapLane=>new(16,296,W-32,83);
    bool PanelUrgent=>PilotGuard.Confirmation.Waiting || PilotGuard.Notice.Length>0 ||
        b.Paused.Length>0 || b.Manual.Length>0 || b.SelfHitPreview || b.Stats.SaveProblem ||
        b.InCombat && b.Forecast.Level is Danger.Unknown or Danger.Lethal;
    float PanelAlpha(float original)=>b.Display.PanelFill(original,PanelUrgent,settingsOpen);

    void LoadAppearance()
    {
        int Number(string key,int initial)=>prefs.GetValue("display",key,initial).AsInt32();
        var p=b.Display;
        p.Theme=Number("theme",0);
        p.Zoom=Setting("rail_zoom",1,.75f,1.4f,"display");
        p.Opacity=Setting("rail_opacity",1,DisplayPrefs.MinRail,1,"display");
        p.PanelOpacity=Setting("panel_opacity",1,DisplayPrefs.MinBackground,1,"display");
        p.MeterOpacity=Setting("counter_opacity",1,DisplayPrefs.MinBackground,1,"display");
        p.Position=new(Setting("rail_x",.5f,0,1,"display"),Setting("rail_y",0,0,1,"display"));
        p.HintsOnly=prefs.GetValue("display","hints_only",false).AsBool();
        p.RailButtons=prefs.GetValue("display","rail_buttons",false).AsBool();
        p.Compare=!p.HintsOnly&&prefs.GetValue("display","close_picks",false).AsBool();
        for(int i=0;i<p.Intensity.Length;i++)p.Intensity[i]=Math.Clamp(Number("strength_"+IntensityKeys[i],-1),-1,2);
        ApplyColors();
    }
    void ApplyColors()
    {
        var colors=b.Display.Colors;
        Mint=new Color(colors.Key);Aqua=new Color(colors.Edge);
        for(int i=0;i<Rim.Length;i++)Rim[i]=i%3==0?Mint:i%3==1?Edge:Aqua;
        for(int i=0;i<trailInk.Length;i++)trailInk[i]=Mint.Lerp(GoldAim,(float)i/(trailInk.Length-1));
    }
    void SaveAppearance()
    {
        var p=b.Display;
        prefs.SetValue("display","theme",p.Theme);
        prefs.SetValue("display","rail_zoom",p.Zoom);
        prefs.SetValue("display","rail_opacity",p.Opacity);
        prefs.SetValue("display","panel_opacity",p.PanelOpacity);
        prefs.SetValue("display","counter_opacity",p.MeterOpacity);
        prefs.SetValue("display","rail_buttons",p.RailButtons);
        prefs.SetValue("display","rail_x",p.Position.X);
        prefs.SetValue("display","rail_y",p.Position.Y);
        prefs.SetValue("display","hints_only",p.HintsOnly);
        prefs.SetValue("display","close_picks",p.Compare);
        for(int i=0;i<p.Intensity.Length;i++)prefs.SetValue("display","strength_"+IntensityKeys[i],p.Intensity[i]);
    }
    void ChangeAppearance(int id)
    {
        var p=b.Display;
        switch(id){
            case >=93 and <=96:p.Theme=id-93;ApplyColors();break;
            case >=230 and <=233:p.Theme=4+id-230;ApplyColors();break;
            case 97: case 98:p.Zoom=Math.Clamp(p.Zoom+(id==97?-.05f:.05f),.75f,1.4f);break;
            case 99: case 100:p.Opacity+=id==99?-.05f:.05f;break;
            case 234: case 235:p.PanelOpacity+=id==234?-.05f:.05f;break;
            case 236: case 237:p.MeterOpacity+=id==236?-.05f:.05f;break;
            case 101:p.HintsOnly=!p.HintsOnly;p.Compare=false;break;
            case 116:p.HintsOnly=p.Compare=false;break;
            case 117:p.Compare=true;p.HintsOnly=false;break;
            case 103:p.Home();break;
            case >=104 and <=108:
                int i=id-104;
                p.Intensity[i]=p.Intensity[i]==2?-1:p.Intensity[i]+1;
                break;
        }
        Layout();Save();
    }

    V MiniSize=>new(MapLane.Size.X*.31f*b.Display.Zoom,16*b.Display.Zoom);
    void PlaceRail(V at)
    {
        var size=MiniSize;
        var inset=V.One*7;
        b.Display.Position=((at-MapLane.Position-inset-size/2)/(MapLane.Size-2*inset-size)).Clamp(V.Zero,V.One);
    }

    void AppearancePage()
    {
        var p=b.Display;
        Text("主题与预览",17,114,W-180,16,White,heavy);
        Text("危险提示保留原色与亮度",W-184,114,166,13,Muted,sans,HorizontalAlignment.Right);
        float col=(W-50)/4;
        for(int i=0;i<DisplayPrefs.Schemes.Length;i++){
            var theme=DisplayPrefs.Schemes[i];
            var r=new R(16+i%4*(col+6),131+i/4*36,col,31);
            Chip(i<4?93+i:230+i-4,r,theme.Name,p.Theme==i,"切换战术条、中枢、提示和内置伤害窗的配色。",new Color(theme.Key));
            Rect(r.Position.X+8,r.End.Y-3,r.Size.X-16,2,new Color(theme.Key));
        }

        // Preview the HUD against both bright and dim surroundings. The
        // classic frame and internal meter adjust the backing only, keeping
        // their numbers opaque; the rail historically fades as a unit.
        float third=(W-44)/3;
        void Sample(int i,string name,float opacity,Color background){
            float x=16+i*(third+6);
            var sw=new R(x,208,third,40);
            Rect(x+3,211,third-6,34,new("22364C"));
            Rect(x+third*.57f,211,third*.43f-3,34,new("B2C4D1"));
            background.A=opacity;
            var ink=Mint;var label=White;
            if(i==0)ink.A=label.A=opacity;
            Box(sw,background,ink,4);
            Text(name,x+3,228,third-6,14,label,heavy,HorizontalAlignment.Center);
        }
        Sample(0,"战术条",p.Opacity,new(p.Colors.Deep));
        Sample(1,"悬浮窗",p.PanelOpacity,facets[0]);
        Sample(2,"伤害窗",p.MeterOpacity,new(p.Colors.Deep));

        Text("战术条位置 · 拖动调整",17,273,W-142,15,White,heavy);
        Chip(103,new R(W-117,259,101,29),"重置布局",false,"重置战术条位置、缩放和三项不透明度；保留主题、伤害窗位置与分类强度。");
        var lane=MapLane;
        Box(lane,new("061722"),Edge,6);
        for(int i=1;i<8;i++)Line(lane.Position.X+i*lane.Size.X/8,lane.Position.Y+2,lane.Position.X+i*lane.Size.X/8,lane.End.Y-2,new("153044"),1);
        for(int i=1;i<=3;i++)Line(20,lane.Position.Y+i*21,W-20,lane.Position.Y+i*21,new("153044"),1);
        var size=MiniSize;
        var mini=new R(lane.Position+V.One*7+(lane.Size-V.One*14-size)*p.Position,size);
        var fill=Mint;fill.A=p.Opacity*.22f;
        Box(mini,fill,Mint,3);
        Surface.DrawCircle(mini.Position+new V(7,mini.Size.Y/2),2.5f,Mint);
        var center=mini.GetCenter();
        Rect(mini.Position.X+15,center.Y-1,size.X*.38f,2,White);
        Rect(mini.End.X-size.X*.22f,center.Y-1,size.X*.16f,2,Mint);
        areas[102]=lane;hints[102]="位置随窗口尺寸保存；避开顶部状态区、伤害统计窗和底部手牌。";

        void Adjust(int id,float y,string name,float val,float min,float max){
            Text(name,19,y+16,126,15,White);
            if(W>=390){
                Rect(149,y+14,W-343,4,Edge);
                float mark=(val-min)/(max-min);
                if(mark>0)Rect(149,y+14,(W-343)*mark,4,Mint);
                Surface.DrawCircle(new V(149+(W-343)*mark,y+16),4,Mint);
            }
            Text($"{val:P0}",W-192,y+16,72,16,Mint,numbers,HorizontalAlignment.Right);
            string tip=name+(id==97?"":" · 不透明度")+$"  {min:P0} – {max:P0}";
            Chip(id,new R(W-105,y,40,32),"−",false,tip);
            Chip(id+1,new R(W-60,y,43,32),"+",false,tip);
        }
        Adjust(97,389,"战术条缩放",p.Zoom,.75f,1.4f);
        Adjust(99,425,"战术条不透明度",p.Opacity,DisplayPrefs.MinRail,1);
        Adjust(234,461,"悬浮窗底色",p.PanelOpacity,DisplayPrefs.MinBackground,1);
        Adjust(236,497,"内置伤害窗底色",p.MeterOpacity,DisplayPrefs.MinBackground,1);
        Chip(116,new R(16,539,third,35),"首选",!p.HintsOnly&&!p.Compare,"原生战术条只展示首选和必要说明。");
        Chip(117,new R(22+third,539,third,35),"接近时对比",p.Compare,"前两项同类动作相差不超过 10 个百分点时，显示备选。只高光首选。");
        Chip(101,new R(28+2*third,539,third,35),"仅高光",p.HintsOnly,"隐藏普通战术条，保留高光、入口、风险提示和手动确认。");
        Text("分类高光强度",17,596,127,15,White,heavy);
        Text("点按切换 · 跟随全局",151,596,W-169,13,Muted,sans,HorizontalAlignment.Right);
        float cell=(W-56)/5;
        for(int i=0;i<5;i++){
            float x=16+i*(cell+6);
            Text(Groups[i],x,621,cell,14,Muted,sans,HorizontalAlignment.Center);
            Chip(104+i,new R(x,636,cell,32),Strengths[p.Intensity[i]+1],p.Intensity[i]>=0);
        }
        Text("悬浮窗布局",17,690,W-34,15,White,heavy);
        for(int i=0;i<3;i++)Chip(40+i,new R(16+i*(third+6),706,third,34),DockNames[i],(int)mode==i);
    }
}
