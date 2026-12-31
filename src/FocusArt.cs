using System;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal enum FocusKind { Auto,Wings,Orbit,Blade,Fox,Hourglass,Fracture,Verify }
internal enum FocusSide { Above,Below,Left,Right }

// Point is the artwork's local origin, Pin is the actual edge of the control.
// Rotation comes from the live card axes, not its axis-aligned bounding box.
internal readonly record struct FocusPose(V Point,V Pin,float Angle,float Size,R Bounds,FocusSide Side)
{
    internal static FocusPose At(ActionCue cue,FocusSide side,float size,float z)
    {
        V x=cue.Horizontal,y=cue.Vertical,half=side switch{
            FocusSide.Left=>x/2,FocusSide.Right=>-x/2,FocusSide.Below=>-y/2,_=>y/2};
        float height=cue.IsPotion?138:158;
        V normal=half.Normalized();
        V pin=cue.Target.GetCenter()-half-normal*4*z;
        if(side is FocusSide.Left or FocusSide.Right && FocusArt.Kind(cue)!=FocusKind.Wings){
            // Hourglasses, masks and punctuation must remain upright when a
            // native button tooltip occupies the area directly above them.
            V position=pin-normal*(145*size)+V.Down*(height*.5f*size);
            return new(position,pin,0,size,new R(position-new V(145,height)*size,new V(290,height)*size),side);
        }
        // At the top potion belt the mask stays upright underneath the bottle.
        V axis=side==FocusSide.Below?-normal:normal;
        V origin=side==FocusSide.Below?pin+axis*(height*size):pin;
        float theta=axis.Angle()-MathF.PI/2;
        V center=origin-axis*(height*size*.5f);
        var halfSpan=(axis.Orthogonal().Abs()*145+axis.Abs()*(height*.5f))*size;
        return new(origin,pin,theta,size,new R(center-halfSpan,halfSpan*2),side);
    }
    internal static float Scale(ActionCue cue,float z)
    {
        float w=cue.Horizontal.Length(),h=cue.Vertical.Length();
        float k=cue.Tone switch{
            CueTone.Card when cue.HandCount>0 || cue.HandSlot>0 =>
                Math.Clamp(w/(233*z),.46f,.80f)*Math.Clamp(1f-.095f*(cue.HandCount-6),.59f,1),
            CueTone.Card=>.36f,
            CueTone.Potion or CueTone.Discard=>Math.Clamp(w/(162*z),.18f,.29f),
            CueTone.End or CueTone.Check or CueTone.Danger=>.56f,
            CueTone.Camp=>.215f,
            CueTone.Option when w>h*1.55f=>Math.Clamp(h/(278*z),.18f,.40f),
            CueTone.Option=>Math.Clamp(w/(240*z),.20f,.49f),
            CueTone.Relic or CueTone.RulePick=>Math.Clamp(w/(315*z),.24f,.42f),
            _=>Math.Clamp(w/(300*z),.26f,.48f)
        };
        return k*z*(cue.Quiet?.62f:1);
    }
}

// One atlas per View. The 12 original transparent layers are embedded in
// PrismHUD.dll and uploaded once; draws never sample the game's card artwork.
internal sealed class FocusArt:IDisposable
{
    ImageTexture atlas;
    bool unavailable;
    internal static FocusKind For(object model)=>model switch{
        PotionModel or RelicModel or PotionReward or RelicReward=>FocusKind.Fox,
        BlitzMerchantEntry entry when entry.MerchantEntryType.ToString() is "Potions" or "Relic" or "TwoRelics"=>FocusKind.Fox,
        CardModel {Type:CardType.Attack}=>FocusKind.Blade,
        CardModel {Type:CardType.Power}=>FocusKind.Orbit,
        CardModel {Type:CardType.Skill}=>FocusKind.Wings,
        _=>FocusKind.Auto
    };
    internal static FocusKind Kind(ActionCue cue)=>cue.Tone switch{
        CueTone.Danger or CueTone.Discard=>FocusKind.Fracture,
        CueTone.Check=>FocusKind.Verify,
        CueTone.End=>FocusKind.Hourglass,
        CueTone.Relic or CueTone.RulePick or CueTone.Potion=>FocusKind.Fox,
        _ when cue.Mark!=FocusKind.Auto=>cue.Mark,
        _ when cue.Enemy!=null=>FocusKind.Blade,
        _=>FocusKind.Wings
    };
    internal bool Ready()
    {
        if(unavailable)return false;
        if(atlas!=null)return true;
        unavailable=true;
        using var stream=typeof(FocusArt).Assembly.GetManifestResourceStream("PrismHUD.focus-e.png")
            ?? throw new InvalidDataException("Missing focus atlas");
        var bytes=new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        using var img=new Image();
        if(img.LoadPngFromBuffer(bytes)!=Error.Ok || img.GetWidth()!=1824 || img.GetHeight()!=1472)
            throw new InvalidDataException("Invalid focus atlas");
        img.GenerateMipmaps();
        atlas=ImageTexture.CreateFromImage(img);
        unavailable=false;return true;
    }
    public void Dispose(){atlas?.Dispose();atlas=null;}

    internal void Plate(Control surface,FocusPose pose,int index,Color ink,float pivot=0,
        float tilt=0,float sx=1,float sy=1,float lift=0)
    {
        var at=pose.Point+new V(0,(-pivot-lift)*pose.Size).Rotated(pose.Angle);
        surface.DrawSetTransform(at,pose.Angle+tilt,new V(sx,sy)*pose.Size);
        surface.DrawTextureRectRegion(atlas,new R(-152,-164+pivot,304,184),
            new R((index%3)*608,(index/3)*368,608,368),ink);
    }
}
