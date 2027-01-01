using System;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class PurchaseCases
{
    static readonly ModelId Relic=new("RELIC","KUNAI"),Bottle=new("POTION","FIRE_POTION"),Card=new("CARD","IMPATIENCE");
    sealed class Sample {
        internal readonly RunManager Manager=RunManager.Instance=new RunManager();
        internal readonly RunState Run=RunSession.State=new RunState();
        internal readonly Bridge Hud=new();
        internal readonly Player Me=RunSession.Local=new Player();
        internal readonly PlayerMapPointHistoryEntry Earlier=new(){Spent=90,Gained=21,Lost=5,Stolen=4,Balance=76,
            Gear=[Relic],Bottles=[Bottle,Bottle],Cards=[Card],Added=[new(),new(),new()],Removed=[new()]};
        internal readonly PlayerMapPointHistoryEntry Later=new(){Spent=70};
        internal readonly Point NotShop=new(){MapPointType=MapPointType.Monster,Rooms=[new(RoomType.Monster)],
            Stats=[new(){Forbidden=true}]};
        internal readonly Point First=new(),Current=new();
        internal Sample(){
            PilotGuard.Moving=false;Me.RunState=Run;Run.Players.Add(Me);
            First.Stats.Add(Earlier);Current.Stats.Add(Later);
            Run.MapPointHistory=[[NotShop,First],[Current]];
            Run.TotalFloor=3;Run.CurrentMapPointHistoryEntry=Current;
        }
        internal PurchaseLedger Read()=>Hud.ReadPurchases();
    }
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);n++;}
        var s=new Sample();
        var display=s.Read();
        Check(display.Rows.Length==2&&s.NotShop.Reads==0&&s.Hud.Errors==0,"only shop floors inspected");
        var latest=display.Rows[0];var past=display.Rows[1];
        Check(latest is {Floor:3,Act:2,Pending:true,Balance:null,Spent:70,Recorded:false} &&
            latest.Status.Contains("未结算") && s.Later.BalanceReads==0,"no active floor balance");
        Check(past is {Floor:2,Act:1,Pending:false,Complete:true,Recorded:true,Spent:90,Gained:21,
            Lost:5,Stolen:4,Balance:76,Added:3,Removed:1},"settlement and independent categories");
        Check(past.Theft=="净被盗 4"&&display.Summary.Contains("90 金"),"do not include loss, theft or open floor");
        Check(past.Items.Select(i=>i.Name).SequenceEqual(["苦无","火焰药水","火焰药水","心神不宁"]) &&
            past.Items.All(i=>i.Known),"explicit receipt categories and repeats");
        Check(past.Items.Single(i=>i.Id=="IMPATIENCE").Label=="无色牌 · 心神不宁" && past.CardNote.Contains("整层"),
            "do not add cards gained to purchases");
        s.Earlier.Gear.Clear();s.Earlier.Cards.Clear();s.Earlier.Bottles.Clear();s.Earlier.Stolen=-7;
        var gone=s.Read().Rows[1];
        Check(!gone.Recorded && gone.Added==3 && gone.Removed==1 && gone.Spent==90,"spent or deck changes not purchases");
        Check(gone.Theft=="净追回 7" && gone.Gained==21 && gone.Lost==5,"recoveries reduce theft, not gains");
        Check(past.Items.Length==4 && past.Stolen==4,"rendered evidence detached from live history");
        s.Earlier.Gear.Add(Relic);s.Earlier.Spent=0;
        Check(s.Read().Rows[1] is {Recorded:true,Spent:0,Complete:true},"bought list does not require a nonzero price");
        s.Earlier.Stolen=int.MinValue;
        Check(s.Read().Rows[1].Theft=="净追回 2147483648","signed recovery bound");
        s.Later.Bottles.Add(Bottle);s.Run.CurrentRoom=new object();
        Check(s.Read().Rows[0] is {Pending:true,Recorded:true,Balance:null},"inventory closed but next floor not entered");
        s.Run.CurrentMapPointHistoryEntry=new Point{MapPointType=MapPointType.RestSite,Rooms=[new(RoomType.RestSite)]};
        s.Run.TotalFloor++;s.Run.MapPointHistory[^1].Add(s.Run.CurrentMapPointHistoryEntry);
        Check(s.Read().Rows[0] is {Pending:false,Balance:0} && s.Read().Summary.Contains("70 金"),"next point settles last shop");

        s=new();s.Earlier.Gear=[new("MOD","OTHER"),new("MISSING","FOO")];
        s.Earlier.Cards=[new("RELIC","KUNAI")];s.Earlier.Bottles=[new("POTION","BAD"),new("POTION","UNKNOWN"),Bottle];
        var uncertain=s.Read().Rows[1];
        Check(uncertain.Items.Length==6 && uncertain.Items.Count(i=>i.Known)==1 &&
            uncertain.Items.Single(i=>i.Known).Id==Bottle.Entry,"bad model or title is isolated");
        Check(uncertain.Items.Single(i=>i.Kind=="无色牌") is {Known:false,Name:"ID: KUNAI"} &&
            uncertain.Items.Any(i=>i.Name=="ID: OTHER"),"wrong kind and unknown ID retain the receipt");
        s.Earlier.Gear=[null,new("RELIC",""),new("RELIC","a\nb"),new("RELIC",new string('x',129)),Relic];
        s.Earlier.Cards=null;s.Earlier.Bottles=[];
        Check(s.Read().Rows[1] is {Complete:false,Recorded:true,Items.Length:1},"partial malformed lists");
        s.Earlier.Added=null;s.Earlier.Removed=null;s.Earlier.Gained=-1;s.Earlier.Balance=-1;
        Check(s.Read().Rows[1] is {Added:null,Removed:null,Gained:null,Balance:null,Complete:false},
            "missing counters and negative money are not zero");

        s=new();
        var foreign=new PlayerMapPointHistoryEntry{Forbidden=true,PlayerId=77,Spent=999,Gear=[Relic]};
        s.First.Stats.Insert(0,foreign);
        Check(s.Read().Rows[1].Spent==90&&foreign.Reads==0,"only the actual seat");
        s.First.Stats=[foreign];
        var orphan=s.Read();
        Check(orphan.Rows[1] is {Complete:false,Recorded:false,Spent:null,Balance:null,Lost:null,Added:null} &&
            s.Hud.Errors==0 && !orphan.Summary.Contains("0 金"),"no foreign disclosure or fabricated zero");
        s.First.Stats=[new(){Forbidden=true},new(){Forbidden=true}];
        Check(!s.Read().Rows[1].Complete && s.Hud.Errors==0,"duplicate local identity rejected");
        s.First.Stats.Clear();
        Check(!s.Read().Rows[1].Recorded && s.Read().Rows[1].Theft=="净被盗 —","missing history row");
        var sum=PurchaseLedger.Collect([past,orphan.Rows[1] with{Floor=6},latest]);
        Check(sum.Summary.Contains("可核支出 90 金")&&sum.Rows[0].Floor==6,"partial totals separate from settled totals");
        Check(PurchaseLedger.Collect([]).Rows.Length==0,"empty list");
        Check(PurchaseLedger.Collect([past with{Spent=int.MaxValue},past with{Spent=1}]).Summary.Contains("2147483648"),
            "long aggregate");

        void NonShop(MapPointType kind,params RoomType[] rooms){
            var sample=new Sample();
            sample.First.MapPointType=kind;
            sample.First.Rooms=rooms.Select(r=>new RoomRow(r)).ToList();
            Check(sample.Read().Rows.Length==1&&sample.First.Reads==0,"untrusted shop identity: "+kind);
        }
        NonShop(MapPointType.Monster,RoomType.Shop);
        NonShop(MapPointType.Ancient);
        NonShop(MapPointType.Unknown);
        NonShop(MapPointType.Unknown,RoomType.Event,RoomType.Shop);
        NonShop(MapPointType.Shop,RoomType.Event);
        s=new();s.First.MapPointType=MapPointType.Unknown;s.Current.MapPointType=MapPointType.Unknown;
        s.Current.Rooms=[];
        Check(s.Read().Rows.Length==2,"unknown resolved to actual shops");
        s.Run.CurrentRoom=new object();
        Check(s.Read().Rows.Length==1,"question mark without evidence is not a shop");

        void Reject(Action<Sample> change,string note,bool during=false){
            var sample=new Sample();
            if(during)sample.Earlier.During=()=>change(sample);else change(sample);
            Check(sample.Read()==null&&sample.Hud.Errors==0,note);
        }
        foreach(var kind in new[]{NetGameType.Host,NetGameType.Client,NetGameType.Fake})
            Reject(x=>x.Manager.NetService.Type=kind,"not singleplayer");
        Reject(x=>x.Hud.Solo=false,"HUD veto");
        Reject(x=>x.Manager.IsCleaningUp=true,"cleanup");
        Reject(x=>x.Manager.HasRunEnded=true,"run ended");
        Reject(x=>x.Manager.IsInProgress=false,"not running");
        Reject(x=>x.Manager.IsChangingRooms=true,"room transition");
        Reject(x=>x.Run.Players.Add(new()),"extra player");
        Reject(x=>x.Run.TotalFloor++,"history incomplete");
        Reject(x=>x.Run.CurrentMapPointHistoryEntry=x.First,"stale tail");
        Reject(x=>RunSession.State=new(),"run replaced",true);
        Reject(x=>RunSession.Local=new Player{RunState=x.Run},"same ID, new local player",true);
        Reject(x=>x.Me.NetId++,"seat changed",true);
        Reject(x=>x.Earlier.PlayerId++,"receipt ownership changed",true);
        Reject(x=>x.Run.CurrentRoom=new MerchantRoom(),"new room",true);
        Reject(x=>x.Run.CurrentMapPointHistoryEntry=new Point(),"new floor",true);
        Reject(x=>x.Run.TotalFloor--,"history count changed",true);
        Reject(x=>PilotGuard.Moving=true,"transition during read",true);
        return n;
    }
}
