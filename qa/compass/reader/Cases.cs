using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class CompassReaderCases
{
    public static int Run(){
        int checks=0;
        var failures=new List<string>();
        void Check(bool ok,string label){checks++;if(!ok)failures.Add(label);}
        Bridge Scene(){
            RunManager.Instance=new();RunSession.State=new();
            PilotGuard.Moving=false;PilotGuard.Watch.Reset();
            PilotGuard.Screen=NCombatRoom.Instance=new();
            var card=new Item("打击",0,6,0);
            var other=new Item("打击",1,6,0);
            var left=new Target("守卫",2,40);
            var right=left with{Id=3};
            var b=new Bridge();
            b.Bind(new(DecisionKind.Combat,[
                new(ActionKind.EndTurn),
                new(ActionKind.PlayCard,card,left),
                new(ActionKind.PlayCard,card,right),
                new(ActionKind.PlayCard,other,left),
                new(ActionKind.PlayCard,new Item("防御",2,0,5)),
                new(ActionKind.UsePotion,new Item("格挡药水",0,0,12,0))]));
            b.Advice=b.reading.Choices[2] with{};
            return b;
        }
        var hud=Scene();
        hud.ReadComparison(1000);
        var old=hud.Plans.Options;
        Check(old is {Count:5,Seen:>0} && hud.Plans.Lead==2,"actual choice index, not search offset");
        Check(old.Lines(2) is {Length:3} target && target.All(r=>r.Line.Steps[0] is {ChoiceIndex:2,Slot:0,Target:3}),"target-specific first step");
        Check(old.Lines(3) is {Length:3} slot && slot.All(r=>r.Line.Steps[0] is {ChoiceIndex:3,Slot:1,Target:2}),"identical names, independent slots");
        Check(old.Lines(5) is {Length:3} bottle && bottle.All(r=>r.Line.Steps[0] is {ChoiceIndex:5,Potion:true,Slot:0}),"potion and card share a slot number");
        Check(old.Lines(0).Length==0 && old.Lines(90).Length==0,"no fallback for unmodelled choice");
        for(ulong t=1001;t<1350;t++)hud.ReadComparison(t);
        Check(hud.Reads==1 && ReferenceEquals(hud.Plans.Options,old),"poll throttle");
        hud.Bind(hud.reading with{Choices=hud.reading.Choices.Select(x=>x with{}).ToList()});
        hud.ReadComparison(1350);
        Check(hud.Reads==2 && ReferenceEquals(hud.Plans.Options,old) && hud.Plans.Lead==2,
            "fresh wrappers and unchanged steps reuse the immutable search");
        hud.Advice=hud.reading.Choices[5];hud.ReadComparison(1700);
        Check(hud.Plans.Lead==5 && ReferenceEquals(old,hud.Plans.Options),"rebinding a new lead does not run a new search");
        hud.Advice=null;hud.ReadComparison(1701);
        Check(hud.Plans.Lead==null && ReferenceEquals(old,hud.Plans.Options),"stale lead withdrawn inside throttle");
        hud.Advice=hud.reading.Choices[0];hud.ReadComparison(2051);
        Check(hud.Plans.Lead==null,"ending the turn is not a card");
        hud.Stars++;hud.ReadComparison(2401);
        Check(!ReferenceEquals(old,hud.Plans.Options),"star change invalidates search");
        hud.Advice=hud.reading.Choices[1];hud.Limit=0;hud.ReadComparison(2751);
        Check(hud.Plans.Options is {Count:1} && hud.Plans.Lead==null,"no lead outside eligible roots");
        hud.DropCompass();
        Check(hud.Plans==null,"drop clears report");
        hud.Limit=3;hud.ReadComparison(2752);
        Check(hud.Plans?.Options?.Count==5 && !ReferenceEquals(old,hud.Plans.Options),"re-entry always samples fresh");

        foreach(bool swapCard in new[]{true,false}){
            var b=Scene();b.ReadComparison(20);
            var prior=b.Plans.Options;
            var choice=b.reading.Choices[2];
            var twin=swapCard?choice with{A=((Item)choice.A) with{}}:choice with{B=((Target)choice.B) with{}};
            b.reading.Choices[2]=twin;b.ReadComparison(21);
            Check(choice==twin && b.Plans.Lead==null && !ReferenceEquals(prior,b.Plans.Options),
                swapCard?"same-valued replacement card":"same-valued replacement target");
            b.Advice=twin;b.ReadComparison(371);
            Check(b.Plans.Lead==2,"current replacement rebinds");
        }
        var unknown=Scene();unknown.CanDeepen=false;unknown.ReadComparison(10);
        Check(unknown.Plans.Options is {Count:5} && unknown.Plans.Options.Lines().All(x=>!x.Verified) &&
            unknown.Plans.Options.Openings.All(x=>!x.Verified) && unknown.Plans.Message.Contains("估算"),
            "unknown modifier downgrades every route");
        var estimate=unknown.Plans.Options;
        unknown.CanDeepen=true;unknown.ReadComparison(360);
        Check(unknown.Plans.Options.Lines().All(x=>x.Verified)&&!ReferenceEquals(estimate,unknown.Plans.Options),
            "verification regained requires a fresh search");
        unknown.reading.Choices.Add(new(ActionKind.PlayCard,new object()));unknown.ReadComparison(361);
        Check(unknown.Plans.Message.Contains("5/6"),"partial coverage remains visible");
        Check(unknown.ReadHorizon(362).Project(0) is {Preferred:-1,Rows.Length:5},
            "do not promote an unopposed idle line over omitted moves");
        var window=Scene();
        window.ReadComparison(1,2,true);
        var initial=window.ReadHorizon(2);
        Check(initial!=null && window.Plans is {Reserve:0,NoPotions:false,Options.Count:5} &&
            initial.Project(0).Rows.Any(r=>r.Style=="先用药"),"independent full budget");
        Check(ReferenceEquals(initial,window.ReadHorizon(3)) && ReferenceEquals(initial,window.ReadHorizon(352)) &&
            window.Reads==3,"read-only horizon reuses unchanged search and does not run twice");
        window.reading.Choices.RemoveAt(5);
        var updated=window.ReadHorizon(353);
        Check(updated!=null && !ReferenceEquals(initial,updated) && updated.Project(5).Rows.Length==4,
            "removed bottle invalidates pressure rows before throttle");
        PilotGuard.Moving=true;
        Check(window.ReadHorizon(354)==null,"movement withdraws pressure preview");
        PilotGuard.Moving=false;
        Check(!ReferenceEquals(updated,window.ReadHorizon(355)),"resample after movement");
        window.DropCompass();
        Check(window.Plans==null && window.ReadHorizon(356)!=null,"fresh search after leaving tab");
        var desk=Scene();
        var first=desk.ReadRobust(50,0,false);
        Check(first is {Rows.Length:5,Model.ChoiceIndex:2} && first.Model.First.Steps[0].Target==3,
            "model first move identified by item and exact target, not displayed name");
        Check(ReferenceEquals(first,desk.ReadRobust(51,0,false)) && desk.Reads==1,
            "unchanged pressure desk shares the immutable comparison");
        desk.Advice=desk.reading.Choices[1];
        var moved=desk.ReadRobust(52,0,false);
        Check(moved.Model.ChoiceIndex==1 && moved.Model.First.Steps[0].Target==2 &&
            !ReferenceEquals(moved,first) && desk.Reads==1,"changed lead rebinds without another hand scan");
        desk.Advice=desk.reading.Choices[5];
        var dry=desk.ReadRobust(53,2,true);
        Check(dry is {Model:null,NoPotions:true,Reserve:2,Rows.Length:4} &&
            dry.Rows.All(r=>r.First.Cost<=1 && r.Spent==0 && r.Replies.Length==3) &&
            !dry.Status.Contains("条件"),"budget does not count as unknown coverage or permit future potion spend");
        desk.reading.Choices.Add(new(ActionKind.PlayCard,new object()));
        Check(desk.ReadRobust(54,2,true) is {Preferred:-1,Rows.Length:4} partial && partial.Status.Contains("条件"),
            "unmodelled card remains uncertain with a budget");
        desk.UnsafeSave=true;
        Check(desk.ReadRobust(55,2,true)==null && desk.Plans.Options==null,"withdraw desk while save is protected");
        desk.UnsafeSave=false;
        var fresh=desk.ReadRobust(56,0,false);
        Check(fresh.Model.ChoiceIndex==5 && !ReferenceEquals(fresh,first) && desk.Plans.Options.Count==5,
            "restore live menu after protection, no leaked budget");
        desk.DropCompass();
        Check(!ReferenceEquals(fresh,desk.ReadRobust(57,0,false)) &&
            ReferenceEquals(PilotGuard.Watch.Peek(desk.observed),desk.reading),"dropping desk does not use ticket");
        var ambiguous=Scene();ambiguous.reading.Choices.Add(ambiguous.Advice with{});ambiguous.ReadComparison(1);
        Check(ambiguous.Plans.Lead==null,"ambiguous duplicate physical binding");
        var altered=Scene();altered.Advice=altered.reading.Choices[5];altered.ReadComparison(1);
        altered.reading.Choices[5]=altered.Advice with{Kind=ActionKind.DiscardPotion};
        altered.ReadComparison(2);
        Check(altered.Plans.Lead==null && altered.Plans.Options.Lines(5).Length==0,"kind changed in place, same bottle");
        var reordered=Scene();reordered.ReadComparison(10);
        var moves=reordered.reading.Choices;
        (moves[1],moves[2])=(moves[2],moves[1]);reordered.ReadComparison(11);
        Check(reordered.Plans.Lead==1 && reordered.Plans.Options.Lines(1).First().Line.Steps[0].Target==3,
            "move with the target, not its previous index");

        void Reject(Action<Bridge> mutate,string label,ulong elapsed=1){
            var b=Scene();b.ReadComparison(100);
            mutate(b);b.ReadComparison(100+elapsed);
            Check(b.Plans is {Options:null,Lead:null,Message.Length:>0} && b.Errors==0,label);
        }
        Reject(b=>b.Solo=false,"not solo");
        Reject(b=>b.InCombat=false,"left combat");
        Reject(b=>b.Thinking=true,"model running");
        Reject(b=>b.AwaitingScreen=true,"screen pending");
        Reject(b=>b.PulseRefreshing=true,"refresh in progress");
        Reject(b=>b.UnsafeSave=true,"unsafe state");
        Reject(b=>b.SaveProblem=true,"save warning");
        Reject(b=>PilotGuard.Moving=true,"moving");
        Reject(b=>PilotGuard.Screen=new NCombatRoom(),"switched screens");
        Reject(b=>RunSession.State=null,"lost run");
        Reject(b=>RunSession.State=new RunState(),"new run");
        Reject(b=>RunSession.State.CurrentRoom=new object(),"room changed");
        Reject(b=>RunSession.State.Players[0].TurnNumber++,"new turn");
        Reject(b=>PilotGuard.Watch.Invalidate(),"read invalidated");
        Reject(b=>PilotGuard.Watch.Issued(b.reading,3),"already issued");
        Reject(b=>b.reading=b.reading with{},"unobserved menu");
        Reject(b=>b.Bind(b.reading with{Kind=DecisionKind.Event}),"not combat menu");
        Reject(b=>RunManager.Instance.ActionQueueSet.IsEmpty=false,"queue busy");
        Reject(b=>b.Forecast=b.Forecast with{Unreadable=1},"unknown intent");
        Reject(b=>b.Forecast=b.Forecast with{UpdatingIntent=true},"updating intent");
        Reject(b=>b.Forecast=b.Forecast with{RespawnFading=true},"respawn transition");
        Reject(b=>b.DuringAdvice=()=>PilotGuard.Watch.Invalidate(),"read invalidated while rebinding cached lead");
        Reject(b=>b.DuringAdvice=()=>RunManager.Instance.ActionQueueSet=new(),"queue swapped while rebinding cached lead");
        Reject(b=>b.Live=b.Forecast with{Turn=3},"live turn drift",350);
        Reject(b=>b.Selecting=true,"turn unavailable",350);

        var changed=Scene();changed.ReadComparison(10);var priorQueue=changed.Plans.Options;
        RunManager.Instance.ActionQueueSet.NextActionId++;changed.ReadComparison(11);
        Check(!ReferenceEquals(priorQueue,changed.Plans.Options),"new queue serial cannot reuse old search");
        priorQueue=changed.Plans.Options;
        RunManager.Instance.ActionQueueSet=new(){NextActionId=43};changed.ReadComparison(12);
        Check(!ReferenceEquals(priorQueue,changed.Plans.Options),"same serial, different queue instance");
        var oldRun=RunSession.State;
        var replacement=new RunState{CurrentRoom=oldRun.CurrentRoom};
        replacement.Players[0]=oldRun.Players[0];replacement.Players[0].RunState=replacement;
        RunSession.State=replacement;
        priorQueue=changed.Plans.Options;changed.ReadComparison(13);
        Check(!ReferenceEquals(priorQueue,changed.Plans.Options),"different run despite reused room, player and queue");
        changed.DropCompass();
        Check(changed.Plans==null && ReferenceEquals(PilotGuard.Watch.Peek(changed.observed),changed.reading),
            "closing comparisons never consumes or invalidates the actual pilot decision");
        var failure=Scene();failure.FailRead=true;failure.ReadComparison(200);
        Check(failure.Plans is {Options:null,Lead:null} && failure.Errors==1,"read failure is visible and inert");
        failure.FailRead=false;failure.ReadComparison(201);
        Check(failure.Plans?.Options?.Count==5,"recover after error");
        foreach(bool reuse in new[]{true,false}){
            void During(Action<Bridge> effect,string label){
                var b=Scene();
                if(reuse)b.ReadComparison(1);
                b.DuringRead=()=>effect(b);
                b.ReadComparison(351);
                Check(b.Plans is {Options:null,Lead:null} && b.Errors==0,label+(reuse?" on refresh":" on initial read"));
            }
            During(b=>PilotGuard.Watch.Invalidate(),"watch changed");
            During(b=>RunManager.Instance.ActionQueueSet.NextActionId++,"serial advanced");
            During(b=>RunManager.Instance.ActionQueueSet=new(),"queue instance replaced");
            During(b=>RunManager.Instance.ActionQueueSet.IsEmpty=false,"queue no longer empty");
            During(b=>RunSession.State=null,"run ended");
            During(b=>b.reading.Choices[2]=b.reading.Choices[2] with{A=((Item)b.reading.Choices[2].A) with{}},
                "hand replaced with identical-looking card");
            During(b=>b.Bind(b.reading with{}),"decision rebound in mid-read");
        }
        if(failures.Count>0)throw new Exception($"{failures.Count}/{checks} failed: "+string.Join("; ",failures));
        return checks;
    }
}
