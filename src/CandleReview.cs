using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    ReadPoint candleAt;
    bool candleManual,blockedBottle;
    Action clearCandle;
    object candleVisuals;
    internal bool CandleCost,CandleReviewing;

    internal void BindCandleClear(MethodInfo clear){
        candleVisuals=Value(controller,"visuals");
        clearCandle=clear.CreateDelegate<Action>(candleVisuals);
    }
    internal void ResetCandleMenu(){candleAt=default;candleManual=blockedBottle=false;}
    internal void NoteCandleMenu(ReadPoint point,bool manual){
        candleAt=point;candleManual=manual;
    }

    // The advisor draws after Apply, even on a refused move. Show(null)
    // may retain a dragged card, so clear its stale overlay explicitly.
    internal void DropCandleGlow(object source)
    {
        if(clearCandle==null || !ReferenceEquals(source,candleVisuals))return;
        try{
            if(Value(source,"previous") is not Choice {Kind:ActionKind.PlayCard or ActionKind.UsePotion} choice ||
               RunSession.State is not { } run || RunSession.TryAdvicePlayer(run) is not { } player)return;
            bool bottle=FoulGuard.Fatal(player,choice);
            if(!bottle && !CandleGuard.Fatal(player,choice))return;
            var at=PilotGuard.Sample(player);
            if(!candleAt.Same(at))NoteCandleMenu(at,false);
            blockedBottle=bottle;
            clearCandle();
        }catch(Exception e){
            clearCandle=null;
            Stats.Issue("清理旧自伤标记失败",e);
        }
    }

    // Do not resurrect a lethal row via the label-only fallback, previous
    // model scores, the comparison pane or a frame from before HP changed.
    bool ShowCandleReview()
    {
        if(!Solo || !InCombat || RunSession.State is not { } run ||
           RunSession.TryAdvicePlayer(run) is not { } player || player.Creature?.CurrentHp is not >0)return false;
        // Most battles never involve a self-hit potion. Skip a second read of the
        // advisor score receipt unless a dangerous item can actually be involved.
        if(player.Creature.CurrentHp!=1 && !blockedBottle && !HasFoulPotion(player))return false;
        var point=PilotGuard.Sample(player);
        if(point.Screen is not NCombatRoom)return false;
        var decision=PilotGuard.Watch.Peek(point) as Decision;
        if(decision!=null && decision.Kind!=DecisionKind.Combat)return false;
        var visuals=Value(controller,"visuals");
        var raw=Value(visuals,"previous") as Choice;
        bool bottle=FoulGuard.Fatal(player,raw);
        bool obsolete=bottle || CandleGuard.Fatal(player,raw);
        if(obsolete)DropCandleGlow(visuals);
        bottle=bottle || FoulGuard.Fatal(player,Lead) || FoulGuard.Fatal(player,RunnerUp);
        bool marked=candleAt.Same(point) && (blockedBottle || player.Creature.CurrentHp==1);
        if(!marked && !obsolete && !bottle && !CandleGuard.Fatal(player,Lead) && !CandleGuard.Fatal(player,RunnerUp)){
            if(Value(controller,"lastKey") is not object key || Value(key,"Kind") is not DecisionKind.Combat ||
               !ReferenceEquals(Value(key,"Run"),run) || Value(key,"Targets") is not List<Choice> targets)return false;
            bottle=targets.Exists(c=>FoulGuard.Fatal(player,c));
            if(!bottle && !targets.Exists(c=>CandleGuard.Fatal(player,c)))return false;
        }
        bottle|=marked && blockedBottle;

        // Keep only a fresh surviving choice. The removed option's numerical
        // score must never be assigned to a different card or target.
        var pick=!(marked && candleManual) && !Thinking && !AwaitingScreen && !PulseRefreshing &&
            CandleGuard.Current(player,decision,raw) && ReferenceEquals(raw,CurrentAdvice())?raw:null;
        Lead=pick;RunnerUp=null;Win=null;ShowWin=false;
        scoresSeen=null;previous=previousOthers=null;PlanHint="";
        Rows.Clear();
        CandleCost=true;
        CandleReviewing=pick==null;
        if(pick!=null){
            Rows.Add(new Row(Clean(pick.Label),null));
            if(Paused.Length==0)Paused=bottle?FoulGuard.Stop:CandleGuard.Warning;
            ReadBottleWarning(Time.GetTicksMsec());
        }else{
            ClearSequence();
            if(marked && candleManual && Signal.Light!=PilotLight.Intervention)
                Signal=new(PilotLight.Intervention,"请手选");
            Rows.Add(new Row(marked && candleManual?"请手动决定下一步":"正在重新核对出牌",null));
            Paused=bottle?FoulGuard.Stop:CandleGuard.Stop;
        }
        return true;
    }

    static bool HasFoulPotion(Player player){
        foreach(var item in player.PotionSlots)
            if(item is FoulPotion)return true;
        return false;
    }
}
