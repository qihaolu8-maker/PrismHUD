using System;
using Godot;
using PrismHUD.Fusion;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

// Independent of Skada's tree and visibility. This is display-only: no hotkey
// listener, invisible input shield, or writes to another mod's settings.
internal sealed class DamageCounter : IDisposable
{
    static readonly V Size=new(258,102);
    readonly Control panel=new(){Name="PrismDamageCounter",Visible=false,
        MouseFilter=Control.MouseFilterEnum.Ignore,FocusMode=Control.FocusModeEnum.None};
    readonly GodotPort ink;
    readonly Bridge owner;
    DamageSummary data;
    float scale;
    bool disabled;

    internal DamageCounter(Bridge owner,Font regular,Font heavy,Font digits)
    {
        this.owner=owner;
        ink=new(panel,regular,heavy,digits,heavy);
        panel.Draw+=Draw;
        owner.Layer.AddChild(panel);
    }

    internal static bool Readable(R bounds,R screen)=>bounds.Size.X>=40 && bounds.Size.Y>=20 &&
        screen.Intersection(bounds).Area>=bounds.Area*.85f;

    internal void Hide(){if(GodotObject.IsInstanceValid(panel))panel.Hide();}

    internal void Present(DamageSummary value,bool right,Control classic)
    {
        if(disabled)return;
        V area=panel.GetViewportRect().Size;
        if(area.X<480 || area.Y<270){Hide();return;}
        data=value;
        float z=Fusion.Layout.Scale(area);
        scale=Math.Clamp(z,.7f,1.6f);
        var size=Size*scale;
        float margin=22*scale;
        R Place(bool atRight){
            float x=atRight?area.X-margin-size.X:margin;
            float y=z*Math.Max(161,WinDock.RelicBottom(area,z,84,x+size.X/2,size.X/2)+9);
            return new R(new V(x,Math.Min(y,area.Y-size.Y-margin)),size);
        }
        bool Overlaps(R rect){
            if(!owner.FusionActive && classic.Visible && rect.Intersects(new R(classic.Position,classic.Size*classic.Scale)))return true;
            foreach(var external in owner.Windows)if(rect.Intersects(external))return true;
            return false;
        }
        var at=Place(right);
        if(Overlaps(at)){
            var opposite=Place(!right);
            if(!Overlaps(opposite))at=opposite;
        }
        panel.Position=at.Position.Round();panel.Size=at.Size;
        owner.Windows.Add(at.Grow(7*scale));
        panel.Show();panel.QueueRedraw();
    }

    void Draw()
    {
        try{
            ink.Begin(V.Zero,scale);
            var theme=owner.Display.Colors;
            ink.Cut(new R(V.Zero,Size),"071723F5",theme.Edge,8,1.3f);
            ink.L(12,1,72,1,theme.Key,2);
            for(int i=0;i<3;i++)ink.L(14+i*5,25,14+i*5,20-4*i,theme.Key,3);
            ink.T("本场输出",34,19,94,15,"F1FBFF",Typeface.Bold,-1);
            ink.T(data.Ready&&data.Turns>0?$"第 {data.Turns} 回合":"同步中",137,19,107,14,"A5C0CF",Typeface.UI,1);
            ink.T(data.Amount(data.Dealt),13,49,110,33,theme.Key,Typeface.Figure,-1);
            ink.T("回均  "+data.Mean,122,50,122,16,"D2F4FA",Typeface.UI,1);
            ink.L(13,70,245,70,"365264");
            ink.T("受伤  "+data.Amount(data.Taken),14,85,111,15,"FFAB98",Typeface.Bold,-1);
            ink.T("格挡吸收  "+data.Amount(data.Blocked),125,85,119,15,"A7DFFF",Typeface.Bold,1);
        }catch(Exception e){
            disabled=true;Hide();owner.Stats.Issue("内置伤害窗绘制失败",e);
        }finally{panel.DrawSetTransform(V.Zero);}
    }

    public void Dispose()
    {
        if(GodotObject.IsInstanceValid(panel)){panel.Draw-=Draw;panel.Hide();panel.QueueFree();}
        ink.Dispose();
    }
}
