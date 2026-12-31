using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using PrismHUD;

// Offline only. Exercise the production CombatReadout.Read and Policy.Effective,
// including the private NIntent fields. Do not create a game or read a save.
namespace Godot {
    public class GodotObject { public static bool IsInstanceValid(object x)=>x!=null; }
    public class CanvasItem {
        public bool Visible=true,Queued;
        public bool IsVisibleInTree()=>Visible;
        public bool IsQueuedForDeletion()=>Queued;
        public (float A,float B) Modulate=(1,1),SelfModulate=(1,1);
    }
    public class Control:CanvasItem {
        public List<Control> Children=new();
        public IEnumerable<Control> GetChildren()=>Children;
    }
    public class RichTextLabel(string value):Control { public string GetParsedText()=>value; }
}
namespace MegaCrit.Sts2.Core.Combat {
    public enum CombatSide{Player,Enemy}
    public enum PlayerTurnPhase{Play,Other}
    public class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsOverOrEnding,IsEnemyTurnStarted;
        public CombatSide CurrentSide;
        public object Encounter;
        public List<Creature> Enemies=new();
        public List<Player> Players=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public partial class Player {
        public Creature Creature=new(){CurrentHp=93,Block=6};
        public Player PlayerCombatState=>this;
        public int Energy=1,TurnNumber=3;
        public PlayerTurnPhase Phase=PlayerTurnPhase.Play;
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    public class AdaptablePower{}
    public class BattlewornDummyTimeLimitPower {public int Amount=3;}
}
namespace MegaCrit.Sts2.Core.Models.Encounters {
    public sealed class BattlewornDummyEventV1Encounter{}
    public sealed class BattlewornDummyEventV2Encounter{}
    public sealed class BattlewornDummyEventV3Encounter{}
}
namespace MegaCrit.Sts2.Core.Models.Monsters {
    public class Monster {
        public string StateId="RESPAWN_MOVE";
        public Monster NextMove=>this;
        public IReadOnlyList<AbstractIntent> Intents=new AbstractIntent[]{new HealIntent(),new BuffIntent()};
    }
    public class TestSubject:Monster {}
    public sealed class BattleFriendV1:Monster {}
    public sealed class BattleFriendV2:Monster {}
    public sealed class BattleFriendV3:Monster {}
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    public class Creature { public uint? CombatId;
        public int CurrentHp,Block,MaxHp=96;
        public bool Adaptable=true;
        public bool HasPower<T>()=>Adaptable&&typeof(T)==typeof(AdaptablePower);
        public BattlewornDummyTimeLimitPower Clock;
        public T GetPower<T>() where T:class=>Clock as T;
        public string Name="实验体";
        public bool IsAlive=>CurrentHp>0;
        public CombatManager CombatState=>CombatManager.Instance;
        public Monster Monster=new TestSubject();
        public Control IntentContainer=new();
    }
}
namespace MegaCrit.Sts2.Core.MonsterMoves.Intents {
    public enum IntentType{Attack,Buff,Heal,Hidden,Unknown,DeathBlow,Stun}
    public class AbstractIntent(IntentType type){public IntentType IntentType=>type;}
    public class HealIntent():AbstractIntent(IntentType.Heal){}
    public class BuffIntent():AbstractIntent(IntentType.Buff){}
    public class StunIntent():AbstractIntent(IntentType.Stun){}
    public class AttackIntent():AbstractIntent(IntentType.Attack){}
    public class MultiAttackIntent:AttackIntent{}
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    public class NCreature(Creature owner):Control {
        public Creature Entity=>owner;
        public Control IntentContainer=>owner.IntentContainer;
    }
    public static class NCombatUi {public static bool IsDebugHidingIntent;}
    public class NIntent(Creature owner,AbstractIntent intent,Creature target,string amount=""):Control {
        readonly Creature _owner=owner;
        readonly AbstractIntent _intent=intent;
        readonly List<Creature> _targets=new(){target};
        readonly RichTextLabel _valueLabel=new(amount);
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    public class NCombatRoom{
        public static NCombatRoom Instance=new();
        public NCreature GetCreatureNode(Creature e)=>new(e);
    }
}
namespace PrismHUD {
    internal partial class Bridge {public static string Clean(string s)=>s;}
    internal static partial class ModFacts {
        public static bool Hidden;
        public static bool Has(Player p,string key)=>Hidden && key=="RUNIC_DOME";
    }
}

public static class RespawnProbe
{
    public static int Run(){
        var cm=CombatManager.Instance=new CombatManager();
        var player=new Player();cm.Players.Add(player);
        var boss=new Creature();cm.Enemies.Add(boss);
        var subject=boss.Monster;
        var pair=subject.Intents;
        var icons=boss.IntentContainer.Children;
        var me=player.Creature;
        NIntent Icon(AbstractIntent i)=>new(boss,i,me);
        void Restore(){icons.Clear();icons.Add(Icon(pair[0]));icons.Add(Icon(pair[1]));}
        var policy=new Policy();
        bool Delay(Threat t,ulong ms)=>policy.WaitForIntent(t,ms,cm,player);
        int passed=0;
        void Verify(bool ok,string why){if(!ok)throw new Exception("FAILED: "+why);passed++;}
        void Pause(string why){
            var t=CombatReadout.Read(player);
            Verify(!t.Complete && t.Loss==null && policy.Effective(Channel.Battle,true,t)==Rule.Manual,why);
        }
        Restore();
        var result=CombatReadout.Read(player);
        Verify(result.Complete && result.Incoming==0 && result.HP==93 && result.Block==6 &&
            policy.Effective(Channel.Battle,true,result)==Rule.Auto,"floor 48: visible TestSubject respawn should not stop automatic end turn");
        boss.IntentContainer.Modulate=(0,1);
        var fade=CombatReadout.Read(player);
        Verify(fade.RespawnFading && !fade.Complete && fade.Loss==null &&
            policy.Effective(Channel.Battle,true,fade)==Rule.Manual,"fading is not safe to commit");
        Verify(Delay(fade,220) && Delay(fade,320),"short retry window");
        boss.IntentContainer.Modulate=(.14f,1);
        var shown=CombatReadout.Read(player);
        Verify(!Delay(shown,370) && policy.Effective(Channel.Battle,true,shown)==Rule.Auto,"fresh evaluation at 370 ms");
        Verify(Delay(fade,400) && !Delay(fade,1650) &&
            policy.Effective(Channel.Battle,true,fade)==Rule.Manual,"bounded wait, then stop");
        boss.IntentContainer.Modulate=(0,1);
        icons[0].Visible=false;Verify(!CombatReadout.Read(player).RespawnFading,"never retry an absent icon");Restore();
        NCombatUi.IsDebugHidingIntent=true;Verify(!CombatReadout.Read(player).RespawnFading,"debug-hidden excluded");
        NCombatUi.IsDebugHidingIntent=false;boss.IntentContainer.Modulate=(1,1);
        policy.ClearWait();
        policy.Change(Channel.Battle,Rule.Ask);
        Verify(!Delay(fade,1710),"no overriding consent mode");
        Verify(policy.Effective(Channel.Battle,true,result)==Rule.Ask,"respect confirmation");
        policy.Change(Channel.Battle,Rule.Manual);
        Verify(policy.Effective(Channel.Battle,true,result)==Rule.Manual,"respect manual");
        policy.Set(Preset.Auto);
        cm.Enemies.Clear();Pause("empty combat");cm.Enemies.Add(boss);
        boss.Monster=new Monster();Pause("unrelated KO");boss.Monster=subject;
        boss.Adaptable=false;Pause("last death");boss.Adaptable=true;
        subject.StateId="BITE_MOVE";Pause("wrong phase");subject.StateId="RESPAWN_MOVE";
        icons.Clear();Pause("no icons");Restore();
        icons[0].Visible=false;Pause("hidden heal");Restore();
        icons[0].Queued=true;Pause("old icon");Restore();
        icons[0]=Icon(new HealIntent());Pause("old heal instance");Restore();
        icons[1]=Icon(pair[0]);Pause("duplicated heal");Restore();
        icons[1]=new NIntent(new Creature(),pair[1],me);Pause("other owner");Restore();
        icons.Add(Icon(new AttackIntent()));Pause("extra attack");Restore();
        subject.Intents=new AbstractIntent[]{pair[0],new AttackIntent()};
        icons[1]=Icon(subject.Intents[1]);Pause("move changed to attack");subject.Intents=pair;Restore();
        NCombatUi.IsDebugHidingIntent=true;Pause("hidden intent mode");NCombatUi.IsDebugHidingIntent=false;
        cm.Players.Add(new Player());Pause("not solo");cm.Players.RemoveAt(1);
        cm.IsOverOrEnding=true;Pause("room ending");cm.IsOverOrEnding=false;
        cm.IsEnemyTurnStarted=true;Pause("enemy turn");cm.IsEnemyTurnStarted=false;
        var attack=new AttackIntent();
        var other=new Creature{CurrentHp=22,Monster=new Monster{Intents=new[]{attack}}};
        cm.Enemies.Add(other);other.IntentContainer.Children.Add(new NIntent(other,attack,me,"99"));
        var lethal=CombatReadout.Read(player);
        Verify(lethal.Level==Danger.Lethal&&lethal.Incoming==99&&policy.Effective(Channel.Battle,true,lethal)==Rule.Manual,"other lethal hit still stops");
        other.IntentContainer.Children.Clear();Pause("unknown second enemy");
        cm.Enemies.Remove(other);
        boss.CurrentHp=30;boss.Monster=other.Monster;
        icons.Clear();icons.Add(new NIntent(boss,attack,me,"12"));
        var live=CombatReadout.Read(player);
        Verify(live.Attacks==1 && live.Incoming==12 && live.Loss==6,"back to ordinary attack after respawn");
        cm.Enemies.Clear();me.CurrentHp=37;me.Block=8;player.Energy=0;
        for(int i=0;i<4;i++){
            var stun=new StunIntent();
            var e=new Creature{CurrentHp=21,Monster=new Monster{StateId="SPAWNED_MOVE",Intents=new[]{stun}}};
            e.IntentContainer.Children.Add(new NIntent(e,stun,me));cm.Enemies.Add(e);
        }
        var arriving=cm.Enemies[3];arriving.IntentContainer.Modulate=(0,1);
        var early=CombatReadout.Read(player);
        Verify(early.UpdatingIntent && !early.Complete && early.EnemyCount==4 && early.Loss==null,"four newly spawned enemies");
        Verify(Delay(early,3000) && Delay(early,3100) && policy.CheckingIntent,"keep pilot during icon animation");
        Verify(policy.Effective(Channel.Battle,true,early)==Rule.Manual,"waiting never permits submission");
        arriving.IntentContainer.Modulate=(1,1);
        var stable=CombatReadout.Read(player);
        Verify(stable.Complete && stable.Incoming==0 && stable.Turn==3 && !Delay(stable,3200) &&
            !policy.CheckingIntent && policy.Effective(Channel.Battle,true,stable)==Rule.Auto,"four visible stuns: allow fresh submission");
        arriving.Monster.Intents=new[]{attack};
        var stale=CombatReadout.Read(player);
        Verify(!stale.Complete && Delay(stale,3300),"old stun cannot conceal the next attack");
        arriving.IntentContainer.Children[0]=new NIntent(arriving,attack,me,"56");
        var newHit=CombatReadout.Read(player);
        Verify(!Delay(newHit,3400) && newHit.Level==Danger.Lethal &&
            policy.Effective(Channel.Battle,true,newHit)==Rule.Manual,"newly visible lethal attack still stops");
        Verify(Delay(early,4000) && Delay(early,5249) && !Delay(early,5250),"no infinite retries");
        Verify(policy.IntentDue(5250,cm,player,3),"expiry even without another submit");
        Verify(Delay(early with{Turn=4},5251),"new turn has a separate deadline");
        Verify(!policy.IntentDue(6600,new object(),player,4) && !policy.CheckingIntent,"old room cannot stop another fight");
        NCombatUi.IsDebugHidingIntent=true;
        Verify(!Delay(CombatReadout.Read(player),5252),"hidden data cannot enable retries");
        NCombatUi.IsDebugHidingIntent=false;
        policy.Change(Channel.Battle,Rule.Ask);
        Verify(!Delay(early,5260) && !policy.CheckingIntent,"preserve user confirmation");
        // Floor 37 screenshot: Battle Friend V2 has no icons by design.
        policy.Set(Preset.Auto);cm.Enemies.Clear();
        me.CurrentHp=63;me.MaxHp=69;me.Block=0;player.Energy=0;
        var dummy=new Creature{Name="战斗好伙伴V2.0",CurrentHp=79,MaxHp=150,Clock=new()};
        cm.Enemies.Add(dummy);
        foreach(var (monster,room) in new (Monster,object)[]{
            (new BattleFriendV2(),new BattlewornDummyEventV2Encounter()),
            (new BattleFriendV1(),new BattlewornDummyEventV1Encounter()),
            (new BattleFriendV3(),new BattlewornDummyEventV3Encounter())}){
            cm.Encounter=room;dummy.Monster=monster;monster.StateId="NOTHING_MOVE";
            monster.Intents=Array.Empty<AbstractIntent>();
            for(int left=3;left>0;left--){
                dummy.Clock.Amount=left;player.TurnNumber=4-left;
                dummy.IntentContainer.Visible=left!=2;
                var t=CombatReadout.Read(player);
                Verify(t.Complete && t.Incoming==0 && t.Remaining==63 && !t.UpdatingIntent &&
                       !Delay(t,6000) && policy.Effective(Channel.Battle,true,t)==Rule.Auto,
                       $"floor 37: {monster.GetType().Name} turn {player.TurnNumber} should not pause F8");
                Verify(t.Sources.Contains("木桩") && t.Sources.Contains(left.ToString()),"visible turn limit");
            }
        }
        var known=CombatReadout.Read(player);
        policy.Change(Channel.Battle,Rule.Ask);
        Verify(policy.Effective(Channel.Battle,true,known)==Rule.Ask,"dummy still asks");
        policy.Change(Channel.Battle,Rule.Manual);
        Verify(policy.Effective(Channel.Battle,true,known)==Rule.Manual,"dummy still manual");
        policy.Set(Preset.Auto);
        var real=dummy.Monster;var matching=cm.Encounter;
        cm.Encounter=null;Pause("no encounter");
        cm.Encounter=new BattlewornDummyEventV1Encounter();Pause("wrong version");cm.Encounter=matching;
        dummy.Clock=null;Pause("missing limit");dummy.Clock=new(){Amount=0};Pause("expired timer");
        dummy.Clock.Amount=1;
        dummy.Monster=new Monster{StateId="NOTHING_MOVE",Intents=Array.Empty<AbstractIntent>()};Pause("imposter");
        dummy.Monster=real;real.StateId="OTHER_MOVE";Pause("move changed");real.StateId="NOTHING_MOVE";
        real.Intents=new[]{attack};Pause("actual attack not yet visible");real.Intents=Array.Empty<AbstractIntent>();
        dummy.IntentContainer.Children.Add(new NIntent(dummy,attack,me,"99"));Pause("stale UI");
        dummy.IntentContainer.Children.Clear();
        cm.Enemies.Add(new Creature{CurrentHp=20});Pause("second enemy");cm.Enemies.RemoveAt(1);
        NCombatUi.IsDebugHidingIntent=true;Pause("debug hidden");NCombatUi.IsDebugHidingIntent=false;
        ModFacts.Hidden=true;Pause("runic dome");ModFacts.Hidden=false;
        cm.Players.Add(new Player());Pause("multiplayer");cm.Players.RemoveAt(1);
        real.Intents=new[]{attack};dummy.IntentContainer.Children.Add(new NIntent(dummy,attack,me,"65"));
        var patched=CombatReadout.Read(player);
        Verify(patched.Level==Danger.Lethal && policy.Effective(Channel.Battle,true,patched)==Rule.Manual,
            "even a named dummy with a live attack must honor lethal protection");
        return passed;
    }
}
