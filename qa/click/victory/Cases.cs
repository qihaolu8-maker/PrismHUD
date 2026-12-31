using System;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;
public static class VictoryCases
{
    public static int Run()
    {
        int checks=0,reports=0,id=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
        var cm=CombatManager.Instance=new();
        var history=cm.History;
        var hero=new Player();
        var pet=new Creature{PetOwner=hero};
        var foe=new Creature{IsEnemy=true};
        RunState run=null;
        CombatRoom room=null;
        void Reset(){
            cm.IsInProgress=cm.IsEnding=false;
            cm.CurrentCombatId=null;
            history.Clear();
        }
        void Begin(int floor,bool newRun=false){
            Reset();
            if(newRun)run=RunSession.State=new RunState{Players={hero}};
            var state=new CombatState(run);
            run.CurrentRoom=room=new CombatRoom(state);
            run.TotalFloor=floor;
            hero.Creature.CombatState=state;hero.PlayerCombatState=hero;hero.TurnNumber=1;
            cm.CurrentCombatId=new CombatId(++id);
            cm.Setup(state);cm.IsInProgress=true;
        }
        void Hit(Creature source,Creature target,int hp,int block=0,int excess=0)=>
            history.Add(new DamageReceivedEntry(source,target,new(hp,block,excess)));
        void Finish(){
            cm.IsInProgress=false;history.Clear();
            hero.PlayerCombatState=null;
            cm.Win(room);cm.End(room);
        }
        using var log=new LastVictory((area,ex)=>reports++);
        log.Attach();log.Attach();Check(cm.Subscribers==4,"attach once");
        Begin(3,true);Check(!log.Read().HasValue,"no empty victory");
        Hit(hero.Creature,foe,22,3);Hit(null,foe,15);
        Hit(foe,hero.Creature,5,6);Hit(hero.Creature,hero.Creature,4,2);
        Hit(new Creature{PetOwner=new Player()},foe,102);
        hero.TurnNumber=4;cm.IsEnding=true;
        Hit(pet,foe,8,0,15);
        cm.IsInProgress=false;
        history.Clear();
        Check(!log.Read().HasValue,"clear is not a victory");
        hero.PlayerCombatState=null;
        cm.Win(room);cm.End(room);Reset();
        var first=log.Read();
        Check(first is {Floor:3,Totals:{Ready:true,Turns:4,PlayerDealt:22,PetDealt:8,Dealt:30,
            Taken:9,Blocked:8,Overkill:15,PeakHit:22,TurnReady:false,TurnDealt:0}},"last hit and origin split");
        run.CurrentRoom=new object();run.TotalFloor=4;
        Check(log.Read()==first,"same run after leaving the room");
        Begin(5);Hit(hero.Creature,foe,999);
        Check(log.Read()==first,"live totals never replace completed battle");
        cm.IsInProgress=false;cm.End(room);Reset();
        Check(log.Read()==first,"loss not published");
        Begin(6);Hit(hero.Creature,foe,100);var obsolete=room;Reset();
        Check(log.Read()==first,"reset and clear not published");
        Begin(6);Hit(hero.Creature,foe,12);
        cm.Win(obsolete);cm.End(obsolete);
        Check(log.Read()==first,"late callbacks rejected");
        Finish();Check(log.Read() is {Floor:6,Totals.Dealt:12},"new encounter same floor replaces correctly");
        Begin(8,true);Check(!log.Read().HasValue,"different run, same player");
        Finish();Check(log.Read() is {Floor:8,Totals.Dealt:0},"a zero damage win is still a result");
        Begin(9);history.Clear();Hit(hero.Creature,foe,17);Finish();
        Check(log.Read()==null,"mid-combat clear cannot create a partial total");
        Begin(10);Hit(hero.Creature,foe,120);
        history.Rows[0]=new CombatHistoryEntry();Hit(hero.Creature,foe,1);Finish();
        Check(log.Read()==null,"replaced history");
        Begin(11);Hit(hero.Creature,foe,55);
        cm.IsInProgress=false;history.Clear();cm.CurrentCombatId=new(++id);
        cm.Win(room);Check(log.Read()==null,"changed combat id");
        Begin(12);Hit(hero.Creature,foe,42);cm.Win(room);
        Check(log.Read()==null,"win without final clear");
        Begin(12);history.Reads=0;
        for(int i=0;i<10000;i++)Hit(hero.Creature,foe,1);
        Finish();
        Check(log.Read() is {Floor:12,Totals.Dealt:10000} && history.Reads<=30000,"incremental over long fights");
        log.Dispose();
        Check(cm.Subscribers==0 && log.Read()==null,"detach removes all callbacks and snapshot");
        Begin(13);Hit(hero.Creature,foe,45);log.Attach();Hit(pet,foe,15);Finish();
        Check(log.Read() is {Floor:13,Totals.Dealt:60},"mid-battle attach with complete prefix");
        log.Dispose();Begin(14);
        for(int i=0;i<CombatTotals.Batch+1;i++)Hit(hero.Creature,foe,1);
        log.Attach();Finish();Check(log.Read()==null,"reject incomplete late attach");
        Begin(15);Hit(hero.Creature,foe,21);
        cm.IsInProgress=false;history.Clear();hero.PlayerCombatState=null;cm.Win(room);
        Check(log.Read() is {Floor:15,Totals.Dealt:21},"publish on win even if ended not yet fired");
        RunSession.State=new RunState{Players={hero}};
        Check(log.Read()==null,"no read on a replaced run before setup");
        RunManager.Instance.Type=NetGameType.Network;
        Begin(16,true);Hit(hero.Creature,foe,100);Finish();Check(log.Read()==null,"not networked");
        RunManager.Instance.Type=NetGameType.Singleplayer;
        Begin(17,true);Hit(hero.Creature,foe,110);run.Players.Add(new Player());Finish();
        Check(log.Read()==null,"no cross-player publishing");
        Check(reports==0,"healthy callbacks");
        Begin(18,true);Hit(hero.Creature,foe,15);Hit(null,null,3);Finish();
        Check(reports==1 && log.Read()==null,"exception contained and snapshot discarded");
        Begin(19);Hit(hero.Creature,foe,10);Finish();
        Check(log.Read() is {Floor:19,Totals.Dealt:10},"next encounter recovers");
        cm.Win(room);cm.End(room);
        Check(log.Read() is {Floor:19,Totals.Dealt:10},"duplicate completion cannot erase a win");
        Begin(20);Hit(hero.Creature,foe,23);cm.IsInProgress=false;history.Clear();
        run.Players[0]=new();cm.Win(room);
        Check(log.Read()==null,"player change before win");
        log.Dispose();
        using var brokenReporter=new LastVictory((_,_)=>throw new Exception("test diagnostic error"));
        brokenReporter.Attach();Begin(21,true);Hit(null,null,1);Finish();
        Check(brokenReporter.Read()==null,"observer faults cannot interrupt gameplay");
        return checks;
    }
}
