using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    readonly ActorMask actorMask=new();
    Node2D litBody;
    NTreasureButton litChest;
    Color originalTint,writtenTint;
    bool tinted,maskUnavailable,actorFailed;

    void StopActorLight()
    {
        if(litBody==null && litChest==null)return;
        try{
            actorMask.Clear();
            // Don't undo a fade, damage flash or another mod's newer colour.
            if(tinted && GodotObject.IsInstanceValid(litBody) && litBody.Modulate==writtenTint)
                litBody.Modulate=originalTint;
        }catch(Exception e){
            actorFailed=true;b.Stats.Issue("目标光效清理",e);
        }finally{
            litBody=null;litChest=null;tinted=maskUnavailable=false;
        }
    }

    // Called only AFTER the per-frame action/actor checks. Do not aim by
    // enemy name, slot position, HP or the text on the recommendation rail.
    bool LightActor(ActionCue c,V area,float z,ulong now)
    {
        if(actorFailed)return false;
        try{
            Node2D body;
            R target;
            Color hue;
            GlowClock clock;
            NTreasureButton chest=null;
            if(c.Chest){
                chest=(NTreasureButton)c.ChoiceArt;
                // Same scene-unique visual used by NTreasureButton._Ready.
                // Some room layouts keep it beside, not inside, the button.
                body=ReferenceEquals(litChest,chest) && GodotObject.IsInstanceValid(litBody) &&
                    litBody.IsInsideTree() && !litBody.IsQueuedForDeletion()?litBody:chest.GetNodeOrNull<Node2D>("%ChestVisual");
                if(!GodotObject.IsInstanceValid(body))return false;
                target=c.Target;hue=Plasma;clock=glow;
            }else{
                if(!targetCue || c.Tone is not (CueTone.Card or CueTone.Potion) ||
                   c.Enemy is not EnemyPoint enemy || !enemy.Visible(area))return false;
                var unit=enemy.Unit;
                if(!GodotObject.IsInstanceValid(unit)||unit.IsQueuedForDeletion()||!unit.IsVisibleInTree()||
                   enemy.Actor is not {IsEnemy:true,IsAlive:true,IsHittable:true} ||
                   !ReferenceEquals(unit.Entity,enemy.Actor) || !GodotObject.IsInstanceValid(unit.Visuals))return false;
                body=unit.Body;
                if(!GodotObject.IsInstanceValid(body)||!unit.Visuals.IsAncestorOf(body))return false;
                target=enemy.Hitbox;hue=GoldAim;
                clock=GlowClock.Read(now,glowSpeed,b.Display.Level(1,glowLevel),c.Quiet,true);
            }
            if(body.IsQueuedForDeletion() || !body.IsVisibleInTree() || body.Modulate.A<=.05f)return false;
            if(!ReferenceEquals(body,litBody)){
                StopActorLight();
                litBody=body;litChest=chest;
            }
            var ink=clock.Tint(hue,.91f+.24f*clock.Pulse);
            if(!maskUnavailable){
                try{
                    if(actorMask.Show(beacon,body,target,ink,z))return true;
                }catch(Exception e){b.Stats.Issue("动态描边不可用，改为本体提亮",e);}
                actorMask.Clear();
                maskUnavailable=true;
            }
            // Unsupported canvas/skin: brighten only the selected artwork.
            // No hitbox frame, no material replacement, no synthetic hover.
            var color=body.Modulate;
            if(!tinted || color!=writtenTint)originalTint=color;
            var boost=chest!=null?new Color(1.08f,1.48f,1.42f):new Color(1.65f,1.24f,.94f);
            writtenTint=originalTint*Colors.White.Lerp(boost,ink.A);
            body.Modulate=writtenTint;tinted=true;
            return true;
        }catch(ObjectDisposedException){
            // A sprite vanished between the tracked decision and drawing.
            // Release this pass in DrawCue, not every future enemy's glow.
            return false;
        }catch(Exception e){
            actorFailed=true;b.Stats.Issue("本体高光不可用，保留指引",e);
            return false;
        }
    }

    void ChestSign(ActionCue c,V area,float z)
    {
        // The native lid extends above the click area. Keep the compact
        // marker away from the tactical rail; the contour uses no such offset.
        float gap=Math.Min(c.Target.Size.Y*.17f,86*z);
        var lid=c with{Target=c.Target.GrowIndividual(0,gap,0,0)};
        var pose=FocusPose.At(lid,FocusSide.Above,(c.Quiet?.23f:.34f)*z,z);
        if(ClearForFocus(lid,pose.Bounds.Grow(z*2),area)){
            try{if(focusArt.Ready())Emblem(pose,FocusKind.Wings,1,Plasma);}
            catch(Exception e){b.Stats.Issue("开箱图标不可用，保留勾选标识",e);}
        }
        ChoiceSeal(lid,pose,area,z,Plasma);
    }
}
