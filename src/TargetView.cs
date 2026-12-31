using Godot;
using System;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace PrismHUD;

internal readonly record struct EnemyPoint(Rect2 Hitbox,Rect2 Intent,string Caption)
{
    internal NCreature Unit {get;init;}
    internal Creature Actor {get;init;}
    public Vector2 Center=>Hitbox.GetCenter();

    public bool Visible(Vector2 view)=>Hitbox.Size.X>4 && Hitbox.Size.Y>4 &&
        new Rect2(Vector2.Zero,view).HasPoint(Center);

    // Fit the tag near the target, leaving the native intent and card label clear.
    public Rect2 Tag(Vector2 area,float z,Rect2 badge)
    {
        var p=Center;
        float w=Math.Min(area.X-16,Math.Clamp(98+Caption.Length*8,150,258)*z);
        float h=33*z,pad=31*z;
        var r=new Rect2(Math.Clamp(p.X-w/2,8,area.X-w-8),p.Y-pad-h,w,h);
        for(int i=0;i<4;i++)
        {
            if(i==1)r.Position=new Vector2(p.X+pad,p.Y-h/2);
            if(i==2)r.Position=new Vector2(p.X-pad-w,p.Y-h/2);
            if(i==3)r.Position=new Vector2(Math.Clamp(p.X-w/2,8,area.X-w-8),p.Y+pad);
            if(r.Position.X>=5 && r.Position.Y>=area.Y*.075f && r.End.X<=area.X-5 &&
               r.End.Y<=area.Y-5 && !r.Intersects(badge.Grow(4)) &&
               (!Intent.HasArea() || !r.Intersects(Intent.Grow(5))))return r;
        }
        return default;
    }
}

internal readonly record struct AimRoute(Vector2 From,Vector2 Bend,Vector2 To)
{
    public Vector2 Point(float u)=>From.Lerp(Bend,u).Lerp(Bend.Lerp(To,u),u);
    public static AimRoute Between(Rect2 badge,Vector2 target,float z,bool shortArrow)
    {
        var d=target-badge.GetCenter();
        var dir=d.LengthSquared()<1?Vector2.Up:d.Normalized();
        var destination=target-dir*19*z;
        if(shortArrow||badge.Grow(65*z).HasPoint(target))
            return new AimRoute(destination-dir*28*z,destination-dir*14*z,destination);
        // Intersect the ray with the badge edge; avoid running through the text.
        float extent=.5f/Math.Max(Math.Abs(dir.X)/badge.Size.X,Math.Abs(dir.Y)/badge.Size.Y);
        var source=badge.GetCenter()+dir*(extent+4*z);
        float bend=Math.Min(76*z,source.DistanceTo(destination)*.2f);
        // Cross the vertical axis continuously during a drag, without
        // flipping the curve from one side of the target to the other.
        var curve=new Vector2(dir.Y,-dir.X)*Math.Clamp(dir.X*2.5f,-1,1)*bend;
        return new AimRoute(source,source.Lerp(destination,.5f)+curve,destination);
    }
}

internal sealed partial class View
{
    static readonly Color GoldAim=new("FFB24F");
    static readonly Color AimShadow=new("07121DF0");
    readonly Vector2[] trail=new Vector2[19];
    readonly Color[] trailInk=TrailColors();
    readonly Vector2[] point=new Vector2[3];
    static readonly Color[] headInk={GoldAim,GoldAim,GoldAim};

    static Color[] TrailColors()
    {
        var colors=new Color[19];
        for(int i=0;i<colors.Length;i++)colors[i]=new Color("60FFEF").Lerp(new Color("FFB24F"),i/18f);
        return colors;
    }

    void LockOn(Vector2 center,float radius,float z,Color ink,bool reduced)
    {
        beacon.DrawArc(center,radius,0,MathF.Tau,40,glow.Tint(AimShadow),6*z,true);
        beacon.DrawArc(center,radius,0,MathF.Tau,40,glow.Tint(ink),2.3f*z,true);
        if(!reduced && !glow.Quiet){
            float rotation=glow.Cycle(4.8f)*MathF.Tau;
            for(int i=0;i<4;i++){
                float a=rotation+i*MathF.PI*.5f;
                HaloArc(center,radius+5*z,a,a+.86f,ink,z,1.9f);
            }
        }
        beacon.DrawCircle(center,4*z,glow.Tint(AimShadow));
        beacon.DrawCircle(center,2.25f*z,glow.Tint(White));
    }

    Rect2 DrawAim(EnemyPoint enemy,Rect2 badge,float z,bool quiet,float pulse,Color? sourceInk=null)
    {
        var center=enemy.Center;
        var path=AimRoute.Between(badge,center,z,quiet);
        var dir=(path.To-path.Bend).Normalized();
        var normal=new Vector2(-dir.Y,dir.X);
        for(int i=0;i<trail.Length;i++)trail[i]=path.Point(i/(trail.Length-1f));
        beacon.DrawPolyline(trail,glow.Tint(AimShadow),8*z,true);
        var start=sourceInk??Mint;
        for(int i=0;i<trailInk.Length;i++)trailInk[i]=glow.Tint(start.Lerp(GoldAim,(float)i/(trailInk.Length-1)));
        beacon.DrawPolylineColors(trail,trailInk,4*z,true);
        if(!quiet && path.From.DistanceTo(path.To)>80*z)
        {
            var dash=path.Point(glow.Cycle(1.2f)*.85f);
            beacon.DrawCircle(dash,7*z,new Color("7BFAFF62"));
            beacon.DrawCircle(dash,3*z,White);
        }
        point[0]=path.To+dir*3*z;
        point[1]=path.To-dir*17*z+normal*10*z;
        point[2]=path.To-dir*17*z-normal*10*z;
        beacon.DrawLine(point[1],point[0],AimShadow,6*z,true);
        beacon.DrawLine(point[0],point[2],AimShadow,6*z,true);
        beacon.DrawPolygon(point,headInk);
        LockOn(center,(12+2*pulse)*z,z,GoldAim,quiet || glowStyle==GlowStyle.Marker);
        return quiet?default:enemy.Tag(beacon.Size,z,badge);
    }
}
