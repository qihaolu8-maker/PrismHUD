using System;
using System.Collections.Generic;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed class DisplayPrefs
{
    internal readonly record struct Swatch(string Name,string Key,string Edge,string Deep,string Ink);
    internal static readonly Swatch[] Schemes={
        new("极光青","60F8E4","277F83","09212D","042824"),
        new("冰川蓝","82D5FF","387AB3","0B2039","061C32"),
        new("星云紫","D0ADFF","805DAC","211934","241437"),
        new("琥珀金","FFCF7A","9C7134","291F18","301C06")};
    internal int Theme;
    internal bool HintsOnly,Compare,RailButtons;
    internal V Position=new(.5f,0);
    internal float Zoom=1,Opacity=1;
    internal readonly int[] Intensity={-1,-1,-1,-1,-1};
    internal Swatch Colors=>Schemes[Theme];
    internal void Home(){Position=new(.5f,0);Zoom=Opacity=1;HintsOnly=Compare=false;}
    internal int Level(int index,int global)=>Intensity[index]<0?global:Intensity[index];

    // Coordinates are normalized to the area left after reserving the ends of
    // the rail, the top bar, and the bottom of the hand.
    internal R Place(V viewport,float top,V size,IReadOnlyList<R> obstacles)
    {
        float edge=Math.Min(10,viewport.X*.02f);
        V lo=new(edge,Math.Max(edge,top));
        V hi=new(Math.Max(lo.X,viewport.X-size.X-edge),Math.Max(lo.Y,viewport.Y*.70f-size.Y));
        V wish=lo+(hi-lo)*Position;
        R chosen=new(wish,size);
        float best=float.MaxValue;
        void Test(V at){
            var r=new R(at.Clamp(lo,hi),size);
            float score=r.Position.DistanceTo(wish);
            foreach(var block in obstacles)
                if(block.HasArea() && block.Intersects(r))score+=viewport.X+viewport.Y+r.Intersection(block).Area;
            if(score<best){best=score;chosen=r;}
        }
        if(obstacles.Count!=0){
            Test(wish);
            foreach(var o in obstacles){
                if(!o.HasArea())continue;
                Test(new(wish.X,o.End.Y+6));Test(new(wish.X,o.Position.Y-size.Y-6));
                Test(new(o.End.X+6,wish.Y));Test(new(o.Position.X-size.X-6,wish.Y));
            }
        }
        return chosen;
    }
}
