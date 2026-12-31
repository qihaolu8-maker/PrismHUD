using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;

// Godot drawing adapter; input and lifecycle belong to the host.
internal sealed class GodotPort:Ink,IDisposable
{
    readonly Control owner;
    readonly Font[] faces;
    readonly StyleBoxFlat paint=new();
    readonly Dictionary<string,Color> colors=new();
    V origin,phase;
    float zoom=1,density=1;
    public GodotPort(Control canvas,Font ui,Font bold,Font digits,Font heading){
        owner=canvas;faces=new[]{ui,bold,digits,heading};
    }
    Color C(string key)
    {
        if(!colors.TryGetValue(key,out var color))colors[key]=color=new Color(key);
        return color;
    }
    internal override void Line(V a,V b,string ink,float size=1)=>owner.DrawLine(a,b,C(ink),size,true);
    internal override void Fill(string ink,params V[] pts)=>owner.DrawColoredPolygon(pts,C(ink));
    internal override void Box(R r,string fill,string stroke=null,float radius=0,float edge=1)
    {
        if(!r.HasArea())return;
        paint.BgColor=C(fill);
        paint.SetCornerRadiusAll((int)radius);
        paint.SetBorderWidthAll(stroke==null?0:Math.Max(1,(int)MathF.Round(edge)));
        if(stroke!=null)paint.BorderColor=C(stroke);
        owner.DrawStyleBox(paint,r);
    }
    internal override void Circle(V c,float r,string color)=>owner.DrawCircle(c,r,C(color),true,-1,true);
    internal override void Arc(V c,float r,float a,float b,string color,float width)=>
        owner.DrawArc(c,r,a,b,Math.Clamp((int)(Math.Abs(b-a)*r/3),12,192),C(color),width,true);
    // Keep the drawing and hit map in canvas coordinates. Rasterize glyphs
    // at the final window density instead of stretching a 12px label to 4K.
    internal void Begin(V at,float factor)
    {
        V canvas=owner.GetViewportRect().Size,window=owner.GetWindow().Size;
        var world=owner.GetGlobalTransformWithCanvas();
        float stretch=canvas.X>0&&canvas.Y>0?Math.Min(window.X/canvas.X,window.Y/canvas.Y):1;
        origin=at;zoom=factor;
        density=Math.Clamp(stretch*factor*world.Y.Length(),.25f,8);
        phase=(world*at)*stretch+(window-canvas*stretch)/2;
        owner.DrawSetTransform(at,0,V.One*factor);
    }
    internal override void Text(string s,R r,int px,string ink,Typeface face,int align)
    {
        if(string.IsNullOrEmpty(s)||!r.HasArea())return;
        var f=faces[(int)face];
        int size=Math.Max(1,(int)MathF.Round(px*density)),min=Math.Max(1,(int)MathF.Round(12*density));
        float room=MathF.Floor(r.Size.X*density);
        float Measure(string text)=>f.GetStringSize(text,HorizontalAlignment.Left,-1,size).X;
        while(size>min&&Measure(s)>room)size--;
        if(Measure(s)>room){
            int lo=0,hi=s.Length;
            while(lo<hi){
                int n=(lo+hi+1)/2;
                if(Measure(s[..n]+"…")<=room)lo=n;else hi=n-1;
            }
            if(lo>0&&char.IsHighSurrogate(s[lo-1]))lo--;
            s=s[..lo]+"…";
        }
        var point=new V(r.Position.X*density,r.GetCenter().Y*density+(f.GetAscent(size)-f.GetDescent(size))/2);
        if(density!=1)owner.DrawSetTransform(origin,0,V.One*(zoom/density));
        owner.DrawString(f,(point+phase).Round()-phase,s,align<0?HorizontalAlignment.Left:
            align>0?HorizontalAlignment.Right:HorizontalAlignment.Center,room,size,C(ink));
        if(density!=1)owner.DrawSetTransform(origin,0,V.One*zoom);
    }
    public void Dispose()=>paint.Dispose();
}

// Exactly one visible entry: top bar or compact in-layer fallback.
internal sealed class Entry:IDisposable
{
    readonly Control button=new(){Name="PrismInlineEntry",MouseFilter=Control.MouseFilterEnum.Stop,
        MouseDefaultCursorShape=Control.CursorShape.PointingHand,Visible=false};
    readonly GodotPort ink;
    readonly Skin theme;
    readonly Action open;
    Situation data;
    bool pressed;
    readonly Action<Exception> fault;
    public Entry(Node bar,Font ui,Font bold,Font digits,Font heading,Style style,Action requestDesk,Action<Exception> fail)
    {
        open=requestDesk;fault=fail;
        ink=new GodotPort(button,ui,bold,digits,heading);theme=new Skin(ink,style);
        button.Draw+=Draw;button.GuiInput+=Input;
        button.MouseExited+=Cancel;
        bar.AddChild(button);
    }
    void Cancel()=>pressed=false;
    internal bool Hovering=>button.Visible && (pressed ||
        new R(V.Zero,button.Size).HasPoint(button.GetLocalMousePosition()));
    void Input(InputEvent e)
    {
        if(e is not InputEventMouseButton {ButtonIndex:MouseButton.Left} left)return;
        bool activate=pressed && !left.Pressed && new R(V.Zero,button.Size).HasPoint(left.Position);
        pressed=left.Pressed;
        button.AcceptEvent();
        if(activate)try{open?.Invoke();}catch(Exception ex){fault(ex);}
    }
    void Draw(){
        try{
            if(data==null||button.Size.Y<=0)return;
            float k=button.Size.Y/48;
            ink.Begin(V.Zero,k);
            theme.Badge(new R(V.Zero,button.Size/k),data);
        }
        catch(Exception e){fault(e);}
        finally{button.DrawSetTransform(V.Zero);}
    }
    public void Hide(){Cancel();if(GodotObject.IsInstanceValid(button))button.Hide();}
    public void Place(Situation frame,R r){
        data=frame;
        theme.Palette(frame.Theme);
        if(button.Size!=r.Size||button.Position!=r.Position)Cancel();
        button.Size=r.Size;button.Position=r.Position;
        string tip=frame.TopWin&&frame.Win.HasValue?"战术中枢 · 预计胜率 "+Situation.P(frame.Win):"打开战术中枢";
        tip+=" · "+frame.Signal.Text;
        if(button.TooltipText!=tip)button.TooltipText=tip;
        button.Show();button.QueueRedraw();
    }
    public void Dispose()
    {
        if(GodotObject.IsInstanceValid(button)){
            button.GuiInput-=Input;button.Draw-=Draw;button.MouseExited-=Cancel;
            button.Hide();button.QueueFree();
        }
        ink.Dispose();
    }
}
