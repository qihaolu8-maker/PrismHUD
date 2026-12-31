using System;
using Godot;

namespace PrismHUD;

internal sealed partial class View
{
    const float MinFactor=.50f, MaxFactor=2.40f, MinW=340, MaxW=780;
    Vector2 resizeEdge;
    Rect2 bounds;
    float resizeH;
    bool resizing;
    ulong showSizeUntil;

    float Setting(string name,float fallback,float low,float high,string section="view")
    {
        float value=prefs.GetValue(section,name,fallback).AsSingle();
        return float.IsFinite(value)?Math.Clamp(value,low,high):fallback;
    }

    void CancelDrag()
    {
        CancelMeterDrag();
        restart.Cancel();
        suiteAt=0;
        CancelModalInput();
        moving=resizing=sliding=false;
        pressedAction=null;
        down=-1;
    }
    void StoreAnchor()
    {
        var point=(Surface.Position/Axis()).Clamp(Vector2.Zero,Vector2.One);
        if(gridDock)gridPosition=Surface.Position;
        else if(inBattle) combat=point;
        else normal=point;
        pinnedHere=true;
        Save();
    }

    void ResetLayout()
    {
        W=368;
        sizeFactor=.96f;
        if(!gridDock)
        {
            if(inBattle)combat=new(.012f,.13f);else normal=new(.986f,.118f);
            compact=false;
        }
        FreshDock();
        Layout();
        Save();
        showSizeUntil=Time.GetTicksMsec()+1200;
    }

    static float BaseZoom(Vector2 v)=>Math.Min(v.X/1600,v.Y/900);

    float Height()
    {
        if(settingsOpen)return CenterHeight;
        if(strip)return stripHeight;
        if(b.Shop!=null)return GoodsY+GoodsGap*b.Shop.Goods.Length+62;
        if(b.Guide!=null)return GuideHeight(b.Guide);
        if(b.Bloom?.Manual==true)return 332;
        if(b.Manual.Length!=0)return 222;
        float listEnd=FirstY+83+Math.Max(0,b.Rows.Count-1)*RowGap;
        float y=ControlsHeight>0 ? AskY+AskOffset+12 : listEnd+StatOffset+AskOffset;
        float width=(W-42)/2;
        for(int i=0;i<2;i++) buttons[i]=new Rect2(16+i*(width+10),y,width,46);
        slider=new Rect2(106,y+54,W-199,28);
        return listEnd+63+StatOffset+AskOffset+(b.Full?40:0)+(Banner.Length>0||b.BuildHint.Length>0||SupplyFooter.Length>0?28:0);
    }

    void Layout()
    {
        var v=Surface.GetViewportRect().Size;
        float baseline=BaseZoom(v);
        if(baseline<=0)return;
        float h=Height();
        // Clamp in viewport units, not desktop pixels. Remember the requested
        // zoom for when a longer list is replaced by a smaller one.
        float zoom=Math.Min(baseline*(nativeSettings?1:sizeFactor),Math.Min(v.X/W,v.Y/h));
        Surface.Size=new Vector2(W,h);
        Surface.Scale=Vector2.One*zoom;
        if(nativeSettings)Surface.Position=(Available()/2).Round();
        else if(!moving && !resizing)
            Surface.Position=Desire().Round().Clamp(Vector2.Zero,Available());
    }

    void Zoom(float step)
    {
        var v=Surface.GetViewportRect().Size;
        var scale=BaseZoom(v);
        if(scale<=0)return;
        float fit=Math.Min(MaxFactor,Math.Min(v.X/W,v.Y/Surface.Size.Y)/scale);
        sizeFactor=Math.Clamp(Surface.Scale.X/scale+step,MinFactor,Math.Max(MinFactor,fit));
        nextScan=0;
        Layout();
        showSizeUntil=Time.GetTicksMsec()+1100;
        Save();
    }

    Vector2 EdgeAt(Vector2 point)
    {
        float edge=Math.Clamp(9/Math.Max(.1f,Surface.Scale.X),6,13);
        if(fold.HasPoint(point) && point.X<W-5)return Vector2.Zero;
        return new(point.X<edge?-1:point.X>W-edge?1:0,
                   point.Y<edge?-1:point.Y>Surface.Size.Y-edge?1:0);
    }
    static Control.CursorShape EdgeCursor(Vector2 edge)=>edge.X==0 ? Control.CursorShape.Vsize :
        edge.Y==0 ? Control.CursorShape.Hsize :
        edge.X==edge.Y ? Control.CursorShape.Fdiagsize : Control.CursorShape.Bdiagsize;

    void BeginResize(Vector2 edge,Vector2 point)
    {
        resizing=true;
        down=-1;
        start=point;
        bounds=new Rect2(Surface.Position,Surface.Size*Surface.Scale);
        resizeH=Surface.Size.Y;
        resizeEdge=edge;
        Surface.TooltipText="";
    }

    void ResizeTo(Vector2 point)
    {
        Vector2 v=Surface.GetViewportRect().Size;
        var scale=BaseZoom(v);
        if(scale<=0)return;
        Vector2 request=bounds.Size+(point-start)*resizeEdge;
        float right=resizeEdge.X<0?bounds.End.X:v.X-bounds.Position.X;
        float bottom=resizeEdge.Y<0?bounds.End.Y:v.Y-bounds.Position.Y;
        float limit=Math.Min(MaxFactor*scale,Math.Min(bottom/resizeH,right/MinW));
        float zoom=Math.Clamp(request.Y/resizeH,Math.Min(MinFactor*scale,limit),limit);
        if(zoom<=0)return;
        // Horizontal edges reflow text/rows, vertical edges set text size. The
        // diagonal grip changes both dimensions without stretching a glyph.
        W=Math.Clamp(Math.Min(right,request.X)/zoom,MinW,MaxW);
        sizeFactor=Math.Clamp(zoom/scale,MinFactor,MaxFactor);
        Layout();
        var size=Surface.Size*Surface.Scale;
        var pos=new Vector2(resizeEdge.X<0?bounds.End.X-size.X:bounds.Position.X,
                            resizeEdge.Y<0?bounds.End.Y-size.Y:bounds.Position.Y);
        Surface.Position=pos.Round().Clamp(Vector2.Zero,Available());
        showSizeUntil=Time.GetTicksMsec()+950;
    }
}
