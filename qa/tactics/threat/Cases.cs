using System;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace PrismHUD;
public static class ThreatCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string detail){if(!ok)throw new Exception(detail);count++;}
        var cm=CombatManager.Instance=new CombatManager();
        var me=new Player{TurnNumber=3};
        me.Creature.CurrentHp=24;me.Creature.Block=4;
        cm.Players.Add(me);
        var policy=new Policy();
        Threat Read(out ThreatOrder order){
            var before=CombatReadout.Read(me);
            var withReport=CombatReadout.ReadWithOrder(me,out order);
            Check(before==withReport,"ordering changed a safety result");
            if(order!=null && (order.Rows.Length!=before.EnemyCount || order.Incoming!=before.Incoming ||
               order.Turn!=before.Turn || order.Rows.Sum(e=>(long)e.Seen)!=before.Incoming ||
               (order.Unknown==0)!=before.Complete))throw new Exception("report/readout disagreement");
            return before;
        }
        Creature Add(uint id,string name,params (AbstractIntent intent,string label)[] signals){
            var enemy=new Creature{Name=name,CombatId=id,CurrentHp=18,
                Monster=new Monster{StateId="MOVE",Intents=signals.Select(s=>s.intent).ToArray()}};
            foreach(var signal in signals)
                enemy.IntentContainer.Children.Add(new NIntent(enemy,signal.intent,me.Creature,signal.label));
            cm.Enemies.Add(enemy);
            return enemy;
        }
        Read(out var order);
        Check(order==null,"no stale rows before combat");
        var stun=Add(8,"幼虫",(new StunIntent(),""));
        var single=Add(4,"哨兵",(new AttackIntent(),"16"));
        var multi=Add(9,"哨兵",(new MultiAttackIntent(),"6×3"));
        var tie=Add(7,"双击",(new AttackIntent(),"9"),(new AttackIntent(),"9"));
        var result=Read(out order);
        Check(order.Rows.Select(x=>x.Id).SequenceEqual(new uint?[]{9,7,4,8}),"stable order by actual total");
        Check(order.Rows[0] is {Multi:true,Damage:18,Detail:"6×3",Label:"哨兵 #9"},"same name by real id");
        Check(order.Rows[1] is {Multi:true,Damage:18,Detail:"9 + 9"},"multiple attack icons");
        Check(order.Rows[2] is {Multi:false,Damage:16,Amount:"16",Label:"哨兵 #4"},"single attack");
        Check(order.Rows[3] is {NoAttack:true,Unknown:false,Detail:"眩晕",Amount:"—"},"verified stun");
        Check(order.Headline.Contains("哨兵 #9")&&order.Headline.Contains("6×3 = 18"),"headline is visible damage, not a target action");
        Check(result.Incoming==52&&result.Loss==48 && policy.Effective(Channel.Battle,true,result)==Rule.Manual,
            "block is subtracted once globally and lethal still stops");
        Check(cm.Enemies.SequenceEqual(new[]{stun,single,multi,tie}),"display never reorders game entities");
        var prior=order;
        single.Name="改名";
        multi.IntentContainer.Children[0].Visible=false;
        result=Read(out order);
        Check(prior.Rows[2].Label=="哨兵 #4"&&prior.Rows[0].Damage==18,"detached snapshot");
        Check(order.Rows[0] is {Id:9,Unknown:true,Damage:null,Amount:"?",NoAttack:false} &&
            order.Headline.Contains("先核对") && result.Incoming==34 && !result.Complete,"hidden icon is not zero");
        Check(policy.Effective(Channel.Battle,true,result)==Rule.Manual,"missing data does not unlock execution");
        tie.IntentContainer.Children[1].Queued=true;
        Read(out order);
        Check(order.Unknown==2 && order.Rows[0] is {Id:7,Unknown:true,Damage:null,Amount:"9 + ?"} &&
            order.Rows[1].Id==9,"partial enemy with a stale hit counts once");
        cm.Enemies.Clear();
        Add(2,"隐藏",(new AbstractIntent(IntentType.Hidden),"99"),(new AbstractIntent(IntentType.Unknown),"999"));
        result=Read(out order);
        Check(result.Unreadable==2&&order.Unknown==1&&order.Rows[0].Seen==0&&!order.Rows[0].Detail.Contains("99"),
            "one unknown enemy, two unreadable icons, no leaked value");
        NCombatUi.IsDebugHidingIntent=true;
        Read(out order);
        Check(order.Rows[0] is {Id:null,Unknown:true} && !order.Rows[0].Label.Contains("隐藏"),"debug-hidden does not expose a target");
        NCombatUi.IsDebugHidingIntent=false;
        cm.Enemies.Clear();
        var wrong=new AttackIntent();
        var foe=Add(5,"守卫",(wrong,"41"));
        foe.IntentContainer.Children[0]=new NIntent(foe,wrong,new Creature(),"41");
        Read(out order);
        Check(order.Rows[0].Damage==null && order.Incoming==0,"different target");
        foe.IntentContainer.Children[0]=new NIntent(foe,new AttackIntent(),me.Creature,"41");
        Read(out order);Check(order.Rows[0].Damage==null,"stale icon");
        cm.Enemies.Clear();
        Add(3,"多段",(new MultiAttackIntent(),"8"));
        Read(out order);
        Check(order.Rows[0].Damage==null,"missing multiplier");
        cm.Enemies.Clear();
        Add(1,"零伤",(new AttackIntent(),"0"));
        Add(2,"强化",(new BuffIntent(),""));
        Read(out order);
        Check(order.Rows[0] is {Damage:0,NoAttack:false,Amount:"0"} && order.Rows[1].NoAttack,
            "actual zero attack differs from a non-attack");
        cm.Enemies.Clear();
        Add(4,"甲",(new AttackIntent(),"2147483x1000"));
        Add(5,"乙",(new AttackIntent(),"648"));
        Read(out order);
        Check(order.Rows[0] is {Id:5,Unknown:true} && order.Rows[1] is {Id:4,Multi:true,Damage:2147483000},
            "overflow retains previous known damage but blocks ranking as complete");
        cm.Enemies.Clear();
        cm.Encounter=new BattlewornDummyEventV2Encounter();
        cm.Enemies.Add(new Creature{Monster=new BattleFriendV2{StateId="NOTHING_MOVE",Intents=[]},
            CurrentHp=79,Clock=new(){Amount=2}});
        Read(out order);
        Check(order.Rows.Single() is {NoAttack:true,Unknown:false,Detail:"剩 2 回合"}&&order.Headline.Contains("无可见直接攻击"),
            "verified empty-intent dummy");
        cm.Enemies.Clear();
        var boss=new Creature();
        foreach(var icon in boss.Monster.Intents)boss.IntentContainer.Children.Add(new NIntent(boss,icon,me.Creature));
        cm.Enemies.Add(boss);
        Read(out order);
        Check(order.Rows.Single() is {NoAttack:true,Detail:"复活与强化"},"visible respawn");
        boss.IntentContainer.Modulate=(0,1);
        Read(out order);
        Check(order.Rows[0].Damage==null,"fading not treated as verified respawn");
        cm.CurrentSide=CombatSide.Enemy;
        Read(out order);
        Check(order==null,"clear on enemy turn");
        cm.IsInProgress=false;
        Read(out order);
        Check(order==null,"clear on leaving combat");
        return count;
    }
}
