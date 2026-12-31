using System;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    readonly FocusArt focusArt=new();
    readonly V[] ellipseLine=new V[49];
    static readonly Color Plasma=new("67FFE6"), Violet=new("D69DFF"),Solar=new("FFC754"),
        Frost=new("8BDFFF"), Fracture=new("FF5F61"),Caution=new("FFAA57");
    static Color LightOf(FocusKind k)=>k switch{
        FocusKind.Orbit=>Violet,FocusKind.Fox=>Frost,FocusKind.Fracture=>Fracture,
        FocusKind.Verify=>Caution,FocusKind.Blade or FocusKind.Hourglass=>Solar,_=>Plasma
    };
    // The primary mark and its target remain authoritative. Later steps
    // are only a preview; never draw a disconnected third step or cover a tip.
    void DrawSequence(ActionCue c,V area,float z)
    {
        var primary=glowStyle==GlowStyle.Focus?PlaceFocus(c,area,z)?.Bounds??default:c.Badge(area,z);
        R previous=default;
        bool Pin(V edge,int number,Color ink){
            V p=edge-V.Down*30*z;
            var r=new R(p-V.One*21*z,V.One*42*z);
            if(!ClearForFocus(c,r,area) || r.Intersects(c.Target) ||
               primary.HasArea() && primary.Grow(z*4).Intersects(r) ||
               previous.HasArea() && previous.Intersects(r))return false;
            previous=r;
            beacon.DrawLine(p+V.Down*13*z,edge-V.Down*3*z,glow.Tint(ink),2*z,true);
            beacon.DrawCircle(p,20*z,glow.Tint(ink,.14f));
            beacon.DrawCircle(p,15*z,new Color("061525"));
            beacon.DrawArc(p,13*z,0,MathF.Tau,40,glow.Tint(ink),2*z,true);
            FocusCaption(number.ToString(),r,ink,z,false);
            return true;
        }
        if(c.Pins.Second is V second && Pin(second,2,Frost) && c.Pins.Third is V third)Pin(third,3,Violet);
    }
    bool ClearForFocus(ActionCue cue,R r,V area)
    {
        if(!FreeOfRail(r,area) || cue.ReadingArea.HasArea() && cue.ReadingArea.Intersects(r))return false;
        return cue.Tone is CueTone.End or CueTone.Check or CueTone.Danger ||
            !b.EndBounds.HasArea() || !r.Intersects(b.EndBounds);
    }
    FocusPose? PlaceFocus(ActionCue cue,V area,float z)
    {
        bool side=cue.Tone==CueTone.Option && cue.Target.Size.X>cue.Target.Size.Y*1.55f ||
            cue.Quiet && cue.Tone is CueTone.End or CueTone.Check or CueTone.Danger;
        float k=FocusPose.Scale(cue,z);
        if(FocusArt.Kind(cue)==FocusKind.Blade)k*=.88f;
        Span<FocusSide> order=stackalloc FocusSide[]{FocusSide.Above,FocusSide.Below,FocusSide.Left,FocusSide.Right};
        if(side){
            order[0]=FocusSide.Left;order[1]=FocusSide.Right;
            order[2]=FocusSide.Above;order[3]=FocusSide.Below;
        }else if(cue.IsPotion){
            order[0]=FocusSide.Below;order[1]=FocusSide.Above;
        }
        foreach(var direction in order){
            // Adjacent hand slots and potion holders are not spare screen space.
            if((cue.Tone==CueTone.Card||cue.IsPotion) && direction is FocusSide.Left or FocusSide.Right)continue;
            for(int i=0;i<3;i++){
                var pose=FocusPose.At(cue,direction,k*(1-.24f*i),z);
                if(ClearForFocus(cue,pose.Bounds.Grow(2*z),area))return pose;
            }
        }
        return null;
    }

    void FocusRing(V p,float radius,float height,float angle,Color color,float w)
    {
        for(int i=0;i<ellipseLine.Length;i++){
            float a=MathF.Tau*i/(ellipseLine.Length-1);
            ellipseLine[i]=p+new V(MathF.Cos(a)*radius,MathF.Sin(a)*height).Rotated(angle);
        }
        beacon.DrawPolyline(ellipseLine,glow.Tint(color),w,true);
    }
    void Emblem(FocusPose pose,FocusKind kind,float age,Color accent)
    {
        float k=pose.Size,angle=pose.Angle,t=glow.Seconds;
        bool active=!glow.Quiet && glowSpeed!=0;
        float wave=active?MathF.Sin(t*MathF.PI*.875f):0;
        Color ink=glow.Tint(Colors.White);
        V At(float x,float y)=>pose.Point+(new V(x,y)*k).Rotated(angle);
        // Transparent moving layers, all transformed around the card's local top.
        try{
            switch(kind){
                case FocusKind.Wings:
                    focusArt.Plate(beacon,pose,1,ink,54,0,1+.045f*wave,1+.18f*wave,2*wave);
                    focusArt.Plate(beacon,pose,0,ink,54,0,1,1,2*wave);
                    break;
                case FocusKind.Orbit:
                    float tilt=wave*.105f;
                    focusArt.Plate(beacon,pose,2,ink,67,tilt);
                    focusArt.Plate(beacon,pose,3,ink,67,0,1,1,2*wave);
                    focusArt.Plate(beacon,pose,4,ink,67,tilt);
                    break;
                case FocusKind.Blade:
                    float landing=active?Math.Max(0,1-age/.18f):0;
                    focusArt.Plate(beacon,pose,5,ink,65,0,1,1,landing*landing*16+wave*1.3f);
                    break;
                case FocusKind.Fox:
                    focusArt.Plate(beacon,pose,6,ink,61,0,1+.065f*wave,1+.14f*wave,3*wave);
                    focusArt.Plate(beacon,pose,7,ink,61,.042f*wave,1,1,2*wave);
                    break;
                case FocusKind.Hourglass:
                    focusArt.Plate(beacon,pose,9,ink,63,0,1,1,2*wave);break;
                case FocusKind.Fracture:
                    focusArt.Plate(beacon,pose,10,ink,63,0,1+.025f*wave,1+.025f*wave);break;
                case FocusKind.Verify:
                    focusArt.Plate(beacon,pose,11,ink,66,0,1,1,wave);break;
            }
            var spark=pose with{Point=pose.Pin};
            focusArt.Plate(beacon,spark,8,glow.Tint(accent,.71f+.13f*wave),72,0,.65f,.52f,-72);
        }finally{beacon.DrawSetTransform(V.Zero);}

        if(kind==FocusKind.Hourglass || kind==FocusKind.Blade){
            for(int i=0;i<2;i++){
                float r=active?(glow.Cycle(kind==FocusKind.Blade?1.5f:2.4f)+.5f*i)%1:.26f+i*.45f;
                var ring=accent;ring.A=kind==FocusKind.Hourglass?.22f+.76f*r:.85f*(1-r);
                float radius=kind==FocusKind.Hourglass?135-102*r:30+93*r;
                FocusRing(At(0,-10),radius*k,radius*k*.125f,angle,ring,Math.Max(1,k*1.9f));
            }
        }
        if(!active)return;
        if(kind==FocusKind.Orbit){
            for(int i=0;i<2;i++){
                float a=i==0?-glow.Cycle(4)*MathF.Tau:glow.Cycle(3.2f)*MathF.Tau+2.9f;
                var spot=new V(MathF.Cos(a)*(i==0?122:82),MathF.Sin(a)*(i==0?24:21))
                    .Rotated(i*.68f-.31f+.105f*wave);
                Spark(At(spot.X,spot.Y-67),9*k,accent);
            }
        }else if(kind==FocusKind.Fox || kind==FocusKind.Wings){
            for(int i=-1;i<=1;i+=2){
                float u=glow.Cycle(2.4f);
                Spark(At(i*(37+80*u),kind==FocusKind.Wings?-64-25*u:-44-26*u*u),k*(5+4*glow.Pulse),White);
            }
        }
        // A bounded amount of ambient motion, not a particle node per cue.
        for(int i=0;i<10;i++){
            float u=(glow.Cycle(2)+(i*.317f))%1;
            float side=i%2==0?1:-1;
            var tint=accent;tint.A=.78f*MathF.Sin(MathF.PI*u);
            float x=side*(27+(i*37%63)+u*17);
            var p=At(x,-16-(kind==FocusKind.Blade?1-u:u)*(57+i%4*17));
            if(kind==FocusKind.Fracture){
                var q=At(side*(63+u*63),-48-i%3*23+u*u*18);
                beacon.DrawLine(q,q+new V(side*10,-7).Rotated(angle)*k,glow.Tint(tint),3*k,true);
            }else if(kind==FocusKind.Blade)
                beacon.DrawLine(p,p+new V(0,-12*k).Rotated(angle),glow.Tint(tint),1.4f*k,true);
            else beacon.DrawCircle(p,(i%3==0?2.15f:1.4f)*k,glow.Tint(tint));
        }
    }

    // Text for safety, slot disambiguation, or the classic panel. No local
    // nameplate in fused mode: the fixed rail already identifies the card.
    void FocusCaption(string text,R box,Color ink,float z,bool outline=true)
    {
        float scale=Math.Max(.1f,BaseZoom((V)beacon.GetWindow().Size)/BaseZoom(beacon.Size));
        int px=Math.Max(10,(int)MathF.Round(16*z*scale));
        float width=box.Size.X*scale;
        var pt=new V(box.Position.X*scale,box.GetCenter().Y*scale+(heavy.GetAscent(px)-heavy.GetDescent(px))*.5f).Round();
        beacon.DrawSetTransform(V.Zero,0,V.One/scale);
        if(outline)beacon.DrawStringOutline(heavy,pt,text,HorizontalAlignment.Center,width,px,
            Math.Max(2,(int)MathF.Round(3*z*scale)),PickShadow);
        beacon.DrawString(heavy,pt,text,HorizontalAlignment.Center,width,px,ink);
        beacon.DrawSetTransform(V.Zero);
    }
    void DrawFocus(ActionCue c,V area,float z,ulong now)
    {
        var kind=FocusArt.Kind(c);
        Color accent=LightOf(kind);
        if(c.Tone==CueTone.RulePick)accent=HaloGold;
        if(c.ChoiceLight)c=ChoiceBloom(c,accent);
        var pose=PlaceFocus(c,area,z);
        // Fit the rest-site label beside the crest, as a single centred
        // unit. A second line above it would touch the native room title.
        if(c.Tone==CueTone.Camp && !c.Quiet && (!b.FusionActive||!b.Display.HintsOnly)
            && pose is FocusPose {Side:FocusSide.Above} camp){
            V shift=new(-22*z,0);
            var unit=camp.Bounds.GrowIndividual(22*z,0,22*z,0);
            if(unit.Size.X<=c.Target.Size.X && ClearForFocus(c,unit.Grow(2*z),area)){
                pose=camp with{Point=camp.Point+shift,Pin=camp.Pin+shift,Bounds=new R(camp.Bounds.Position+shift,camp.Bounds.Size)};
                FocusCaption(c.Tag,new R(unit.End.X-44*z,camp.Point.Y-66*camp.Size-12*z,44*z,24*z),accent,z);
            }
        }
        bool loaded=false;
        if(pose.HasValue){
            try{loaded=focusArt.Ready();}
            catch(Exception e){b.Stats.Issue("无框贴图不可用，改用星点",e);}
        }
        if(loaded)Emblem(pose.Value,kind,now>=switchedAt?(now-switchedAt)*.001f:1,accent);
        else {
            V p=pose?.Pin??c.Lip(1)-V.Down*6*z;
            if(ClearForFocus(c,new R(p-V.One*6*z,V.One*12*z),area))Spark(p,8*z,accent);
        }
        // A bottle already has a use/discard emblem. In particular a red
        // discard warning must never carry a friendly confirmation check.
        if(c.ChoiceLight && !c.IsPotion)ChoiceSeal(c,pose,area,z,accent);
        if(!c.Quiet && pose is FocusPose stamp){
            string label=c.Tone switch{
                CueTone.Danger or CueTone.Check=>c.Label,
                CueTone.Discard=>c.Tag,
                CueTone.Potion when !b.FusionActive||!b.Display.HintsOnly=>c.Tag,
                CueTone.End when !b.FusionActive=>"结束回合",
                _ when !b.FusionActive && (c.Tone==CueTone.Card||c.Shopping)=>c.Label,
                _=>null
            };
            if(!string.IsNullOrEmpty(label)){
                float w=(c.IsPotion?86:Math.Clamp(label.Length*19+18,72,360))*z;
                float y=stamp.Side==FocusSide.Below?stamp.Bounds.End.Y+2*z:stamp.Bounds.Position.Y-28*z;
                var tag=new R(Math.Clamp(stamp.Bounds.GetCenter().X-w/2,0,Math.Max(0,area.X-w)),y,w,24*z);
                if(c.IsPotion && b.FusionActive && b.RailFootprint.Intersects(tag.Grow(3*z))){
                    var bar=b.RailFootprint;
                    float x=stamp.Pin.X<bar.GetCenter().X?bar.Position.X-w-5*z:bar.End.X+5*z;
                    if(Math.Abs(x-tag.Position.X)<.32f*w)tag.Position=new(x,y);
                }
                if(ClearForFocus(c,tag.Grow(2*z),area))FocusCaption(label,tag,accent,z);
            }
        }
        if(!targetCue || c.Enemy is not EnemyPoint enemy || !enemy.Visible(area))return;
        glow=GlowClock.Read(now,glowSpeed,b.Display.Level(1,glowLevel),c.Quiet,true);
        if(c.IsPotion){LockOn(enemy.Center,14*z,z,GoldAim,c.Quiet);return;}
        if(c.Tone!=CueTone.Card)return;
        var box=pose?.Bounds??c.Target;
        var targetTag=DrawAim(enemy,box,z,c.Quiet||!loaded,glow.Pulse,accent);
        if(!b.FusionActive && targetTag.HasArea() && ClearForFocus(c,targetTag,area))
            FocusCaption(enemy.Caption,targetTag,GoldAim,z);
    }
}
