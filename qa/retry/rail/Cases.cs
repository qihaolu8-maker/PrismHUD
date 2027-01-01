#pragma warning disable CS0649
using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;
namespace MegaCrit.Sts2.Core.Nodes.Debug {internal static class NDevConsole {internal static bool IsConsoleVisible;}}
namespace PrismHUD {
internal sealed partial class Bridge {
    internal Threat Forecast;
    internal int StoppedMode;
}

// RoomRestart itself is tested with its original reflection boundary by hub/restart.
internal sealed class RoomRestart {
    internal TaskCompletionSource Completion=new();
    internal int Calls;
    internal bool Blocked,Refuse;
    internal Task LastRequest=>Completion.Task;
    object offer;
    internal void ClearRail()=>offer=null;
    internal object RailOffer(Bridge b,object route,out string reason){
        reason=Blocked?"unavailable":"";
        return Blocked?null:offer??=new();
    }
    internal bool RailSend(Bridge b,object route,object ticket,out string reason){
        reason="refused";
        if(Refuse || offer==null || ticket!=offer || route!=b.rematch.PendingTicket)return false;
        Calls++;ClearRail();return true;
    }
}

public static class RetryRailCases {
    static int n;
    static readonly ReplayMove strike=new("strike",0,"A"),other=new("defend",0,""),retarget=strike with{Target="B"};
    static void Check(bool yes,string name){if(!yes)throw new InvalidOperationException(name);n++;}
    static Bridge Start(int stopped=2,bool fork=true){
        var b=PilotGuard.Hud=new Bridge();
        Time.Now=100;PilotGuard.InSettings=false;NDevConsole.IsConsoleVisible=false;
        PilotGuard.Confirmation.Clear();PilotGuard.Watch.Reset();
        var p=b.Start();p.CurrentHp=7;p.TurnNumber=5;p.Energy=0;
        b.StoppedMode=stopped;
        b.hit=b.Forecast=new Threat(7,77,0,0,23,1,1,0,true){Turn=5};
        b.rematch.Avoid([],Bridge.Key.Opening,fork?[strike,retarget,other]:[strike,retarget],out _);
        b.played.Add(strike);
        Check(b.rematch.Arm(b.hit,true,5,b.played,Time.Now),"fixture lethal route");
        b.advice=new(ActionKind.EndTurn,null,null);
        b.menu=new([b.advice]);var at=PilotGuard.Sample(p);
        PilotGuard.Watch.Observe(at,at,b.menu);
        return b;
    }
    static void Reload(Bridge b,bool match=true){
        var run=RunSession.State=new RunState();var p=run.Players[0];
        b.battle=new(p.CombatState);b.played.Clear();
        b.rematch.Enter(match?Bridge.Key:Bridge.Key with{Opening="changed"},Time.Now);
        var skip=b.rematch.Avoid([],Bridge.Key.Opening,[strike,retarget,other],out _);
        Check(match?skip!=null && skip.SetEquals([strike,retarget]):skip==null,"different card, not another target");
        b.hit=b.Forecast=new Threat(p.CurrentHp,80,0,3,6,1,1,0,true){Turn=1};
        var card=new CardModel(p);p.Cards.Add(card);
        b.advice=new(ActionKind.PlayCard,card,null);
        b.menu=new([b.advice,new(ActionKind.EndTurn,null,null)]);
        var point=PilotGuard.Sample(p);PilotGuard.Watch.Observe(point,point,b.menu);
        b.RoomReload.Completion.SetResult();
        b.PollRailRestart(150);b.TickHandoff(150);
    }

    public static int Run(){
        n=0;
        var b=Start(fork:false);
        Check(b.RetryOffer()==null && b.RetryReason.Length>0,"no merely retargeted branch");
        foreach(int prior in new[]{0,1,2}){
            b=Start(prior);
            var token=b.RetryOffer();
            Check(token!=null && ReferenceEquals(token,b.RetryOffer()) && b.RoomReload.Calls==0,"no passive restart");
            Check(!b.RestartNow(new()) && !b.RestartNow(null),"foreign receipt");
            Check(b.RestartNow(token) && b.RoomReload.Calls==1,"single click restarts");
            Check(!b.RestartNow(token) && b.RetryOffer()==null && b.RoomReload.Calls==1,"double click suppressed");
            Reload(b);
            b.TickHandoff(1649);Check(b.Calls==0,"grace period");
            b.TickHandoff(1650);b.TickHandoff(2000);
            Check(b.Calls==(prior==0?0:1) && b.Layer.Detached,"resume combat only if previously stopped");
        }
        void Reject(Action<Bridge> change,string why){
            var x=Start();var ticket=x.RetryOffer();change(x);
            Check(!x.RestartNow(ticket) && x.RoomReload.Calls==0 && x.Layer.Detached,why);
        }
        Reject(x=>x.hit=x.hit with{Incoming=0},"rescue");
        Reject(x=>x.hit=x.hit with{Incoming=24},"different lethal attack");
        Reject(x=>x.hit=x.hit with{Unreadable=1},"unknown");
        Reject(x=>x.hit=x.hit with{UpdatingIntent=true},"pending intent");
        Reject(x=>x.hit=x.hit with{RespawnFading=true},"respawn");
        Reject(x=>x.Forecast=x.Forecast with{Turn=6},"turn changed");
        Reject(x=>x.advice=new(ActionKind.PlayCard,null,null),"not ending");
        Reject(x=>x.menu.Choices.Clear(),"menu changed");
        Reject(x=>x.StoppedMode=1,"different driving receipt");
        Reject(x=>x.Driving=true,"pilot still running");
        Reject(x=>x.Thinking=true,"old score");
        Reject(x=>x.NativeRequired=true,"diagnostic mode");
        Reject(x=>x.Solo=false,"multiplayer");
        Reject(x=>x.CanCompare=false,"checkpoint");
        Reject(x=>x.Policy.Guard=false,"guard disabled");
        Reject(x=>x.Layer.Focused=false,"focus");
        Reject(x=>NDevConsole.IsConsoleVisible=true,"console");
        Reject(x=>CombatManager.Instance.Entries.Add(new CombatHistoryEntry()),"changed history");
        Reject(x=>x.RoomReload.ClearRail(),"scene changed");
        Reject(x=>x.RoomReload.Blocked=true,"plugin unavailable");
        Reject(x=>x.RoomReload.Refuse=true,"plugin rejected on release");
        Reject(x=>PilotGuard.InSettings=true,"hub open");
        Reject(x=>Time.Now+=1200001,"expired route");
        Reject(x=>x.PollRailRestart(Time.Now+1501),"expired view");
        Reject(x=>RunSession.State.Players[0].CurrentHp=0,"actual death is too late");
        b=Start();Check(b.RestartNow(b.RetryOffer()),"different room test");Reload(b,false);
        b.TickHandoff(2000);Check(b.Calls==0 && b.Layer.Detached,"wrong room no resume");
        b=Start();b.CanRetry=false;
        Check(b.RestartNow(b.RetryOffer()),"safe manual restart with no automatic permission");
        Reload(b);b.TickHandoff(2000);Check(b.Calls==0,"unknown mod blocks automatic continuation");
        b=Start();Check(b.RestartNow(b.RetryOffer()),"cancel before resume");Reload(b);
        b.Layer.Input(new InputEventKey{Pressed=true});b.TickHandoff(2000);
        Check(b.Calls==0 && b.RoomReload.Calls==1,"player cancellation");
        b=Start();Check(b.RestartNow(b.RetryOffer()),"cancelled reload");b.RoomReload.Completion.SetCanceled();
        b.PollRailRestart(160);b.TickHandoff(2000);
        Check(b.Calls==0 && b.Layer.Detached && b.RoomReload.Calls==1,"no unattended retry");
        b.rematch.Enter(Bridge.Key,2000);
        Check(b.rematch.Avoid([],Bridge.Key.Opening,[strike,retarget,other],out _)?.SetEquals([strike])==true,
            "ordinary retry never inherits failed click preference");
        foreach(string reason in new[]{"menu","profile","timeout","same battle"}){
            b=Start();Check(b.RestartNow(b.RetryOffer()),"unverified reload "+reason);
            if(reason=="menu")RunSession.State=null;
            if(reason=="profile")SaveManager.Instance.CurrentProfileId++;
            if(reason!="timeout")b.RoomReload.Completion.SetResult();
            b.PollRailRestart(reason=="timeout"?15100UL:200UL);
            b.rematch.Enter(Bridge.Key,16000);
            Check(b.rematch.Avoid([],Bridge.Key.Opening,[strike,retarget,other],out _)?.SetEquals([strike])==true &&
                b.Layer.Detached && b.Calls==0,"unverified click is retired: "+reason);
        }
        return n;
    }
}
}
