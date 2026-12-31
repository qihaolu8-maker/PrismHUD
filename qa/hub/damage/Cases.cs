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
            =>rows.Add(new DamageReceivedEntry(dealer,target,new(hp,guard,excess)));
        void Expect(long own,long loss,long guard,string name){
            var actual=meter.Read(me);
            Check(actual==new DamageSummary(true,own,loss,guard,me.TurnNumber),name+": "+actual);
        }

        Check(meter.Read(null)==default,"no player");
        Expect(0,0,0,"no damage is different from unavailable");
        rows.Add(new CombatHistoryEntry());
        Hit(actor,foe,5,13,999);Hit(actor,foe,0,7);Hit(actor,foe2,9);
        Expect(14,0,0,"multiple hits, capped HP, no overkill or enemy block");
        Hit(pet,foe,4);Hit(otherPet,foe,12);Hit(peer.Creature,foe,22);
        Hit(foe,foe2,14);Hit(null,foe,13);Hit(actor,peer.Creature,3);
        Expect(18,0,0,"only our attacks and pet attacks against enemies");
        Hit(foe,pet,7,3);Hit(foe,peer.Creature,10,6);
        Hit(foe,actor,6,3,9);Hit(foe,actor,0,6);Hit(actor,actor,2,1);Hit(null,actor,4);
        Expect(18,12,10,"incoming includes self-damage and unknown sources, excludes pet");
        history.Reads=0;
        bool steady=true;
        for(int i=0;i<100;i++)steady&=meter.Read(me)==new DamageSummary(true,18,12,10,1);
        Check(steady,"100 steady HUD reads do not inflate totals");
        Check(history.Reads<=100,"idle cost independent of history size");
        me.TurnNumber++;
        Expect(18,12,10,"new turn without damage");
        Check(meter.Read(peer)==new DamageSummary(true,34,13,6,1),"switching viewer recomputes local share");
        Expect(18,12,10,"restoring original viewer");

        rows.Clear();
        Expect(0,0,0,"clear before next poll");
        Hit(actor,foe,50);
        Expect(50,0,0,"one new hit");
        rows.Clear();Hit(actor,foe,12);
        Expect(12,0,0,"same-length clear and refill");
        rows.Clear();Hit(actor,foe,1);Hit(foe,actor,4,5);
        Expect(1,4,5,"longer clear and refill");
        cm.CurrentCombatId=new CombatId(2);
        Expect(0,0,0,"old prefix does not migrate to new combat id");
        Hit(actor,foe,7);Expect(7,0,0,"new attack only");
        actor.CombatState=new Battle();me.TurnNumber=1;
        Expect(0,0,0,"room restart, same id but new combat instance");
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
        for(int i=0;i<CombatTotals.Batch+1;i++)Hit(actor,foe,int.MaxValue);
        Check(meter.Read(me)==default && history.Reads<=CombatTotals.Batch+1,"bounded backfill does not publish partial data");
        history.Reads=0;
        Expect((long)(CombatTotals.Batch+1)*int.MaxValue,0,0,"large totals without overflow");
        Check(history.Reads<=3,"continued from previous cursor");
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
