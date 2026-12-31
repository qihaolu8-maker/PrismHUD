using System;
using System.Collections.Generic;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;

// Geometry shared by live screens and headless tests. Coordinates use Godot
// canvas units, not desktop pixels. The modal is designed in 1600x900 units.
internal static class Layout
{
    internal static float Scale(V area)=>Math.Min(area.X/1600,area.Y/900);
    internal static V Origin(V area)=>(area-new V(1600,900)*Scale(area))/2;
    internal static V InDesk(V area,V local)=>(local-Origin(area))/Scale(area);

    internal static R? Entry(V area,float midY,IReadOnlyList<R> occupied)
    {
        float z=Math.Clamp(Scale(area),.80f,1.35f);
        float y=Math.Max(2,midY-24*z);
        for(int i=0;i<2;i++)
        {
            var size=new V(i==0?172:48,48)*z;
            var wish=new R(new V(area.X*.66f-size.X/2,y),size);
            if(TopSpace.Nearest(wish,area.X,occupied) is float x)return new R(new V(x,y),size);
        }
        return null;
    }

    internal static R Backup(V area,float railY)
    {
        float z=Scale(area),side=46*z;
        return new R(Math.Min(area.X-side-6,area.X/2+260*z),railY*z,side,side);
    }

    // Use a fixed horizontal lane even on a narrow card-grid recommendation.
    // Round to a small grid to prevent subpixel shifts during relic animations.
    internal static float RelicFloor(R holder,V area,float scale,float baseline,float? center=null,float? halfWidth=null)
    {
        float cx=center??area.X/2, half=halfWidth??247.5f*scale;
        if(!holder.HasArea()||holder.End.X<cx-half-8*scale||holder.Position.X>cx+half+65*scale)return 0;
        float bottom=holder.End.Y/scale;
        if(bottom<baseline-5||bottom>174||holder.Position.Y/scale<baseline-32)return 0;
        return MathF.Ceiling((bottom+6)/4)*4;
    }
}
