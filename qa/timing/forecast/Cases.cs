using System;

namespace PrismHUD;
public static class ForecastChecks
{
    sealed record Actor(int Id);
    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var clock=new ForecastCadence();
        var here=new ForecastStamp(new Actor(1),new Actor(2),new Actor(3),4,4,true,34,80,5,3,2,5,18,false);
        Check(clock.Due(here,100,false),"first sample");
        clock.Accept(here,100);
        Check(!clock.Due(here,229,false)&&clock.Due(here,230,false),"stable rate unchanged");
        Check(clock.Due(here,99,false),"clock reset");
        Check(!clock.Due(here,100,true)&&clock.Due(here,145,true),"settling icons refresh on next HUD tick");
        foreach(var changed in new[]{
            here with{Room=new Actor(1)},here with{Combat=new Actor(2)},here with{Player=new Actor(3)},
            here with{Turn=5},here with{Round=5},here with{Acting=false},here with{HP=33},
            here with{MaxHP=81},here with{Block=11},here with{Energy=2},here with{Stars=3},
            here with{Cards=4},here with{NextAction=19},here with{NextAction=null},here with{Waiting=true}})
            Check(clock.Due(changed,145,false),"old frame was reused");
        clock.Clear();Check(clock.Due(here,145,false),"leave combat");
        // A 45 ms real HUD tick, versus one synthetic action every 450 game ms.
        foreach(uint speed in new uint[]{1,3,10,20}){
            clock.Clear();
            int oldMisses=0;uint before=0;ulong oldAt=0;
            for(ulong tick=0;tick<30;tick++){
                ulong now=tick*45;uint action=(uint)(now*speed/450);
                var board=here with{NextAction=action};
                bool read=clock.Due(board,now,false);
                if(action!=before && now<oldAt)oldMisses++;
                if(now>=oldAt)oldAt=now+130;
                if(action!=before)Check(read,"late display at "+speed+"x");
                if(read)clock.Accept(board,now);
                before=action;
            }
            if(speed>=10)Check(oldMisses>0,"fixture must expose stale frames on the old cadence");
        }
        return n;
    }
}
