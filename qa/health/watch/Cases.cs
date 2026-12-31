using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

public static class WatchCases
{
    static int checks;
    static void Check(bool expected,string why){
        if(!expected)throw new InvalidOperationException(why);
        checks++;
    }
    sealed class Fight {
        internal Bridge b=new();
        internal Controller c=>b.controller;
        internal Player p=new();
        internal Choice a=new(2,new(),new(),"card"),other=new(1,null,null,"end");
        internal Fight(bool full=false){
            Time.Now=100;
            PilotGuard.Owner=b;
            PilotGuard.Watch.Reset();
            b.FullActive=full;
            var room=new CombatRoom();
            RunSession.State=new(){CurrentRoom=room,Players={p}};
            p.CombatState=room.CombatState;
            RunManager.Instance=new();
            CombatManager.Instance=new();
            Result();
        }
        internal void Result(){
            c.lastKey=new(){Targets=new(){a,other}};
            c.lastScores=new double[]{.8,.2};
            var at=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(at,at,new object());
        }
        internal bool Gate(int elapsed=250,bool alt=false){
            Time.Now+=(ulong)elapsed;
            b.PulseStep(Time.Now);
            // Re-read: wrappers change every time, actors keep their identity.
            var d=new Decision(DecisionKind.Combat,new(){a with {},other with {}});
            return b.PulsePermit(p,d,d.Choices[alt?1:0]);
        }
        internal void Repeat(int n,bool alt=false){
            for(int i=0;i<n;i++)Check(!Gate(250,alt),"old proposal must not pass twice");
        }
        internal void Timeout(){
            var old=c.lastKey;var scores=c.lastScores;var token=c.pendingKey;
            Check(Gate(0),"first automatic candidate");
            b.pilot.Actions++; // an attempted but unaccepted manual play
            Repeat(11);
            Check(c.lastKey==old && !b.PulseRefreshing,"no early refresh");
            Repeat(1);
            Check(c.lastKey==null && b.PulseRefreshing && PilotGuard.Watch.Waiting,"one refresh after 3s");
            Check(c.lastScores==scores && c.pendingKey==token && c.pending==null && c.preparing==null,"model ownership");
            Check(b.Clears==1 && b.Logs==1 && b.Halts==0 && b.pilot.Actions==1,"no direct action or double refresh");
            Check(b.Draw() && b.Rows.Count==1 && !b.ShowWin && b.Rows[0].Score==null,"hide stale results");
        }
    }

    static void Protected(Action<Fight> pause,Action<Fight> resume,string what){
        var f=new Fight();
        Check(f.Gate(0),"arm "+what);
        f.Repeat(8);
        var old=f.c.lastKey;
        pause(f);
        f.Repeat(16);
        Check(f.c.lastKey==old && f.b.Logs==0 && f.b.Halts==0,"suspend "+what);
        resume(f);
        f.Repeat(9);
        Check(f.c.lastKey==old,"no carryover "+what);
    }

    public static int Run()
    {
        checks=0;
        foreach(bool full in new[]{false,true}){
            var f=new Fight(full);
            f.Timeout();
            f.b.Thinking=true;f.b.PulseStep(Time.Now+=19000);f.b.Thinking=false;
            f.Result();
            f.Repeat(12);
            Check(f.b.Halts==0 && f.b.Logs==1 && !f.b.PulseRefreshing,"new result gets its own window");
            f.Repeat(1);
            Check(f.b.Halts==1 && !f.b.Driving && f.b.Clears==1,"stop after one result");
        }
        var g=new Fight();
        g.Timeout();g.Result();
        Check(g.Gate(250,true),"a fresh, different, normally guarded move may pass once");
        g.b.pilot.Actions++;
        g.Repeat(3,true);
        g.Repeat(13);
        Check(g.b.Halts==1 && g.b.Logs==1,"never replay the first move or cycle");
        var h=new Fight();
        var stale=h.c.lastScores;
        h.Timeout();h.Result();h.c.lastScores=stale;
        Check(!h.Gate() && h.b.Halts==1,"reject torn key/scores");
        var k=new Fight();
        k.Timeout();k.a=k.a with {F1=4};k.Result();
        Check(!k.Gate(),"a feature change is not a new action");

        Protected(f=>f.c.pending=Task.CompletedTask,f=>f.c.pending=null,"unconsumed result");
        Protected(f=>f.c.preparing=Task.CompletedTask,f=>f.c.preparing=null,"preparing");
        Protected(f=>f.c.retryAt=ulong.MaxValue,f=>f.c.retryAt=0,"backoff");
        Protected(f=>f.b.Layer.Focused=false,f=>f.b.Layer.Focused=true,"focus");
        Protected(f=>f.b.CheckingIntent=true,f=>f.b.CheckingIntent=false,"intent");
        Protected(f=>f.b.SaveProblem=true,f=>f.b.SaveProblem=false,"save conflict");
        Protected(f=>SaveManager.Instance.CurrentRunSaveTask=Task.FromResult(0).ContinueWith(_=>{},new System.Threading.CancellationToken(true)),
            f=>SaveManager.Instance.CurrentRunSaveTask=null,"save incomplete");
        Protected(f=>RunManager.Instance.IsEmpty=false,f=>RunManager.Instance.IsEmpty=true,"queue");
        Protected(f=>RunManager.Instance.IsRunning=true,f=>RunManager.Instance.IsRunning=false,"executor");
        Protected(f=>NCombatRoom.Instance.IsInCardSelection=true,f=>NCombatRoom.Instance.IsInCardSelection=false,"select");
        Protected(f=>NTargetManager.Instance.IsInSelection=true,f=>NTargetManager.Instance.IsInSelection=false,"target");
        Protected(f=>NModalContainer.Instance.OpenModal=new(),f=>NModalContainer.Instance.OpenModal=null,"modal");
        Protected(f=>CombatManager.Instance.PlayerActionsDisabled=true,f=>CombatManager.Instance.PlayerActionsDisabled=false,"action lock");
        Protected(f=>f.p.Phase=PlayerTurnPhase.Wait,f=>f.p.Phase=PlayerTurnPhase.Play,"phase");
        var w=new Fight();
        Check(w.Gate(),"arm");
        w.b.pilot.awaiting=new();
        Check(w.Gate(12000) && w.b.Halts==0,"preserve native 10s timeout path");
        w.b.pilot.awaiting=null;w.b.pilot.submitted=new(){State=GameActionState.Executing};
        Check(w.Gate() && w.b.Logs==0,"preserve submitted wait");
        w.b.pilot.submitted.State=GameActionState.Canceled;
        Check(!w.Gate() && w.b.Halts==1,"don't resubmit cancellation");

        var p=new Fight();
        Check(p.Gate(),"arm progress");
        p.Repeat(10);
        Check(!p.Gate(8000) && p.b.Logs==0,"a stalled game clock is not evidence");
        p.b.Layer.Focused=false;
        RunManager.Instance.NextActionId++;
        Check(p.Gate(),"real progress never blocked by monitor eligibility");
        p.b.Layer.Focused=true;
        Check(p.Gate(),"rearm when eligible");
        CombatManager.Instance.Entries.Add(new());
        Check(p.Gate(),"history advanced");
        p.c.lastKey.Frame[0]++;
        Check(p.Gate(),"frame bytes changed");
        p.p.TurnNumber++;
        Check(p.Gate(),"another turn");
        p.b.FullActive=true;
        Check(p.Gate(),"mode change");
        p.b.Guard=false;
        Check(p.Gate() && p.Gate(),"guard disabled");
        p.b.Guard=true;
        Check(p.Gate(),"rearm");
        PilotGuard.KeepingPotions=true;
        Check(p.Gate() && p.Gate(),"reserve workflow owns its own gate");
        PilotGuard.KeepingPotions=false;
        var q=new Fight();
        q.c.Supported=false;
        Check(q.Gate() && q.Gate(),"unsupported SDK");
        q.c.Supported=true;RunManager.Instance.Type=NetGameType.Client;
        Check(q.Gate() && q.Gate(),"no multiplayer intervention");
        RunManager.Instance.Type=NetGameType.Singleplayer;
        var single=new Decision(DecisionKind.Combat,new(){q.a});
        Check(q.b.PulsePermit(q.p,single,q.a) && q.b.PulsePermit(q.p,single,q.a),"single-choice fast path");
        Check(q.Gate(),"arm mismatched receipt");
        q.c.lastKey.Targets[0]=q.a with {B=new()};
        Check(!q.Gate() && q.b.Halts==1 && q.b.Clears==0,"changed target hands back control, never recomputes");
        return checks;
    }
}
