using System;
using System.Collections.Generic;
using Godot;

namespace PrismHUD;

internal static class TopSpace
{
    // Search only horizontal free intervals in the same row. Do not drop a
    // second win label onto the relics, card grid, or a different mod's HUD.
    internal static float? Nearest(Rect2 win,float width,IReadOnlyList<Rect2> busy)
    {
        const float gap=8;
        float end=width-win.Size.X-gap;
        if(end<gap)return null;
        float? best=null;
        float nearest=float.MaxValue;
        void Try(float left)
        {
            if(left<gap||left>end)return;
            float distance=Math.Abs(left-win.Position.X);
            if(distance>=nearest)return;
            var candidate=new Rect2(new Vector2(left,win.Position.Y),win.Size).Grow(gap-.1f);
            for(int i=0;i<busy.Count;i++)
                if(busy[i].Intersects(candidate))return;
            best=left;
            nearest=distance;
        }
        Try(Math.Clamp(win.Position.X,gap,end));
        if(nearest==0)return best;
        for(int i=0;i<busy.Count;i++)
        {
            Try(busy[i].Position.X-gap-win.Size.X);
            Try(busy[i].End.X+gap);
        }
        return best;
    }
}
