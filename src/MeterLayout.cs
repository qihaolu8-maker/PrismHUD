using System;
using System.Collections.Generic;

namespace PrismHUD;

// Only the requested position is saved. A temporary obstruction must never
// change the user's anchor, zoom or detailed/compact preference.
internal readonly record struct MeterLayout(bool Placed,float X,float Y,float Zoom,bool Snap)
{
    internal static MeterLayout Default=>new(false,0,0,1,true);
    internal const float MinZoom=.7f,MaxZoom=1.5f;

    internal MeterLayout ScaleBy(int step)=>this with {
        Zoom=Math.Clamp(MathF.Round(Zoom*20+step)/20,MinZoom,MaxZoom)
    };

    internal MeterLayout Move(MeterTrack t,float x,float y)
    {
        if(!float.IsFinite(x)||!float.IsFinite(y)||!t.Fits)return this;
        float radius=Snap?26*t.Scale:0;
        static float At(float value,float min,float max,float radius){
            if(max<=min)return 0;
            if(value<=min+radius && value-min<=max-value)return 0;
            if(value>=max-radius)return 1;
            return (value-min)/(max-min);
        }
        return this with{Placed=true,X=At(x,t.Left,t.Right,radius),Y=At(y,t.Top,t.Bottom,radius)};
    }
}

// The editor and live meter share the same viewport coordinates. The final
// 30% is reserved for the player's hand; relic rows can raise the top bound.
internal readonly record struct MeterTrack(float Left,float Top,float Right,float Bottom,float Scale,float Width,float Height)
{
    internal const float Compact=102,Detailed=176;
    internal bool Fits=>Right>=Left && Bottom>=Top && Width>0 && Height>0;
    internal static MeterTrack Create(float w,float h,float z,float zoom,bool details){
        float top=MathF.Ceiling(161*z);
        float scale=Math.Min(Math.Clamp(z,.7f,1.6f)*zoom,
            Math.Min((w-2)/302,(h*.70f-top)/Compact));
        float margin=MathF.Ceiling(22*scale);
        float width=258*scale,height=(details?Detailed:Compact)*scale;
        return new(margin,top,MathF.Floor(w-margin-width),MathF.Floor(h*.70f-height),scale,width,height);
    }
    internal SlotBox Desired(MeterLayout layout,bool right){
        float x=layout.Placed?layout.X:right?1:0,y=layout.Placed?layout.Y:0;
        return new(MathF.Round(Left+(Right-Left)*x),MathF.Round(Top+(Bottom-Top)*y),Width,Height);
    }

    // First try the exact column, then the nearest clear position in that
    // column. A fully blocked column falls through to the normal side lanes.
    internal SlotBox? InColumn(SlotBox wish,float relicFloor,IReadOnlyList<SlotBox> blocks){
        float min=Math.Max(Top,MathF.Ceiling(relicFloor)),max=Bottom;
        if(!Fits || !(min<=max))return null;
        float best=float.MaxValue;
        SlotBox? result=null;
        void Try(float y){
            if(y<min||y>max||Math.Abs(y-wish.Y)>=best)return;
            for(int i=0;i<blocks.Count;i++){
                var r=blocks[i];
                if(r.W>0 && r.H>0 && r.X<wish.X+wish.W && r.X+r.W>wish.X &&
                   r.Y<y+wish.H && r.Y+r.H>y)return;
            }
            result=wish with{Y=y};best=Math.Abs(y-wish.Y);
        }
        Try(Math.Clamp(wish.Y,min,max));
        if(result.HasValue)return result;
        for(int i=0;i<blocks.Count;i++){
            var r=blocks[i];
            Try(MathF.Ceiling(r.Y+r.H+6));
            Try(MathF.Floor(r.Y-wish.H-6));
        }
        return result;
    }
}
