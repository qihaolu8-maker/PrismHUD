using System;
using System.Collections.Generic;
using Godot;
using RS=Godot.RenderingServer;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD;

// Render only the selected artwork in a transparent pass. This reuses the
// live animated meshes; it never captures the screen, reads back pixels,
// replaces a shared material or creates another game object/animation.
internal sealed class ActorMask
{
    const int Width=704,Height=544;
    const string Code="""
        shader_type canvas_item;
        render_mode blend_add, unshaded;
        uniform vec2 reach;
        varying vec4 ink;
        void vertex() { ink = COLOR; }
        void fragment() {
            float a = texture(TEXTURE, UV).a;
            float near_sum = 0.0;
            float mid_sum = 0.0;
            float far_sum = 0.0;
            float peak = 0.0;
            for (int i=0; i<8; i++) {
                float t = float(i) * 0.78539816;
                vec2 v = vec2(cos(t), sin(t)) * reach;
                float s = texture(TEXTURE, UV + v).a;
                peak = max(peak,s);
                near_sum += s;
                vec2 m = vec2(cos(t+0.39269908), sin(t+0.39269908)) * reach;
                mid_sum += texture(TEXTURE, UV + 2.35 * m).a;
                far_sum += texture(TEXTURE, UV + 4.7 * v).a;
            }
            float rim = (1.0 - a) * smoothstep(0.08, 0.9, peak);
            float bloom = (1.0 - a) * (near_sum * 0.10 + mid_sum * 0.14 + far_sum * 0.056);
            vec2 edge = min(UV,vec2(1.0)-UV);
            float fade = smoothstep(0.0,0.05,min(edge.x,edge.y));
            float strength = min(1.0, rim * 0.83 + bloom + 0.14 * a);
            COLOR = vec4(mix(ink.rgb,vec3(1.0),rim * 0.26), ink.a * strength * fade);
        }
        """;

    readonly List<CanvasItem> marked=new();
    Rid viewport,canvas,surface;
    Shader shader;
    ShaderMaterial material;
    uint bit;
    int childCount;
    R last;
    float lastZoom;

    bool Gather(CanvasItem item)
    {
        if(marked.Count>=384)return false;
        marked.Add(item);
        foreach(var child in item.GetChildren(true)){
            if(child is not CanvasItem art || art is Control or GpuParticles2D or CpuParticles2D ||
               art.TopLevel || art.IsQueuedForDeletion())continue;
            if(!Gather(art))return false;
        }
        return true;
    }

    bool Bind(Control overlay,Node2D body)
    {
        canvas=body.GetCanvas();
        if(!canvas.IsValid || canvas==overlay.GetCanvas() || !Gather(body))return false;
        // Include the ancestor path required for 2D visibility, not its
        // siblings (other enemies, intent widgets, HP bars and background).
        uint free=0x000FF000u;
        CanvasItem current=body;
        while(true){
            Node parent=current.GetParent();
            if(parent==null)break;
            foreach(var other in parent.GetChildren(true))
                if(other is CanvasItem neighbor && !ReferenceEquals(neighbor,current))free&=~neighbor.VisibilityLayer;
            if(current.TopLevel || parent is not CanvasItem ancestor)break;
            if(ancestor is TextureRect or ColorRect or Sprite2D or Panel or CanvasGroup ||
               ancestor.GetCanvas()!=canvas || marked.Count>=448)return false;
            marked.Add(ancestor);
            current=ancestor;
        }
        foreach(var item in marked)free&=~item.VisibilityLayer;
        if(free==0)return false;
        bit=free & (~free+1u);
        childCount=body.GetChildCount(true);
        foreach(var item in marked)item.VisibilityLayer|=bit;
        viewport=RS.ViewportCreate();
        RS.ViewportSetSize(viewport,Width,Height);
        RS.ViewportSetDisable3D(viewport,true);
        RS.ViewportSetTransparentBackground(viewport,true);
        RS.ViewportSetParentViewport(viewport,body.GetViewport().GetViewportRid());
        RS.ViewportSetCanvasCullMask(viewport,bit);
        RS.ViewportAttachCanvas(viewport,canvas);
        RS.ViewportSetUpdateMode(viewport,RS.ViewportUpdateMode.Always);
        shader=new Shader{Code=Code};
        material=new ShaderMaterial{Shader=shader};
        surface=RS.CanvasItemCreate();
        RS.CanvasItemSetParent(surface,overlay.GetCanvasItem());
        RS.CanvasItemSetDrawBehindParent(surface,true);
        RS.CanvasItemSetMaterial(surface,material.GetRid());
        RS.CanvasItemSetDefaultTextureFilter(surface,RS.CanvasItemTextureFilter.Linear);
        RS.ViewportSetActive(viewport,true);
        return true;
    }

    internal bool Show(Control overlay,Node2D body,R hit,Color ink,float zoom)
    {
        if(viewport.IsValid && (body.GetChildCount(true)!=childCount || body.GetCanvas()!=canvas))
            Clear();
        if(!viewport.IsValid && !Bind(overlay,body))return false;
        // Use the hitbox only as a generous camera crop. Arms, flapping wings
        // and the wide roots of the chest can extend past it on every side.
        V span=hit.Size*2.15f+new V(72,72)*zoom;
        var crop=new R(hit.GetCenter()-span*.5f,span);
        var k=new V(Width,Height)/span;
        var camera=new Transform2D(new V(k.X,0),new V(0,k.Y),-crop.Position*k);
        RS.ViewportSetCanvasTransform(viewport,canvas,camera*body.GetCanvasTransform());
        if(crop!=last || zoom!=lastZoom){
            if(span!=last.Size || zoom!=lastZoom)
                material.SetShaderParameter("reach",new V(2.7f,2.7f)*zoom/span);
            RS.CanvasItemClear(surface);
            RS.CanvasItemAddTextureRect(surface,crop,RS.ViewportGetTexture(viewport),false);
            last=crop;lastZoom=zoom;
        }
        RS.CanvasItemSetModulate(surface,ink);
        return true;
    }

    internal void Clear()
    {
        // Remove only our borrowed bit; preserve any simultaneous layer edits.
        if(bit!=0)
            foreach(var item in marked)
                if(GodotObject.IsInstanceValid(item))item.VisibilityLayer&=~bit;
        marked.Clear();bit=0;
        if(surface.IsValid){RS.FreeRid(surface);surface=default;}
        if(viewport.IsValid){
            RS.ViewportSetActive(viewport,false);
            RS.FreeRid(viewport);viewport=default;
        }
        material?.Dispose();shader?.Dispose();material=null;shader=null;
        canvas=default;last=default;
    }
}
