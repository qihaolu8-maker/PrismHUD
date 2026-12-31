using System;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class ReportCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);n++;}
        var start=new FloorLine(1,1,"先祖",75,75,99,0,75,0,0,0,0,0,0);
        var eventCost=new FloorLine(2,1,"事件",55,75,110,20,0,0,0,0,0,0,1);
        var battle=new FloorLine(3,1,"精英",42,75,140,13,0,0,0,0,0,1,3);
        var store=new FloorLine(4,1,"商店",42,75,30,0,0,110,1,0,0,0,0);
        var camp=new FloorLine(5,1,"营火",58,75,30,0,16,0,0,0,0,0,0);
        var open=new FloorLine(6,1,"首领",0,75,30,58,0,0,0,0,0,1,8,true);
        var original=new[]{start,eventCost,battle,store,camp,open};
        var book=new ReviewBook();
        book.Import(original);
        book.Track(new(3,false,"a","b",.5,.5,false));
        book.Track(new(4,false,"c","d",.2,.6));
        book.Track(new(3,true,"e","f",.1,.8));
        book.Track(new(6,true,"open","leader",.01,.98));
        book.Track(new(1,false,"bad","bad",double.NaN,.9));
        var live=RunReport.Read(book.Floors,book.Picks);
        Check(RunReport.Read([],[])==null && RunReport.Read([open],[])==null,"no settled floors");
        Check(live is {Floors:5,Fights:1,FightDamage:13,OtherDamage:20,Heavy:1},"exclude live boss and separate event");
        Check(live.Last==camp && live.Peak==battle && live.Bottles==null,"peak separate from last");
        Check(live is {Spent:110,Recovered:16,Used:1},"exclude spawn heal");
        Check(live is {Automatic:1,Manual:2,Different:2,Gap:{Actual:"e",First:"f",Auto:true}},"max gap in eligible picks, no ties");
        Check(live.Next(false).Contains("精英"),"grounded advice");
        var all=RunReport.Read([start,battle,open with{Current=false}],[],0);
        Check(all.FightDamage==71&&all.Heavy==2&&all.Next(true).Contains("2 战"),"two high-loss fights");
        Check(RunReport.Read([eventCost],[]).Next(true).Contains("无法拆分"),"no invented event outcome");
        Check(RunReport.Read([start],[]).Peak==null,"no fake peak");
        Check(RunReport.Read([battle,battle],[])==null,"duplicate floors");
        Check(RunReport.Read([battle,start],[])==null,"unordered floors");
        Check(RunReport.Read([start with{Gold=-1}],[])==null,"invalid accounting");
        Check(RunReport.Read([start with{Hurt=-1}],[])==null,"negative damage");
        Check(RunReport.Read([start with{Hurt=int.MaxValue},store with{Hurt=10}],[]).OtherDamage>int.MaxValue,
            "large sums remain nonnegative");
        Check(book.Floors.Length==6 && book.Damage==91 && book.Automatic==2 && book.Picks.Length==4,
            "report leaves original ledger untouched");
        var b=new Bridge();b.ObserveDefeat();
        Check(b.LastLoss==null,"no live run");
        void Ignore(Action<RunManager,RunState,Player,Row> change,string label){
            var m=RunManager.Instance=new RunManager();
            var run=RunSession.State=new RunState();
            change(m,run,run.Players[0],run.CurrentMapPointHistoryEntry.PlayerStats[0]);
            var old=b.LastLoss;
            b.ObserveDefeat();
            Check(ReferenceEquals(old,b.LastLoss),label);
        }
        Ignore((m,r,p,h)=>m.HasRunEnded=false,"pending loss, revive or room restart");
        Ignore((m,r,p,h)=>m.WinTime=10,"completed victory");
        Ignore((m,r,p,h)=>m.IsAbandoned=true,"abandoned");
        Ignore((m,r,p,h)=>m.IsGameOver=false,"no game-over receipt");
        Ignore((m,r,p,h)=>m.IsCleaningUp=true,"transition");
        Ignore((m,r,p,h)=>m.NetService.Type=NetGameType.Multiplayer,"not singleplayer");
        Ignore((m,r,p,h)=>r.Players.Add(p),"multiple players");
        Ignore((m,r,p,h)=>p.RunState=new RunState(),"wrong run");
        Ignore((m,r,p,h)=>p.IsDead=false,"zero hp but not dead");
        Ignore((m,r,p,h)=>p.CurrentHp=3,"alive");
        Ignore((m,r,p,h)=>r.CurrentMapPointHistoryEntry=new Entry(),"old history tail");
        Ignore((m,r,p,h)=>r.CurrentMapPointHistoryEntry.PlayerStats.Add(h),"unverified row owner");
        Ignore((m,r,p,h)=>h.PlayerId=1,"wrong player");
        Ignore((m,r,p,h)=>h.CurrentHp=1,"stale health");
        Ignore((m,r,p,h)=>r.TotalFloor=2,"missing floor");
        Ignore((m,r,p,h)=>h.MaxHp++,"different max hp");
        Ignore((m,r,p,h)=>h.CurrentGold++,"stale gold");
        Ignore((m,r,p,h)=>h.HpHealed=-1,"negative healing");
        Ignore((m,r,p,h)=>h.GoldSpent=-2,"negative spending");
        b.historyOwner=RunSession.State=new RunState();
        b.Book.Track(new(1,false,"picked","best",.25,.50));
        b.ObserveDefeat();
        Check(b.LastLoss is {FightDamage:33,Manual:1,Bottles:1,Gap:{Actual:"picked"}} &&
            b.LastLoss.Next(true).Contains("余 1 瓶"),"verified death and advice owner");
        var retained=b.LastLoss;
        b.Book.Clear();RunSession.State.CurrentMapPointHistoryEntry.PlayerStats[0].DamageTaken=10;
        b.ObserveDefeat();
        Check(ReferenceEquals(retained,b.LastLoss)&&retained.FightDamage==33,"immutable same-run snapshot");
        Ignore((m,r,p,h)=>m.HasRunEnded=false,"new run retains latest loss");
        b.Book.Track(new(1,true,"old","old",.25,.25));
        RunManager.Instance=new RunManager();RunSession.State=new RunState();
        b.ObserveDefeat();
        Check(!ReferenceEquals(b.LastLoss,retained)&&b.LastLoss.Gap==null&&b.LastLoss.Automatic==0,
            "new loss supersedes old, stale model choices excluded");
        retained=b.LastLoss;
        var delayed=RunSession.State=new RunState();
        delayed.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentHp=33;
        b.ObserveDefeat();
        delayed.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentHp=0;
        delayed.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentGold=1;
        b.ObserveDefeat();
        Check(ReferenceEquals(b.LastLoss,retained),"wait for synced hp and gold");
        delayed.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentGold=62;
        b.ObserveDefeat();
        Check(!ReferenceEquals(b.LastLoss,retained),"capture once on third eligible tick");
        retained=b.LastLoss;
        var timeout=RunSession.State=new RunState();
        timeout.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentHp=10;
        for(int i=0;i<3;i++)b.ObserveDefeat();
        timeout.CurrentMapPointHistoryEntry.PlayerStats[0].CurrentHp=0;
        for(int i=0;i<100;i++)b.ObserveDefeat();
        Check(ReferenceEquals(b.LastLoss,retained),"bounded reads after three attempts");
        return n;
    }
}
