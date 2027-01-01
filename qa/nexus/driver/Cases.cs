#pragma warning disable CS0649,CS0414
using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using PrismHUD;
using Sts2Headless;

namespace MegaCrit.Sts2.Core.Entities.Cards {
    internal enum CardType{Attack,Skill,Power}
    internal enum TargetType{Self,AnyEnemy}
}
namespace MegaCrit.Sts2.Core.Combat {
    internal enum PlayerTurnPhase{Play}
    internal class Battle{
        public int RoundNumber=4;
        public List<Player> Players=new();
        public List<Creature> Enemies=new();
    }
}
namespace MegaCrit.Sts2.Core.Rooms {internal class CombatRoom{}}
namespace MegaCrit.Sts2.Core.Runs {
    internal class TestQueue{internal bool IsEmpty=true;internal uint NextActionId;}
    internal class RunManager{
        internal static RunManager Instance=new();
        internal TestQueue ActionQueueSet=new();
        internal bool IsSingleplayerOrFakeMultiplayer=true;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    internal class Creature {
        internal bool IsEnemy=true,IsAlive=true,IsHittable=true;
        internal int CurrentHp=60,MaxHp=80,Block;
        internal uint? CombatId=1;
        internal string Name="同名";
        internal List<Unit> Powers=new();
        internal object Monster=new Unit("monster");
        internal Battle CombatState=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    internal class Player{
        internal Player PlayerCombatState=>this;
        internal Player RunState=>this;
        internal object CurrentRoom=new CombatRoom();
        internal Player Hand=>this;
        internal Creature Creature=new();
        internal int TotalFloor=17,TurnNumber=4,Stars;
        internal List<CardModel> Cards=new();
        internal PlayerTurnPhase Phase;
        internal int Allowed=6;
        internal bool HiddenIntent,NoHeal;
        internal bool Has(string id)=>false;
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers {
    internal sealed record SlipperyPower(int Layers):Unit("SLIPPERY_POWER",Layers);
    internal sealed record ExplosivePower(int Damage):Unit("EXPLOSIVE_POWER",Damage);
    internal sealed record HardToKillPower(int Damage):Unit("HARD_TO_KILL_POWER",Damage);
}
namespace MegaCrit.Sts2.Core.Models {
    internal record Unit(string Entry,int Amount=0){
        internal Creature Owner;
        internal bool IsVisible=true;
        public Unit Id=>this;
        public decimal BaseValue=>Amount;
        public string GetFormattedText()=>Entry;
    }
    internal class Vars:Dictionary<string,Unit>{public Unit Block=>this["Block"];}
    internal class CardModel {
        internal Unit Id=new("DEFEND_IRONCLAD");
        internal string Title=>Id.Entry;
        internal CardModel EnergyCost=>this;
        internal int Canonical=1,BaseReplayCount,ExtraReplayThisTurn,Bonus,StarPrice,Reads;
        internal bool CostsX,HasStarCostX,Unknown;
        internal bool IsBasicStrikeOrDefend=true;
        internal object Affliction;
        internal CardType Type=CardType.Skill;
        internal TargetType TargetType;
        internal bool GainsBlock=>DynamicVars.ContainsKey("Block");
        internal int GetStarCostWithModifiers()=>StarPrice;
        internal int GetAmountToSpend(){Reads++;return Canonical;}
        internal Vars DynamicVars=new();
        internal Player Owner=RunSession.State;
    }
    internal class PotionModel {
        internal Unit Id=new("BLOCK_POTION");
        internal Unit Title=>Id;
        internal Vars DynamicVars=new(){{"Block",new Unit("Block",12)}};
        public bool Valid=true;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    internal class NCombatRoom{
        internal NCombatRoom Ui=>this;
        internal NCombatRoom Hand=>this;
        internal bool InCardPlay,IsInCardSelection;
        internal List<Holder> ActiveHolders=new();
        internal bool IsAwaitingPlay(Holder h)=>false;
        internal Creature GetCreatureNode(Creature c)=>c;
    }
    internal record Holder(CardModel CardModel);
}
namespace Sts2Headless{
    internal enum ActionKind{PlayCard,EndTurn,UsePotion,DiscardPotion,Unknown}
    internal enum DecisionKind{Combat}
    internal record Choice(ActionKind Kind,object A=null,object B=null);
    internal class Decision{internal DecisionKind Kind;internal List<Choice> Choices=new();}
    internal class RunSession{
        internal static Player State=new();
        internal static Player TryAdvicePlayer(Player p)=>p;
    }
}
namespace PrismHUD {
    internal static class ActionCue{
        internal static int FindSlot(List<Holder> holders,CardModel card,Func<Holder,CardModel> read)=>
            holders.FindIndex(x=>ReferenceEquals(read(x),card));
    }
    internal static class ModFacts{
        internal static Player For(Player p)=>p;
        internal static int CardPlaysLeft(Player p)=>p.Allowed;
        internal static (bool Complete,bool Unknown,int Damage,int Block) Enchantments(CardModel c)=>
            (true,c.Unknown,0,c.Bonus);
    }
    internal static class CombatReadout{
        public static Threat Hit;
        public static Threat Read(Player p)=>Hit;
    }
    internal static class PotionFocus{
        public static bool Valid(Player p,Choice a,out int slot)=>CanAct(p,a,out slot);
        public static bool CanAct(Player p,Choice a,out int slot){slot=0;return a.A is PotionModel {Valid:true};}
    }
    internal static class PilotGuard{
        public static bool Locked,KeepingPotions;
        public static readonly Consent Confirmation=new();
        public static bool Moving,InSettings,Failed;
        public static PilotWatch Watch=new();
        public static NCombatRoom Scene=new();
        public static ReadPoint Sample(Player p)=>new(Scene,p.CurrentRoom,p,p.TurnNumber,Moving);
    }
    internal sealed partial class Bridge {
        internal bool Driving,FullActive,PulseRefreshing,CanDeepen=true;
        internal Decision rerouted;
        internal readonly TempoLog Audit=new();
        internal FinishInput FinishSample;
        internal FinishInput ReadFinish(Player p,NCombatRoom room,Decision d,Threat hit)=>FinishSample;
        internal Bridge ReadAdaptive(Player p)=>this;
        Threat WithDread(Player p,Threat hit)=>hit;
        internal bool Solo=true,PlannerReady=true,UnsafeSave,SaveProblem,Thinking,AwaitingScreen;
        internal object Controller=>this;
        object controller=>this;
        internal Bridge Stats=>this;
        internal void Issue(string s,Exception e)=>throw new Exception(s,e);
        internal Policy Policy=new();
        object scoresSeen;
        internal string PlanHint;
        internal double[] Scores;
        internal byte[] Frame;
        internal bool Retry;
        internal int RetryChecks;
        internal bool RetryEligible(Player p,Decision menu){RetryChecks++;return Retry;}
        internal TacticalChoice Selected=>selectedPlan?.Rank;
        internal object Value(object obj,string key)=>key switch{
            "lastScores"=>Scores,"lastBestIndex"=>0,"lastKey"=>this,"Frame"=>Frame,"Run"=>RunSession.State,
            _=>throw new Exception(key)};
        static bool Live(object x)=>x!=null;
        static string Clean(string s)=>s;
        Choice CurrentAdvice()=>null;
    }
    internal static partial class AdvisorCompat {
        internal static Bridge ui=new();
        internal static Choice Apply(Decision d){
            var point=PilotGuard.Sample(RunSession.State);
            PilotGuard.Watch.Observe(point,point,d);
            RankBattle(d,ui.Scores);
            var visual=d.Choices[0];
            ShowTactic(ref visual);
            return visual;
        }
    }
    public static class DecisionProbe {
        // Minimal single-seat public frame, including turn and foe trailers.
        static byte[] Frame(Threat hit){
            int[] stride={32,25,8,16,10,10,9,7,5,3,6,2,14,6,6,7};
            var w=new int[218];w[0]=0x424f5053;w[1]=w[2]=1;w[3]=-2099757099;w[4]=-1799481386;
            w[7]=w.Length*4;w[8]=19;w[9]=64;w[12]=1;w[16]=2;w[18]=1;w[27]=17;w[36]=4;
            for(int i=0;i<16;i++){int d=80+i*5;w[d]=i;w[d+1]=i==0?1:0;w[d+2]=stride[i];w[d+3]=i==0?640:768;}
            w[165]=hit.HP;w[166]=hit.MaxHP;w[167]=hit.Block;w[170]=hit.Energy;
            w[192]=17;w[193]=1;w[194]=11;w[195]=197*4;
            w[198]=hit.HP;w[199]=hit.Block;w[200]=hit.Incoming;w[204]=hit.Loss.Value;
            w[208]=18;w[209]=1;w[210]=5;w[211]=213*4;
            var data=new byte[w.Length*4];Buffer.BlockCopy(w,0,data,0,data.Length);return data;
        }
        public static int Run(){
            int passed=0;
            void Check(bool x,string name){if(!x)throw new Exception(name);passed++;}
            var p=RunSession.State;var ui=AdvisorCompat.ui;p.Creature.CombatState.Players.Add(p);
            var a=new CardModel{DynamicVars=new(){{"Block",new Unit("Block",5)}}};
            var b=new CardModel{Bonus=3,DynamicVars=a.DynamicVars};
            p.Cards.AddRange(new[]{a,b});PilotGuard.Scene.ActiveHolders.AddRange(new[]{new Holder(a),new Holder(b)});
            var first=new Choice(ActionKind.PlayCard,a);var second=new Choice(ActionKind.PlayCard,b);
            var end=new Choice(ActionKind.EndTurn);var d=new Decision{Choices=new(){first,second}};
            var hit=new Threat(20,80,0,1,10,1,1,0,true){Turn=4};
            void Prepare(Threat h){CombatReadout.Hit=h;ui.Frame=Frame(h);}
            Prepare(hit);ui.Scores=new[]{.54,.46};
            bool Picks(Choice c)=>ReferenceEquals(c,AdvisorCompat.Apply(d));
            Check(Picks(second),"better enchanted block under near scores");
            Check(ui.Scores.SequenceEqual(new[]{.54,.46}) && d.Choices[0]==first,"raw scores/order unchanged");
            int index=0;Check(ui.ValidateTactic(p,d,ref index,out bool rescue)&&index==1&&!rescue,"submitted index agrees");
            index=0;d.Choices[1]=new Choice(ActionKind.PlayCard,b);
            Check(!ui.ValidateTactic(p,d,ref index,out _)&&index==0,"new wrapper cannot use old plan");
            d.Choices[1]=second;Check(Picks(second),"fresh match");
            b.Canonical=2;Check(!ui.ValidateTactic(p,d,ref index,out _),"cost change revoked");
            b.Canonical=1;b.Unknown=true;Check(Picks(first),"unknown enchantment");b.Unknown=false;
            a.Canonical=0;p.PlayerCombatState.Cards.Remove(a);Check(Picks(first),"original no longer in hand");
            p.Cards.Add(a);a.Canonical=1;
            ui.Scores=new[]{.75,.25};Check(Picks(first),"clear model lead stays");
            ui.Scores=new[]{.54,.46};ui.Policy.Tactics=1;Check(Picks(first),"rescue-only mode");
            d.Choices[0]=end;Prepare(hit with{HP=5});
            Check(Picks(second),"lethal end turn replaced with visible guard");
            index=0;Check(ui.ValidateTactic(p,d,ref index,out rescue)&&index==1&&rescue,"rescue routed to confirmation");
            p.Allowed=0;Check(Picks(end),"no plays left");
            p.Allowed=6;p.HiddenIntent=true;Check(Picks(end),"hidden intent");p.HiddenIntent=false;
            var potion=new PotionModel();var drink=new Choice(ActionKind.UsePotion,potion);
            d.Choices[1]=drink;Check(Picks(drink),"verified block potion");
            potion.Valid=false;Check(Picks(end),"moved potion");potion.Valid=true;
            ui.Policy.Change(Channel.Potion,Rule.Manual);Check(Picks(end),"manual-only potion");
            ui.Policy.Set(Preset.Auto);potion.Id=new("BLOOD_POTION");potion.DynamicVars["HealPercent"]=new("HealPercent",20);
            Check(Picks(drink),"immediate heal");p.NoHeal=true;Check(Picks(end),"mark prevents healing");
            p.NoHeal=false;ui.UnsafeSave=true;Check(Picks(end),"unsafe save");ui.UnsafeSave=false;
            p.TurnNumber++;Check(Picks(end),"turn mismatch");p.TurnNumber--;
            ui.Frame[0]=0;Check(Picks(end),"stale model frame");
            Prepare(hit with{HP=5});ui.Policy.Tactics=0;Check(Picks(end),"model-only mode");
            ui.Policy.Tactics=2;RunManager.Instance.IsSingleplayerOrFakeMultiplayer=false;
            Check(Picks(end),"not solo");RunManager.Instance.IsSingleplayerOrFakeMultiplayer=true;
            ui.Scores=new[]{double.NaN,.46};Check(Picks(end),"bad score");
            var facts=new BossFacts(55,75,14,6,5,0,5,3,5,1,3,2,3,1,false,Array.Empty<string>());
            Check((facts with{Guard=true}).Rate("RUNIC_DOME").Score<facts.Rate("RUNIC_DOME").Score,"dome / guard conflict");
            Check((facts with{MultiEnchanted=2}).Rate("PANDORAS_BOX").Score<facts.Rate("PANDORAS_BOX").Score,"keep stacked basics");
            Check((facts with{NoHeal=true}).Rate("FUSION_HAMMER").Score<facts.Rate("FUSION_HAMMER").Score,"camp conflict");
            // With only one energy, two free guards cannot make an attack
            // safe; three free guards can. The 4th step changes the result.
            p.Cards.Clear();ui.Policy.Set(Preset.Auto);ui.Policy.Tactics=2;
            p.Allowed=6;p.Creature.CurrentHp=20;
            var foe=new Creature{CombatState=p.Creature.CombatState,CombatId=7};
            p.Creature.CombatState.Enemies.Add(foe);
            CardModel Guard(int cost,int amount)=>new(){Canonical=cost,DynamicVars=new(){{"Block",new("Block",amount)}}};
            var main=Guard(1,8);
            var attack=new CardModel{Type=CardType.Attack,Id=new("STRIKE_IRONCLAD"),
                TargetType=TargetType.AnyEnemy,DynamicVars=new(){{"Damage",new("Damage",10)}}};
            p.Cards.AddRange([main,attack,Guard(0,4),Guard(0,4),Guard(0,4)]);
            Decision Options(){
                PilotGuard.Scene.ActiveHolders=p.Cards.Select(c=>new Holder(c)).ToList();
                var menu=new Decision{Choices=p.Cards.Select(c=>new Choice(ActionKind.PlayCard,c,
                    c.TargetType==TargetType.AnyEnemy?foe:null)).ToList()};
                menu.Choices.Add(end);return menu;
            }
            hit=hit with{Incoming=12};Prepare(hit);d=Options();
            var raw=new[]{.48,.43,.02,.02,.02,.03};ui.Scores=raw.ToArray();
            var evidence=d.Choices.ToArray();
            var preview=ui.ExploreTurn(p,PilotGuard.Scene,d,hit);
            Check(preview is {Truncated:false,Depth:4,Count:5} &&
                preview.ForChoice(1) is {Remaining:20,Loss:0,Damage:10},"visible search in desk");
            Check(ui.ExploreTurn(p,PilotGuard.Scene,d,hit with{Unreadable=1})==null,"unreadable in desk");
            Check(Picks(d.Choices[0]) && ui.Selected==null,"ordinary turn keeps old search");
            ui.Retry=true;
            foreach(var c in p.Cards)c.Reads=0;
            Check(Picks(d.Choices[1]) && ui.Selected is {Index:1,Rescue:false,Line.Steps.Length:4} &&
                ui.Selected.Reason.Contains("同房换线"),"same room verified longer line");
            Check(p.Cards.All(c=>c.Reads==1) && d.Choices.SequenceEqual(evidence) && raw.SequenceEqual(ui.Scores),
                "one candidate scan, no menu or score changes");
            index=0;
            Check(ui.ValidateTactic(p,d,ref index,out rescue)&&index==1&&!rescue &&
                p.Cards.All(c=>c.Reads==2),"only current first action, freshly checked");
            void Revoke(Action change,string why){
                Check(Picks(d.Choices[1]),"arm "+why);
                change();int requested=0;
                Check(!ui.ValidateTactic(p,d,ref requested,out _)&&requested==0,why);
            }
            Revoke(()=>ui.Retry=false,"fork expired");ui.Retry=true;
            Revoke(()=>ui.Scores[1]=.425,"same score array edited");ui.Scores=raw.ToArray();
            Revoke(()=>ui.Frame=Frame(hit),"new frame with same bytes");
            Revoke(()=>d.Choices[^1]=end with{},"changed competing object");d=Options();
            Revoke(()=>PilotGuard.Watch.Invalidate(),"observation revoked");
            Revoke(()=>p.Allowed=3,"changed card limit");p.Allowed=6;
            Revoke(()=>p.Cards[4].Unknown=true,"unknown modifier on fourth card");p.Cards[4].Unknown=false;
            Revoke(()=>foe.IsHittable=false,"target no longer reachable");foe.IsHittable=true;
            Revoke(()=>ui.Policy.Change(Channel.Battle,Rule.Manual),"changed control policy");ui.Policy.Set(Preset.Auto);
            Revoke(()=>d.Choices.RemoveRange(1,d.Choices.Count-1),"menu collapsed before execution");d=Options();
            Check(ui.ValidateTactic(p,new Decision{Choices=[end]},ref index,out _),"unrelated single-choice fast path");
            ui.Scores=[.51,.40,.02,.02,.02,.03];Check(Picks(d.Choices[0]),"outside 10 points");
            ui.Scores=raw.ToArray();ui.Policy.Set(Preset.Learn);Check(Picks(d.Choices[0]),"learning");
            ui.Policy.Set(Preset.Assist);Check(Picks(d.Choices[0]),"manual");
            ui.Policy.Set(Preset.Auto);ui.Policy.Guard=false;Check(Picks(d.Choices[0]),"disabled guard");
            ui.Policy.Guard=true;ui.Policy.Tactics=1;Check(Picks(d.Choices[0]),"rescue only");
            ui.Policy.Tactics=2;
            attack.DynamicVars["Damage"]=new("Damage",4);Check(Picks(d.Choices[0]),"less than five damage");
            attack.DynamicVars["Damage"]=new("Damage",5);Check(Picks(d.Choices[1]),"five damage threshold");
            attack.StarPrice=p.Stars=1;Check(Picks(d.Choices[0]),"does not spend extra stars");attack.StarPrice=p.Stars=0;
            main.Canonical=0;Check(Picks(d.Choices[0]),"free root does not lose to costlier equivalent");main.Canonical=1;
            p.Cards.Add(new(){Type=CardType.Power});d=Options();
            ui.Scores=[.48,.43,.02,.02,.02,.01,.02];
            Check(Picks(d.Choices[0]),"unmodelled card cannot be discarded in retry comparison");
            p.Cards.RemoveAt(5);d=Options();ui.Scores=raw.ToArray();
            int previous=ui.RetryChecks;Prepare(hit with{HP=5,Incoming=19});
            Check(Picks(d.Choices[0]) && ui.RetryChecks==previous,"no retry promotion on lethal forecast");
            Prepare(hit);p.Allowed=10;
            p.Cards.AddRange([Guard(0,1),Guard(0,1),Guard(0,1)]);
            d=Options();ui.Scores=[.48,.43,.01,.01,.01,.01,.01,.01,.03];
            Check(ui.ExploreTurn(p,PilotGuard.Scene,d,hit).Truncated && Picks(d.Choices[0]),"truncation is preview-only");
            // The old 3-HP rule abstains. At 17 HP against 6, however,
            // the final band moves from zero to one under the same budget.
            p.Cards.Clear();p.Allowed=6;ui.Retry=false;
            var weak=Guard(1,5);var strong=Guard(1,8);
            p.Cards.AddRange([weak,strong,attack]);d=Options();
            var danger=hit with{HP=17,Incoming=6};p.Creature.CurrentHp=17;
            Prepare(danger);ui.Scores=[.48,.45,.04,.03];
            var saved=d.Choices.ToArray();var weights=ui.Scores.ToArray();
            Check(Picks(saved[0]) && ui.Selected==null,"read-only advice does not invoke pilot");
            foreach(bool full in new[]{true,false}){
                ui.FullActive=full;ui.Driving=true;
                Check(Picks(saved[1]) && ui.Selected is {Robust:true,Rescue:false,Index:1} &&
                    ui.Selected.Reason.Contains("稳健首步"),full?"F7 robust":"F8 robust");
                index=0;
                Check(ui.ValidateTactic(p,d,ref index,out rescue)&&index==1&&!rescue,"one rechecked card");
                Check(weights.SequenceEqual(ui.Scores) && saved.Zip(d.Choices).All(x=>ReferenceEquals(x.First,x.Second)),
                    "input menu and model weights are not rewritten");
                Revoke(()=>ui.FullActive=!full,"switched control mode");ui.FullActive=full;
                Revoke(()=>ui.Driving=false,"pilot stopped");ui.Driving=true;
                Revoke(()=>RunManager.Instance.ActionQueueSet.NextActionId++,"action serial");
                Revoke(()=>RunManager.Instance.ActionQueueSet=new(),"different action queue");
                Revoke(()=>RunManager.Instance.ActionQueueSet.IsEmpty=false,"busy queue");
                RunManager.Instance.ActionQueueSet.IsEmpty=true;
                Revoke(()=>ui.Frame[40]^=1,"mutated same frame outside parsed fields");Prepare(danger);
                Revoke(()=>ui.Scores[3]=.02,"other score changed");ui.Scores=weights.ToArray();
                Revoke(()=>d.Choices[2]=saved[2] with{},"unselected attack replaced");d.Choices[2]=saved[2];
                Revoke(()=>foe.CurrentHp--,"unselected target changed");foe.CurrentHp++;
                Revoke(()=>p.Allowed--,"card limit changed");p.Allowed++;
                Revoke(()=>ui.CanDeepen=false,"adaptive veto");ui.CanDeepen=true;
                Revoke(()=>PilotGuard.Watch.Invalidate(),"ticket expired");
                Revoke(()=>ui.Policy.Guard=false,"guard disabled");ui.Policy.Guard=true;
                Revoke(()=>ui.Policy.Change(Channel.Battle,Rule.Ask),"user changed permission");ui.Policy.Set(Preset.Auto);
                Revoke(()=>ui.Policy.Tactics=1,"only rescue");ui.Policy.Tactics=2;
                Revoke(()=>PilotGuard.KeepingPotions=true,"reservation");PilotGuard.KeepingPotions=false;
                Revoke(()=>ui.PulseRefreshing=true,"watchdog");ui.PulseRefreshing=false;
                Revoke(()=>ui.rerouted=d,"rematch owns branch");ui.rerouted=null;
            }
            ui.Policy.Tactics=0;Check(Picks(saved[0]),"model only");ui.Policy.Tactics=2;
            ui.Policy.Change(Channel.Battle,Rule.Manual);Check(Picks(saved[0]),"not automatic");ui.Policy.Set(Preset.Auto);
            ui.Scores=[.6,.33,.04,.03];Check(Picks(saved[0]),"not near");ui.Scores=weights;
            Prepare(danger with{InDread=true});Check(Picks(saved[0]),"Dread preview only");Prepare(danger);
            d.Choices.Add(drink);ui.Scores=[.48,.45,.03,.02,.02];
            Check(Picks(saved[1]) && ui.Selected.Robust,"ignored bottle does not shift real indices");
            Revoke(()=>potion.Valid=false,"unverified potion entry");potion.Valid=true;
            d.Choices[^1]=new(ActionKind.Unknown);Check(Picks(saved[0]),"unknown menu entry");
            d.Choices.RemoveAt(4);ui.Scores=weights;
            Prepare(danger with{HP=20,Incoming=10});
            Check(Picks(saved[1]) && ui.Selected is {Robust:false},"unchanged ordinary tactical choice when all bands fail");
            Prepare(danger with{HP=5,Incoming=10});
            Check(Picks(saved[1]) && ui.Selected is {Robust:false,Rescue:true},"lethal rescue retains consent");
            var finishing=hit with{HP=45,Energy=5,Incoming=6};
            Prepare(finishing);
            var hammer=new CardModel{Canonical=3,Type=CardType.Attack,Id=new("BLUDGEON"),
                IsBasicStrikeOrDefend=false,TargetType=TargetType.AnyEnemy,DynamicVars=new(){{"Damage",new("Damage",42)}}};
            var bash=new CardModel{Canonical=2,Type=CardType.Attack,Id=new("BASH"),
                IsBasicStrikeOrDefend=false,TargetType=TargetType.AnyEnemy,DynamicVars=new(){{"Damage",new("Damage",10)}}};
            p.Cards.Clear();p.Cards.AddRange([hammer,bash]);d=Options();
            ui.Scores=[.48,.45,.07];
            var rawPick=d.Choices[0];var nextPick=d.Choices[1];
            var sample=new FinishInput(finishing,0,6,0,[new(7,"foe",59,0,6)],
                [new(0,0,"hammer",3,0,7,42),new(1,1,"bash",2,0,7,10,ApplyVulnerable:true)]);
            ui.FinishSample=sample;
            foreach(bool full in new[]{true,false}){
                ui.FullActive=full;ui.Driving=false;
                Check(Picks(rawPick),"no takeover no change");
                ui.Driving=true;
                Check(Picks(nextPick) && ui.Selected is {Finish:true,Robust:false,Line.Steps.Length:2} &&
                    ui.Selected.Reason.Contains("斩杀"),"complete kill outside additive planner");
                index=0;
                Check(ui.ValidateTactic(p,d,ref index,out rescue) && !rescue && index==1,
                    "only first action submitted");
                Revoke(()=>ui.FullActive=!full,"finish mode changed");ui.FullActive=full;
                Revoke(()=>ui.FinishSample=sample with{Complete=false},"unknown mechanism");ui.FinishSample=sample;
                Revoke(()=>ui.FinishSample=sample with{Enemies=[sample.Enemies[0] with{Artifact=1}]},"artifact");ui.FinishSample=sample;
                Revoke(()=>ui.FinishSample=sample with{Enemies=[sample.Enemies[0] with{Revives=true}]},"revival");ui.FinishSample=sample;
                Revoke(()=>ui.FinishSample=sample with{Strength=1},"changed damage source");ui.FinishSample=sample;
                Revoke(()=>ui.Scores[2]=.06,"changed competing weight");ui.Scores[2]=.07;
                Revoke(()=>ui.Policy.Guard=false,"finish disabled");ui.Policy.Guard=true;
                Revoke(()=>ui.Policy.Tactics=1,"rescue only");ui.Policy.Tactics=2;
                Revoke(()=>ui.Policy.Change(Channel.Battle,Rule.Ask),"requires manual consent");ui.Policy.Set(Preset.Auto);
                Revoke(()=>ui.rerouted=d,"already on a retry fork");ui.rerouted=null;
                Revoke(()=>PilotGuard.KeepingPotions=true,"potion reservation");PilotGuard.KeepingPotions=false;
            }
            ui.Scores=[.60,.33,.07];Check(Picks(rawPick),"no overrule on large gap");
            ui.Scores=[.48,.45,.07];Prepare(finishing with{InDread=true});Check(Picks(rawPick),"Dread is display only");
            Prepare(finishing with{HP=5});Check(Picks(rawPick),"do not turn possible death into an attack");
            var cache=new FinishMemo();
            var compare=cache.Compare(sample,false);
            Check(ReferenceEquals(compare,cache.Compare(sample,false)) &&
                !ReferenceEquals(compare,cache.Compare(sample,true)),"no cached authorization");
            var cached=cache.Compare(sample,false);
            sample.Enemies[0]=sample.Enemies[0] with{HP=80};
            Check(!ReferenceEquals(cached,cache.Compare(sample,false)) && !cache.Compare(sample,false).Best.Full,
                "in-place health change invalidates cached preview");
            var waterfall=finishing with{InDread=true,MaxBlast=3,Incoming=7,Energy=4};
            p.Cards.Clear();p.Cards.AddRange([hammer,strong]);d=Options();
            var order=new FinishInput(waterfall,0,6,0,[new(7,"foe",24,0,7,Explosive:3)],
                [new(0,0,"hammer",3,0,7,32),new(1,1,"guard+",1,0,-1,0,Block:8)],
                Dominion:"WaterfallGiantDominion");
            Prepare(waterfall);ui.FinishSample=order;
            ui.Scores=[.48,.45,.07];ui.Policy.Set(Preset.Auto);ui.Policy.Tactics=2;
            foreach(bool full in new[]{true,false}){
                ui.FullActive=full;ui.Driving=true;
                Check(Picks(d.Choices[1]) && ui.Selected is {Dread:true,Robust:false,Finish:false,Rescue:false} &&
                    ui.Selected.Reason.Contains("恐惧"),"Dread guard only when active");
                index=0;
                Check(ui.ValidateTactic(p,d,ref index,out rescue)&&!rescue&&index==1,"fresh Dread first card");
                Revoke(()=>ui.FinishSample=order with{Dominion="VantomDominion"},"changed dominion");
                ui.FinishSample=order;
                Revoke(()=>ui.FinishSample=order with{Complete=false},"Dread proof missing");
                ui.FinishSample=order;
                Revoke(()=>ui.FullActive=!full,"Dread handoff");ui.FullActive=full;
                Revoke(()=>ui.FinishSample=order with{Enemies=[order.Enemies[0] with{HP=23}]},"enemy lost HP");
                ui.FinishSample=order;
                Revoke(()=>ui.rerouted=d,"Dread retry branch");ui.rerouted=null;
                Revoke(()=>ui.Policy.Guard=false,"Dread guard disabled");ui.Policy.Guard=true;
                Revoke(()=>PilotGuard.KeepingPotions=true,"Dread potion held");PilotGuard.KeepingPotions=false;
                Revoke(()=>ui.Scores[1]=.32,"Dread margin");ui.Scores[1]=.45;
                Revoke(()=>ui.Policy.Change(Channel.Battle,Rule.Ask),"Dread manual consent");ui.Policy.Set(Preset.Auto);
            }
            ui.Driving=false;Check(Picks(d.Choices[0]),"inspection does not apply Dread plan");
            ui.Driving=true;ui.FinishSample=order with{Dominion="unknown"};
            Check(Picks(d.Choices[0]),"unknown domain has no fallthrough to finish");
            var passive=new Creature{CombatState=p.Creature.CombatState,CombatId=8,CurrentHp=23};
            foe.CurrentHp=21;
            d=new Decision{Choices=[new(ActionKind.PlayCard,hammer,passive),new(ActionKind.PlayCard,hammer,foe),end]};
            ui.Scores=[.997,.002,.001];
            var split=waterfall with{Block=8,Energy=3,EnemyCount=2};
            void PreparePair(){
                Prepare(split);
                var bytes=ui.Frame;Array.Resize(ref bytes,bytes.Length+20);
                Buffer.BlockCopy(BitConverter.GetBytes(bytes.Length),0,bytes,7*4,4);
                Buffer.BlockCopy(BitConverter.GetBytes(2),0,bytes,209*4,4);
                ui.Frame=bytes;
            }
            PreparePair();
            var same=new FinishInput(split,0,6,0,[new(8,"passive",23,0,0,Explosive:3),new(7,"threat",21,0,7,Explosive:3)],
                [new(0,0,"hammer",3,0,8,32),new(1,0,"hammer",3,0,7,32)],Dominion:"WaterfallGiantDominion");
            ui.FinishSample=same;
            foreach(var full in new[]{false,true}){
                ui.FullActive=full;
                Check(!ui.Policy.BlastPriority && Picks(d.Choices[0]),"large margin untouched by default");
                ui.Policy.BlastPriority=true;
                Check(Picks(d.Choices[1]) && ui.Selected.Dread && ui.Selected.Reason.Contains("防爆优先"),
                    "high-scored target changed on identical hammer");
                index=0;Check(ui.ValidateTactic(p,d,ref index,out rescue)&&index==1&&!rescue,"confirmed identical card and price");
                Revoke(()=>ui.Policy.BlastPriority=false,"switch revoked before play");ui.Policy.BlastPriority=true;
                var originalTarget=d.Choices[1];
                d.Choices[1]=new(ActionKind.PlayCard,bash,foe);
                Check(Picks(d.Choices[0]),"identity differs even with identical slot in snapshot");
                d.Choices[1]=originalTarget;
                ui.FinishSample=same with{Enemies=[same.Enemies[0],same.Enemies[1] with{HP=33}]};
                Check(Picks(d.Choices[0]),"one target is not in range");
                ui.FinishSample=same with{Cards=[same.Cards[0],same.Cards[1] with{Cost=2}]};
                Check(Picks(d.Choices[0]),"different cost");
                ui.FinishSample=same;
                ui.Policy.BlastPriority=false;
            }
            return passed;
        }
    }
}
