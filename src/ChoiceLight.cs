using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    ActionCue ChoiceBloom(ActionCue c,Color ink)
    {
        try{
            float power=c.Quiet?.81f:.83f+.22f*glow.Pulse;
            return relicAura.Contour(beacon,c,glow.Tint(ink,power));
        }catch(Exception e){
            relicAura.DisableContour();
            b.Stats.Issue("当前选项轮廓不可用，保留推荐标识",e);
            return c;
        }
    }

    // A check is readable without colour or animation. It sits on the edge,
    // independently of the floating emblem, even if space for that art runs out.
    void ChoiceSeal(ActionCue c,FocusPose? pose,V area,float z,Color ink)
    {
        float r=Math.Min(11*z,Math.Min(c.Horizontal.Length(),c.Vertical.Length())*.17f);
        if(c.Quiet)r*=.85f;
        var x=c.Horizontal;var y=c.Vertical;
        var center=c.Target.GetCenter();
        var preferred=pose?.Pin??c.Lip(1);
        if(c.Tone==CueTone.Camp && pose is FocusPose crest)
            preferred=crest.Point+V.Up.Rotated(crest.Angle)*(66*crest.Size);
        Span<V> points=stackalloc V[]{preferred,center-x*.5f,center+x*.5f,c.Lip(1),c.Lip(-1)};
        foreach(var p in points){
            if(!ClearForFocus(c,new R(p-V.One*(r+2*z),V.One*(2*r+4*z)),area))continue;
            beacon.DrawCircle(p,r*1.50f,glow.Tint(ink,.16f),true,-1,true);
            beacon.DrawCircle(p,r*1.13f,PickShadow,true,-1,true);
            beacon.DrawCircle(p,r*.97f,glow.Tint(ink.Lerp(White,.22f)),true,-1,true);
            var elbow=p+new V(-.13f,.32f)*r;
            beacon.DrawLine(p-new V(.48f,.03f)*r,elbow,PickShadow,.27f*r,true);
            beacon.DrawCircle(elbow,.135f*r,PickShadow);
            beacon.DrawLine(elbow,p+new V(.48f,-.34f)*r,PickShadow,.27f*r,true);
            return;
        }
    }
}
