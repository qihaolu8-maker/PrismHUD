using System;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;

internal sealed partial class Skin
{
    const string Ice="97CBFF", Sea="78E8C1", Night="071420", Steel="8DABBE";
    enum Glyph { Blade, Hourglass, Cards, Shop, Choice, Bottle, Shield, Warning, Lock, Focus, Branch }
    static Glyph Mark(Situation s)=>s.ProtectedEvent?Glyph.Shield:s.EndRisk||s.CandleReviewing||s.Blast?.Review==true?Glyph.Warning:
        s.Potion.Length>0?Glyph.Bottle:s.Intent switch{
            Intent.Shop or Intent.Blitz=>Glyph.Shop,Intent.Grid=>Glyph.Cards,
            Intent.End=>Glyph.Hourglass,Intent.Play=>Glyph.Blade,_=>Glyph.Choice
        };
    string Tint(Situation s)=>s.ProtectedEvent?Sea:s.CandleReviewing||s.Discard||s.Blast?.Review==true||s.EndRisk&&s.Hit.Level==Danger.Lethal?
        Coral:s.Intent is Intent.End or Intent.Blitz?Sun:Key;

    // All glyphs share a 24-unit square. Lines stay crisp at the HUD zoom;
    // shapes and captions distinguish status even when the accent is changed.
    void Icon(Glyph glyph,V center,string color,float k=1)
    {
        V P(float x,float y)=>center+new V(x,y)*k;
        void L(float x,float y,float u,float v)=>d.Line(P(x,y),P(u,v),color,1.85f*k);
        void Dot(float x,float y)=>d.Circle(P(x,y),1.7f*k,color);
        void Path(params V[] points)=>d.Path(color,1.8f*k,points);
        switch(glyph){
            case Glyph.Blade:
                Path(P(-5,2),P(5,-8),P(10,-10),P(8,-4),P(-2,6));
                L(-8,-1,1,8);L(-4,4,-9,9);L(-11,7,-7,11);
                L(3,-2,7,-6);break;
            case Glyph.Hourglass:
                L(-9,-9,9,-9);L(-9,9,9,9);
                Path(P(-6,-8),P(-6,-5),P(6,5),P(6,9));
                Path(P(6,-8),P(6,-5),P(-6,5),P(-6,9));
                d.Fill(color,P(-4,8),P(0,4),P(4,8));break;
            case Glyph.Cards:
                Path(P(-5,8),P(-10,6),P(-6,-9),P(0,-8));
                Path(P(-2,-7),P(10,-7),P(10,10),P(-2,10),P(-2,-7));d.Gem(P(4,1),3*k,color);break;
            case Glyph.Shop:
                Path(P(-9,-4),P(9,-4),P(10,9),P(-10,9),P(-9,-4));
                d.Arc(P(0,-4),5*k,MathF.PI,MathF.Tau,color,1.8f*k);
                d.Gem(P(0,2.5f),3*k,color);break;
            case Glyph.Choice:
                Path(P(-9,-1),P(0,-10),P(9,-1),P(0,8),P(-9,-1));
                d.Gem(P(0,-1),4*k,color);L(-5,7,0,11);L(0,11,5,7);break;
            case Glyph.Bottle:
                L(-5,-10,5,-10);
                Path(P(-3,-10),P(-3,-4),P(-8,2),P(-8,6),P(-4,10),P(4,10),P(8,6),P(8,2),P(3,-4),P(3,-10));
                Path(P(-8,2),P(-3,1),P(2,3),P(8,2));Dot(1,6);break;
            case Glyph.Shield:
                Path(P(-9,-7),P(0,-10),P(9,-7),P(8,3),P(5,7),P(0,11),P(-5,7),P(-8,3),P(-9,-7));
                Path(P(-4,0),P(-1,3),P(5,-3));break;
            case Glyph.Warning:
                Path(P(-11,8),P(0,-10),P(11,8),P(-11,8));L(0,-4,0,2);Dot(0,5);break;
            case Glyph.Lock:
                d.Arc(P(0,-2),5*k,MathF.PI,MathF.Tau,color,1.8f*k);
                Path(P(-8,-2),P(8,-2),P(8,9),P(-8,9),P(-8,-2));Dot(0,3);break;
            case Glyph.Focus:
                d.Ring(center,7*k,color,1.5f*k);Dot(0,0);
                L(-11,0,-6,0);L(11,0,6,0);L(0,-11,0,-6);L(0,11,0,6);break;
            case Glyph.Branch:
                Path(P(-9,-7),P(-4,-7),P(4,6),P(10,6));Path(P(6,2),P(10,6),P(6,10));
                Path(P(-9,6),P(-5,6),P(4,-7),P(10,-7));Path(P(6,-11),P(10,-7),P(6,-3));break;
        }
    }

    void PrismBadge(R r,Situation s)
    {
        var a=r.Position;float width=r.Size.X,mid=r.GetCenter().Y;
        bool tiny=width<131,score=s.TopWin && s.Win is double x && double.IsFinite(x) && !s.Guarded;
        d.Cut(r.Grow(-1),Night+"F5",Edge,9,1.25f);
        d.L(a.X+11,a.Y+1,a.X+Math.Min(51,width-11),a.Y+1,Key,2);
        V center=tiny?r.GetCenter():new(a.X+24,mid);
        if(s.ProtectedEvent)Icon(Glyph.Shield,center,Sea,1.2f);else Sigil(center,13);
        var lamp=tiny?new V(r.End.X-8,r.End.Y-8):center+new V(13,10);
        d.Circle(lamp,5.7f,Night);d.Circle(lamp,3.7f,s.Signal.Color);
        if(tiny)return;
        d.L(a.X+48,mid-12,a.X+48,mid+12,Edge);
        if(score){
            if(s.Mode.Length>0)d.T(s.Mode,a.X+51,mid-9,35,13,Key,Typeface.Figure);
            d.T("胜率",a.X+52,mid+(s.Mode.Length>0?8:0),33,13,Faint,Typeface.UI);
            d.T(Situation.P(s.Win),a.X+86,mid,width-106,20,Snow,Typeface.Figure);
        }
        else d.T("战术中枢",a.X+50,mid,width-69,16,Snow);
        d.Path(Key,1.7f,new(r.End.X-17,mid-2),new(r.End.X-13,mid+2),new(r.End.X-9,mid-2));
    }

    static string RailLabel(Situation s)
    {
        if(s.CandleReviewing)return "自伤保护";
        if(s.Blast?.Review==true)return "爆炸复核";
        if(s.ProtectedEvent)return "事件保护";
        if(s.EndRisk)return s.Hit.Level==Danger.Lethal?"致命风险":"回合复核";
        if(s.Loading)return "模型准备";
        if(s.Journey?.Changed==true)return s.Journey.Topic+"改荐";
        if(s.Potion.Length!=0)return s.Discard?"弃置建议":"药水建议";
        return s.Intent switch{
            Intent.End=>"回合建议",Intent.Shop=>s.Price.HasValue?"购买建议":"商店建议",
            Intent.Blitz=>$"剩 {s.Picks} 件",Intent.Grid=>"选牌建议",Intent.Other=>s.Prompt,_=>"出牌建议"};
    }

    static string MainLine(Situation s)
    {
        if(s.Guarded)return s.GuardAction;
        if(!s.HasPick)return s.Picks==0?"已选完":"请手选";
        string action=s.First.Name;
        if(s.Intent==Intent.Blitz && s.First.Detail.Length>0)action=s.First.Detail+" · "+action;
        if(s.Target?.Length>0)action+="   →   "+s.Target;
        if(s.Price.HasValue)action+="   ·   "+s.Price.Value+" 金币";
        return action;
    }

    // In the shop the full comparison, basket, win estimate and controls
    // belong to the command center, not a second row over the card titles.
    internal void ShopRibbon(Situation s)
    {
        const float w=ShopLane.Width,mid=ShopLane.Height/2;
        bool warn=s.Notice.Length>0,limit=!warn && s.Limit.Length>0;
        string ink=warn||limit?Sun:Key;
        d.Cut(new R(0,0,w,ShopLane.Height),warn||limit?"211E1BFB":"071420FB",warn||limit?"815E37":Edge,8,1.4f);
        d.L(12,0,54,0,ink,2);
        Icon(warn?Glyph.Warning:limit?Glyph.Lock:Glyph.Shop,new V(20,mid),ink,.82f);
        d.T(warn?"注意":limit?"限制":RailLabel(s),37,mid,71,15,ink,Face,-1);
        d.L(110,9,110,33,Edge);
        bool cost=!warn && !limit && s.Price is int price && price>=0 && price<=s.Gold;
        string action=warn?s.Notice:limit?s.Limit:MainLine(s);
        bool scored=!warn && !s.Loading && s.HasPick && s.First.Probability is >=0 and <=1;
        float end=scored?w-126:w-10;
        if(cost){
            end-=112;
            d.T($"买后剩 {s.Gold-s.Price.Value} 金",end+1,mid,108,15,Sun,Face,1);
        }
        d.T(action,122,mid,end-124,warn||limit?15:18,Snow,Face,-1);
        if(scored){
            d.L(w-118,9,w-118,33,Edge);
            d.T(s.Journey?.Changed==true?"原模型":"动作倾向",w-111,mid,54,12,Faint,Typeface.UI,-1);
            d.T(s.First.Score,w-58,mid,50,16,Key,Typeface.Figure,1);
        }
    }

    void OrbitRail(Situation s,float cx,float y,bool dock)
    {
        float w=RailWidth(s),x=cx-w/2,right=x+w,mid=y+25;
        string accent=Tint(s);
        bool number=!s.Guarded && !s.Loading && s.HasPick && s.First.Probability is >=0 and <=1;
        bool grade=!s.Guarded && !s.Loading && s.HasPick && s.First.Grade!=null;
        string rim=s.Guarded?accent+"AB":Edge;
        var r=new R(x,y,w,50);
        d.Cut(r.Grow(2),"020914C9",null,10);
        d.Cut(r,s.EndRisk?"231921FC":"071420FB",rim,9,1.4f);
        d.Fill(accent+"1D",new(x+5,y+11),new(x+11,y+5),new(x+115,y+5),new(x+106,y+45),new(x+11,y+45),new(x+5,y+39));
        d.L(x+116,y+7,x+108,y+43,accent+"91",1.3f);
        d.L(x+12,y,x+52,y,accent,2.5f);
        Icon(Mark(s),new V(x+23,mid),accent,.93f);
        bool slot=s.Intent==Intent.Play && s.HandSlot>0;
        d.T(RailLabel(s),x+39,slot?y+16:mid,66,slot?15:16,accent,Face,-1);
        if(slot)d.T("手牌 "+s.HandSlot,x+39,y+34,66,14,Snow,Face,-1);
        float tail=s.Short?66:84;
        d.T(MainLine(s),x+126,mid,w-131-tail,20,Snow,Typeface.Bold,-1);
        d.L(right-tail,mid-14,right-tail,mid+14,rim);
        if(number || grade){
            if(!s.Short)d.T(number?s.Tactic.Length>0||s.Journey?.Changed==true?"原模型":"动作倾向":"规则分",right-tail+3,y+12,tail-10,12,Faint,Typeface.UI);
            d.T(s.First.Score,right-tail+2,s.Short?mid:y+31,tail-10,20,accent,Typeface.Figure);
        }else if(s.Guarded){
            d.T(s.ProtectedEvent?"避险":s.Hit.Level==Danger.Lethal?"停止":"核对",right-tail+2,mid,tail-10,16,accent);
        }else{
            d.Circle(new(right-tail/2-4,mid),4,s.Signal.Color);
            d.Circle(new(right-tail/2-15,mid),2,s.Signal.Color+"75");
            d.Circle(new(right-tail/2+7,mid),2,s.Signal.Color+"75");
        }
        if(number){
            float run=w-24,amount=run*(float)s.First.Probability.Value;
            d.Box(new R(x+12,y+48,run,2),"254255");
            if(amount>0)d.Box(new R(x+12,y+48,amount,2),accent);
        }
        float yy=y+50;
        if(s.Near || s.ContextHint.Length>0){
            bool notice=s.Notice.Length>0 || s.SelfHitPreview;
            bool bottle=!notice && s.Battle && s.Limit.Length>0;
            bool locked=!notice && !bottle && s.Limit.Length>0;
            bool priority=!notice && !bottle && !locked && !s.Near && s.Tactic.Length==0 &&
                s.Journey==null && s.ThreatHint.Length>0;
            float h=HintHeight(s);
            string tone=notice||locked?Sun:s.Near?Ice:Key;
            string sub=notice?"注意":bottle?"药效":locked?"限制":priority?"威胁":s.Tactic.Length>0?"推演":s.Journey?.Ask==true?"需确认":
                s.Journey!=null?s.Journey.Topic:s.Near?"备选":s.Battle && s.Hit.PracticeTurns>0?"限时木桩":s.Route?"路线参考":"构筑参考";
            string message=s.ContextHint;
            if(s.Near){
                var alt=s.Options[1];
                message=alt.Name+(alt.Detail.Length>0?" → "+alt.Detail:"");
                d.Cut(new R(x,yy+3,w,h-3),"0B1F32F9","3B6080",5);
                d.T(alt.Score,right-80,yy+h/2+1,67,16,tone,Typeface.Figure,1);
            }else d.Cut(new R(x,yy+3,w,h-3),notice||locked?"211E1BF9":Deep+"FA",notice||locked?"815E37":Edge,5);
            float my=yy+h/2+1,bar=x+(sub.Length<=2?69:99);
            Icon(locked?Glyph.Lock:notice?Glyph.Warning:bottle?Glyph.Bottle:priority?Glyph.Focus:
                s.Near||s.Route?Glyph.Branch:Glyph.Cards,new(x+17,my),tone,.70f);
            d.T(sub,x+31,my,bar-x-35,14,tone,Face,-1);
            d.L(bar,my-7,bar,my+7,tone+"54");
            d.T(message,bar+11,my,right-bar-(s.Near?92:22),15,
                s.Blast is {Review:true} blast && message==blast.Summary ||
                s.CostPreview is {Risk:true} cost && message==cost.Line?Coral:notice?Sun:Silver,Typeface.UI,-1);
            yy+=h;
        }
        if(!dock)return;
        if(s.RetryRow){
            RetryRibbon(s,x,y,yy,w);
            yy+=RetryHeight;
        }
        if(Forecast(s)){
            Readout(s,x,yy,w);
            yy+=31;
        }
        Controls(s,x,yy,w);
    }

    void Readout(Situation s,float x,float y,float w)
    {
        var hit=s.Hit;
        float mid=y+16;
        bool risk=hit.Level==Danger.Lethal;
        d.Cut(new R(x,y+2,w,29),risk?"331B20FB":"0A2030FA",risk?"A44A44":Edge,5);
        float col=w/5;
        for(int i=1;i<5;i++)d.L(x+col*i,mid-7,x+col*i,mid+7,"375466");
        string first=hit.Turn>0?$"{hit.Turn}回合 · {hit.EnemyCount}敌":$"敌方 {hit.EnemyCount}";
        d.T(first,x+3,mid,col-6,14,Ice);
        d.T($"能量 {hit.Energy}",x+col+3,mid,col-6,15,Sun);
        d.T("来袭 "+hit.Damage,x+col*2+3,mid,col-6,15,!hit.Complete?Sun:hit.Incoming>0?"FFB484":Snow);
        d.T((s.SeparateLoss?"原格挡 ":"格挡 ")+hit.Block,x+col*3+3,mid,col-6,15,"A7DFFF");
        d.T((s.SeparateLoss?"敌袭估损 ":"估损 ")+hit.LossText,x+col*4+3,mid,col-6,15,!hit.Complete?Sun:hit.Loss>0?Coral:Key);
    }

    // Draw the button only when its corresponding live input region is armed.
    internal enum PadState { Passive, Ready, Hover, Pressed }
    internal PadState FullPad,BattlePad,RetryPad;

    // Keep the consequence and the trigger together. The disabled state
    // paints a reason but owns no hit region.
    void RetryRibbon(Situation s,float x,float y,float top,float w)
    {
        var button=RetrySlot(s);
        button.Position+=new V(x,y);
        bool ready=s.RetryReady && RetryPad!=PadState.Passive;
        d.Cut(new R(x,top+3,w,RetryHeight-3),ready?"291D20FE":"10202CFE",ready?"935049":Edge,6);
        float tx=x+12,room=button.Position.X-tx-7;
        d.T(ready?"点击读取检查点 · 丢失本房操作":"暂不可重启",tx,top+17,room,14,ready?Sun:Steel,Face,-1);
        d.T(ready?"仅此前已接管时尝试续战":s.RetryHint,tx,top+36,room,13,Silver,Typeface.UI,-1);
        string fill=RetryPad switch{PadState.Hover=>"FFDF97",PadState.Pressed=>"FF976B",
            PadState.Ready=>"FFBD77",_=>"203240"};
        d.Cut(button,fill,ready?"FFE4B1":"3B5365",6,1.4f);
        string ink=ready?"311B12":"8BA2B1";
        var c=button.GetCenter();
        var pivot=new V(button.Position.X+18,c.Y);
        d.Arc(pivot,7.5f,-2.55f,2.45f,ink,2);
        d.Path(ink,2,pivot+new V(-6,-10),pivot+new V(-7,-3),pivot+new V(0,-4));
        d.T("重启换线",button.Position.X+31,c.Y,button.Size.X-37,16,ink,Typeface.Bold);
    }
    void Controls(Situation s,float x,float y,float w)
    {
        bool small=w<450;
        var r=new R(x,y+2,w,32);
        d.Cut(r,"061522FA",Edge,6);
        float mid=y+18,span=ShortcutSpan(w);
        void KeyHint(int index,string hotkey,string caption,bool available){
            bool on=s.Mode.Length>0 && s.Mode==hotkey,held=s.StoppedMode==index+1;
            float left=x+8+index*span;
            string tint=held?Sun:on?Sea:available?Key:Steel;
            var state=index==0?FullPad:BattlePad;
            if(state!=PadState.Passive){
                var pad=Shortcut(s,index);
                var shade=on?Sun:Key;
                var strength=state==PadState.Pressed?"4C":state==PadState.Hover?"30":"13";
                d.Cut(new R(x+pad.Position.X,y+2,pad.Size.X,pad.Size.Y),shade+strength,
                    shade+(state==PadState.Ready?"8A":"FF"),5);
                if(on)caption=small?"停止":"停止接管";
            }
            d.Cut(new R(left,mid-11,37,22),on?tint:held?"39291E":"102C39",tint+(on?"FF":"9E"),4);
            d.T(hotkey,left+1,mid,35,15,on?Night:tint,Typeface.Bold);
            d.T(caption,left+42,mid,span-48,14,held||on?tint:available?Snow:Steel,Typeface.Bold,-1);
        }
        KeyHint(0,s.Key7,small?"全程":"全程接管",s.AllowFull);
        KeyHint(1,s.Key8,small?"战斗":"战斗接管",s.AllowBattle);
        float cut=x+2*span+4;
        d.L(cut,mid-8,cut,mid+8,Edge);
        bool paused=s.StoppedMode!=0;
        string state=paused?"已暂停":s.Rechecking?"复核中":s.Loading?"加载中":
            s.Signal.Light==PilotLight.Driving?s.Mode+" 接管中":s.Signal.Text;
        string color=paused?Coral:s.Rechecking?Sun:s.Signal.Color;
        d.Circle(new(cut+13,mid),5.5f,color+"27");d.Circle(new(cut+13,mid),3,color);
        // The short rail already marks the active F7/F8 key. Reuse its
        // redundant status caption, but never the pause or consent region.
        bool iconOnly=small && (s.CostPreview.HasValue || s.Blast!=null) && !paused && !s.Rechecking &&
            s.Signal.Light is PilotLight.Ready or PilotLight.Driving;
        float stateWidth=iconOnly?0:small?71:90;
        if(!iconOnly)d.T(state,cut+23,mid,stateWidth,14,color,Typeface.Bold,-1);
        string detail;
        if(s.Loading)detail=s.LoadMs>=5000?"正在初始化":"请稍候";
        else if(s.InferenceMs>=300 && !s.Guarded)detail=$"推理 {s.InferenceMs/1000d:0.0} 秒";
        else if(s.Intent==Intent.Shop && s.Price is int cost && cost<=s.Gold)detail=$"买后剩 {s.Gold-cost} 金";
        else if(s.Blast!=null)detail=small&&!iconOnly?"":s.Blast.Short;
        else if(s.CostPreview is { } immediate)detail=small&&!iconOnly?"":immediate.Compact;
        else if(s.SeparateLoss && s.ForecastEnabled)detail="估损未计自伤";
        else if(s.Battle && s.ForecastEnabled && s.Hit.PlayerTurn)
            detail=s.Hit.Remaining is int left?$"生命 {s.Hit.HP} → {left}":$"生命 {s.Hit.HP} → ?";
        else if(!s.Guarded && s.TopWin && s.Win.HasValue)detail="胜率 "+Situation.P(s.Win);
        else detail=s.Latency=="未采集"?"":s.Latency;
        float start=cut+24+stateWidth;
        d.T(detail,start,mid,x+w-start-9,14,s.Intent==Intent.Shop?Sun:
            s.EndRisk||s.Blast?.Review==true||s.CostPreview is {Risk:true}?Coral:
            s.CostPreview.HasValue || s.Blast!=null?Sun:Silver,Typeface.Bold,1);
    }
}
