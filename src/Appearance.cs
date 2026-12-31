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
    R RailMap=>new(16,226,W-32,141);
    R MapLane=>new(16,251,W-32,102);

    void LoadAppearance()
    {
        int Number(string key,int initial)=>prefs.GetValue("display",key,initial).AsInt32();
        var p=b.Display;
        p.Theme=Math.Clamp(Number("theme",0),0,DisplayPrefs.Schemes.Length-1);
        p.Zoom=Setting("rail_zoom",1,.75f,1.4f,"display");
        p.Opacity=Setting("rail_opacity",1,.55f,1,"display");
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
            case 97: case 98:p.Zoom=Math.Clamp(p.Zoom+(id==97?-.05f:.05f),.75f,1.4f);break;
            case 99: case 100:p.Opacity=Math.Clamp(p.Opacity+(id==99?-.05f:.05f),.55f,1);break;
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
        Text("主题色",17,116,W-155,16,White,heavy);
        Text("危险提示保留原色",W-177,116,159,13,Muted,sans,HorizontalAlignment.Right);
        float col=(W-50)/4;
        for(int i=0;i<4;i++){
            var theme=DisplayPrefs.Schemes[i];
            var r=new R(16+i*(col+6),135,col,37);
            Chip(93+i,r,theme.Name,p.Theme==i,"切换战术条、战术中枢和操作提示的强调色。",new Color(theme.Key));
            Rect(r.Position.X+8,r.End.Y-3,r.Size.X-16,2,new Color(theme.Key));
        }

        Text("战术条位置",17,202,W-128,16,White,heavy);
        Chip(103,new R(W-117,186,101,29),"恢复默认",false,"重置位置、缩放和透明度，并恢复战术条。");
        Box(RailMap,new("061722"),Edge,7);
        Text("在下方区域点按或拖动",25,240,W-50,13,Muted);
        var lane=MapLane;
        for(int i=1;i<8;i++)Line(lane.Position.X+i*lane.Size.X/8,253,lane.Position.X+i*lane.Size.X/8,355,new("153044"),1);
        for(int i=0;i<=4;i++)Line(24,253+i*25,W-24,253+i*25,new("153044"),1);
        var size=MiniSize;
        var mini=new R(lane.Position+V.One*7+(lane.Size-V.One*14-size)*p.Position,size);
        var fill=Mint;fill.A=p.Opacity*.22f;
        Box(mini,fill,Mint,3);
        Surface.DrawCircle(mini.Position+new V(7,mini.Size.Y/2),2.5f,Mint);
        var center=mini.GetCenter();
        Rect(mini.Position.X+15,center.Y-1,size.X*.38f,2,White);
        Rect(mini.End.X-size.X*.22f,center.Y-1,size.X*.16f,2,Mint);
        areas[102]=lane;hints[102]="位置随窗口尺寸保存；避开顶部状态区、伤害统计窗和底部手牌。";

        void Adjust(int id,float y,string name,float val){
            Text(name,19,y+16,95,15,White);
            Text($"{val:P0}",W-192,y+16,72,16,Mint,numbers,HorizontalAlignment.Right);
            Chip(id,new R(W-105,y,40,32),"−");Chip(id+1,new R(W-60,y,43,32),"+");
        }
        Adjust(97,379,"战术条缩放",p.Zoom);Adjust(99,419,"不透明度",p.Opacity);
        float third=(W-44)/3;
        Chip(116,new R(16,463,third,35),"首选",!p.HintsOnly&&!p.Compare,"原生战术条只展示首选和必要说明。");
        Chip(117,new R(22+third,463,third,35),"接近时对比",p.Compare,"前两项同类动作相差不超过 10 个百分点时，显示备选。只高光首选。");
        Chip(101,new R(28+2*third,463,third,35),"仅高光",p.HintsOnly,"隐藏普通战术条，保留高光、入口、风险提示和手动确认。");
        Text("分类高光强度",17,524,127,15,White,heavy);
        Text("点按切换 · 跟随全局",151,524,W-169,13,Muted,sans,HorizontalAlignment.Right);
        float cell=(W-56)/5;
        for(int i=0;i<5;i++){
            float x=16+i*(cell+6);
            Text(Groups[i],x,552,cell,14,Muted,sans,HorizontalAlignment.Center);
            Chip(104+i,new R(x,568,cell,33),Strengths[p.Intensity[i]+1],p.Intensity[i]>=0);
        }
        Text("悬浮窗布局",17,628,W-34,15,White,heavy);
        for(int i=0;i<3;i++)Chip(40+i,new R(16+i*(third+6),644,third,34),DockNames[i],(int)mode==i);
        Text(p.Compare?"原生布局 · 倾向相差 ≤10 个百分点时显示备选":"极简条保留文字；仅高光不显示普通推荐条。",18,696,W-36,13,Muted);
    }
}
