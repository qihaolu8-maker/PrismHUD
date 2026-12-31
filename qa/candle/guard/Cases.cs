using System;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using PrismHUD;
using Sts2Headless;

// The only simulated relic check is PlayableEnergy.Candle. Exercise both
// the early option filter and the actual submission gate independently.
public static class CandleCases
{
    public static int Run(){
        int count=0;
        void Check(bool condition,string why){
            if(!condition)throw new InvalidOperationException(why);
            count++;
        }
        var p=RunSession.Me=new();
        var combat=CombatManager.Instance=new CombatManager{IsInProgress=true,CurrentSide=CombatSide.Player};
        combat.Players.Add(p);
        var ui=new Bridge();
        PilotGuard.Install(new HarmonyLib.Harmony(),(t,m)=>null,ui);
        var gate=typeof(PilotGuard).GetMethod("Allow",BindingFlags.NonPublic|BindingFlags.Static);
        var consent=PilotGuard.Confirmation;
        void Setup(bool full,bool guard,int hp=1,int block=3){
            PilotGuard.Reset();Time.Now+=200;
            ui.FullActive=full;ui.Driving=true;ui.Remap=null;ui.GatePasses=0;
            ui.Policy.Set(Preset.Auto);ui.Policy.Guard=guard;
            p.Phase=PlayerTurnPhase.Play;p.TurnNumber=2;p.Candle=true;p.Energy=0;
            p.Creature.MaxHp=70;p.Creature.CurrentHp=hp;p.Creature.Block=block;
            ActiveScreenContext.Instance=new();
        }
        bool Submit(Decision d,int index=0,bool observe=true){
            Time.Now++;
            var point=PilotGuard.Sample(p);
            if(observe && !PilotGuard.Watch.Observe(point,point,d))throw new Exception("invalid observation");
            object[] args=[p,d,index];
            bool allowed=(bool)gate.Invoke(null,args);
            if(allowed && (int)args[2]!=(ui.Remap??index))throw new Exception("unexpected submitted action");
            return allowed;
        }
        Choice Play(CardType type,int cost=-1)=>new(ActionKind.PlayCard,"同名",new CardModel(cost,type));
        var curse=Play(CardType.Curse);
        var twin=Play(CardType.Curse);
        var attack=Play(CardType.Attack,0);
        var skill=Play(CardType.Skill,0);
        var status=Play(CardType.Status);
        var select=new Choice(ActionKind.SelectCard,"选择诅咒",curse.A);
        var end=new Choice(ActionKind.EndTurn,"结束回合");
        Setup(false,true);
        var foreign=Play(CardType.Curse);
        ((CardModel)foreign.A).Owner=new(){Candle=true};
        var detached=Play(CardType.Curse);((CardModel)detached.A).Owner=null;
        var nonlocal=new Decision([foreign,detached]);
        Check(!CandleGuard.Fatal(p,foreign)&&!CandleGuard.Fatal(p,detached)&&
            !CandleGuard.Filter(p,nonlocal)&&nonlocal.Choices.Count==2,"only the current actor's actual curse");
        Check(!CandleGuard.Fatal(null,curse)&&!CandleGuard.Fatal(p,null)&&!CandleGuard.Filter(p,null),
            "no fabricated curse from an unavailable observation");
        var item=new PotionModel(TargetType.AllEnemies);
        var drink=new Choice(ActionKind.UsePotion,"药水",item);
        var discard=new Choice(ActionKind.DiscardPotion,"弃药",item);
        void Remaining(bool review,params Choice[] kept){
            var menu=new Decision([curse,..kept,twin]);
            Check(CandleGuard.Filter(p,menu)&&CandleGuard.NeedsReview(menu)==review,"fallback for "+string.Join(",",kept.Select(x=>x.Kind)));
            Check(menu.Choices.Count==kept.Length&&menu.Choices.Select((c,i)=>ReferenceEquals(c,kept[i])).All(x=>x),
                "fallback keeps the exact remaining actions");
        }
        Remaining(true);
        Remaining(true,end);
        Remaining(true,drink);
        Remaining(true,discard);
        Remaining(true,discard,end);
        Remaining(false,attack);
        Remaining(false,status,skill,end);
        Check(item.Validations==0&&ui.GatePasses==0,"filter never executes or activates a potion");
        var changing=new Decision([curse,attack,end]);
        Check(CandleGuard.Filter(p,changing)&&!CandleGuard.NeedsReview(changing),"safe route initially present");
        p.Creature.CurrentHp=2;
        Check(!CandleGuard.Filter(p,new([curse,attack,end])),"new observation after recovery is evaluated afresh");

        foreach(bool full in new[]{false,true})
        foreach(bool guard in new[]{true,false}){
            string mode=(full?"F7":"F8")+(guard?" protected":" guard off");
            Setup(full,guard);
            Check(CandleGuard.Fatal(p,curse) && CandleGuard.Fatal(p,twin),"HP=1, block=3 "+mode);
            var options=new Decision([curse,attack,twin,status,curse,skill,end]);
            Check(CandleGuard.Filter(p,options),"remove all fatal entries "+mode);
            Choice[] expected=[attack,status,skill,end];
            Check(options.Choices.Count==expected.Length && options.Choices.Select((x,i)=>ReferenceEquals(x,expected[i])).All(x=>x),
                "retain actual alternatives in original order "+mode);
            Check(!CandleGuard.Filter(p,options),"filter is idempotent "+mode);
            Check(Submit(options) && ui.Driving && ui.GatePasses==1,"safe card remains playable "+mode);
            Check(!Submit(options,0,false),"same filtered menu not replayed "+mode);
            var only=new Decision([curse,twin]);
            Check(CandleGuard.Filter(p,only) && only.Choices.Count==0,"no invented end turn "+mode);
            foreach(int block in new[]{0,3,999}){
                Setup(full,guard,1,block);
                var stale=new Decision([attack,curse,twin]);
                Check(!Submit(stale,1) && !ui.Driving && !consent.Waiting && ui.GatePasses==0 &&
                    PilotGuard.LastPause==CandleGuard.Stop,
                    "unfiltered lethal proposal stopped before admission "+mode+" block "+block);
                Check(!Submit(stale,2) && ui.GatePasses==0,"trailing duplicate not admitted "+mode);
                Check(p.Creature.CurrentHp==1 && p.Creature.Block==block,"no state mutation "+mode);
            }
            Setup(full,guard);
            Check(!Submit(new([curse]))&&!ui.Driving&&ui.GatePasses==0,"forced single curse "+mode);
            Setup(full,guard);ui.Remap=1;
            Check(!Submit(new([attack,curse]))&&!ui.Driving&&ui.GatePasses==0,"recheck actual reranked card "+mode);
            Setup(full,guard,2);
            var changed=new Decision([curse,status]);
            Check(!CandleGuard.Filter(p,changed) && !CandleGuard.Fatal(p,curse),"initial candidate safe at 2 HP "+mode);
            var at=PilotGuard.Sample(p);
            PilotGuard.Watch.Observe(at,at,changed);
            p.Creature.CurrentHp=1;
            Check(!Submit(changed,0,false)&&!ui.Driving&&ui.GatePasses==0,"HP fell during inference "+mode);
            Setup(full,guard,2);
            Check(Submit(new([curse])) && ui.Driving,"not a blanket curse ban "+mode);
            Setup(full,guard,2);ui.Policy.Change(Channel.Battle,Rule.Ask);
            Check(!Submit(changed) && consent.Waiting && consent.Approve(consent.Pending,Time.Now),"consent for 2 HP "+mode);
            p.Creature.CurrentHp=1;
            Check(!Submit(changed)&&!ui.Driving&&!consent.Waiting&&ui.GatePasses==0,"2 HP approval invalid at 1 HP "+mode);
            Setup(full,guard);p.Candle=false;
            Check(!CandleGuard.Fatal(p,curse)&&!CandleGuard.Filter(p,changed),"without candle "+mode);
            Setup(full,guard);
            foreach(var move in new[]{attack,skill,status}){
                var safe=new Decision([move]);
                Check(!CandleGuard.Fatal(p,move)&&!CandleGuard.Filter(p,safe)&&Submit(safe)&&ui.Driving,
                    "non-curse unaffected "+mode);
            }
            var selection=new Decision([select],DecisionKind.CardSelect);
            Check(!CandleGuard.Fatal(p,select)&&!CandleGuard.Filter(p,selection)&&Submit(selection)&&ui.Driving,
                "selecting is not playing "+mode);
            var reward=new Decision([new(ActionKind.PickCardReward,"拿取诅咒",curse.A)],DecisionKind.CardReward);
            Check(!CandleGuard.Filter(p,reward)&&Submit(reward),"reward not a play "+mode);
            var outside=new Decision([curse],DecisionKind.CardSelect);
            Check(!CandleGuard.Filter(p,outside)&&outside.Choices.Count==1,"only combat menus can be filtered "+mode);
        }
        return count;
    }
}
