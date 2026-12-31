using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// A potion can move between slots and a replacement can have the same id.
// Require the local player's instance, a unique real slot and a live model.
internal static class PotionFocus
{
    internal static int Slot(Player p,PotionModel bottle)
    {
        if(p==null||bottle==null||!ReferenceEquals(bottle.Owner,p)||bottle.IsQueued||
           bottle.HasBeenRemovedFromState || !p.CanUseOrRemovePotions || !p.Creature.IsAlive)return -1;
        var slots=p.PotionSlots;
        int found=-1;
        for(int i=0;i<slots.Count;i++){
            if(!ReferenceEquals(slots[i],bottle))continue;
            if(found>=0)return -1;
            found=i;
        }
        return found;
    }

    internal static bool Valid(Player p,Choice choice,out int slot)
    {
        slot=-1;
        if(choice?.A is not PotionModel item || RunManager.Instance.IsPotionUseLocked)return false;
        slot=Slot(p,item);
        if(slot<0)return false;
        if(choice.Kind==ActionKind.DiscardPotion)return choice.B==null;
        if(choice.Kind!=ActionKind.UsePotion || item.Usage is PotionUsage.None or PotionUsage.Automatic ||
           ItemRules.Conflict(p,choice)!=null)return false;
        var target=choice.B as Creature;
        if(choice.B!=null && (target==null || !target.IsAlive ||
           !ReferenceEquals(target.CombatState,p.Creature.CombatState)))return false;
        return item.TargetType switch{
            TargetType.AnyEnemy=>target is {IsEnemy:true,IsHittable:true} && target.CombatState!=null,
            TargetType.Self=>target==null || ReferenceEquals(target,p.Creature),
            TargetType.AnyPlayer=>target==null || !target.IsEnemy,
            TargetType.AnyAlly=>target!=null && !target.IsEnemy && !ReferenceEquals(target,p.Creature),
            _=>target==null
        };
    }

    internal static bool CanAct(Player p,Choice choice,out int slot)
    {
        slot=-1;
        if(!ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)) || !Valid(p,choice,out slot))return false;
        if(choice.Kind==ActionKind.DiscardPotion)return true;
        var item=(PotionModel)choice.A;
        // AllEnemies (e.g. Explosive Ampoule) has no individual target.
        // Only player-directed potions may default to the local player.
        var target=choice.B as Creature;
        if(target==null && item.TargetType is TargetType.Self or TargetType.AnyPlayer)target=p.Creature;
        return item.PassesCustomUsabilityCheck && item.IsValidTarget(target);
    }
}

internal sealed partial class Bridge
{
    NPotionHolder bottleHolder;
    IScreenContext bottleScene;
    Choice bottleChoice;
    int bottleIndex;
    NCreature bottleTarget;
    bool bottleFailed;

    bool ShowPotion(IScreenContext scene)=>scene!=null && Solo && !bottleFailed && Shop==null &&
        Manual.Length==0 && AnalysisEnabled &&
        NGame.Instance?.Transition?.InTransition!=true;

    internal ActionCue? ReadPotion()
    {
        try{
            var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
            if(!ShowPotion(scene))return null;
            var choice=CurrentAdvice();
            if(choice?.A is not PotionModel bottle || choice.Kind is not (ActionKind.UsePotion or ActionKind.DiscardPotion))return null;
            var player=RunSession.TryAdvicePlayer(RunSession.State);
            if(!PotionFocus.Valid(player,choice,out int slot))return null;
            if(!ReferenceEquals(bottleChoice,choice)){
                bottleChoice=choice;bottleScene=scene;
            }
            if(!ReferenceEquals(bottleScene,scene))return null;
            bottleIndex=slot;
            var belt=NRun.Instance?.GlobalUi?.TopBar?.PotionContainer;
            if(!Live(belt) || bottleIndex<0 || bottleIndex>=belt.Holders.Count)return null;
            bottleHolder=belt.Holders[bottleIndex];
            bottleTarget=null;
            if(choice.Kind==ActionKind.UsePotion && bottle.TargetType==TargetType.AnyEnemy &&
               choice.B is Creature target && scene is NCombatRoom room) bottleTarget=room.GetCreatureNode(target);
            bool drop=choice.Kind==ActionKind.DiscardPotion;
            var label=Clean(choice.Label);
            if(!drop && bottle.TargetType==TargetType.AllEnemies){
                if(bottle is FoulPotion)label+=" · 含自己";
                else if(!label.Contains("全体"))label+=" · 全体敌人";
            }
            var hint=new ActionCue(default,(drop?"弃置":"使用")+" · "+(bottleIndex+1),label,
                drop?CueTone.Discard:CueTone.Potion);
            return TrackPotion(hint);
        }
        catch(Exception ex){bottleFailed=true;Stats.Issue("药水定位",ex);return null;}
    }

    ActionCue? TrackPotion(ActionCue hint)
    {
        try{
            var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
            if(!ShowPotion(scene) || !ReferenceEquals(scene,bottleScene))return null;
            var now=CurrentAdvice();
            if(now?.A is not PotionModel bottle || now.Kind!=bottleChoice.Kind ||
               !ReferenceEquals(bottle,bottleChoice.A)||!ReferenceEquals(now.B,bottleChoice.B))return null;
            var p=RunSession.TryAdvicePlayer(RunSession.State);
            if(!PotionFocus.Valid(p,now,out int slot)||slot!=bottleIndex)return null;
            if(PilotGuard.Confirmation.Pending is { } ask &&
               (ask.BottleSlot!=slot || ask.Discard!=(now.Kind==ActionKind.DiscardPotion) ||
                !ReferenceEquals(ask.Screen,scene) || !ReferenceEquals(ask.Actor,p) ||
                !ReferenceEquals(ask.Item,bottle) || !ReferenceEquals(ask.Target,now.B)))return null;
            var belt=NRun.Instance?.GlobalUi?.TopBar?.PotionContainer;
            if(!Live(belt)||bottleIndex>=belt.Holders.Count||!ReferenceEquals(belt.Holders[bottleIndex],bottleHolder)||
                !Live(bottleHolder)||bottleHolder.IsQueuedForDeletion()||!bottleHolder.IsEnabled)return null;
            var sprite=bottleHolder.Potion;
            if(!Live(sprite)||!ReferenceEquals(sprite.Model,bottle))return null;
            var image=sprite.Image;
            var area=Live(image) && image.Size.X>12 && image.Size.Y>12?Bounds(image):Bounds(bottleHolder);
            EnemyPoint? point=null;
            if(bottle.TargetType==TargetType.AnyEnemy && now.Kind==ActionKind.UsePotion){
                if(!Live(bottleTarget)||bottleTarget.IsQueuedForDeletion()||
                   !ReferenceEquals(bottleTarget.Entity,now.B)||!Live(bottleTarget.Hitbox))return null;
                var enemy=bottleTarget.Entity;
                point=new EnemyPoint(Bounds(bottleTarget.Hitbox),default,"#"+enemy.CombatId+"  "+Clean(enemy.Name)){
                    Unit=bottleTarget,Actor=enemy
                };
            }
            bool quiet=TipsOpen() || new Rect2(Vector2.Zero,bottleHolder.Size).HasPoint(bottleHolder.GetLocalMousePosition());
            return hint with{Target=area,ChoiceArt=image,Quiet=quiet,Enemy=point};
        }
        catch(Exception ex){bottleFailed=true;Stats.Issue("跟踪药水",ex);return null;}
    }
}
