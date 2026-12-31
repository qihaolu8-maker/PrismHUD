using System;

namespace PrismHUD;

internal sealed partial class DisplayPrefs
{
    // These indices are saved in the player's existing config. Keep 0–3
    // stable and leave warning/critical colours outside the theme table.
    internal readonly record struct Swatch(string Name,string Key,string Edge,string Deep,string Ink);
    internal static readonly Swatch[] Schemes={
        new("极光青","60F8E4","277F83","09212D","042824"),
        new("冰川蓝","82D5FF","387AB3","0B2039","061C32"),
        new("星云紫","D0ADFF","805DAC","211934","241437"),
        new("琥珀金","FFCF7A","9C7134","291F18","301C06"),
        new("苔原绿","9FEE9C","49935D","0D251F","082B16"),
        new("晚樱粉","FFB6E0","A35C8D","29162A","340F2A"),
        new("柠檬黄","F0F68B","87933E","20250F","202608"),
        new("高对比","FFFFFF","A7D9FF","020914","010711")};

    internal const float MinRail=.55f,MinBackground=.65f;
    int theme;
    float railAlpha=1,panelAlpha=1,meterAlpha=1;
    string meterFill;
    internal int Theme {
        get=>theme;
        set{theme=(uint)value<Schemes.Length?value:0;meterFill=null;}
    }
    internal Swatch Colors=>Schemes[theme];
    static float ClampAlpha(float value,float min)=>float.IsFinite(value)?Math.Clamp(value,min,1):1;
    internal float Opacity {get=>railAlpha;set=>railAlpha=ClampAlpha(value,MinRail);}
    internal float PanelOpacity {get=>panelAlpha;set=>panelAlpha=ClampAlpha(value,MinBackground);}
    internal float MeterOpacity {
        get=>meterAlpha;
        set{meterAlpha=ClampAlpha(value,MinBackground);meterFill=null;}
    }
    internal string MeterFill=>meterFill??=Colors.Deep+((int)MathF.Round(meterAlpha*255)).ToString("X2");
    internal void ResetOpacity()=>Opacity=PanelOpacity=MeterOpacity=1;
    internal float PanelFill(float original,bool urgent,bool settings)=>
        original<=0?0:urgent?1:settings?original:original*panelAlpha;
}
