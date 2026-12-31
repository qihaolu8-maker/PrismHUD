using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

// Geometry is relative to the first visible layer. Moving, turning or zooming
// the whole object therefore changes only the final draw transform.
internal sealed partial class RelicAura
{
    readonly record struct Skin(Texture2D Texture,V Size,R Region,Vector4 Margins,Transform2D Pose,bool Hollow)
    {
        internal bool Same(Skin b)=>ReferenceEquals(Texture,b.Texture) && Size==b.Size &&
            Region==b.Region && Margins==b.Margins && Hollow==b.Hollow &&
            Pose.Origin.DistanceSquaredTo(b.Pose.Origin)<.04f &&
            ((Pose.X-b.Pose.X)*Size.X).LengthSquared()<.04f &&
            ((Pose.Y-b.Pose.Y)*Size.Y).LengthSquared()<.04f;
    }
    sealed class Part(Node node,Alpha alpha)
    {
        internal readonly Node Node=node;
        internal readonly Alpha Pixels=alpha;
        internal Skin Layout;
    }
    readonly List<Part> parts=new();
    Control owner;
    ImageTexture outline;
    R litBox,artBox;
    bool failed;

    void ClearContour()
    {
        outline?.Dispose();outline=null;
        owner=null;parts.Clear();failed=false;
    }

    // Only examine artwork owned by the already matched option. Never pick
    // the closest image on screen, a translated name, or a sibling's icon.
    void Bind(Node node)
    {
        if(node==null)return;
        if(node is TextureRect or NinePatchRect or Sprite2D){
            parts.Add(new Part(node,parts.Count==0?primary:new Alpha()));
            return;
        }
        Node Field(string key)=>node.GetType().GetField(key,
            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)?.GetValue(node) as Node;
        switch(node.GetType().Name){
            case "NMerchantCard":Bind(Field("_cardNode"));return;
            case "NMerchantCardRemoval":Bind(Field("_removalVisual"));return;
            case "NMerchantPotion":Bind(Field("_potionNode"));return;
            case "NMerchantRelic":Bind(Field("_relicNode"));return;
            case "NPotion":Bind(Field("<Image>k__BackingField"));return;
            case "NRelic":Bind(Field("<Icon>k__BackingField"));return;
            case "NBlitzMerchantSlot":case "NNormalMapPoint":case "NAncientMapPoint":
            case "NRestSiteButton":Bind(Field("_icon"));return;
            case "NEventOptionButton":case "NCardRewardAlternativeButton":case "NChoiceSelectionSkipButton":
                Bind(Field("_image"));return;
            case "NRewardButton":Bind(Field("_background"));return;
            case "NProceedButton":case "NBackButton":case "NConfirmButton":Bind(Field("_buttonImage"));return;
            case "NCard":
                foreach(string key in new[]{"_frame","_portraitBorder","_banner","_ancientBorder",
                    "_energyIcon","_unplayableEnergyIcon","_starIcon","_unplayableStarIcon"})
                    Bind(Field(key));
                return;
            case "NCardBundle":
                foreach(var child in node.FindChildren("*","",true,false))
                    if(child.GetType().Name=="NCard")Bind(child);
                return;
        }
        // Some button skins expose a container instead of the background.
        // A unique visible backing image is required; shadows are not a mask.
        if(node is not Control button)return;
        Control only=null;
        foreach(var child in button.FindChildren("*","",true,false)){
            if(child is not Control art || art is not (TextureRect or NinePatchRect) ||
               !art.IsVisibleInTree() || art.Size.X<button.Size.X*.65f || art.Size.Y<button.Size.Y*.55f)continue;
            var name=art.Name.ToString();
            if(name.Contains("Outline",StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Shadow",StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Glow",StringComparison.OrdinalIgnoreCase))continue;
            if(only!=null)return;
            only=art;
        }
        if(only!=null)Bind(only);
    }

    static Skin Sample(Node node)
    {
        if(!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())return default;
        Texture2D tex;
        Transform2D pose;
        V size,offset=V.Zero;
        R region=default;
        Vector4 margins=default;
        bool flipX=false,flipY=false,hollow=false;
        if(node is not Sprite2D && node is Control c && c.IsVisibleInTree() && c.Modulate.A>.05f){
            pose=c.GetGlobalTransformWithCanvas();size=c.Size;
            if(c is NinePatchRect patch){
                tex=patch.Texture;region=patch.RegionRect;hollow=!patch.DrawCenter;
                if(patch.AxisStretchHorizontal!=NinePatchRect.AxisStretchMode.Stretch ||
                   patch.AxisStretchVertical!=NinePatchRect.AxisStretchMode.Stretch)return default;
                margins=new(patch.PatchMarginLeft,patch.PatchMarginTop,patch.PatchMarginRight,patch.PatchMarginBottom);
            }else if(c is TextureRect t && GodotObject.IsInstanceValid(t.Texture)){
                tex=t.Texture;flipX=t.FlipH;flipY=t.FlipV;
                if(tex.GetWidth()<1 || tex.GetHeight()<1 || size.X<=0 || size.Y<=0)return default;
                V natural=tex.GetSize(),ratio=size/natural;
                switch(t.StretchMode){
                    case TextureRect.StretchModeEnum.Tile:return default;
                    case TextureRect.StretchModeEnum.Keep: size=natural;break;
                    case TextureRect.StretchModeEnum.KeepCentered:offset=(size-natural)/2;size=natural;break;
                    case TextureRect.StretchModeEnum.KeepAspect:
                    case TextureRect.StretchModeEnum.KeepAspectCentered:
                        size=natural*Math.Min(ratio.X,ratio.Y);
                        if(t.StretchMode==TextureRect.StretchModeEnum.KeepAspectCentered)offset=(c.Size-size)/2;
                        break;
                    case TextureRect.StretchModeEnum.KeepAspectCovered:
                        V crop=size/Math.Max(ratio.X,ratio.Y);region=new R((natural-crop)/2,crop);break;
                }
            }else return default;
        }else if(node is Sprite2D s && s.IsVisibleInTree() && s.Modulate.A>.05f){
            pose=s.GetGlobalTransformWithCanvas();
            var box=s.GetRect();size=box.Size;offset=box.Position;
            region=new R((s.RegionEnabled?s.RegionRect.Position:V.Zero)+(V)s.FrameCoords*size,size);
            flipX=s.FlipH;flipY=s.FlipV;tex=s.Texture;
        }else return default;
        if(!GodotObject.IsInstanceValid(tex)||size.X<=0||size.Y<=0 ||
           tex.GetWidth()<1||tex.GetHeight()<1||Math.Abs(pose.Determinant())<.000001f)return default;
        if(!region.HasArea())region=new R(V.Zero,tex.GetSize());
        if(flipX)offset.X+=size.X;
        if(flipY)offset.Y+=size.Y;
        pose=new Transform2D(flipX?-pose.X:pose.X,flipY?-pose.Y:pose.Y,pose*offset);
        // A resized ordinary texture is still the same shape. Move its scale
        // into the matrix instead of rasterizing it again during hover tweens.
        if(node is TextureRect){
            pose=new Transform2D(pose.X*(size.X/region.Size.X),pose.Y*(size.Y/region.Size.Y),pose.Origin);
            size=region.Size;
        }
        return new Skin(tex,size,region,margins,pose,hollow);
    }

    // Nine-patch corners keep their original pixel dimensions. Stretching
    // the entire texture would move the bevels on long event buttons.
    static float Axis(float x,float size,float src,float lo,float hi)
        =>x<lo?x:x>=size-hi?src-(size-x):lo+(x-lo)*(src-lo-hi)/(size-lo-hi);

    void Bake()
    {
        outline?.Dispose();outline=null;
        R combined=default;
        using var sheet=new Sheet();
        foreach(var part in parts){
            var s=part.Layout;
            if(s.Texture==null)continue;
            if(!part.Pixels.Read(s.Texture,512,sheet))return;
            R rect=s.Pose*new R(V.Zero,s.Size);
            combined=combined.HasArea()?combined.Merge(rect):rect;
        }
        if(!combined.HasArea())return;
        V dims=combined.Size;
        float scale=Math.Min(720f/Math.Max(dims.X,dims.Y),220f/Math.Min(dims.X,dims.Y));
        int w=(int)MathF.Round(dims.X*scale),h=(int)MathF.Round(dims.Y*scale);
        if(w<8||h<8)return;
        var alpha=new byte[w*h];
        V step=dims/new V(w,h);
        int left=w,right=-1,top=h,bottom=-1,occupied=0;
        foreach(var part in parts){
            var s=part.Layout;
            if(s.Texture==null)continue;
            var inv=s.Pose.AffineInverse();
            var a=part.Pixels;var m=s.Margins;
            V ratio=new V(a.W,a.H)/s.Texture.GetSize();
            if(m.X+m.Z>s.Size.X || m.Y+m.W>s.Size.Y)return;
            for(int y=0;y<h;y++){
                V pos=inv*(combined.Position+step*new V(.5f,y+.5f));
                for(int x=0;x<w;x++,pos+=inv.X*step.X){
                    if(pos.X<0||pos.Y<0||pos.X>=s.Size.X||pos.Y>=s.Size.Y)continue;
                    if(s.Hollow&&pos.X>=m.X&&pos.X<s.Size.X-m.Z&&pos.Y>=m.Y&&pos.Y<s.Size.Y-m.W)continue;
                    int u=(int)((s.Region.Position.X+Axis(pos.X,s.Size.X,s.Region.Size.X,m.X,m.Z))*ratio.X);
                    int v=(int)((s.Region.Position.Y+Axis(pos.Y,s.Size.Y,s.Region.Size.Y,m.Y,m.W))*ratio.Y);
                    if((uint)u>=a.W || (uint)v>=a.H)continue;
                    byte coverage=a.Data[v*a.W+u];
                    ref byte pixel=ref alpha[y*w+x];
                    bool added=pixel<104 && coverage>=104;
                    pixel=Math.Max(pixel,coverage);
                    if(!added)continue;
                    occupied++;
                    left=Math.Min(left,x);right=Math.Max(right,x);
                    top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                }
            }
        }
        if(right<=left || bottom<=top)return;
        // Even a texture with transparent padding can be a solid quad.
        // No silhouette is better than an artificial rectangular frame.
        if(occupied==(right-left+1)*(bottom-top+1))return;
        artBox=new R(combined.Position+step*new V(left,top),step*new V(right-left+1,bottom-top+1));
        int pad=Math.Max(4,(int)MathF.Ceiling(Math.Min(right-left+1,bottom-top+1)*.175f));
        var bytes=Build(alpha,w,h,pad,alphaOnly:true,exterior:true);
        if(bytes==null)return;
        litBox=new R(combined.Position-step*pad,combined.Size+step*(2*pad));
        using var img=Image.CreateFromData(w+pad*2,h+pad*2,false,Image.Format.Rgba8,bytes);
        img.GenerateMipmaps();
        outline=ImageTexture.CreateFromImage(img);
    }

    internal ActionCue Contour(Control layer,ActionCue cue,Color ink)
    {
        if(!ReferenceEquals(owner,cue.ChoiceArt)){
            ClearContour();owner=cue.ChoiceArt;
            if(GodotObject.IsInstanceValid(owner))Bind(owner);
        }
        if(failed || parts.Count==0 || !GodotObject.IsInstanceValid(owner))return cue;
        Transform2D world=default,inv=default;
        bool active=false,dirty=false;
        foreach(var part in parts){
            if(!GodotObject.IsInstanceValid(part.Node) ||
               (!ReferenceEquals(part.Node,owner) && !owner.IsAncestorOf(part.Node)))return cue;
            var s=Sample(part.Node);
            if(s.Texture!=null){
                if(!active){world=s.Pose;inv=world.AffineInverse();active=true;}
                s=s with{Pose=inv*s.Pose};
            }
            if(!s.Same(part.Layout)){part.Layout=s;dirty=true;}
        }
        if(!active)return cue;
        if(dirty)Bake();
        if(outline==null)return cue;
        var mark=cue.At(new Transform2D(world.X,world.Y,world*artBox.Position),artBox.Size);
        // A flipped texture should not flip the lettering or the crest.
        if(mark.Down.Y<0)mark=mark with{Down=-mark.Down};
        if(mark.Across.X<0)mark=mark with{Across=-mark.Across};
        if(!mark.OnScreen(layer.Size) || !mark.Target.Intersects(cue.Target))return cue;
        if(cue.Shopping && !RoundItem(cue) && mark.Target.Size.Y<cue.Target.Size.Y*.42f)return cue;
        try{
            layer.DrawSetTransformMatrix(world);
            layer.DrawTextureRect(outline,litBox,false,ink);
        }finally{layer.DrawSetTransform(V.Zero);}
        return mark;
    }
    internal void DisableContour(){failed=true;}
    static bool RoundItem(ActionCue c)=>c.Mark==FocusKind.Fox || c.Removal;
}
