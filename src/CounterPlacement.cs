using System;
using System.Collections.Generic;

namespace PrismHUD;

internal readonly record struct SlotBox(float X,float Y,float W,float H);

internal static class CounterPlacement
{
    // Obstacles are in canvas coordinates, including partially visible meters.
    // Snap inward before testing; a later rounding pass must not create overlap.
    internal static SlotBox? Find(float width,float height,float w,float h,float margin,
        float leftY,float rightY,bool preferRight,IReadOnlyList<SlotBox> obstacles)
    {
        float left=MathF.Ceiling(margin),right=MathF.Floor(width-w-margin);
        float floor=Math.Min(height*.70f,height-margin);
        if(!(w>0 && h>0 && margin>=0 && right>=left) ||
           !float.IsFinite(width) || !float.IsFinite(height))return null;
        leftY=MathF.Ceiling(Math.Max(margin,leftY));
        rightY=MathF.Ceiling(Math.Max(margin,rightY));

        SlotBox? Lane(float x,float y)
        {
            while(y+h<=floor){
                float next=y;
                for(int i=0;i<obstacles.Count;i++){
                    var o=obstacles[i];
                    if(o.W>0 && o.H>0 && o.X<x+w && o.X+o.W>x && o.Y<y+h && o.Y+o.H>y)
                        next=Math.Max(next,MathF.Ceiling(o.Y+o.H+6));
                }
                // Every move clears at least one entire blocker. Recheck in
                // case another panel occupies the new position lower down.
                if(next==y)return new SlotBox(x,y,w,h);
                y=next;
            }
            return null;
        }

        if(preferRight){
            (left,right)=(right,left);
            (leftY,rightY)=(rightY,leftY);
        }
        var first=Lane(left,leftY);
        if(first?.Y==leftY)return first;
        var second=Lane(right,rightY);
        // Prefer either undisturbed top spot before shifting into the playfield.
        if(second is { } other && (other.Y==rightY || first==null || other.Y<first.Value.Y))return second;
        return first;
    }
}
