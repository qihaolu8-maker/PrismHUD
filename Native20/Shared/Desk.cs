using System;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;
internal sealed partial class Skin
{
    internal static readonly R Center=new(326,166,948,568),Close=new(1204,182,50,48);
    internal static readonly R Full=new(840,650,186,54),Battle=new(1040,650,198,54);
    internal static readonly R LessDelay=new(716,571,36,32),MoreDelay=new(912,571,36,32);
    internal static R Tab(int i)=>new(581+i*78,185,75,40);
    static readonly string[] tabs={"接管策略","显示设置","运行监控","牌组雷达","推演复盘","模组联动","全局运营","指挥台"};
    static int TabId(int i)=>i>=4?i+5:i+3;
    // Hit map shared by the real control and the offline test harness.
    internal static int Hit(V pos,Situation s)
    {
        if(Close.HasPoint(pos)||!Center.HasPoint(pos))return 2;
        if(Full.HasPoint(pos)&&s.AllowFull)return 0;
        if(Battle.HasPoint(pos)&&s.AllowBattle)return 1;
        if(!s.AllowSettings)return -1;
        for(int i=0;i<tabs.Length;i++)if(Tab(i).HasPoint(pos))return TabId(i);
        if(LessDelay.HasPoint(pos)&&s.SpeedStep<29)return 7;
        if(MoreDelay.HasPoint(pos)&&s.SpeedStep>0)return 8;
        return -1;
    }
    void TabGlyph(int i,V p,string ink)
    {
        V At(float x,float y)=>p+new V(x,y);
        switch(i){
            case 0:
                d.Path(ink,1.55f,At(-7,-5),At(0,-8),At(7,-5),At(6,3),At(0,8),At(-6,3),At(-7,-5));
                d.Path(ink,1.6f,At(-3,-1),At(-1,2),At(3,-2));break;
            case 1:
                for(int j=-1;j<=1;j++){
                    d.Line(At(-8,j*6),At(8,j*6),ink,1.3f);
                    d.Circle(At(j==0?3:-3,j*6),2.2f,ink);
                }break;
            case 2:
                d.Path(ink,1.8f,At(-9,1),At(-5,1),At(-2,-6),At(1,6),At(4,-1),At(9,-1));break;
            case 4:Icon(Glyph.Branch,p,ink,.78f);break;
            case 7:Icon(Glyph.Focus,p,ink,.72f);break;
            case 6:
                d.Ring(p,8,ink);
                d.Path(ink,1.5f,At(-3,5),At(-1,-1),At(4,-5),At(2,2),At(-3,5));break;
            case 5:
                d.Path(ink,1.4f,At(-6,-5),At(6,0),At(-6,5));
                d.Circle(At(-6,-5),2.8f,ink);d.Circle(At(-6,5),2.8f,ink);d.Circle(At(6,0),3,ink);break;
            case 3:
                d.Box(new R(At(-5,-8),new V(12,14)),"102A38",ink,2,1.5f);
                d.Path(ink,1.4f,At(-8,-5),At(-8,9),At(4,9));
                d.Gem(At(1,-1),3,ink);break;
        }
    }


    void Readout(Situation s)
    {
        bool blitz=s.Intent==Intent.Blitz;
        bool warn=s.Guarded;
        bool number=!warn&&!blitz&&s.Win is >=0 and <=1;
        string accent=warn?Tint(s):blitz?Sun:Key;
        V c=new(507,404);
        d.Cut(new R(349,263,316,338),"061623EC","233D50",10);
        for(int i=-5;i<=5;i++){
            d.L(c.X+24*i,277,c.X+24*i,530,accent+"10");
            d.L(365,c.Y+22*i,649,c.Y+22*i,accent+"10");
        }
        d.Glow(c,139,accent);
        d.Circle(c,105,Night);
        d.Ring(c,94,accent+"2E");
        const float start=MathF.PI*.75f, sweep=MathF.PI*1.5f;
        d.Arc(c,105,start,start+sweep,"294052",7);
        d.Arc(c,115,start,start+sweep,accent+"4F",1);
        float fraction=number?(float)s.Win.Value:0;
        for(int i=0;i<=60;i++){
            var u=V.Right.Rotated(start+i*sweep/60);
            d.Line(c+u*116,c+u*(i%5==0?126:120),i<=fraction*60&&number?accent:"456576",i%5==0?2:1);
        }
        if(fraction>0){
            float end=start+sweep*fraction;
            d.Arc(c,105,start,end,accent,6);
            var head=c+V.Right.Rotated(end)*105;
            d.Circle(head,9,accent+"36");d.Circle(head,4.2f,Snow);
        }
        if(warn){
            Icon(Mark(s),c+new V(0,-38),accent,1.68f);
            d.T(s.ProtectedEvent?"事件保护":s.Hit.Caption,390,413,234,28,accent,Face);
            d.T(s.ProtectedEvent?"规则已核对":"请手动复核",399,451,216,16,Silver,Typeface.UI);
        }else if(blitz||number){
            d.T(blitz?"还可选择":"预计胜率",415,364,184,17,Silver,Typeface.UI);
            d.T(blitz?s.Picks.ToString():Situation.P(s.Win),404,410,206,46,Snow,Typeface.Figure);
            if(blitz)d.T("件",458,452,98,18,Sun);
            else d.Star(c+V.Down*50,10,Key);
        }else{
            Sigil(c+new V(0,-14),36);
            d.T("暂无胜率估计",405,451,204,17,Faint);
        }
        d.Path(accent,1.6f,new(493,503),new(507,511),new(521,503));
        d.Path(accent+"73",1.6f,new(493,510),new(507,518),new(521,510));
        bool combat=s.Battle && s.ForecastEnabled;
        string label=blitz?"选择方式":s.Intent==Intent.Shop?"持有金币":
            combat?s.SeparateLoss?"敌袭估损":"本回合估损":"当前界面";
        string value=blitz?"手动选择":s.Intent==Intent.Shop?s.Gold.ToString():combat?
            s.Hit.Complete?s.Hit.LossText+" 生命":s.Hit.Caption:s.ProtectedEvent?"审判":s.Location;
        bool loss=combat && s.Hit.Loss>0;
        d.Box(new R(364,543,286,43),loss?"321E25":Deep,loss?"72403F":Edge,6);
        d.T(label,378,565,110,15,Silver,Typeface.UI,-1);
        d.T(value,484,565,150,19,loss?Coral:accent,Face,1);
    }

    void Basket(CampaignNote plan)
    {
        const float x=697,w=552;
        d.T("组合参考",x,278,215,22,Snow,Face,-1);
        d.T("当前标价  ·  每买一件重新计算",919,278,324,15,Faint,Typeface.UI,1);
        for(int i=0;i<Math.Min(3,plan.Items.Length);i++){
            var item=plan.Items[i];
            float y=305+55*i;
            if(i==0)d.Cut(new R(x,y,w,50),Key+"12",Key+"77",8);
            else d.L(x+6,y+50,x+w-6,y+50,Edge);
            d.T((i+1).ToString("00"),706,y+25,49,16,i==0?Key:Steel,Typeface.Figure);
            d.T(item.Name,764,y+25,161,19,Snow,Face,-1);
            d.T(item.Reason,934,y+25,191,15,Silver,Typeface.UI,-1);
            d.T(item.Price+" 金",1134,y+25,96,18,Sun,Face,1);
        }
        d.Box(new R(x,482,w,65),Deep,Edge,7);
        d.T($"合计  {plan.Spent} 金     ·     余  {plan.Balance} 金",714,503,353,18,Key,Face,-1);
        d.T($"预留  {plan.Reserve} 金",1078,503,150,15,Silver,Typeface.UI,1);
        d.T(plan.Reason,714,530,510,15,Faint,Typeface.UI,-1);
    }

    void Candidates(Situation s)
    {
        if(s.Intent==Intent.Shop && !s.Guarded && s.Notice.Length==0 &&
           s.Journey is {Market:true,Items.Length:>0} basket){
            Basket(basket);return;
        }
        const float x=697,w=552;
        bool blitz=s.Intent==Intent.Blitz;
        string accent=Tint(s);
        d.T(s.Guarded?RailLabel(s):s.Header,x,278,267,22,Snow,Face,-1);
        d.T(s.Meter,1082,278,161,15,Faint,Typeface.UI,1);
        if(s.Guarded){
            d.Cut(new R(x,307,w,160),accent+"0F",accent+"87",9);
            d.Gem(new V(743,352),28,accent+"10",accent+"4A");
            Icon(Mark(s),new V(743,352),accent,1.47f);
            d.T(s.GuardAction,787,351,424,27,Snow,Face,-1);
            d.L(719,392,1227,392,accent+"55");
            d.T(s.Notice.Length>0?s.Notice:s.Hit.Caption,720,430,504,18,accent,Face,-1);
            d.T("保护提示不使用模型概率",719,513,501,16,Faint,Typeface.UI,-1);
            return;
        }
        if(s.Options.Length==0)d.T("等待新的行动建议",x,417,w,20,Faint);
        for(int i=0;i<Math.Min(blitz?6:4,s.Options.Length);i++){
            bool lead=i==0&&s.HasPick;
            var a=s.Options[i];
            float y=blitz?303+i*42:i==0?303:389+(i-1)*56;
            float height=blitz?39:i==0?78:52;
            float mid=y+height/2-(!blitz&&lead?5:0);
            string ink=lead?accent:Silver;
            if(lead){
                d.Cut(new R(x,y,w,height),accent+"14",accent+"77",8);
                d.L(x+10,y,x+75,y,accent,2);
                var at=new V(731,mid);
                if(!blitz)d.Gem(at,22,accent+"12",accent+"5C");
                Icon(Mark(s),at,accent,blitz?.8f:1.05f);
            }else{
                if(i>0)d.L(x+7,y+height-1,x+w-7,y+height-1,"244052");
                d.T((i+1).ToString("00"),706,mid,49,16,Steel,Typeface.Figure);
            }
            bool detail=a.Detail.Length>0;
            d.T(a.Name,769,mid,detail?188:345,lead&&!blitz?23:18,lead?Snow:Silver,Face,-1);
            if(detail)d.T(a.Detail,963,mid,149,15,lead?ink:Faint,Typeface.UI,-1);
            d.T(a.Score,1118,mid,110,blitz?17:lead?24:19,ink,Typeface.Figure,1);
            if(!blitz && a.Probability is >=0 and <=1){
                float ty=y+height-(lead?14:6);
                d.Box(new R(769,ty,459,lead?4:2),"2A4557");
                if(a.Probability>0)d.Box(new R(769,ty,459*(float)a.Probability.Value,lead?4:2),lead?accent:"7197AA");
            }
        }
    }

    internal void CenterPage(Situation s,int hover=-1)
    {
        d.Box(new R(0,0,1600,900),"02081399");
        d.Cut(Center.Grow(7),"02081196",null,18);
        d.Cut(Center,"081726FC",Edge,12,1.5f);
        d.Fill(Deep+"EA",new(328,179),new(339,168),new(1261,168),new(1272,179),new(1272,242),new(328,242));
        d.L(327,243,1273,243,Edge);
        d.L(350,167,514,167,Key,2);
        Sigil(new V(367,205),20);
        d.T("战术中枢",394,205,96,22,Snow,Face,-1);
        d.Box(new R(490,190,84,30),s.Signal.Color+"10",s.Signal.Color+"43",6);
        d.Circle(new V(501,205),3.5f,s.Signal.Color);
        d.T(s.Signal.Text,510,205,61,14,s.Signal.Color,Typeface.UI,-1);
        if(s.AllowSettings){
            for(int i=0;i<tabs.Length;i++){
                bool over=hover==TabId(i);
                var tab=Tab(i);
                string accent=i==7?Sun:Key;
                d.Box(tab,over?accent+"24":i>=6?accent+"12":"122738",over?accent:i>=6?accent+"99":"2B4C60",6);
                TabGlyph(i,new V(tab.Position.X+11,205),over?Snow:accent);
                d.T(tabs[i],tab.Position.X+20,205,tab.Size.X-21,13,over||i>=6?accent:Snow);
            }
        }else d.T(s.Location,655,205,512,18,Silver,Typeface.UI,1);
        if(hover==2)d.Box(Close.Grow(-6),"233E54",null,5);
        d.L(1220,197,1237,214,hover==2?Snow:Faint,2);d.L(1220,214,1237,197,hover==2?Snow:Faint,2);
        Readout(s);Candidates(s);
        if(s.AllowSettings){
            d.Box(LessDelay,hover==7?Key+"30":"10273A",Edge,5);
            d.Box(MoreDelay,hover==8?Key+"30":"10273A",Edge,5);
            d.T("−",716,587,36,19,s.SpeedStep<29?Key:Edge);d.T("+",912,587,36,19,s.SpeedStep>0?Key:Edge);
            d.T($"AI 间隔  {(30-s.SpeedStep)/10f:0.0} 秒",752,587,160,16,Silver);
            d.T(s.Location,959,587,284,15,Faint,Typeface.UI,1);
        }
        d.L(348,620,1250,620,"294457");
        bool blitz=s.Intent==Intent.Blitz;
        string headline=s.Guarded?"由保护规则接管判断":s.ContextHint.Length>0?s.ContextHint:
            s.SeparateLoss?s.CostPreview?.Line??"敌袭估损未计入自伤":
            blitz?"按规则比较，离店后手动恢复接管":s.Intent==Intent.Shop&&s.Price.HasValue?$"推荐商品购入后余 {s.Gold-s.Price.Value} 金币":
            s.Intent==Intent.Grid?"悬停读牌时，优先保留卡面":!s.Battle||!s.ForecastEnabled?s.Location:s.Hit.Complete?
            $"来袭 {s.Hit.Damage}   ·   格挡 {s.Hit.Block}   ·   生命 {s.Hit.HP} → {s.Hit.Remaining}":"意图不完整，暂不预测";
        bool alert=s.Guarded || s.Notice.Length>0 || s.Limit.Length>0 || s.SeparateLoss;
        Icon(s.Limit.Length>0?Glyph.Lock:s.Guarded?Mark(s):alert?Glyph.Warning:Glyph.Focus,new(367,663),alert?Sun:Key);
        string help=s.Guarded?"请选择安全选项，接管时需手动核对。":blitz?"规则分不是模型概率。":"动作概率表示选择倾向，不是选完后的胜率。";
        if(!s.Guarded && s.Notice.Length==0 && s.Journey is { } plan){
            if(!alert)headline=plan.Market?"当前建议 · "+MainLine(s):plan.Reason;
            help=(plan.Ask?"接管需确认":"仅供比较")+"   ·   原模型："+plan.Model;
        }
        if(!s.Guarded && s.SeparateLoss){
            if(s.CostPreview is { } action && action.Line!=headline)help=action.Line;
            else help="敌袭估损按行动前格挡计算，不包含本次自伤。";
        }
        d.T(headline,392,663,425,18,s.CostPreview is {Risk:true} cost && cost.Line==headline?Coral:alert?Sun:Snow,Face,-1);
        d.T(help,392,692,425,14,Faint,Typeface.UI,-1);
        void Keycap(R r,string key,string label,bool enabled,bool over,bool main){
            string fill=!enabled?"0D2030":main?Key:over?Key+"2A":"133043";
            string text=!enabled?"718B9C":main?Ink:Snow;
            d.Cut(r,fill,enabled?Key:"31485A",8,1.4f);
            d.Box(new R(r.Position.X+12,r.Position.Y+11,46,32),enabled&&main?Ink+"20":"07172690",
                !enabled?"395164":main?Ink+"85":Edge,5);
            d.T(key,r.Position.X+12,r.GetCenter().Y,46,16,!main&&enabled?Key:text,Typeface.Figure);
            d.T(label,r.Position.X+62,r.GetCenter().Y,r.Size.X-76,18,text,Face);
            if(over&&enabled)d.L(r.Position.X+12,r.End.Y-4,r.End.X-12,r.End.Y-4,main?Ink:Key,2);
        }
        Keycap(Full,s.Key7,"全程接管",s.AllowFull,hover==0,false);
        Keycap(Battle,s.Key8,"战斗接管",s.AllowBattle,hover==1,true);
    }
}
