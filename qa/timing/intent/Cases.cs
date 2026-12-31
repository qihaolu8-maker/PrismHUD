using System;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using PrismHUD;
using Sts2Headless;

public static class IntentCases
{
    public static int Run(int speed){
        int checks=0;
        void Check(bool ok,string why){
            if(!ok)throw new Exception($"synthetic {speed}x at {Time.Now} ms: {why}");
            checks++;
        }
        // Compress the game-side event spacing, not the real monotonic
        // deadline. This does not measure SpeedX or real frame rates.
        ulong tick=(ulong)(300/speed);
        var combat=CombatManager.Instance=new CombatManager();
        var player=RunSession.Me=new();
        player.Creature.CurrentHp=37;player.Creature.Block=8;
        combat.Players.Add(player);
        var foe=new Creature{CurrentHp=21,Name="测试敌人"};
        combat.Enemies.Add(foe);
        var ui=new Bridge();
        PilotGuard.Install(new HarmonyLib.Harmony(),(t,m)=>null,ui);
        var allow=typeof(PilotGuard).GetMethod("Allow",BindingFlags.NonPublic|BindingFlags.Static);
        Decision End()=>new([new(ActionKind.EndTurn,"结束回合")]);
        bool Submit(Decision d,bool observe=true){
            var point=PilotGuard.Sample(player);
            if(observe&&!PilotGuard.Watch.Observe(point,point,d))throw new Exception("observation rejected");
            object[] args=[player,d,0];
            return (bool)allow.Invoke(null,args);
        }
        void Setup(bool full=false){
            PilotGuard.Reset();Time.Now+=2000;
            ui.Driving=true;ui.FullActive=full;ui.Policy.Set(Preset.Auto);
            ActiveScreenContext.Instance=new();
            combat.IsInProgress=true;combat.IsOverOrEnding=false;
            combat.CurrentSide=CombatSide.Player;combat.IsEnemyTurnStarted=false;
            player.Phase=PlayerTurnPhase.Play;player.TurnNumber=3;
            foe.Monster=new Monster{StateId="MOVE",Intents=[new StunIntent()]};
            foe.IntentContainer.Children.Clear();
            foe.IntentContainer.Modulate=(1,1);
            NCombatUi.IsDebugHidingIntent=false;
        }
        void Show(AbstractIntent intent,string text=""){
            foe.Monster.Intents=[intent];
            foe.IntentContainer.Children.Clear();
            foe.IntentContainer.Children.Add(new NIntent(foe,intent,player.Creature,text));
        }
        ulong Wait(bool full=false){
            Setup(full);
            Check(!Submit(End())&&ui.Driving&&ui.Policy.CheckingIntent&&ui.Forecast.UpdatingIntent,
                "missing icon starts bounded wait");
            return Time.Now;
        }
        foreach(bool full in new[]{false,true}){
            ulong start=Wait(full);
            Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;
            var stale=End();
            Check(!Submit(stale)&&ui.Driving&&ui.Policy.CheckingIntent&&!ui.Forecast.Complete,
                "phase changed before side: hold the same window without stopping");
            Check(PilotGuard.Watch.Waiting && PilotGuard.Watch.Peek(PilotGuard.Sample(player))==null,
                "transition retires the previous read");
            Time.Now+=tick;player.Phase=PlayerTurnPhase.Play;combat.IsEnemyTurnStarted=true;
            Check(!Submit(End())&&ui.Driving&&ui.Policy.CheckingIntent,
                "side updated before enemy flag: still no submission");
            Time.Now+=tick;combat.IsEnemyTurnStarted=false;
            Show(new StunIntent());foe.IntentContainer.Modulate=(0,1);
            Check(!Submit(End())&&ui.Driving,"icon still fading");
            Time.Now+=tick;foe.IntentContainer.Modulate=(1,1);
            Check(!Submit(stale,false),"stale end cannot be replayed");
            Time.Now+=tick;var fresh=End();
            Check(Submit(fresh)&&ui.Driving&&!ui.Policy.CheckingIntent&&ui.Forecast.Complete,
                "only a fresh confirmed stun lets the adapter continue");
            Check(!Submit(fresh,false),"still one release per observation");

            start=Wait(full);player.Phase=PlayerTurnPhase.Other;Time.Now+=tick;
            Check(!Submit(End())&&ui.Driving,"hold while phase syncs");
            player.Phase=PlayerTurnPhase.Play;Time.Now+=tick;
            Show(new AttackIntent(),"45");
            Check(!Submit(End())&&!ui.Driving&&ui.Forecast.Level==Danger.Lethal&&
                ui.StoppedMode==(full?1:2),"new lethal attack blocks immediately");

            start=Wait(full);Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;
            Check(!Submit(End())&&ui.Driving,"rechecking");
            player.Phase=PlayerTurnPhase.Play;
            Time.Now=start+1249;Check(!Submit(End())&&ui.Driving,"still waiting at 1249");
            Time.Now=start+1250;PilotGuard.Sync();
            Check(!ui.Driving&&!ui.Policy.CheckingIntent,"not another 1250 ms after handoff");

            start=Wait(full);Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;
            Time.Now=start+1250;
            Check(!Submit(End())&&!ui.Driving&&!ui.Policy.CheckingIntent,"phase stuck at deadline stops");

            start=Wait(full);Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;
            combat.IsEnemyTurnStarted=true;combat.CurrentSide=CombatSide.Enemy;
            Check(!Submit(End())&&ui.Driving,"first obsolete end on the enemy side");
            Time.Now+=tick;
            Check(!Submit(End())&&ui.Driving,"duplicate obsolete end does not stop the next player turn");
            Time.Now=start+1250;PilotGuard.Sync();
            Check(ui.Driving&&!ui.Policy.CheckingIntent&&!PilotGuard.Confirmation.Waiting&&ui.Results.Count==0,
                "old wait never stops or acts on an already committed enemy turn");
            player.TurnNumber++;player.Phase=PlayerTurnPhase.Play;
            combat.IsEnemyTurnStarted=false;combat.CurrentSide=CombatSide.Player;
            Time.Now+=tick;Show(new AttackIntent(),"50");
            Check(!Submit(End())&&!ui.Driving,"new turn must verify its own attack");
        }
        Setup();player.Phase=PlayerTurnPhase.Other;
        Check(!Submit(End())&&!ui.Driving,"do not create a wait for an unsynchronised board");
        Wait();Time.Now+=tick;player.TurnNumber++;player.Phase=PlayerTurnPhase.Other;
        Check(!Submit(End())&&!ui.Driving,"do not carry a window to a new turn");
        Wait();Time.Now+=tick;ActiveScreenContext.Instance=new();player.Phase=PlayerTurnPhase.Other;
        Check(!Submit(End())&&!ui.Driving,"do not carry a window to a new screen");
        var initial=Wait();RunSession.State.CurrentRoom=new();
        Time.Now=initial+1250;PilotGuard.Sync();
        Check(ui.Driving&&!ui.Policy.CheckingIntent,"reused screen and actor do not stop another room");
        Wait();Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;combat.IsOverOrEnding=true;
        Check(!Submit(End())&&!ui.Driving,"ending combat cannot borrow player grace");
        Wait();Time.Now+=tick;NCombatUi.IsDebugHidingIntent=true;
        Check(!Submit(End())&&!ui.Driving,"explicitly hidden remains a hard stop");
        Wait();Time.Now+=tick;Show(new AbstractIntent(IntentType.Unknown));
        Check(!Submit(End())&&!ui.Driving,"unknown intent stays blocked");
        Wait();Time.Now+=tick;Show(new MultiAttackIntent(),"15×3");
        Check(!Submit(End())&&!ui.Driving&&ui.Forecast.Incoming==45,"multi-hit lethal still blocks");
        Wait();Time.Now+=tick;player.Phase=PlayerTurnPhase.Other;
        ui.Policy.Change(Channel.Battle,Rule.Manual);
        Check(!Submit(End())&&!ui.Driving,"manual policy wins");
        return checks;
    }
}
