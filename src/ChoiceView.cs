using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    Color PickMint=>Mint;
    static readonly Color PickGold=new("FFD279"),PickShadow=new("02161FF2");
    bool FreeOfRail(R r,V area)
    {
        if(!new R(V.Zero,area).Encloses(r)||b.FusionActive&&b.RailFootprint.Intersects(r))return false;
        foreach(var win in b.Windows)if(win.Intersects(r))return false;
        return true;
    }

    void DrawBottle(ActionCue cue,V area,float z)
    {
        var r=cue.Target;
        bool discard=cue.Tone==CueTone.Discard;
        var ink=discard?new Color("FF907A"):new Color("68FFE2");
        float radius=Math.Max(r.Size.X,r.Size.Y)*.54f+2*z;
        for(int i=0;i<4;i++){
            float a=i*MathF.PI/2+.13f;
            HaloArc(r.GetCenter(),radius,a,a+1.31f,ink,z,2.1f);
        }
        if(!cue.Quiet && (discard || !b.FusionActive || !b.Display.HintsOnly)){
            var p=r.GetCenter()+V.Down*radius;
            var chip=new R(Math.Clamp(p.X-46*z,4,area.X-92*z-4),p.Y+10*z,92*z,27*z);
            var rail=b.RailFootprint;
            if(rail.HasArea()&&chip.Grow(3*z).Intersects(rail)){
                float gap=p.X<rail.GetCenter().X?rail.Position.X-chip.Size.X-7*z:rail.End.X+7*z;
                if(Math.Abs(gap-chip.Position.X)<chip.Size.X*.43f)chip.Position=new V(gap,chip.Position.Y);
            }
            if(FreeOfRail(chip.Grow(3*z),area))OptionBadge(chip,cue.Tag,ink,z,!discard);
            else Spark(p,6*z,ink);
        }
        if(targetCue && cue.Enemy is EnemyPoint enemy && enemy.Visible(area)){
            glow=GlowClock.Read(Time.GetTicksMsec(),glowSpeed,b.Display.Level(1,glowLevel),cue.Quiet);
            LockOn(enemy.Center,14*z,z,GoldAim,cue.Quiet);
        }
    }
    void OptionBadge(R badge,string label,Color ink,float z,bool ready=true)
    {
        void Chip(R tile,Color color){
            beaconBox.BgColor=color;beaconBox.SetBorderWidthAll(0);beaconBox.SetCornerRadiusAll((int)(6*z));
            beacon.DrawStyleBox(beaconBox,tile);
        }
        Chip(badge.Grow(2*z),PickShadow);Chip(badge,ink);
        var p=badge.Position+new V(12,14)*z;
        if(ready){
            beacon.DrawLine(p,p+new V(4,4)*z,PickShadow,2.8f*z,true);
            beacon.DrawLine(p+new V(4,4)*z,p+new V(12,-5)*z,PickShadow,2.8f*z,true);
        }else{
            beacon.DrawLine(p+new V(6,-8)*z,p+new V(6,2)*z,PickShadow,3*z,true);
            beacon.DrawCircle(p+new V(6,6)*z,1.8f*z,PickShadow);
        }
        float stretch=Math.Max(.1f,Math.Min((float)beacon.GetWindow().Size.X/beacon.Size.X,
                                           (float)beacon.GetWindow().Size.Y/beacon.Size.Y));
        int px=Math.Max(10,(int)MathF.Round(16*z*stretch));
        var pos=badge.Position*stretch+new V(25*z*stretch,(badge.Size.Y*stretch+heavy.GetAscent(px)-heavy.GetDescent(px))*.5f);
        beacon.DrawSetTransform(V.Zero,0,V.One/stretch);
        beacon.DrawString(heavy,pos.Round(),label,HorizontalAlignment.Center,(badge.Size.X-31*z)*stretch,px,PickShadow);
        beacon.DrawSetTransform(V.Zero);
    }

    void DrawOption(ActionCue cue,V area,float z)
    {
        var ink=PickMint;
        var r=cue.Target;
        if(glowStyle==GlowStyle.Marker && !cue.Quiet){Pointer(r,area,z,ink,false);return;}
        if(glowStyle==GlowStyle.Orbit && r.Size.X<=r.Size.Y*1.25f)Orbit(r,ink,z);
        else Flow(r.GetCenter(),V.Right*r.Size.X,V.Down*r.Size.Y,ink,z);
        if(cue.Quiet || b.FusionActive&&b.Display.HintsOnly)return;
        if(cue.Tone==CueTone.Camp && glowStyle==GlowStyle.Fusion)
        {
            float width=80*z;
            var badge=new R(r.GetCenter().X-width/2,r.Position.Y-36*z,width,27*z);
            if(!FreeOfRail(badge.Grow(3*z),area))return;
            var center=badge.GetCenter()+V.Down*badge.Size.Y*.5f;
            for(int i=-1;i<=1;i+=2)beacon.DrawLine(center+new V(7*i,0)*z,center+V.Down*5*z,ink,3*z,true);
            OptionBadge(badge,cue.Tag,ink,z);
        }
        else if(r.Size.X>r.Size.Y*1.6f)
        {
            // Point from the margin instead of covering an event's title or cost.
            var tip=new V(r.Position.X-6*z,r.GetCenter().Y);
            if(!FreeOfRail(new R(tip-new V(21,14)*z,new V(24,28)*z),area))return;
            for(int d=-1;d<=1;d+=2){
                var tail=tip+new V(-10,10*d)*z;
                beacon.DrawLine(tip,tail,PickShadow,8*z,true);
                beacon.DrawLine(tip,tail,ink,4*z,true);
            }
        }
    }

    void DrawSphere(ActionCue cue,V area,float z,float pulse)
    {
        var mark=cue.Sphere;
        var ink=mark.Switch?PickGold:PickMint;
        var fill=glow.Tint(ink,.11f+.06f*pulse);
        var line=glow.Tint(ink,.68f);
        for(int i=0;i<mark.Count;i++){
            var r=mark.Neighbors[i].Grow(-z);
            if(!r.HasArea())continue;
            if(glowStyle==GlowStyle.Focus){
                float extent=Math.Min(r.Size.X,r.Size.Y);
                beacon.DrawCircle(r.GetCenter(),extent*.36f,fill);
                beacon.DrawArc(r.GetCenter(),extent*.36f,0,MathF.Tau,32,line,z*1.45f,true);
                continue;
            }
            beacon.DrawRect(r,fill);
            beacon.DrawLine(r.Position,new V(r.End.X,r.Position.Y),line,1.5f*z,true);
            beacon.DrawLine(new V(r.End.X,r.Position.Y),r.End,line,1.5f*z,true);
            beacon.DrawLine(r.End,new V(r.Position.X,r.End.Y),line,1.5f*z,true);
            beacon.DrawLine(new V(r.Position.X,r.End.Y),r.Position,line,1.5f*z,true);
        }
        var target=cue.Target;
        var center=target.GetCenter();
        float radius=Math.Min(target.Size.X,target.Size.Y)*.21f;
        LockOn(center,radius,z,ink,glowStyle==GlowStyle.Marker);
        if(glowStyle!=GlowStyle.Marker){
            for(int i=0;i<4;i++){
                var axis=V.Up.Rotated(MathF.PI*.5f*i);
                var a=center+axis*(radius+3*z);
                var b=center+axis*radius*1.95f;
                beacon.DrawLine(a,b,PickShadow,4*z,true);
                beacon.DrawLine(a,b,glow.Tint(ink),1.8f*z,true);
            }
        }
        var tool=mark.Button;
        if(!tool.HasArea() || !FreeOfRail(tool,area))return;
        if(glowStyle==GlowStyle.Focus)tool=ChoiceBloom(cue with{Target=tool},ink).Target;
        if(glowStyle is GlowStyle.Marker or GlowStyle.Focus)Pointer(tool,area,z,ink,false);
        else Flow(tool.GetCenter(),V.Right*tool.Size.X,V.Down*tool.Size.Y,ink,z);
        // The two buttons stack vertically, so label the side rather than
        // covering the neighboring tool or the instruction text below.
        var badge=new R(tool.Position.X-128*z,tool.GetCenter().Y-13.5f*z,109*z,27*z);
        if(FreeOfRail(badge.Grow(4*z),area)&&!badge.Intersects(target.Grow(target.Size.X))){
            if(glowStyle==GlowStyle.Focus)FocusCaption(mark.Prompt,badge,ink,z);
            else OptionBadge(badge,mark.Prompt,ink,z,!mark.Switch);
        }
    }
}
