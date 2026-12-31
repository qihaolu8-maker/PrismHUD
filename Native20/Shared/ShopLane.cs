using System;
using System.Collections.Generic;

namespace PrismHUD.Fusion;

// Viewport coordinates, not a particular resolution or a screenshot crop.
internal readonly record struct ShopBox(float X,float Y,float W,float H)
{
    internal bool Clear(float width,float height,float gap,List<ShopBox> items){
        if(!(W>0 && H>0 && X>=0 && Y>=0 && X+W<=width && Y+H<=height))return false;
        foreach(var item in items){
            if(item.W>0 && item.H>0 && X<item.X+item.W+gap && X+W+gap>item.X &&
               Y<item.Y+item.H+gap && Y+H+gap>item.Y)return false;
        }
        return true;
    }
}

internal sealed class ShopLane
{
    internal const float Width=486,Height=42;
    internal readonly List<ShopBox> Obstacles=new(24);
    internal ShopBox Strip {get;private set;}
    internal ShopBox Badge {get;private set;}
    internal bool Visible=>Strip.W>0;
    ulong blockedUntil;

    internal void Reset(){Strip=Badge=default;Obstacles.Clear();blockedUntil=0;}

    internal void Arrange(float width,float height,float top,float scale,float zoom,float alignment,
        bool hidden,bool needsEntry,bool unmeasured,bool holdIcon,ulong now)
    {
        float side=42*scale,gap=Math.Max(4,6*scale),padding=Math.Max(gap,12*scale);
        float w=Width*scale*zoom;
        var line=new ShopBox(padding+Math.Clamp(alignment,0,1)*(width-w-2*padding),
            top,w,Height*scale*zoom);
        if(unmeasured || !line.Clear(width,height,gap,Obstacles))blockedUntil=now+330;
        // Do not move the shortcut away from a pointer travelling to it,
        // and do not create an invisible input surface over a card.
        bool keep=Badge.W==side && Badge.Y>=top && Badge.Clear(width,height,gap,Obstacles);
        Strip=hidden || now<blockedUntil || holdIcon && keep && !Visible?default:line;
        if(!needsEntry && (Visible || hidden)){Badge=default;return;}
        if(keep && !Visible)return;
        Badge=default;
        bool Try(float x,float y){
            var spot=new ShopBox(x,y,side,side);
            if(!spot.Clear(width,height,gap,Obstacles))return false;
            if(Visible && spot.X<Strip.X+Strip.W+gap && spot.X+side+gap>Strip.X &&
               spot.Y<Strip.Y+Strip.H+gap && spot.Y+side+gap>Strip.Y)return false;
            Badge=spot;return true;
        }
        if(Visible && (Try(Strip.X+Strip.W+gap,top) || Try(Strip.X-gap-side,top)))return;
        for(int row=0;row<5;row++){
            float y=top+row*(side+gap);
            if(y+side>height*.72f)break;
            if(Try(width-padding-side,y) || Try(padding,y))return;
        }
    }
}
