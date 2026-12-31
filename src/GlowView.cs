using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal enum GlowStyle { Fusion, Edge, Orbit, Marker, Focus }

// Real time, not game time. Animation never controls the projection of the
// target: even at zero speed, cards and relics follow the current draw frame.
internal readonly record struct GlowClock(float Seconds,float Gain,bool Quiet)
{
    public static GlowClock Read(ulong ms,int speed,int strength,bool quiet,bool keepStroke=false)
    {
        float rate=speed switch{0=>0,1=>.5f,3=>1.5f,_=>1};
        float gain=strength switch{0=>.56f,2=>1.24f,_=>.95f};
        return new(quiet?0:(ms%96000)*.001f*rate,quiet&&!keepStroke?gain*.45f:gain,quiet);
    }
    public float Cycle(float period)=>Seconds%period/period;
    public float Pulse=>.5f+.5f*MathF.Sin(Cycle(2.4f)*MathF.Tau);
    public Color Tint(Color c,float power=1){
        c.A*=Math.Clamp(power*Gain,0,1);return c;
    }
}

internal sealed partial class View
{
    GlowStyle glowStyle;
    int glowLevel=1,glowSpeed=2;
    GlowClock glow;
    readonly V[] contour=new V[21],spark=new V[8];
    readonly float[] lengths=new float[21];
    readonly RelicAura relicAura=new();
    static readonly Color HaloGold=new("FFD47B"),HaloWhite=new("FFF6DC");
    bool maskFailed;

    void Spark(V at,float size,Color ink)
    {
        beacon.DrawCircle(at,size*.95f,glow.Tint(ink,.075f));
        beacon.DrawCircle(at,size*.57f,glow.Tint(ink,.14f));
        for(int i=0;i<8;i++){
            float radius=i%2==0?(i%4==0?1:.78f):.23f;
            spark[i]=at+V.Up.Rotated(i*MathF.Tau/8)*size*radius;
        }
        beacon.DrawColoredPolygon(spark,glow.Tint(ink));
        beacon.DrawCircle(at,size*.16f,glow.Tint(White));
    }

    void HaloArc(V center,float radius,float from,float to,Color ink,float z,float width=1.3f)
    {
        int steps=Math.Clamp((int)MathF.Ceiling(radius*(to-from)/4),8,96);
        beacon.DrawArc(center,radius,from,to,steps,glow.Tint(ink,.13f),z*(width+5),true);
        beacon.DrawArc(center,radius,from,to,steps,glow.Tint(PickShadow,.67f),z*(width+1.6f),true);
        beacon.DrawArc(center,radius,from,to,steps,glow.Tint(ink,.98f),z*width,true);
    }

    // Paired, counter-rotating arcs; no full-screen material or particle nodes.
    void Orbit(R rect,Color ink,float z)
    {
        V center=rect.GetCenter();
        float radius=Math.Max(rect.Size.X,rect.Size.Y)*.62f;
        float spin=glow.Cycle(24)*MathF.Tau;
        for(int i=0;i<4;i++){
            float a=i*MathF.Tau/4+spin-MathF.PI/2;
            HaloArc(center,radius,a+.14f,a+1.43f,ink,z);
            if(glow.Quiet)continue;
            float inner=a-2*spin+.2f;
            beacon.DrawArc(center,radius*.90f,inner,inner+1.16f,28,glow.Tint(ink,.53f),z,true);
            var axis=V.Right.Rotated(a+.78f);
            beacon.DrawLine(center+axis*(radius-3*z),center+axis*(radius+3*z),glow.Tint(ink,.81f),z,true);
            var ray=V.Right.Rotated(a);
            float crown=MathF.Pow(Math.Max(0,-ray.Y),4);
            Spark(center+ray*radius,Math.Min(radius*.22f,(7+5*crown)*z)*(1+.16f*glow.Pulse),ink.Lerp(HaloWhite,.46f));
        }
    }

    // Follow both axes of a fanned card. The thin moving streak travels at
    // constant distance along the perimeter rather than jumping at corners.
    void Flow(V center,V across,V down,Color ink,float z,bool soft=false)
    {
        var u=across.Normalized();var v=down.Normalized();
        float w=across.Length()*.5f+2*z,h=down.Length()*.5f+2*z;
        float curve=Math.Min(Math.Min(w,h)*.23f,12*z);
        for(int i=0;i<4;i++){
            V p=center+u*((i==0||i==3?-1:1)*(w-curve))+v*((i<2?-1:1)*(h-curve));
            for(int j=0;j<5;j++){
                float a=(i+2+j*.25f)*MathF.PI*.5f;
                contour[i*5+j]=p+(u*MathF.Cos(a)+v*MathF.Sin(a))*curve;
            }
        }
        contour[20]=contour[0];
        float strength=soft ? .88f : 1f;
        if(!glow.Quiet){
            beacon.DrawPolyline(contour,glow.Tint(ink,(.08f+.065f*glow.Pulse)*strength),z*(soft?17:12),true);
            beacon.DrawPolyline(contour,glow.Tint(ink,(.19f+.105f*glow.Pulse)*strength),z*7,true);
        }
        beacon.DrawPolyline(contour,glow.Tint(PickShadow,.8f),z*3.6f,true);
        beacon.DrawPolyline(contour,glow.Tint(ink,(.72f+.22f*glow.Pulse)*strength),z*1.9f,true);
        if(glow.Quiet)return;
        for(int i=1;i<contour.Length;i++)lengths[i]=lengths[i-1]+contour[i-1].DistanceTo(contour[i]);
        float total=lengths[^1],span=Math.Min(total*.11f,z*80);
        V Along(float d){
            d=(d+total)%total;
            int i=1;while(i<20 && lengths[i]<d)i++;
            return contour[i-1].Lerp(contour[i],(d-lengths[i-1])/Math.Max(.001f,lengths[i]-lengths[i-1]));
        }
        for(int k=0;k<2;k++){
            float tip=(glow.Cycle(3.2f)+k*.5f)*total;
            V head=Along(tip),last=head;
            for(int j=1;j<=14;j++){
                var next=Along(tip-span*j/14);
                beacon.DrawLine(last,next,glow.Tint(ink.Lerp(White,.78f),(15-j)/14f),z*2.6f,true);
                last=next;
            }
            Spark(head,5*z,ink);
        }
    }

    // Reserve the native text and keep the sign outside the item's silhouette.
    void Pointer(R rect,V area,float z,Color ink,bool diamond)
    {
        float gap=((diamond?20:14)+3*glow.Pulse)*z;
        var p=new V(rect.GetCenter().X,rect.Position.Y-gap);
        bool below=!FreeOfRail(new R(p-V.One*16*z,V.One*32*z),area);
        if(below)p.Y=rect.End.Y+gap;
        if(!FreeOfRail(new R(p-V.One*15*z,V.One*30*z),area))return;
        if(diamond){
            beacon.DrawCircle(p,15*z,glow.Tint(ink,.17f));
            for(int i=0;i<4;i++){
                var a=p+V.Up.Rotated(i*MathF.PI*.5f)*11*z;
                var b=p+V.Up.Rotated((i+1)*MathF.PI*.5f)*11*z;
                beacon.DrawLine(a,b,PickShadow,z*5,true);
                beacon.DrawLine(a,b,glow.Tint(ink),z*2.3f,true);
            }
            Spark(p,6*z,ink);
        }else{
            float s=below?-1:1;
            for(int i=0;i<2;i++)
                for(int j=-1;j<=1;j+=2){
                    var a=p+new V(0,s*(6-i*8))*z;
                    var b=a+new V(j*9,-s*6)*z;
                    beacon.DrawLine(a,b,PickShadow,z*6,true);
                    beacon.DrawLine(a,b,glow.Tint(ink),z*3.4f,true);
                }
        }
    }

    void DrawRelic(ActionCue c,V area,float z)
    {
        Color ink=c.Tone==CueTone.RulePick?HaloGold:PickMint;
        if(glowStyle==GlowStyle.Marker){Pointer(c.Target,area,z,ink,false);return;}
        bool outlined=false;
        if(glowStyle!=GlowStyle.Orbit && !maskFailed)
        {
            try{
                float power=glowStyle==GlowStyle.Edge?1f:.78f;
                outlined=relicAura.Draw(beacon,c.RelicIcon,c.Target,glow.Tint(ink,(.8f+.2f*glow.Pulse)*power));
            }
            catch(Exception e){
                maskFailed=true;b.Stats.Issue("遗物描边，改用星轨",e);
            }
        }
        if(!outlined || (glowStyle==GlowStyle.Fusion && !glow.Quiet))Orbit(c.Target,ink,z);
    }
}
