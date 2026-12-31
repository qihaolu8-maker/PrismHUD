using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace PrismHUD;

internal static class WinDock
{
    static Bridge ui;
    static CanvasLayer speed;
    static ulong scanAfter;
    static bool unavailable;
    static readonly List<Label> status=new();
    static readonly List<Rect2> busy=new();

    internal static void Install(Harmony hooks,Func<string,string,MethodInfo> target,Bridge bridge)
    {
        ui=bridge;
        try
        {
            hooks.Patch(target("WinIndicator","Show"),postfix:new HarmonyMethod(typeof(WinDock),nameof(After)));
        }
        catch(Exception e){ui.Stats.Issue("顶栏适配",e);}
    }

    static bool HasSpeedOverlay(Window root)
    {
        if(GodotObject.IsInstanceValid(speed)&&speed.IsInsideTree())return speed.Visible;
        ulong now=Time.GetTicksMsec();
        if(now<scanAfter)return false;
        scanAfter=now+1500;
        status.Clear();
        foreach(var child in root.GetChildren())
        {
            if(child is not CanvasLayer layer || layer.GetType().FullName!="SpeedX.Scripts.TurboOverlay")continue;
            speed=layer;
            foreach(var control in layer.GetChildren())
                if(control is Label label)status.Add(label);
            return layer.Visible;
        }
        return false;
    }

    // Only the advisor's own label is moved. Its Show method restores its
    // preferred position and decides visibility before each postfix call.
    static void After(object __instance)
    {
        if(unavailable||PilotGuard.Failed)return;
        try
        {
            if(ui.Value(__instance,"label") is not Label win || !GodotObject.IsInstanceValid(win) ||
               !win.IsVisibleInTree() || win.GetParent() is not NTopBar top)return;
            if(ui.FusionActive || !ui.TopWin || AdvisorCompat.BloomPaused){win.Hide();return;}
            if(!HasSpeedOverlay(win.GetTree().Root))return;
            var rect=Bounds(win);
            busy.Clear();
            foreach(var text in status)
                if(GodotObject.IsInstanceValid(text)&&!string.IsNullOrEmpty(text.Text))Occupy(text);
            if(!busy.Exists(r=>r.Intersects(rect.Grow(6))))return;

            Occupy(top.LeftContainer);Occupy(top.RightContainer);Occupy(top.Timer);
            Occupy(top.PotionContainer);Occupy(top.RoomIconsContainer);Occupy(top.BlitzMap);
            Occupy(top.FloorIcon);Occupy(top.BossIcon);Occupy(top.Map);Occupy(top.Deck);Occupy(top.Pause);
            float? x=TopSpace.Nearest(rect,win.GetViewportRect().Size.X,busy);
            if(!x.HasValue){win.Hide();return;}
            var local=top.GetGlobalTransformWithCanvas().AffineInverse();
            win.Position+=local.BasisXform(new Vector2(x.Value-rect.Position.X,0));

            void Occupy(Control c)
            {
                if(!GodotObject.IsInstanceValid(c)||!c.IsVisibleInTree()||c.Modulate.A<=.05f)return;
                var r=Bounds(c);
                if(r.HasArea() && r.Position.Y<rect.End.Y+8 && r.End.Y>rect.Position.Y-8)busy.Add(r);
            }
        }
        catch(Exception e)
        {
            unavailable=true;
            ui.Stats.Issue("顶栏避让",e);
        }
    }
    // All tested rectangles are expressed in canvas space, even when SpeedX
    // or the native bar uses a different parent transform.
    internal static Rect2[] Slots(NTopBar top)
    {
        busy.Clear();
        if(HasSpeedOverlay(top.GetTree().Root))
            foreach(var label in status)
                if(GodotObject.IsInstanceValid(label)&&label.Text.Length>0)Add(label);
        Add(top.Portrait);Add(top.Hp);Add(top.Gold);Add(top.PotionContainer);Add(top.RoomIcon);
        Add(top.RoomIconsContainer);Add(top.BlitzMap);Add(top.FloorIcon);Add(top.BossIcon);
        Add(top.Timer);Add(top.Map);Add(top.Deck);Add(top.Pause);
        return busy.ToArray();
        void Add(Control c)
        {
            if(!GodotObject.IsInstanceValid(c)||!c.IsVisibleInTree()||c.Modulate.A<=.05f)return;
            Rect2 r=Bounds(c);
            if(r.HasArea())busy.Add(r);
        }
    }
    // The rack itself spans the viewport even when it is almost empty.
    // Only visible holders in the central lane can displace the rail.
    internal static float RelicBottom(Vector2 area,float scale,float baseline,float center,float half)
    {
        var rack=MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.RelicInventory;
        if(!GodotObject.IsInstanceValid(rack)||!rack.IsVisibleInTree())return 0;
        float bottom=0;
        var items=rack.RelicNodes;
        for(int i=0;i<items.Count;i++){
            var holder=items[i];
            if(!GodotObject.IsInstanceValid(holder)||!holder.IsVisibleInTree())continue;
            bottom=Math.Max(bottom,Fusion.Layout.RelicFloor(Bounds(holder),area,scale,baseline,center,half));
        }
        return bottom;
    }
    static Rect2 Bounds(Control c)=>c.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,c.Size);
}
