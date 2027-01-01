using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;
internal sealed partial class Skin
{
    internal void Badge(R r,Situation s)
    {
        if(Tech){PrismBadge(r,s);return;}
        V p=r.Position; float w=r.Size.X;
        var c=r.GetCenter();
        bool tiny=w<110;
        if(Light&&!tiny)
        {
            d.L(p.X+2,r.End.Y-2,r.End.X-2,r.End.Y-2,Key+"70");
            Sigil(new V(p.X+23,c.Y),15);
        }
        else {
            Tile(r);
            Sigil(tiny?c:new V(p.X+25,c.Y),15);
        }
        if(tiny)return;
        if(!Light)d.T(s.Mode.Length>0?s.Mode:"AI",p.X+43,c.Y,30,16,Key,Typeface.Figure);
        bool number=s.TopWin && s.Win.HasValue;
        d.T(number?Situation.P(s.Win):"战术中枢",p.X+(Light?43:71),c.Y+.5f,w-(Light?64:92),
            number?21:16,Light?Key:Snow,number?Typeface.Figure:Typeface.Bold);
        d.Path(Key,1.7f,new(r.End.X-16,c.Y-2),new(r.End.X-12,c.Y+2),new(r.End.X-8,c.Y-2));
    }

    // The native life bar remains in place. Paint only the segment liable to
    // be lost, leaving the numeric HP and original gameplay control untouched.
    internal void Lifeline(R bar,Threat f,bool projectOnly=false)
    {
        if(!bar.HasArea()||!f.PlayerTurn || f.MaxHP<=0)return;
        if(projectOnly)
        {
            // Do not hatch across the game's own health numbers.
            float band=Math.Clamp(bar.Size.Y*.28f,2,6);
            bar=new R(bar.Position.X,bar.End.Y-band,bar.Size.X,band);
        }
        float x=bar.Position.X,y=bar.Position.Y,w=bar.Size.X;
        if(f.Loss is >0 && f.Remaining.HasValue){
            float start=x+w*Math.Clamp((float)f.Remaining.Value/f.MaxHP,0,1);
            float end=x+w*Math.Clamp((float)f.HP/f.MaxHP,0,1);
            if(end>start)
            {
            d.Box(new(start,y,end-start,bar.Size.Y),"FFAB745E");
                for(float a=start+2;a<end-3;a+=6)
                    d.L(a,bar.End.Y-1,Math.Min(end-1,a+5),y+1,"FFE3A1CD",1.5f);
                d.L(start,y-2,start,bar.End.Y+2,"FFE4A8",2);
            }
        }
        string delta=f.Loss==null?"?":f.LossText;
        if(projectOnly)return;
        if(Tech) {
            Metrics(new R(bar.GetCenter().X-139,bar.End.Y+10,278,32),f);
            return;
        }
        d.Box(new R(bar.End.X+8,bar.GetCenter().Y-13,49,26),"100F1BEF",f.Loss>0?"C9795C":"8DB093",12);
        d.T(delta,bar.End.X+9,bar.GetCenter().Y,47,18,f.Loss>0?Coral:Key,Typeface.Figure);
        if(!Light)
        {
            var c=bar.GetCenter();
            d.Box(new(c.X-91,bar.End.Y+8,182,28),"18131DD8","BE935E8C",14);
            d.T($"格挡 {f.Block}    ·    预计 {f.Remaining?.ToString()??"?"} 生命",c.X-90,bar.End.Y+22,180,14,Paper);
        }
    }
    // A single compact forecast ledge under the command rail. The player's
    // original bar is reserved for the tiny loss hatch and game status icons.
    internal void Metrics(R frame,Threat f)
    {
        bool risk=f.Level==Danger.Lethal;
        string loss=!f.Complete?Sun:f.Loss>0?Coral:Key;
        d.Cut(frame,risk?"39191FF7":"061823F2",risk?"C36353":"265363",6);
        float x=frame.Position.X,y=frame.GetCenter().Y,w=frame.Size.X/3;
        d.L(x+w,y-7,x+w,y+7,"254352");d.L(x+w*2,y-7,x+w*2,y+7,"254352");
        V strike=new(x+14,y),shield=new(x+w+14,y),heart=new(x+2*w+14,y);
        d.Path("FFAF80",1.8f,strike+new V(-5,5),strike+new V(5,-5),strike+new V(1,-5));
        d.Line(strike+new V(-5,0),strike+new V(0,5),"FFAF80",1.8f);
        d.Path("8FD6FF",1.55f,shield+new V(0,-6),shield+new V(5,-4),shield+new V(4,2),shield+new V(0,6),
            shield+new V(-4,2),shield+new V(-5,-4),shield+new V(0,-6));
        d.Path(loss,1.65f,heart+new V(-7,1),heart+new V(-3,1),heart+new V(-1,-5),heart+new V(2,5),heart+new V(4,0),heart+new V(7,0));
        d.T($"来袭 {f.Damage}",x+22,y,w-26,15,Snow);
        d.T($"格挡 {f.Block}",x+w+22,y,w-26,15,"B4E4FF");
        d.T("估损 "+f.LossText,x+2*w+22,y,w-26,15,loss);
    }

    internal static float RailWidth(Situation s)=>s.Short?354:s.Intent==Intent.Grid?408:495;
    internal static bool Forecast(Situation s)=>s.Battle&&s.ForecastEnabled&&s.Hit.PlayerTurn&&!s.Short;
    internal static float HintHeight(Situation s)=>s.Near||s.ContextHint.Length>0?
        s.Notice.Length>0||s.SelfHitPreview?36:32:0;
    internal const float RetryHeight=52;
    internal static R RetrySlot(Situation s)=>new(RailWidth(s)-118,50+HintHeight(s)+7,110,39);
    internal static float RailHeight(Situation s)=>50+HintHeight(s)+(s.RetryRow?RetryHeight:0)+(Forecast(s)?31:0)+34;
    internal static float ShortcutSpan(float width)=>width<450?100:117;
    internal static R Shortcut(Situation s,int index){
        float span=ShortcutSpan(RailWidth(s));
        return new R(4+index*span,RailHeight(s)-32,span-4,31);
    }
    internal void Rail(Situation s,float cx,float y,bool dock=false)
    {
        if(Tech){OrbitRail(s,cx,y,dock);return;}
        if(s.Intent!=Intent.Grid)return;
        float width=RailWidth(s),left=cx-width/2;
        Tile(new R(left,y,width,46),Deep+"FA",Edge);
        d.T(RailLabel(s),left+13,y+23,93,16,Key,Face);
        d.T(MainLine(s),left+115,y+23,width-206,18,Snow,Typeface.Bold,-1);
        d.T(s.HasPick?s.First.Score:"—",left+width-89,y+23,76,20,Key,Typeface.Figure,1);
    }

    internal void Focus(R rect,Situation s,bool reading)
    {
        bool end=s.Intent==Intent.End,shop=s.Intent==Intent.Shop;
        if(s.Options.Length==0||rect.Size.X<10||rect.Size.Y<10)return;
        var key=end ? s.Hit.Level==Danger.Lethal?Coral:Sun:Key;
        V p=rect.Position;V size=rect.Size;V c=rect.GetCenter();
        for(int i=5;i>0;i--)d.Box(rect.Grow(i*2),"00000000",key+"18",end?16:10,2.1f);
        if(!Tech)d.Box(rect.Grow(2),"00000000",key,end?15:10,Light?1.8f:2.5f);
        if(Tech||Forge)
        {
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    V corner=c+(size/2+V.One*4)*new V(i,j);
                    if(Tech)
                        d.Path(key,3.4f,corner-new V(21*i,0),corner,corner-new V(0,21*j));
                    else d.Gem(corner,5,Key,"5B3D20");
                }
        }
        if(reading)return;
        float mid=c.X;
        if(end)
        {
            string label=s.Hit.Level==Danger.Lethal?"危险 · 先别结束":!s.Hit.Complete?"先核对意图":
                s.Hit.Loss>0?"建议结束 · 估损 "+s.Hit.Loss:"建议结束回合";
            Tile(new R(mid-94,p.Y-61,188,38),Deep+"F9",key);
            d.T(label,mid-92,p.Y-42,184,17,key,Face);
        }
        else if(Light && !shop)
        {
            Sigil(new V(mid,p.Y-32),19);
            return;
        }
        else
        {
            string text=shop?(s.Price.HasValue?$"建议购买 · {s.Price} 金":"建议选择") :
                s.Intent==Intent.Grid?"推荐":Tech?"首选":"首选   "+Situation.P(s.First.Probability);
            float w=shop?182:Tech?82:150;
            R tag=new(mid-w/2,p.Y-57,w,36);
            if(Forge)
            {
                d.Path(Edge,2,new(mid-w/2-31,p.Y-43),new(mid-w/2-5,p.Y-43),new(mid-w/2+4,p.Y-35));
                d.Path(Edge,2,new(mid+w/2+31,p.Y-43),new(mid+w/2+5,p.Y-43),new(mid+w/2-4,p.Y-35));
                d.Gem(new V(mid-w/2-29,p.Y-43),3,Key);
                d.Gem(new V(mid+w/2+29,p.Y-43),3,Key);
            }
            Tile(tag,Tech?Key:Deep+"FE",Key);
            d.T(text,tag.Position.X+4,tag.GetCenter().Y,w-8,17,Tech?Ink:Key,Face);
        }
        for(int i=0;i<2;i++){
            V tip=new(mid,p.Y-5-i*7);
            d.Path(key,2.4f,tip-new V(9,5),tip,tip+new V(9,-5));
        }
    }

    internal void Aim(V source,V target,Situation s,bool quiet)
    {
        if(s.Intent!=Intent.Play||string.IsNullOrEmpty(s.Target))return;
        V delta=target-source;
        if(delta.Length()<42)return;
        var unit=delta.Normalized();
        var b=target-unit*24;
        var a=quiet?target-unit*65:source;
        var handle=(a+b)*.5f+new V(-Math.Min(170,Math.Abs(b.Y-a.Y)*.69f),-15);
        V Curve(float t)=>a.Lerp(handle,t).Lerp(handle.Lerp(b,t),t);
        string ink=Forge?Sun:Light?"DFCAFF":"5FFDF1";
        string last=Tech?"FFCA74":Forge?"FFF1AF":"F6EDFF";
        if(!quiet)
        {
            if(!Light)for(int i=0;i<28;i++)d.Line(Curve(i/28f),Curve((i+1f)/28),"040F1AC0",6.5f);
            for(int i=0;i<28;i++)
            {
                var l=Curve(i/28f);var r=Curve((i+1f)/28);
                if(Light){if(i%2==0){d.Circle(l,4,"17162CA0");d.Circle(l,2.7f,ink);}continue;}
                d.Line(l,r,i>21?last:ink,Tech?2.7f:2.25f);
                if(i%7==0)d.Gem(l,3.6f,Snow,ink);
            }
        }
        V dir=(b-handle).Normalized(), side=new V(dir.Y,-dir.X);
        d.Fill(Black,b+dir*6,b-dir*20+side*11,b-dir*15,b-dir*20-side*11);
        d.Fill(last,b+dir*3,b-dir*17+side*8,b-dir*12,b-dir*17-side*8);
        d.Ring(target,18,"271B1CB8",5);d.Ring(target,18,last,1.9f);
        for(int i=0;i<4;i++){var tip=V.Up.Rotated(i*MathF.PI*.5f);d.Line(target+tip*13,target+tip*24,last,2);}
        if(!quiet&&!Light)
        {
            string id=s.Id.HasValue?"#"+s.Id.Value:"目标";
            d.Box(new R(target.X-28,target.Y-60,56,27),"1F1812F0",last,5);
            d.T(id,target.X-26,target.Y-46,52,16,last,Typeface.Figure);
        }
    }

    internal void Paint(Places p,Situation s,bool quiet=false)
    {
        if(p.Badge.HasArea())Badge(p.Badge,s);
        if(s.Intent==Intent.Play||s.Intent==Intent.End)Lifeline(p.Health,s.Hit);
        if(!quiet||s.Intent==Intent.Grid)Rail(s,p.View.X*.5f,81);
        if(p.Focus.HasArea() && p.Enemy.HasValue)Aim(new V(p.Focus.GetCenter().X,p.Focus.Position.Y-60),p.Enemy.Value,s,quiet);
        Focus(p.Focus,s,quiet);
    }
}
