using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;

// Viewport coordinates only. The renderer never knows the game scene, owns
// no input, and does not read game state. Both ports use this contract.
internal enum Style { Forge, Prism, Wisp }
internal enum Intent { Play, End, Shop, Grid, Pause, Other, Blitz }
internal enum Typeface { UI, Bold, Figure, Serif }
internal readonly record struct ActionLine(string Name,string Detail,double? Probability,string Grade=null)
{
    internal string Score=>Grade??Situation.P(Probability);
}
internal sealed record Situation(Intent Intent,string Location,double? Win,Threat Hit,
    ActionLine[] Options,string Target,uint? Id,int Gold,int? Price,string Key7,string Key8)
{
    internal bool TopWin {get;init;}=true;
    internal string Mode {get;init;}="";
    internal string Notice {get;init;}="";
    internal string Tactic {get;init;}="";
    internal CampaignNote Journey {get;init;}
    internal string Prompt {get;init;}="行动建议";
    internal PilotSignal Signal {get;init;}=new(PilotLight.Ready,"仅建议");
    internal int Theme {get;init;}
    internal string Potion {get;init;}="";
    internal int HandSlot {get;init;}
    internal string BuildHint {get;init;}="";
    internal string ThreatHint {get;init;}="";
    internal string Limit {get;init;}="";
    internal bool SelfHitPreview {get;init;}
    internal bool CandleCost {get;init;}
    internal bool CandleReviewing {get;init;}
    internal ActionCost? CostPreview {get;init;}
    internal BlastReport Blast {get;init;}
    internal bool SeparateLoss=>Battle && (SelfHitPreview || CandleCost || CostPreview.HasValue || Blast!=null);
    internal bool ProtectedEvent {get;init;}
    internal int StoppedMode {get;init;}
    internal bool Rechecking {get;init;}
    internal bool Loading {get;init;}
    internal ulong LoadMs {get;init;}
    internal ulong InferenceMs {get;init;}
    internal string Latency {get;init;}="";
    internal bool Compare {get;init;}
    internal bool Route {get;init;}
    internal bool EndRisk=>Intent==Intent.End&&(!Hit.Complete||Hit.Level==Danger.Lethal||Rechecking);
    internal bool RetryReady {get;init;}
    internal string RetryHint {get;init;}="";
    internal bool RetryRow=>EndRisk && Hit.Level==Danger.Lethal && (RetryReady || RetryHint.Length>0);
    internal bool Guarded=>ProtectedEvent||EndRisk||Blast?.Review==true;
    internal bool Discard=>Potion.StartsWith("弃置",StringComparison.Ordinal);
    internal bool Near=>Compare && !Guarded && Journey==null && Tactic.Length==0 && !Short && HasPick && Options.Length>=2 &&
        Intent is Intent.Play or Intent.Grid or Intent.Shop && Potion.Length==0 &&
        Notice.Length==0 && Limit.Length==0 && Options[0].Probability is double a &&
        Options[1].Probability is double b && a is >0 and <=1 && b>0 && b<=a && a-b<=.100000001;
    internal string ContextHint=>Notice.Length!=0?Notice:Limit.Length!=0?Limit:Tactic.Length!=0?Tactic:
        Journey?.Summary??(ThreatHint.Length!=0?ThreatHint:BuildHint);
    internal string GuardAction=>!EndRisk?First.Name:Hit.Level==Danger.Lethal?"先别结束回合":
        Hit.RespawnFading?"正在核对复活意图":Rechecking?"正在复核敌方意图":"请先核对意图";
    internal bool AllowFull {get;init;}=true;
    internal bool AllowBattle {get;init;}=true;
    internal bool AllowSettings {get;init;}
    internal bool Short {get;init;}
    internal int Picks {get;init;}
    internal int SpeedStep {get;init;}
    internal bool ForecastEnabled {get;init;}=true;
    internal bool HasPick {get;init;}=true;
    internal string Meter=>Guarded?"安全规则":Intent==Intent.Blitz?"规则分 / 100":"动作概率";
    internal bool Battle=>Intent is Intent.Play or Intent.End;
    public ActionLine First=>Options.Length==0?new("等候决策","",null):Options[0];
    public static string P(double? x)=>x is double p&&double.IsFinite(p)?(Math.Clamp(p,0,1)*100).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"%":"—";
    public string Header=>Intent switch{
        Intent.Shop=>"商店建议",Intent.Blitz=>"极速商店",Intent.Grid=>"选牌建议",Intent.End=>"回合分析",_=>"战术分析"
    };
}
internal readonly record struct Places(R Badge,R Health,R Focus,V? Enemy,V View);
internal abstract class Ink
{
    internal abstract void Line(V a,V b,string ink,float size=1);
    internal abstract void Fill(string ink,params V[] polygon);
    internal abstract void Box(R rect,string fill,string stroke=null,float radius=0,float edge=1);
    internal abstract void Circle(V center,float radius,string color);
    internal abstract void Arc(V center,float radius,float a,float b,string color,float width);
    internal abstract void Text(string content,R rect,int size,string ink,Typeface face,int align);
    internal void L(float a,float b,float c,float d,string color,float w=1)=>Line(new(a,b),new(c,d),color,w);
    internal void T(string s,float x,float y,float w,int px,string col,Typeface face=Typeface.Bold,int align=0)
        =>Text(s,new R(x,y-px,w,2*px),px,col,face,align);
    internal void Ring(V c,float r,string color,float w=1)=>Arc(c,r,0,MathF.Tau,color,w);
    internal void Path(string color,float width,params V[] pts)
    {
        for(int i=1;i<pts.Length;i++)Line(pts[i-1],pts[i],color,width);
    }
    internal void Gem(V c,float r,string fill,string stroke=null)
    {
        var p=new V[]{c+V.Up*r,c+V.Right*r,c+V.Down*r,c+V.Left*r};
        Fill(fill,p);
        if(stroke!=null)Path(stroke,1,p[0],p[1],p[2],p[3],p[0]);
    }
    internal void Star(V c,float radius,string color)
    {
        for(int i=0;i<4;i++)
        {
            var k=V.Up.Rotated(i*MathF.PI*.5f);
            Fill(color,c+k*radius,c+k.Rotated(.7854f)*(radius*.28f),c,c+k.Rotated(-.7854f)*(radius*.28f));
        }
    }
    internal void Cut(R r,string color,string stroke,float k=8,float edge=1)
    {
        var p=r.Position;var e=r.End;
        V[] pts={new(p.X+k,p.Y),new(e.X-k,p.Y),new(e.X,p.Y+k),new(e.X,e.Y-k),
            new(e.X-k,e.Y),new(p.X+k,e.Y),new(p.X,e.Y-k),new(p.X,p.Y+k)};
        Fill(color,pts);
        if(stroke!=null)for(int i=0;i<8;i++)Line(pts[i],pts[(i+1)%8],stroke,edge);
    }
    internal void Glow(V c,float r,string color)
    {
        for(int i=8;i>0;i--)Circle(c,r*i/8,color+"0C");
    }
}
internal sealed partial class Skin
{
    internal readonly Style Mode;
    readonly Ink d;
    internal string Key,Ink,Edge,Deep,Faint;
    internal bool Forge=>Mode==Style.Forge;
    internal bool Light=>Mode==Style.Wisp;
    internal bool Tech=>Mode==Style.Prism;
    internal static string[] Names={"星铸","棱镜","幽光"};
    const string Paper="FAF2DC",Silver="CBD9E2",Sun="FFCC75",Coral="FF8E77",Black="080E17",Snow="F6FBFF";
    internal Skin(Ink draw,Style mode)
    {
        d=draw;Mode=mode;
        (Key,Ink,Edge,Deep,Faint)=mode switch{
            Style.Forge=>("FFDC8D","382016","AB7F46","211D21","C3B898"),
            Style.Prism=>("60F8E4","042824","277F83","09212D","A3C7CC"),
            _=>("DFC6FF","23172F","8164AD","1B182F","C3BAD6")};
    }
    Typeface Face=>Forge?Typeface.Serif:Typeface.Bold;
    internal void Palette(int index){
        if(!Tech)return;
        var palette=DisplayPrefs.Schemes[index];
        Key=palette.Key;Edge=palette.Edge;Deep=palette.Deep;Ink=palette.Ink;
    }
    void Tile(R r,string dark=null,string edge=null)
    {
        string c=dark??Deep+"FA";string outline=edge??Edge;
        if(Light)d.Box(r,c,outline,Math.Min(18,r.Size.Y*.5f),1.2f);
        else d.Cut(r,c,outline,Forge?10:6,1.5f);
        if(Forge)d.Cut(r.Grow(-4),"00000000","DCA76059",7);
    }
    void Sigil(V p,float r)
    {
        d.Glow(p,r*1.7f,Key);
        if(Forge)
        {
            d.Ring(p,r,Edge,1.8f);
            for(int i=0;i<8;i++){
                var e=V.Up.Rotated(MathF.Tau*i/8);
                d.Line(p+e*r*.82f,p+e*r*1.15f,Key,1.5f);
            }
            d.Gem(p,r*.69f,"1E5148",Key); d.Star(p,r*.62f,Paper);
        }
        else if(Tech)
        {
            V peak=p+V.Up*r, left=p+new V(-.85f,.7f)*r,right=p+new V(.85f,.7f)*r,mid=p+new V(0,.25f)*r;
            d.Fill("1A756F",left,mid,peak);d.Fill("58CFC6",mid,right,peak);
            d.Path(Key,2,left,peak,right,mid,left);d.Line(peak,mid,Snow,1.4f);
            d.Path(Key,1.6f,p+new V(-.56f,.91f)*r,p+new V(0,.61f)*r,p+new V(.56f,.91f)*r);
        }
        else
        {
            d.Arc(p,r,-.95f,3.82f,Key,1.8f);
            d.Arc(p,r*.78f,-1.41f,1.23f,Edge,1.2f);
            d.Star(p,r*.9f,Key);d.Star(p+new V(-.62f,-.82f)*r,r*.34f,Snow);
        }
    }
}
