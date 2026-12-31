using System;
using System.Collections.Generic;
namespace PrismHUD;
public static class TransferCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;}
        var plan=new RematchPlan();
        var key=new FightKey(712,23,1,7,2,4,"A","HALL","open");
        var danger=new Threat(30,91,0,2,56,1,1,0,true){Turn=12};
        ReplayMove a=new("strike",0,"one"), b=new("strike",0,"two"), c=new("guard",0,"");
        var options=new HashSet<ReplayMove>{a,b};
        Check(!plan.CanExplore && plan.PendingTicket==null && plan.MatchedTicket==null,"initial state");
        plan.Enter(key,0);
        plan.Avoid([],"S",options,out _);
        Check(plan.Arm(danger,true,12,[a],300)&&plan.CanExplore,"untried target");
        var ticket=plan.PendingTicket;
        Check(ticket!=null && plan.MatchedTicket==null,"no match before entry");
        Check(plan.Enter(key,400)==RetryStart.Matched && ReferenceEquals(plan.MatchedTicket,ticket),"exact receipt");
        Check(plan.PendingTicket==null&&!plan.CanExplore,"not reusable");
        Check(plan.Avoid([],"S",options,out _)?.SetEquals([a])==true,"same card, new target");
        Check(plan.Arm(danger,true,12,[b],500)&&!plan.CanExplore,"exhausted fork");
        plan.Enter(key,600);
        plan.Avoid([],"S",options,out _);
        plan.Avoid([a],"next",[c,b],out _);
        Check(plan.Arm(danger,true,12,[a,c],700)&&plan.CanExplore,"later fork after identical prefix");
        plan.Continued(12,3);
        Check(plan.PendingTicket==null&&!plan.CanExplore,"manual action cancels");
        plan.Arm(danger,true,12,[a,c],800);
        Check(plan.Enter(key with{Opening="different"},900)==RetryStart.OpeningChanged &&
            plan.MatchedTicket==null && plan.Attempts==0,"different opening clears evidence");
        plan.Enter(key,950);plan.Avoid([],"S",options,out _);plan.Arm(danger,true,12,[a],1000);
        Check(plan.Enter(key,1201001)==RetryStart.Expired && plan.MatchedTicket==null,"expired");
        plan.Avoid([],"S",options,out _);plan.Arm(danger,true,12,[b],1300000);
        Check(plan.Enter(key with{Seed=24},1300300)==RetryStart.NewRoom && plan.MatchedTicket==null,"other run");
        return n;
    }
}
