using System;
using System.Collections.Generic;
using Godot;
using PrismHUD.Fusion;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

// Independent of Skada's tree and visibility. This is display-only: no hotkey
// listener, invisible input shield, or writes to another mod's settings.
internal sealed class DamageCounter : IDisposable
{
    static readonly V Compact=new(258,MeterTrack.Compact),Detailed=new(258,MeterTrack.Detailed);
    readonly List<SlotBox> obstacles=new();
    V logicalSize;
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

    internal void Present(DamageSummary value,bool right,bool details,Control classic,MeterLayout layout)
    {
        if(disabled)return;
        V area=panel.GetViewportRect().Size;
        if(area.X<480 || area.Y<270){Hide();return;}
        data=value;
        float z=Fusion.Layout.Scale(area);
        obstacles.Clear();
        void Avoid(R r)=>obstacles.Add(new(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y));
        foreach(var r in owner.Windows)Avoid(r);
        if(classic?.Visible==true)Avoid((classic.GetGlobalTransformWithCanvas()*new R(V.Zero,classic.Size)).Grow(6));
        SlotBox? Place(){
            var track=MeterTrack.Create(area.X,area.Y,z,layout.Zoom,logicalSize==Detailed);
            scale=track.Scale;
            if(!track.Fits)return null;
            float Top(float x)=>z*Math.Max(161,WinDock.RelicBottom(area,z,84,x+track.Width/2,track.Width/2)+9);
            if(layout.Placed){
                var wish=track.Desired(layout,right);
                if(track.InColumn(wish,Top(wish.X),obstacles) is { } pinned)return pinned;
            }
            return CounterPlacement.Find(area.X,area.Y,track.Width,track.Height,track.Left,
                Top(track.Left),Top(track.Right),right,obstacles);
        }
        logicalSize=details?Detailed:Compact;
        var slot=Place();
        if(slot==null && details){
            logicalSize=Compact;
            slot=Place();
        }
        if(slot is not { } at){Hide();return;}
        panel.Position=new(at.X,at.Y);panel.Size=new(at.W,at.H);
        if(classic==null)owner.Windows.Add(new R(panel.Position,panel.Size).Grow(7*scale));
        panel.Show();panel.QueueRedraw();
    }

    void Draw()
    {
        try{
            ink.Begin(V.Zero,scale);
            var theme=owner.Display.Colors;
            ink.Cut(new R(V.Zero,logicalSize),owner.Display.MeterFill,theme.Edge,8,1.3f);
            ink.L(12,1,72,1,theme.Key,2);
            for(int i=0;i<3;i++)ink.L(14+i*5,25,14+i*5,20-4*i,theme.Key,3);
            ink.T("本场输出",34,19,94,15,"F1FBFF",Typeface.Bold,-1);
            ink.T(data.Ready&&data.Turns>0?$"第 {data.Turns} 回合":"同步中",137,19,107,14,"A5C0CF",Typeface.UI,1);
            ink.T(data.Amount(data.Dealt),13,49,110,33,theme.Key,Typeface.Figure,-1);
            ink.T("本回合  "+data.ThisTurn,122,39,122,15,"D2F4FA",Typeface.Bold,1);
            ink.T("回均  "+data.Mean,122,58,122,14,"A5C0CF",Typeface.UI,1);
            ink.L(13,70,245,70,"365264");
            ink.T("受伤  "+data.Amount(data.Taken),14,85,111,15,"FFAB98",Typeface.Bold,-1);
            ink.T("格挡吸收  "+data.Amount(data.Blocked),125,85,119,15,"A7DFFF",Typeface.Bold,1);
            if(logicalSize==Detailed){
                ink.L(13,101,245,101,"365264");
                ink.T("本人  "+data.Amount(data.PlayerDealt),14,119,111,15,theme.Key,Typeface.Bold,-1);
                ink.T("宠物  "+data.Amount(data.PetDealt),126,119,118,15,"BFAAFF",Typeface.Bold,1);
                const float bar=230;
                float direct=data.DirectShare*bar;
                ink.Box(new R(14,134,bar,4),data.Ready&&data.Dealt>0?"BFAAFF":"365264");
                if(direct>0)ink.Box(new R(14,134,direct,4),theme.Key);
                ink.T("最高单击  "+data.Amount(data.PeakHit),14,155,121,14,"FFCE88",Typeface.UI,-1);
                ink.T("过量  "+data.Amount(data.Overkill),137,155,107,14,"BCD2DE",Typeface.UI,1);
            }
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
