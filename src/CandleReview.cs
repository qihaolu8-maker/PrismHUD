using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    ReadPoint candleAt;
    bool candleManual;
    Action clearCandle;
    object candleVisuals;
    internal bool CandleCost,CandleReviewing;

    internal void BindCandleClear(MethodInfo clear){
        candleVisuals=Value(controller,"visuals");
        clearCandle=clear.CreateDelegate<Action>(candleVisuals);
    }
    internal void ResetCandleMenu(){candleAt=default;candleManual=false;}
    internal void NoteCandleMenu(ReadPoint point,bool manual){
        candleAt=point;candleManual=manual;
    }

    // The advisor draws after Apply, even on a refused move. Show(null)
    // may retain a dragged card, so clear its stale overlay explicitly.
    internal void DropCandleGlow(object source)
    {
        if(clearCandle==null || !ReferenceEquals(source,candleVisuals))return;
        try{
            if(Value(source,"previous") is not Choice {Kind:ActionKind.PlayCard} choice ||
               RunSession.State is not { } run || RunSession.TryAdvicePlayer(run) is not { } player ||
               !CandleGuard.Fatal(player,choice))return;
            var at=PilotGuard.Sample(player);
            if(!candleAt.Same(at))NoteCandleMenu(at,false);
            clearCandle();
        }catch(Exception e){
            clearCandle=null;
            Stats.Issue("清理旧诅咒标记失败",e);
        }
    }

    // Do not resurrect a lethal row via the label-only fallback, previous
    // model scores, the comparison pane or a frame from before HP changed.
    bool ShowCandleReview()
    {
        if(!Solo || !InCombat || RunSession.State is not { } run ||
           RunSession.TryAdvicePlayer(run) is not { } player || player.Creature?.CurrentHp!=1)return false;
        var point=PilotGuard.Sample(player);
        if(point.Screen is not NCombatRoom)return false;
        var decision=PilotGuard.Watch.Peek(point) as Decision;
        if(decision!=null && decision.Kind!=DecisionKind.Combat)return false;
        var visuals=Value(controller,"visuals");
        var raw=Value(visuals,"previous") as Choice;
        bool obsolete=CandleGuard.Fatal(player,raw);
        if(obsolete)DropCandleGlow(visuals);
        bool marked=candleAt.Same(point);
        if(!marked && !obsolete && !CandleGuard.Fatal(player,Lead) && !CandleGuard.Fatal(player,RunnerUp) &&
           !(Value(controller,"lastKey") is object key && Value(key,"Kind") is DecisionKind.Combat &&
             ReferenceEquals(Value(key,"Run"),run) && Value(key,"Targets") is List<Choice> targets &&
             targets.Exists(c=>CandleGuard.Fatal(player,c))))return false;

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
            if(Paused.Length==0)Paused=CandleGuard.Warning;
            ReadBottleWarning(Time.GetTicksMsec());
        }else{
            ClearSequence();
            if(marked && candleManual && Signal.Light!=PilotLight.Intervention)
                Signal=new(PilotLight.Intervention,"请手选");
            Rows.Add(new Row(marked && candleManual?"请手动决定下一步":"正在重新核对出牌",null));
            Paused=CandleGuard.Stop;
        }
        return true;
    }
}
