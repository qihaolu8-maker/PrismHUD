using System;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace PrismHUD;

public static class DamageCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;}
        var meter=new CombatTotals();
        var cm=CombatManager.Instance=new CombatManager();
        var history=(HistoryList)cm.History.Entries;
        var rows=history.Data;
        var fight=new Battle();
        var me=new Player();var peer=new Player();
        var actor=me.Creature;
        actor.CombatState=peer.Creature.CombatState=fight;
        var pet=new Creature{PetOwner=me};
        var otherPet=new Creature{PetOwner=peer};
        var foe=new Creature{IsEnemy=true};
        var foe2=new Creature{IsEnemy=true};
        void Hit(Creature dealer,Creature target,int hp,int guard=0,int excess=0)
            =>rows.Add(new DamageReceivedEntry(dealer,target,new(hp,guard,excess)){
                Round=actor.CombatState.RoundNumber,Side=actor.CombatState.CurrentSide,
                Turns=[(me,me.TurnNumber),(peer,peer.TurnNumber)]});
        void Expect(long own,long loss,long guard,string name){
            var actual=meter.Read(me);
            Check(actual.Ready && actual.Dealt==own && actual.PlayerDealt+actual.PetDealt==own &&
                actual.Taken==loss && actual.Blocked==guard && actual.Turns==me.TurnNumber,name+": "+actual);
        }
        void Turn(long? value,string name){
            var result=meter.Read(me);
            Check(result.Ready && result.TurnReady==value.HasValue && result.TurnDealt==value.GetValueOrDefault(),
                name+": "+result);
        }

        Check(meter.Read(null)==default,"no player");
        Expect(0,0,0,"no damage is different from unavailable");
        Turn(0,"known empty player turn");
        rows.Add(new CombatHistoryEntry());
        Hit(actor,foe,5,13,999);Hit(actor,foe,0,7);Hit(actor,foe2,9);
        Expect(14,0,0,"multiple hits, capped HP, no overkill or enemy block");
        Hit(pet,foe,4,1,8);Hit(otherPet,foe,12,0,37);Hit(peer.Creature,foe,22);
        Hit(foe,foe2,14);Hit(null,foe,13);Hit(actor,peer.Creature,3);
        Expect(18,0,0,"only our attacks and pet attacks against enemies");
        Hit(foe,pet,7,3);Hit(foe,peer.Creature,10,6);
        Hit(foe,actor,6,3,9);Hit(foe,actor,0,6);Hit(actor,actor,2,1);Hit(null,actor,4);
        Expect(18,12,10,"incoming includes self-damage and unknown sources, excludes pet");
        var snapshot=meter.Read(me);
        Check(snapshot is {PlayerDealt:14,PetDealt:4,PeakHit:9,Overkill:1007,TurnDealt:18,TurnReady:true},
            "split, overkill and peak exclude allied, enemy, blocked and self damage");
        history.Reads=0;CombatHistoryEntry.PredicateCalls=0;
        bool steady=true;
        for(int i=0;i<100;i++)steady&=meter.Read(me)==snapshot;
        Check(steady,"100 steady HUD reads do not inflate totals");
        Check(history.Reads<=100,"idle cost independent of history size");
        Check(CombatHistoryEntry.PredicateCalls<=100,"idle turn check is constant");
        me.TurnNumber++;
        Expect(18,12,10,"new turn without damage");
        Turn(0,"extra player turn without a new round");
        Check(meter.Read(peer) is {Ready:true,Dealt:34,PlayerDealt:22,PetDealt:12,Taken:13,Blocked:6,Turns:1,
            TurnDealt:0,Overkill:37,PeakHit:22},"switching viewer recomputes local share");
        Expect(18,12,10,"restoring original viewer");
        Hit(pet,foe,31,2,13);
        Check(meter.Read(me) is {Dealt:49,PetDealt:35,PeakHit:31,Overkill:1020,TurnDealt:31},
            "pet can set the peak; prior-turn hit excluded");
        peer.TurnNumber++;
        Turn(0,"another player's extra turn also changes the SDK turn stamp");
        Hit(actor,foe,7);Turn(7,"new local contribution");
        fight.CurrentSide=CombatSide.Enemy;
        Hit(actor,foe,3);Hit(pet,foe,2);
        Turn(null,"enemy phase has no local turn value");
        Expect(61,12,10,"retaliation still belongs to overall damage");
        fight.CurrentSide=CombatSide.Player;fight.RoundNumber++;
        Turn(0,"next round without a player counter change");
        me.Phase=PlayerTurnPhase.AutoPrePlay;
        Hit(pet,foe,15);
        Turn(null,"no current number during pre-play");
        me.Phase=PlayerTurnPhase.Play;
        Turn(15,"SDK counts this turn's pre-play hit");
        cm.IsStarting=true;Turn(null,"starting");cm.IsStarting=false;
        cm.IsEnemyTurnStarted=true;Turn(null,"enemy turn already started");cm.IsEnemyTurnStarted=false;
        cm.EndingPlayerTurnPhaseOne=true;Turn(null,"end phase one");cm.EndingPlayerTurnPhaseOne=false;
        cm.EndingPlayerTurnPhaseTwo=true;Turn(null,"end phase two");cm.EndingPlayerTurnPhaseTwo=false;
        me.Phase=PlayerTurnPhase.AutoPostPlay;Turn(null,"post-play");me.Phase=PlayerTurnPhase.Play;
        fight.RoundNumber++;Turn(0,"new round with no new history rows");
        Hit(actor,foe,8);Hit(pet,foe,6);Turn(14,"one phase, two sources");
        fight.CurrentSide=CombatSide.None;Turn(null,"unknown side");
        fight.CurrentSide=CombatSide.Player;me.TurnNumber=0;Turn(null,"unknown turn number");
        me.TurnNumber=3;

        rows.Clear();
        Expect(0,0,0,"clear before next poll");
        Check(meter.Read(me) is {PetDealt:0,Overkill:0,PeakHit:0,TurnDealt:0},"clear removes all details");
        Hit(actor,foe,50);
        Expect(50,0,0,"one new hit");
        rows.Clear();Hit(actor,foe,12);
        Expect(12,0,0,"same-length clear and refill");
        Check(meter.Read(me) is {PeakHit:12,TurnDealt:12},"no stale peak or turn after equal-length refill");
        rows.Clear();Hit(actor,foe,1);Hit(foe,actor,4,5);
        Expect(1,4,5,"longer clear and refill");
        cm.CurrentCombatId=new CombatId(2);
        Expect(0,0,0,"old prefix does not migrate to new combat id");
        Check(meter.Read(me) is {PeakHit:0,TurnReady:true,TurnDealt:0},"new fight without old peak");
        Hit(actor,foe,7);Expect(7,0,0,"new attack only");
        actor.CombatState=new Battle();me.TurnNumber=1;
        Expect(0,0,0,"room restart, same id but new combat instance");
        Check(meter.Read(me) is {PeakHit:0,TurnDealt:0,PlayerDealt:0},"restart resets details");
        rows.Clear();Hit(actor,foe,3);
        Expect(3,0,0,"repopulated after restart");
        meter.Reset();
        Expect(3,0,0,"late attachment recomputes live battle");

        cm.IsInProgress=false;Check(meter.Read(me)==default,"menu");
        cm.IsInProgress=true;cm.IsEnding=true;Check(meter.Read(me)==default,"settling");
        cm.IsEnding=false;cm.CurrentCombatId=null;Check(meter.Read(me)==default,"partial setup");
        cm.CurrentCombatId=new CombatId(3);actor.CombatState=null;Check(meter.Read(me)==default,"detached actor");
        actor.CombatState=fight;fight.Live=false;Check(meter.Read(me)==default,"preview");
        fight.Live=true;me.PlayerCombatState=null;Check(meter.Read(me)==default,"no turn data");
        me.PlayerCombatState=me;cm.History.Entries=rows.Where(_=>true);
        Check(meter.Read(me)==default,"unsupported non-indexable history");
        cm.History.Entries=history;
        rows.Clear();history.Reads=0;
        for(int i=0;i<CombatTotals.Batch+1;i++)Hit(actor,foe,int.MaxValue,0,int.MaxValue);
        Check(meter.Read(me)==default && history.Reads<=CombatTotals.Batch+1,"bounded backfill does not publish partial data");
        history.Reads=0;
        Expect((long)(CombatTotals.Batch+1)*int.MaxValue,0,0,"large totals without overflow");
        Check(history.Reads<=3,"continued from previous cursor");
        snapshot=meter.Read(me);
        Check(snapshot.PlayerDealt==snapshot.Dealt && snapshot.Overkill==snapshot.Dealt &&
            snapshot.PeakHit==int.MaxValue && snapshot.TurnDealt==snapshot.Dealt,"64-bit detail totals");
        rows.Clear();
        for(int i=0;i<CombatTotals.Batch+2;i++)Hit(actor,foe,6);
        Check(meter.Read(me)==default,"partial turn hidden during backfill");
        me.TurnNumber++;
        Hit(pet,foe,19);
        history.Reads=0;
        Turn(19,"mid-backfill turn change excludes both processed and unprocessed older hits");
        Check(history.Reads<=5,"no rescan on phase change during backfill");
        rows.Clear();
        for(int i=0;i<CombatTotals.Batch+2;i++)Hit(foe,actor,9);
        Check(meter.Read(me)==default,"second backfill");
        rows.Clear();Hit(foe,actor,1,2);
        Expect(0,1,2,"clear during backfill cancels prior damage");
        for(int i=0;i<CombatTotals.Batch+2;i++)Hit(actor,foe,99);
        Check(meter.Read(me)==default,"history grows beyond budget");
        cm.CurrentCombatId=new CombatId(4);
        Hit(actor,foe,8);
        Expect(8,0,0,"combat change skips even previously unprocessed old rows");
        return n;
    }
}
