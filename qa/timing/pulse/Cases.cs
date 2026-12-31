using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

public static class PulseTimingCases
{
    static int count;
    static void Check(bool ok,string why){
        if(!ok)throw new Exception(why);
        count++;
    }
    sealed class Fight
    {
        internal Bridge Ui=new();
        internal Player Actor=new();
        readonly Choice card=new(2,new(),new(),"skill"),second=new(2,new(),new(),"skill");
        internal Controller AI=>Ui.controller;
        internal Fight(bool full){
            Time.Now=10000;
            PilotGuard.Owner=Ui;PilotGuard.Watch.Reset();
            Ui.FullActive=full;
            var room=new CombatRoom();
            RunSession.State=new(){CurrentRoom=room,Players={Actor}};
            Actor.CombatState=room.CombatState;
            NCombatRoom.Instance=new();
            CombatManager.Instance=new();RunManager.Instance=new();
            SaveManager.Instance=new();NModalContainer.Instance=new();NTargetManager.Instance=new();
        }
        internal void Observe(int ms){
            Time.Now=10000UL+(ulong)ms;
            Ui.PulseStep(Time.Now);
        }
        // Each proposal is an independently observed menu with fresh wrappers.
        // A pass means admission only: no action actually advances this board.
        internal bool Offer(int ms,int which=0,float feature=0){
            Time.Now=10000UL+(ulong)ms;
            var d=new Decision(DecisionKind.Combat,new(){card with{F0=feature},second with{}});
            var point=PilotGuard.Sample(Actor);
            PilotGuard.Watch.Observe(point,point,d);
            AI.lastKey=new(){Targets=new(d.Choices)};
            AI.lastScores=which==0?[.51,.49]:[.49,.51];
            if(!PilotGuard.Watch.Current(d,point,Time.Now))throw new Exception("not a fresh decision");
            if(!Ui.PulsePermit(Actor,d,d.Choices[which]))return false;
            PilotGuard.Watch.Issued(d,Time.Now);Ui.pilot.Actions++;
            return true;
        }
    }

    // Speed changes callback frequency, not the source of elapsed time.
    public static void Churn(int speed,bool full,bool changeTarget){
        var f=new Fight(full);
        Check(f.Offer(0),"initial proposal");
        int refresh=-1,halt=-1;
        int nextSample=50;
        for(int i=1;i<=speed*80;i++){
            int ms=i*100/speed;
            while(nextSample<=ms){f.Observe(nextSample);nextSample+=50;}
            bool passed=f.Offer(ms,changeTarget?i%2:0,changeTarget?0:i%2);
            if(passed && (!changeTarget || i!=30*speed+1))throw new Exception("reissued a prior candidate");
            if(f.Ui.Logs>0 && refresh<0)refresh=ms;
            if(!f.Ui.Driving){halt=ms;break;}
        }
        string run=$"{speed}x {(full?"F7":"F8")} {(changeTarget?"alternating choices":"feature churn")}";
        Check(refresh==3000,run+" refresh at "+refresh);
        Check(halt==6000+100/speed && f.Ui.Halts==1,run+" halt at "+halt);
        Check(f.Ui.Clears==1 && f.Ui.Logs==1 && f.Ui.pilot.Actions==(changeTarget?2UL:1UL),run+" bounded passes");
        Check(!f.Offer(halt+1) && f.Ui.Halts==1,run+" trailing proposal after handoff");
    }

    // A busy sample can fall entirely between two calls to the auto gate.
    // Neither the first calculation nor the second timeout may count it.
    public static void Interruption(bool afterRefresh,int mode){
        var f=new Fight(afterRefresh);
        void Busy(bool on){
            switch(mode){
                case 0:RunManager.Instance.IsRunning=on;break;
                case 1:RunManager.Instance.IsEmpty=!on;break;
                case 2:NCombatRoom.Instance.IsInCardSelection=on;break;
                case 3:NTargetManager.Instance.IsInSelection=on;break;
                case 4:NModalContainer.Instance.OpenModal=on?new():null;break;
                case 5:SaveManager.Instance.CurrentRunSaveTask=on?new TaskCompletionSource<bool>().Task:null;break;
                case 6:f.AI.pending=on?Task.CompletedTask:null;break;
                case 7:f.AI.preparing=on?Task.CompletedTask:null;break;
                case 8:f.Ui.pilot.awaiting=on?new():null;break;
                case 9:f.Ui.pilot.submitted=on?new(){State=GameActionState.Executing}:null;break;
                case 10:f.Ui.CheckingIntent=on;break;
                case 11:f.Ui.Layer.Focused=!on;break;
                case 12:f.Ui.SaveProblem=on;break;
                case 13:PilotGuard.Locked=on;break;
                case 14:f.AI.retryAt=on?ulong.MaxValue:0;break;
                case 15:CombatManager.Instance.EndingPlayerTurnPhaseOne=on;break;
                default:throw new Exception("bad fixture");
            }
        }
        Check(f.Offer(0),"arm");
        int start=afterRefresh?3100:0;
        for(int t=100;t<start+3000;t+=100)
            if(f.Offer(t))throw new Exception("duplicate before interruption");
        Busy(true);f.Observe(start+2950);Busy(false);
        int prior=afterRefresh?1:0;
        for(int t=start+3000;t<start+6000;t+=100){
            if(f.Offer(t) || f.Ui.Halts!=0 || f.Ui.Logs!=prior)
                throw new Exception($"transient {mode} crossed window at {t}; halts={f.Ui.Halts} refreshes={f.Ui.Logs}");
        }
        Check(!f.Offer(start+6000) && f.Ui.Logs==1 && f.Ui.Halts==prior && f.Ui.pilot.Actions==1,
            "new clean window eventually resolves");
    }
    public static int Run(){
        count=0;
        foreach(var speed in new[]{1,3,10,20})
        foreach(bool full in new[]{false,true}){
            Churn(speed,full,false);Churn(speed,full,true);
            var f=new Fight(full);
            Check(f.Offer(0),"arm burst");
            for(int i=1;i<=speed*100;i++){
                int ms=i*100/speed;
                // Zero-cost effects can change history without changing HP.
                CombatManager.Instance.Entries.Add(new());
                if(!f.Offer(ms,i%2))throw new Exception("progress blocked");
            }
            Check(f.Ui.Halts==0 && f.Ui.Logs==0,"real progress never triggers refresh");
        }
        for(int mode=0;mode<16;mode++){
            Interruption(false,mode);
            Interruption(true,mode);
        }
        var watch=new PilotWatch();var read=new ReadPoint(new(),new(),new(),2,false);var task=new object();
        watch.Observe(read,read,task);watch.Issued(task,19);
        for(int i=0;i<20;i++){
            var wrapper=new object();
            watch.Observe(read,read,wrapper);
            Check(!watch.Current(wrapper,read,19),"same render frame cannot be issued twice");
        }
        var next=new object();
        Check(watch.Observe(read,read,next) && watch.Current(next,read,20),"fresh next render frame");
        return count;
    }
}
