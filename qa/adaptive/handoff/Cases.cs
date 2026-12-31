using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

public static class HandoffCases
{
    static int n;
    static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);n++;}
    static readonly ReplayMove first=new("card",0,"foe"),other=new("defence",0,"");
    sealed class Trial
    {
        internal readonly Bridge b=PilotGuard.Hud=new();
        internal readonly TaskCompletionSource result=new();
        internal Player p;
        internal Creature foe;
        internal Trial(){
            Time.Now=100;
            PilotGuard.InSettings=true;
            PilotGuard.Watch.Reset();
            p=b.Start();
            b.hit=new Threat(20,80,0,0,60,1,1,0,true){Turn=3};
            b.rematch.Avoid([],Bridge.Key.Opening,[first,other],out _);
            Check(b.rematch.Arm(b.hit,true,3,[first],Time.Now),"arm lethal branch");
        }
        internal void Begin(){
            Check(b.CanOfferHandoff() && b.PrepareHandoff(),"explicit preparation");
            b.BeginHandoff(result.Task);
            PilotGuard.InSettings=false;
        }
        internal void Reload(bool match=true){
            var run=RunSession.State=new RunState();p=run.Players[0];
            b.battle=new(p.CombatState);
            b.rematch.Enter(match?Bridge.Key:Bridge.Key with{Opening="different"},Time.Now);
            b.hit=new Threat(p.CurrentHp,80,p.Block,p.Energy,8,1,1,0,true){Turn=1};
            var card=new CardModel(p);p.Cards.Add(card);
            foe=new Creature{CombatState=p.CombatState};
            b.advice=new Choice(ActionKind.PlayCard,card,foe);
            b.menu=new([b.advice,new(ActionKind.EndTurn,null,null)]);
            var at=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(at,at,b.menu);
            result.SetResult();
        }
        internal void Tick(ulong now){Time.Now=now;b.TickHandoff(now);}
        internal void Stopped(string detail){
            Tick(2200);Tick(2500);
            Check(b.Calls==0 && b.Layer.Detached,detail);
        }
    }
    public static int Run()
    {
        n=0;
        var t=new Trial();
        t.Reload();t.Stopped("normal confirmation never authorizes combat");
        t=new Trial();t.b.BeginHandoff(Task.CompletedTask);t.Reload();t.Stopped("task alone");
        t=new Trial();t.b.hit=t.b.hit with{Incoming=0};
        Check(!t.b.CanOfferHandoff()&&!t.b.PrepareHandoff(),"no longer lethal");
        t=new Trial();t.b.rematch.Continued(3,1,true);
        Check(!t.b.CanOfferHandoff(),"rescued old route");
        t=new Trial();t.b.CanRetry=false;
        Check(!t.b.PrepareHandoff(),"unsupported mod combination");
        t=new Trial();t.b.CanCompare=false;
        Check(!t.b.PrepareHandoff(),"unverified plugin or battle");
        t=new Trial();t.b.Policy.Set(Preset.Learn);
        Check(!t.b.PrepareHandoff(),"learning mode");
        t=new Trial();t.Begin();t.Tick(200);t.Reload();t.Tick(400);
        Check(t.b.Calls==0 && t.b.HandoffStatus.Contains("取消"),"cancellation grace");
        t.b.Layer.Input(new InputEventMouseMotion());
        t.b.Layer.Input(new InputEventMouseButton{Pressed=false});
        t.Tick(1899);Check(t.b.Calls==0,"too early");
        t.Tick(1900);t.Tick(1910);
        Check(t.b.Calls==1 && t.b.Driving && t.b.Layer.Detached,"one battle start, no other input");
        t=new Trial();t.Begin();t.result.SetCanceled();t.Stopped("cancelled request");
        t=new Trial();t.Begin();t.result.SetException(new InvalidOperationException());t.Stopped("failed request");
        t=new Trial();t.Begin();t.result.SetResult();t.Stopped("successful task, old room");
        t=new Trial();t.Begin();t.Tick(16000);t.Reload();t.Stopped("timeout");
        t=new Trial();t.Begin();t.b.Layer.Lost();t.Reload();t.Stopped("lost focus during load");
        t=new Trial();t.Begin();t.Reload(false);t.Stopped("changed opening");
        t=new Trial();t.Begin();t.Reload();t.b.Thinking=true;t.Tick(400);
        Check(t.b.Calls==0 && !t.b.Layer.Detached,"no activation during inference");
        t.b.Thinking=false;t.Tick(500);t.Tick(2000);
        Check(t.b.Calls==1 && t.b.Layer.Detached,"grace starts after model readiness");
        t=new Trial();t.Begin();t.Reload();t.Tick(500);t.Tick(4000);t.Stopped("stalled grace");
        t=new Trial();t.Begin();t.Reload();t.Tick(500);t.b.Partial=true;t.b.Receive=false;
        t.Tick(2000);t.Tick(2100);Check(t.b.Calls==1 && !t.b.Driving,"partial rail rejection stops");
        void Reject(Action<Trial> change,string title){
            var f=new Trial();f.Begin();f.Reload();f.Tick(500);
            change(f);f.Stopped(title);
        }
        Reject(x=>x.b.CancelHandoff(),"explicit cancel");
        Reject(x=>x.b.Layer.Lost(),"focus event");
        Reject(x=>x.b.Layer.Focused=false,"focus poll");
        Reject(x=>x.b.Layer.Input(new InputEventKey{Pressed=true}),"physical key");
        Reject(x=>x.b.Layer.Input(new InputEventMouseButton{Pressed=true}),"click");
        Reject(x=>x.b.Layer.Input(new InputEventScreenTouch{Pressed=true}),"touch");
        Reject(x=>x.b.Layer.Input(new InputEventJoypadButton{Pressed=true}),"controller");
        Reject(x=>x.b.Layer.Input(new InputEventJoypadMotion{AxisValue=-.8f}),"stick");
        Reject(x=>x.b.Driving=true,"manual start never toggled off");
        Reject(x=>x.b.Policy.Guard=false,"protection off");
        Reject(x=>x.b.Policy.Change(Channel.Battle,Rule.Manual),"manual policy");
        Reject(x=>x.b.CanRetry=false,"adaptation veto");
        Reject(x=>x.b.CanCompare=false,"changed opening evidence");
        Reject(x=>x.b.UnsafeSave=true,"unsafe");
        Reject(x=>x.b.SaveProblem=true,"save warning");
        Reject(x=>SaveManager.Instance.CurrentProfileId++,"profile");
        Reject(x=>SaveManager.Instance.CurrentRunSaveTask=new TaskCompletionSource().Task,"save pending");
        Reject(x=>SaveManager.Instance.CurrentRunSaveTask=Task.FromCanceled(new(true)),"save cancelled");
        Reject(x=>RunSession.State=new RunState(),"different run");
        Reject(x=>x.b.rematch.Enter(Bridge.Key,600),"unrelated later room");
        Reject(x=>x.b.battleKey.Append('X'),"opening changed on scene");
        Reject(x=>x.p.NetId++,"changed player");
        Reject(x=>x.b.played.Add(first),"player acted");
        Reject(x=>x.p.TurnNumber++,"later turn");
        Reject(x=>x.b.chords[1]++,"changed key");
        Reject(x=>x.b.Permit=false,"rail denied");
        Reject(x=>RunManager.Instance.NextActionId++,"enqueued");
        Reject(x=>CombatManager.Instance.Entries.Add(new()),"history moved");
        Reject(x=>x.b.position=new(),"changed model position");
        Reject(x=>x.b.hit=x.b.hit with{Incoming=100},"lethal opening");
        Reject(x=>x.b.hit=x.b.hit with{Unreadable=1},"unclear intents");
        Reject(x=>x.p.Cards.Clear(),"hand changed");
        Reject(x=>x.foe.CurrentHp--,"target changed");
        Reject(x=>x.foe.IsHittable=false,"lost target");
        Reject(x=>x.b.advice=x.b.advice with{B=new Creature{CombatState=x.p.CombatState}},"another target");
        Reject(x=>x.b.NativeRequired=true,"controller diagnostic");
        Reject(x=>x.b.Thinking=true,"new inference");
        Reject(x=>PilotGuard.InSettings=true,"re-open control center");
        return n;
    }
}
