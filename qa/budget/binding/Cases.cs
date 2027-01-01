using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using Sts2Headless;

namespace PrismHUD;

public static class CampBindingCases
{
    sealed class Sample
    {
        internal Bridge Hud;
        internal RunState Run=new();
        internal RunManager Manager=new();
        internal Player Me;
        internal PlayerMapPointHistoryEntry Other=new(){Forbidden=true,Recorded=["HEAL"],Healing=240};
        internal PlayerMapPointHistoryEntry Smith=new(){Recorded=["SMITH"],Upgrades=[new()]};
        internal PlayerMapPointHistoryEntry Blank=new();
        internal PlayerMapPointHistoryEntry Live=new();
        internal MapPointHistoryEntry First,Second,Last;
        internal Sample(Bridge hud=null){
            PilotGuard.Moving=false;Hud=hud??new();
            RunManager.Instance=Manager;RunSession.State=Run;
            Me=RunSession.Local=new(){RunState=Run};Run.Players.Add(Me);
            MapPointHistoryEntry Floor(MapPointType type,RoomType room,PlayerMapPointHistoryEntry row)=>
                new(){MapPointType=type,Rooms=[new(room)],PlayerStats=[row]};
            First=Floor(MapPointType.RestSite,RoomType.RestSite,Smith);
            Second=Floor(MapPointType.Unknown,RoomType.RestSite,Blank);
            Last=Floor(MapPointType.RestSite,RoomType.RestSite,Live);
            Run.MapPointHistory=[[Floor(MapPointType.Monster,RoomType.Monster,Other),First,
                Floor(MapPointType.Shop,RoomType.Shop,Other)],[Second,Last]];
            Run.TotalFloor=5;Run.CurrentMapPointHistoryEntry=Last;
        }
        internal CampLedger Read()=>Hud.ReadCampLedger();
    }

    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);n++;}
        var sample=new Sample();
        sample.Blank.Healing=9;sample.Blank.Upgrades.Add(new());
        var report=sample.Read();
        Check(report!=null && report.Rows.Length==3 && sample.Hud.Errors==0,"all camps across acts");
        Check(report.Rows.Select(x=>x.Floor).SequenceEqual([5,4,2]),"latest first, floor numbers include non-camps");
        Check(sample.Other.Reads==0 && sample.Run.MapPointHistory[0][0].StatsAccesses==0 &&
              sample.Run.MapPointHistory[0][2].StatsAccesses==0,"non-camp effects never read");
        var smith=report.Rows.Single(x=>x.Floor==2);
        Check(smith is {Act:1,Pending:false,Upgraded:1} && smith.Choices.SequenceEqual(["锻造"]),"global floor and actual upgrade");
        var blank=report.Rows.Single(x=>x.Floor==4);
        var pending=report.Rows.Single(x=>x.Floor==5);
        Check(blank is {Act:2,Pending:false,Recorded:false} && pending is {Act:2,Pending:true,Recorded:false},
            "historical unknown camp is not an unfinished current camp");
        Check(blank.Status=="历史无记录" && pending.Status=="本层未结算","no unearned skip claim");
        Check(!blank.Recorded && blank.Healed==9 && blank.Upgraded==1,"floor gains never imply a choice");
        sample.Live.Recorded.Add("HEAL");sample.Live.Healing=12;
        var updated=sample.Read().Rows.Single(x=>x.Floor==5);
        Check(updated.Pending && updated.Recorded && updated.Status=="本层已记录 · 未结算" &&
            updated.Choices.SequenceEqual(["休息"]),"choice may precede departure");
        Check(pending.Choices.Length==0 && sample.Live.Recorded.SequenceEqual(["HEAL"]),"snapshot does not alias choices");
        sample.Run.CurrentRoom=new object();
        var left=sample.Read().Rows.Single(x=>x.Floor==5);
        Check(!left.Pending && left.Recorded && left.Healed==12,"travel away with current history tail intact");
        sample.Live.Recorded[0]="TOKE";sample.Live.Removals.Add(new());
        Check(sample.Read().Rows.Single(x=>x.Floor==5).Removed==1 && left.Choices[0]=="休息","reread current statistics");

        // The next run has the same local ID, length and floor numbering.
        var again=new Sample(sample.Hud);
        again.Smith.Recorded.Clear();again.Smith.Upgrades.Clear();
        Check(again.Read().Rows.All(x=>!x.Recorded) && smith.Recorded,"previous run must not leak into the new report");
        bool Unverified(CampLedger ledger)=>ledger?.Rows.SingleOrDefault(x=>x.Floor==2) is
            {Complete:false,Choices.Length:0,Healed:null,Upgraded:null,Removed:null,Status:"记录未核实"};
        var different=new PlayerMapPointHistoryEntry{PlayerId=88,Forbidden=true,Recorded=["HEAL"],Healing=123};
        again.First.PlayerStats=[different];
        var orphan=again.Read();
        Check(different.Reads==0 && Unverified(orphan),"wrong player's receipt ignored");
        again.Smith.Recorded.Add("SMITH");again.Smith.Upgrades.Add(new());
        again.First.PlayerStats=[different,again.Smith];
        var shared=again.Read();
        Check(different.Reads==0 && shared.Rows.Single(x=>x.Floor==2) is {Complete:true,Upgraded:1} actual &&
            actual.Choices.SequenceEqual(["锻造"]),"matching by ID, never first row");
        var duplicate=new PlayerMapPointHistoryEntry{Forbidden=true,Recorded=["TOKE"]};
        again.First.PlayerStats=[again.Smith,duplicate];
        Check(Unverified(again.Read()) && duplicate.Reads==0,"duplicate local ID is ambiguous");
        again.First.PlayerStats.Clear();
        Check(Unverified(again.Read()),"missing local ID");
        void NotCamp(MapPointType type,params RoomType[] rooms){
            var s=new Sample();
            s.Second.MapPointType=type;s.Second.Rooms=rooms.Select(kind=>new MapPointRoomHistoryEntry(kind)).ToList();
            s.Blank.Forbidden=true;
            var result=s.Read();
            Check(s.Second.StatsAccesses==0 && s.Blank.Reads==0 && result.Rows.Select(x=>x.Floor).OrderBy(x=>x).SequenceEqual([2,5]),
                "no false attribution or renumbering: "+type+"/"+string.Join(",",rooms));
        }
        NotCamp(MapPointType.Unknown);
        NotCamp(MapPointType.Unknown,RoomType.RestSite,RoomType.Event);
        NotCamp(MapPointType.RestSite,RoomType.Event);
        NotCamp(MapPointType.Monster,RoomType.RestSite);
        NotCamp(MapPointType.Shop,RoomType.RestSite);
        var current=new Sample();
        current.Last.MapPointType=MapPointType.Unknown;current.Last.Rooms.Clear();
        Check(current.Read().Rows.Single(x=>x.Floor==5).Pending,"live camp with no serialized room yet");
        current.Run.CurrentRoom=new();
        Check(current.Read().Rows.All(x=>x.Floor!=5),"leaving an ambiguous final room removes that provisional camp");
        var mismatch=new Sample();mismatch.Run.CurrentMapPointHistoryEntry=mismatch.First;
        Check(mismatch.Read()==null,"tail identity");
        mismatch.Run.CurrentMapPointHistoryEntry=mismatch.Last;mismatch.Run.TotalFloor++;
        Check(mismatch.Read()==null,"unaccounted floor");
        mismatch.Run.TotalFloor--;mismatch.Run.CurrentMapPointHistoryEntry=null;
        Check(mismatch.Read()==null,"live camp without a bound history row");
        mismatch.Run.CurrentMapPointHistoryEntry=mismatch.Last;
        mismatch.Last.MapPointType=MapPointType.Monster;
        Check(mismatch.Read()==null,"room and floor disagree");
        var empty=new Sample();
        empty.Run.CurrentRoom=new();empty.Run.CurrentMapPointHistoryEntry=null;
        empty.Run.TotalFloor=0;empty.Run.MapPointHistory=[[]];
        Check(empty.Read() is {Rows.Length:0},"no visits is distinct from an unavailable run");

        void Deny(Action<Sample> change,string why){
            var s=new Sample();
            change(s);
            Check(s.Read()==null && s.Smith.Reads==0 && s.Live.Reads==0,why);
        }
        Deny(s=>s.Hud.Solo=false,"not solo");
        foreach(var type in new[]{NetGameType.Fake,NetGameType.Host,NetGameType.Client})
            Deny(s=>s.Manager.NetService.Type=type,"network "+type);
        Deny(s=>s.Run.Players.Add(new()),"second player");
        Deny(s=>RunSession.Local=new(){RunState=s.Run},"same ID, mismatched actor");
        Deny(s=>s.Me.RunState=new(),"old run reference");
        Deny(s=>RunSession.State=null,"missing run");
        Deny(s=>PilotGuard.Moving=true,"scene transition");
        Deny(s=>s.Manager.IsChangingRooms=true,"changing rooms");
        Deny(s=>s.Manager.IsCleaningUp=true,"cleanup");
        Deny(s=>s.Manager.IsInProgress=false,"not active");
        Deny(s=>s.Manager.HasRunEnded=true,"ended");

        void Changed(Action<Sample> swap,string why){
            var s=new Sample();
            s.Smith.DuringRead=()=>swap(s);
            Check(s.Read()==null && s.Smith.Reads>0,why);
        }
        Changed(s=>RunSession.State=new(),"run replaced during observation");
        Changed(s=>RunSession.Local=new(){RunState=s.Run},"actor changed during observation");
        Changed(s=>s.Me.NetId++,"seat changed during observation");
        Changed(s=>s.Run.TotalFloor++,"floor changed during observation");
        Changed(s=>s.Run.Players.Add(new()),"second player joined during observation");
        Changed(s=>s.Run.CurrentRoom=new object(),"room replaced during observation");
        Changed(s=>s.Run.CurrentMapPointHistoryEntry=s.First,"history tail changed during observation");
        Changed(s=>PilotGuard.Moving=true,"transition started during observation");
        PilotGuard.Moving=false;
        return n;
    }
}
