using System;
using System.Linq;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Map {
    enum MapPointType {RestSite,Monster}
    sealed class Point {
        internal MapPointType MapPointType;
        internal List<string> RestSiteChoices=[];
        internal Point GetEntry(ulong id)=>id==1?this:null;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        internal ulong NetId=1;
        internal Run RunState;
    }
}
namespace MegaCrit.Sts2.Core.Entities.RestSite {class RestSiteOption {internal bool IsEnabled=true;}}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {class NRestSiteRoom {internal static NRestSiteRoom Instance=new();}}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Map {class NMapScreen {}}
namespace MegaCrit.Sts2.Core.Rooms {class RestSiteRoom {internal List<RestSiteOption> Options=[];}}
namespace Sts2Headless {
    enum ActionKind {RestOption,Leave,MapMove,SelectCard}
    enum DecisionKind {RestSite,Map,CardSelect,Event}
    record Choice(ActionKind Kind,object A=null);
    record Decision(DecisionKind Kind,List<Choice> Choices);
    class Run {
        internal object CurrentRoom;
        internal Point CurrentMapPointHistoryEntry;
        internal Player Me;
    }
    static class RunSession {
        public static Run State;
        public static Player TrySoloPlayer(Run run)=>run?.Me;
    }
}
namespace PrismHUD {
public static class CampCases {
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);n++;}
        var p=new Player();var room=new RestSiteRoom();
        var run=RunSession.State=p.RunState=new(){Me=p,CurrentRoom=room};
        var view=NRestSiteRoom.Instance;var map=new NMapScreen();
        var heal=new RestSiteOption();var forge=new RestSiteOption();var unavailable=new RestSiteOption{IsEnabled=false};
        room.Options.AddRange([heal,forge,unavailable]);
        Choice Rest(RestSiteOption o)=>new(ActionKind.RestOption,o);
        var leave=new Choice(ActionKind.Leave);var move=new Choice(ActionKind.MapMove);
        var rest=Rest(heal);var smith=Rest(forge);var disabled=Rest(unavailable);
        var forged=Rest(new RestSiteOption());
        Decision Camp(params Choice[] a)=>new(DecisionKind.RestSite,a.ToList());
        var travel=new Decision(DecisionKind.Map,[move]);
        var gate=new CampGate();
        Check(!gate.LateProceed(run,true,900),"never blocks without F7 travel");
        gate.Depart(run,1000);
        Check(!gate.LateProceed(run,false,1001),"not changing rooms");
        Check(gate.LateProceed(run,true,1002),"overlapping auto-proceed");
        Check(!gate.LateProceed(new Run(),true,1002),"different run");
        Check(!gate.LateProceed(run,true,999),"invalid clock");
        Check(!gate.LateProceed(run,true,16000),"expired transition");
        foreach(int speed in new[]{1,3,10,20}){
            var floor=run.CurrentMapPointHistoryEntry=new();
            ulong t=10000;
            var offered=Camp(rest,leave,disabled,smith,forged);
            Check(gate.Check(p,view,offered,null,t) && offered.Choices.SequenceEqual([rest,smith]),"exclude leave and stale options");
            Check(gate.Check(p,view,offered,smith,t),"valid smith");
            Check(!gate.Check(p,view,offered,leave,t),"no recorded result yet");
            Check(CampGate.Receipt(p)==null,"click alone is not completion");
            Check(gate.Check(p,new object(),new(DecisionKind.CardSelect,[new(ActionKind.SelectCard)]),null,t),"nested upgrade UI");
            Check(!gate.Check(p,map,travel,null,t),"early map prevented");
            Check(!gate.Check(p,map,travel,move,t+5),"submission also checked");
            Check(travel.Choices.Single()==move,"never edit map destinations");
            Check(!gate.Check(p,view,offered,forged,t+10),"detached option");
            forge.IsEnabled=false;
            Check(!gate.Check(p,view,offered,smith,t+15),"disabled since evaluation");
            forge.IsEnabled=true;
            Check(!gate.Check(p,new NRestSiteRoom(),offered,rest,t+20),"different room node");
            Check(!gate.Check(p,view,Camp(leave),null,t+25),"animation with empty selector");
            floor.RestSiteChoices.Add(speed%2==0?"SMITH":"HEAL");
            Check(CampGate.Receipt(p)==floor.RestSiteChoices[0],"success belongs to the local player");
            t+=50;
            Check(!gate.Check(p,view,Camp(leave),null,t) && gate.Note.Contains("已完成"),"visible receipt");
            Check(!gate.Check(p,map,travel,null,t+CampGate.Settle-1),"readable at any speed");
            Check(gate.Check(p,map,travel,null,t+CampGate.Settle),"map after success");
            Check(gate.Check(p,map,travel,move,t+CampGate.Settle) && gate.Note=="","only after completion");
            floor.RestSiteChoices.Clear();
            Check(!gate.Check(p,map,travel,move,t+2200),"consent revoked");
            Check(!gate.Check(p,map,travel,null,t+2200+CampGate.Timeout) && gate.Pause,"no endless wait");
            gate.Clear();
        }
        var stale=run.CurrentMapPointHistoryEntry=new(){RestSiteChoices=["HEAL"]};
        gate.Check(p,map,travel,null,3);
        run.CurrentMapPointHistoryEntry=new();
        Check(!gate.Check(p,map,travel,move,4000),"previous camp cannot authorize the next one");
        run.CurrentMapPointHistoryEntry=stale;p.NetId=2;
        Check(!gate.Check(p,map,travel,move,5000),"another player");
        p.NetId=1;run.CurrentRoom=new object();
        run.CurrentMapPointHistoryEntry=new();
        Check(!gate.Check(p,map,travel,move,5100),"map overlay retains this floor's obligation");
        run.CurrentMapPointHistoryEntry.MapPointType=MapPointType.Monster;
        Check(gate.Check(p,map,travel,move,5200),"unrelated floor");
        Check(gate.Check(p,new object(),new(DecisionKind.Event,[leave]),leave,5300),"leave event unaffected");
        return n;
    }
}
}
