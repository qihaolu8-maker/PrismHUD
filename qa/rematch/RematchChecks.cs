using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;
using PrismHUD;

namespace Godot { public static class Time {public static ulong Now=1; public static ulong GetTicksMsec()=>Now;} }
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    public enum NetGameType {Singleplayer,Client}
    public class Net {public NetGameType Type;}
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {public class NCombatRoom{}}
namespace MegaCrit.Sts2.Core.Rooms {
    public class CombatRoom { public CombatState CombatState=new();public Item Encounter=new("Falls"); }
}
namespace MegaCrit.Sts2.Core.Runs {
    public class RunManager {
        public static RunManager Instance=new();
        public MegaCrit.Sts2.Core.Multiplayer.Game.Net NetService=new();
        public bool IsSingleplayerOrFakeMultiplayer=true;
        readonly long _startTime=100;
        public long Stamp=>_startTime;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    public enum CardType{Attack,Skill,Power,Curse}
    public enum PlayerTurnPhase{Play,Wait}
    public class Cost {
        public int Canonical=1,Spend=1;
        public bool CostsX;
        public int GetAmountToSpend()=>Spend;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    public class CardModel(string id,Player p,CardType type):Item(id) {
        public Player Owner=p;public int CurrentUpgradeLevel;public CardType Type=type;
        public Cost EnergyCost=new();
        public string Enchants="";
        public int Stars,BaseReplayCount,ExtraReplayThisTurn;
        public bool HasStarCostX,ExhaustOnNextPlay,ShouldRetainThisTurn;
        public Item Affliction;
        public int GetStarCostWithModifiers()=>Stars;
        public new string Title=>ThrowTitle?throw new Exception("missing local text"):Display??Id.Entry;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    public class Creature {
        public string Name=>"训练目标";
        public Item Monster;public uint? CombatId;public int Block,CurrentHp=60,MaxHp=91;
        public bool IsAlive=true,IsHittable=true;public bool IsEnemy=>Monster!=null;
        public CombatState CombatState;public List<Item> Powers=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public class Player {
        public Game RunState=>RunSession.State;public Creature Creature=new();public Item Character=new("hero");
        public List<Item> PotionSlots=new(),Relics=new();public PlayerCombatState PlayerCombatState=new();
    }
    public class PlayerCombatState {
        public int Energy=3,Stars,TurnNumber=1;public PlayerTurnPhase Phase=PlayerTurnPhase.Play;
        public PlayerCombatState Hand=>this;public List<CardModel> Cards=new();
        public Pile DrawPile=new(),DiscardPile=new();
        public OrbQueue OrbQueue=new();
    }
    public class Pile {public List<CardModel> Cards=new();}
    public class OrbQueue { public int Capacity;public List<Item> Orbs=new(); }
}
namespace MegaCrit.Sts2.Core.Combat.History {
    public abstract class CombatHistoryEntry { public Creature Actor; }
}
namespace MegaCrit.Sts2.Core.Combat.History.Entries {
    public class CardPlayStartedEntry(Play play):CombatHistoryEntry { public Play CardPlay=>play; }
    public class PotionUsedEntry:CombatHistoryEntry { public Item Potion; public Creature Target; }
}
namespace MegaCrit.Sts2.Core.Combat {
    public class CombatManager {
        public static CombatManager Instance=new();public bool IsInProgress=true,IsOverOrEnding;
        public CombatManager History=>this;public List<CombatHistoryEntry> Entries=new();
    }
    public record Play(Player Player,CardModel Card,Creature Target=null,bool IsAutoPlay=false,bool IsFirstInSeries=true,int Energy=1,int Stars=0){
        public (int EnergySpent,int StarsSpent) Resources=>(Energy,Stars);
    }
    public class CombatState {public Game RunState=RunSession.State;public List<Player> Players=new();public List<Creature> Enemies=new(),Allies=new();}
}
namespace Sts2Headless {
    public enum DecisionKind{Combat,Event}
    public enum ActionKind{PlayCard,EndTurn,UsePotion,DiscardPotion}
    public record Choice(ActionKind Kind,object A=null,object B=null);
    public record Decision(DecisionKind Kind,List<Choice> Choices);
    public static class RunSession {public static Game State=new();public static Player TryAdvicePlayer(Game g)=>g.P;public static Player TrySoloPlayer(Game g)=>g.P;}
}
namespace PrismHUD {
    public class Item(string entry){
        public string Display;public bool ThrowTitle;
        public Item Title=>this;
        public string GetFormattedText()=>Display??Entry;
        public Item Id=>this;public string Entry=entry;public int Amount=1;
        public bool IsMelted,ShowCounter;
        public int DisplayAmount,Status,StackCount;
    }
    internal static class ModFacts {public static string EnchantmentKey(CardModel card)=>card.Enchants;}
    public class Game {
        public List<Player> Players=>[P];
        public Player P;public Game Rng=>this;public ulong Seed=1801;
        public int CurrentActIndex=0,TotalFloor=17;
        public (int col,int row)? CurrentMapCoord=(1,4);public object CurrentRoom;
    }
    static class PilotGuard {
        internal static bool Failed=false,Moving=false,InSettings=false;
        internal static Consent Confirmation=new();
    }
    public static class RematchChecks {public static int Run()=>Bridge.Test();}
    internal sealed partial class Bridge {
        public bool UnsafeSave,SaveProblem=false;public Bridge Stats=>this;
        readonly Policy Policy=new();
        bool Unreadable=false,InDanger=false;
        Threat CurrentThreat(Player p)=>new(p.Creature.CurrentHp,91,p.Creature.Block,p.PlayerCombatState.Energy,
            InDanger?100:8,2,2,Unreadable?1:0,true){Turn=p.PlayerCombatState.TurnNumber};
        Threat Forecast=new(30,91,0,2,56,1,1,0,true){Turn=12};
        static string Clean(string t)=>t;
        readonly List<string> log=new();
        public void Log(string t)=>log.Add(t);
        public void Issue(string t,Exception e)=>throw new Exception(t,e);
        public static int Test(){
            int count=0;
            void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
            var b=new Bridge(); Player p=null;CombatRoom room=null;
            CardModel strike=null,twin=null,block=null;
            Creature left=null,right=null;var history=CombatManager.Instance.History.Entries;
            void Played(Play play)=>history.Add(new CardPlayStartedEntry(play));
            bool Caption(string phrase)=>b.RetryCaption(Time.Now).Contains(phrase);
            void Start(){
                room=new();history.Clear();RunSession.State.CurrentRoom=room;
                var state=room.CombatState;
                RunSession.State.P=p=new();state.Players.Add(p);p.Creature.CombatState=state;
                state.Enemies.Add(left=new Creature{CombatState=state,CombatId=4,Monster=new("same")});
                state.Enemies.Add(right=new Creature{CombatState=state,CombatId=5,Monster=new("same")});
                p.PlayerCombatState.Cards.AddRange(new[]{strike=new("打击",p,CardType.Attack),
                    twin=new("打击",p,CardType.Attack),block=new("防御",p,CardType.Skill)});
            }
            Choice A()=>new(ActionKind.PlayCard,strike,left);
            Choice B()=>new(ActionKind.PlayCard,block);
            Choice C()=>new(ActionKind.PlayCard,twin,right);
            var end=new Choice(ActionKind.EndTurn);var potion=new Choice(ActionKind.UsePotion);
            Choice[] Read(params Choice[] choices){
                var d=new Decision(DecisionKind.Combat,choices.ToList());
                b.CompareRetry(p,d,new ReadPoint(new NCombatRoom(),room,p,p.PlayerCombatState.TurnNumber,false));
                return d.Choices.ToArray();
            }
            void Risk(){
                p.PlayerCombatState.TurnNumber=12;p.PlayerCombatState.Energy=2;p.Creature.CurrentHp=30;
                Read(end);
                Check(b.RememberLethal(p,b.Forecast),"30 HP vs 56 damage on turn 12");
                Check(b.RetryCaption(Time.Now).Contains("重启"),"manual restart instruction");
            }
            Start();Check(Read(A(),B(),C(),end).Length==4,"untouched first attempt");
            Check(b.RetryCaption(Time.Now)=="","normal play has no retry prompt");
            Played(new(p,block,IsAutoPlay:true));Played(new(p,strike,left));
            Played(new(p,strike,left,IsFirstInSeries:false));
            p.PlayerCombatState.TurnNumber=12;p.PlayerCombatState.Energy=2;
            Check(!b.RememberLethal(p,b.Forecast),"mismatched HP");
            p.Creature.CurrentHp=30;
            Check(!b.RememberLethal(p,b.Forecast with{Turn=11}),"stale turn cannot arm a route");
            Check(!b.RememberLethal(p,b.Forecast with{Unreadable=1}),"unknown intent");
            Check(!b.RememberLethal(p,b.Forecast with{Incoming=12}),"nonlethal");
            Risk();Check(b.rematch.Attempts==0,"not committed until new room");
            Start();left.CombatId=9;right.CombatId=10;
            Check(b.RetryCaption(Time.Now)=="","a stale battle cannot show its warning in a new room");
            for(int i=0;i<4;i++){
                var alt=Read(A(),new Choice(ActionKind.PlayCard,twin,left),B(),C(),potion,end);
                Check(alt.SequenceEqual(new[]{B(),C(),potion,end}),"prune failed copies, not other targets or non-card choices");
            }
            Check(b.rematch.Attempts==1 && b.rematch.Furthest==12 && b.RetryCaption(Time.Now).Contains("换线"),"first retry");
            Check(Caption("第1回合")&&Caption("总第1步")&&Caption("避开打击→#9")&&Caption("另有2招"),
                "report skipped move with live target number and distinct remaining moves");
            Check(!Caption("same")&&!Caption("Falls")&&!Caption("1801")&&!Caption("已出牌")&&!Caption("胜利"),"no internal keys or execution claims");
            Check(b.log.Count(x=>x.Contains("避开"))==1,"duplicate reads log once");
            Time.Now+=4000;
            Read(A(),B(),C(),potion,end);
            Check(b.RetryCaption(Time.Now)=="","same read cannot prolong banner");
            Played(new(p,block));Risk();
            Start();Check(Read(A(),B(),C(),end).SequenceEqual(new[]{C(),end}),"explore a third line");
            Check(Caption("等2招") && Caption("另有1招"),"multiple pruned moves labeled separately from available");
            Played(new(p,twin,right));Read(A(),B(),end);Played(new(p,block));Risk();
            Start();Check(Read(A(),B(),C(),end).SequenceEqual(new[]{C(),end}),"revisit the only opening with unexplored continuations");
            Check(Caption("后续再分岔") && !Caption("另有"),"seen opening is not a fresh move");
            Played(new(p,twin,right));Check(Read(A(),B(),end).SequenceEqual(new[]{A(),end}),"diverge deeper on matching prefix");
            Check(Caption("总第2步避开防御")&&Caption("另有1招"),"deeper branch identified");
            Played(new(p,strike,left));Risk();
            Start();Check(Read(A(),B(),C(),end).Length==4,"exhausted tree never forces passing");
            Check(Caption("均已尝试") && !Caption("避开"),"exhaustion clearly reported");
            Played(new(p,block));Risk();
            Start();p.Creature.CurrentHp--;Check(Read(A(),B(),end).Length==3 && b.rematch.Attempts==0,"changed start");
            Check(Caption("开局不同"),"same encounter with altered opening gets a reason");
            Played(new(p,strike,left));Risk();Start();RunSession.State.TotalFloor++;
            Check(Read(A(),B(),end).Length==3 && b.rematch.Attempts==0,"new floor");
            Check(b.RetryCaption(Time.Now)=="","a new floor has no prior room hints");
            Played(new(p,strike,left));Risk();Time.Now+=1200001;
            Check(!b.RememberLethal(p,b.Forecast) && !Caption("重启"),"old lethal notice does not refresh beyond expiry");
            Start();
            Check(Read(A(),B(),end).Length==3 && b.rematch.Attempts==0,"expired room memory");
            Check(Caption("已过期"),"matched but expired route explains why");
            Played(new(p,strike,left));Risk();p.PlayerCombatState.TurnNumber++;
            Check(!Caption("重启"),"old lethal caption disappears on a new turn before fresh read");
            Read(end);
            Check(!b.rematch.Armed,"rescued attempt cleared");
            Start();Read(A(),B(),end);Played(new(p,strike,left));Risk();Start();
            b.UnsafeSave=true;Check(Read(A(),B(),end).Length==3,"save protection");
            b.UnsafeSave=false;RunManager.Instance.IsSingleplayerOrFakeMultiplayer=false;
            Check(Read(A(),B(),end).Length==3,"multiplayer excluded");
            RunManager.Instance.IsSingleplayerOrFakeMultiplayer=true;
            b.Policy.Guard=false;Check(Read(A(),B(),end).Length==3,"guard disabled");
            b.Policy.Guard=true;Check(Read(A(),end).Length==2,"only one possible play");
            Check(Caption("尚无可替换"),"no implied alternative for one action");
            Check(Read(A(),B(),end).SequenceEqual(new[]{B(),end}),"valid retry remains possible");
            Check(b.Policy.Effective(Channel.Battle,true,b.Forecast)==Rule.Manual,"lethal guard retained");
            b.InDanger=true;
            Check(Read(A(),B(),end).Length==3,"never mask a potential escape on a lethal turn");
            Check(Caption("保留全部自救")&&!Caption("避开"),"lethal round supersedes old pruning caption");
            b.InDanger=false;b.Unreadable=true;
            Check(Read(A(),B(),end).Length==3,"unknown enemy intent preserves all choices");
            Check(Caption("战况未核实"),"unknown intent supersedes old caption");
            b.Unreadable=false;
            Check(Read(A(),C(),end).Length==3,"a different legal action set is a different fork");
            Check(Caption("不匹配"),"unmatched fork does not claim a new strategy");
            Check(Read(A(),B(),C(),end).Length==4,"new legal alternatives do not inherit old restrictions");

            b=new Bridge();Start();Read(A(),B(),end);Played(new(p,block));
            p.PlayerCombatState.TurnNumber=3;Read(A(),B(),end);Played(new(p,strike,left));Risk();
            Start();Read(A(),B(),end);Played(new(p,block));
            p.PlayerCombatState.TurnNumber=3;
            Check(b.RetryCaption(Time.Now)=="","old suggestion hidden when the next turn starts");
            Check(Read(A(),B(),end).SequenceEqual(new[]{B(),end}) && Caption("第3回合") && Caption("总第2步"),
                "turn and chronological decision count are independent");
            history.Clear();Check(Read(A(),B(),end).Length==3 && Caption("未核实") && !Caption("避开"),
                "truncated history clears branch and stale recommendation");

            Choice Twin()=>new(ActionKind.PlayCard,twin,left);
            void Pair(Action modifiers,int energy=1,int stars=0){
                b=new Bridge();Start();modifiers();
                Check(Read(A(),Twin(),end).Length==3,"initial variants passed through");
                Played(new(p,strike,left,Energy:energy,Stars:stars));
                // Post-play cleanup is not evidence of the original price,
                // affliction or enchantment at the fork.
                strike.EnergyCost.Spend=9;strike.Enchants="removed";
                strike.Affliction=null;strike.ExtraReplayThisTurn=0;
                strike.CurrentUpgradeLevel=0;
                Risk();Start();modifiers();
                Check(Read(A(),Twin(),end).SequenceEqual(new[]{Twin(),end}),"only the exact failed variant is masked");
                Check(Caption("手牌1·打击"),"specific slot identifies visually identical variants");
            }
            Pair(()=>{strike.Enchants="FIRE:1,GUARD:2";twin.Enchants="FIRE:1";});
            Pair(()=>{strike.Enchants="FIRE:1,GUARD:2";twin.Enchants="FIRE:1,GUARD:3";});
            Pair(()=>strike.EnergyCost.Spend=0,0);
            Pair(()=>{p.PlayerCombatState.Stars=2;strike.Stars=2;},1,2);
            Pair(()=>strike.CurrentUpgradeLevel=1);
            Pair(()=>strike.Affliction=new("NERF"){Amount=2});
            Pair(()=>strike.ExtraReplayThisTurn=1);
            Pair(()=>{p.PlayerCombatState.Energy=1;strike.EnergyCost.CostsX=true;});
            b=new Bridge();Start();Read(A(),B(),end);
            Played(new(p,strike,left,Energy:0));p.Creature.CurrentHp=30;p.PlayerCombatState.Energy=2;p.PlayerCombatState.TurnNumber=12;
            Check(!b.RememberLethal(p,b.Forecast),"mismatched payment cannot confirm a discarded route");

            b=new Bridge();Start();Read(A(),B(),end);Played(new(p,strike,left));Risk();Start();
            twin.Enchants=null;
            Check(Read(A(),B(),end).Length==3 && !b.rematch.Active,"unknown enchantment opts out");
            b=new Bridge();Start();Read(A(),B(),end);Played(new(p,strike,left));Risk();Start();
            p.Relics.Add(new("COUNTER"){ShowCounter=true,DisplayAmount=8});
            Check(Read(A(),B(),end).Length==3 && b.rematch.Attempts==0,"relic state changed");
            b=new Bridge();Start();Read(A(),B(),end);Played(new(p,strike,left));Read(end);
            history.Clear();Read(A(),B(),end);Check(!b.rematch.Active,"truncated history invalidates the route");
            b=new Bridge();Start();Read(A(),B(),end);Played(new(p,strike,left));Read(end);
            history[0]=new CardPlayStartedEntry(new(p,block));Read(A(),B(),end);
            Check(!b.rematch.Active,"history replaced without count change");
            b=new Bridge();Start();Read(A(),B(),end);
            Played(new(p,new CardModel("unknown",p,CardType.Attack),left));Read(end);
            Check(!b.rematch.Active,"unobserved card cannot be assumed to be a previous candidate");

            // Same hand and remaining potion slots in the fixture. Only the
            // chronological log distinguishes when the bottle was used.
            void Drink(Creature who)=>history.Add(new PotionUsedEntry{Actor=p.Creature,Potion=new Item("fire"),Target=who});
            b=new Bridge();Start();Read(A(),B(),potion,end);
            Drink(left);Read(A(),B(),end);Played(new(p,strike,left));Risk();
            Start();Check(Read(A(),B(),potion,end).Length==4,"an early potion never bans a card or potion");
            Drink(left);
            Check(Read(A(),B(),potion,end).SequenceEqual(new[]{B(),potion,end}),"matching potion and target permit later branch");
            Check(Caption("总第2步"),"user potion counts toward full action history");
            Played(new(p,strike,left));Risk();Start();Read(A(),B(),potion,end);
            Drink(right);
            Check(Read(A(),B(),potion,end).Length==4,"different potion target is not the same prefix");
            Check(Caption("已偏离旧路线"),"different prefix gets no stale pruning hint");
            Check(b.rematch.Attempts==1,"repeated confirmed potion route does not consume another slot");
            b=new Bridge();Start();Read(A(),B(),potion,end);Played(new(p,strike,left));Drink(left);Read(end);
            Check(b.played.Count==2 && !b.played[0].Potion && b.played[1].Potion,"real interleaved play order");
            // Two different openings both have alternatives later in the
            // fight. Continue from the longer-lived one (then lower overkill).
            var identity=new FightKey(1,2,0,17,3,4,"hero","boss","opener");
            var a=new ReplayMove("A",0,"0");var x=new ReplayMove("X",0,"0");
            var options=new HashSet<ReplayMove>{a,x};
            var bounded=new RematchPlan();
            bounded.Enter(identity,1);
            for(int i=0;i<=RematchPlan.Limit;i++){
                var v=a with{Energy=i};
                bounded.Avoid(new(),"fork",new(){v,x},out _);
                Check(bounded.Arm(b.Forecast,true,10,new(){v},100),"bounded route");
                bounded.Enter(identity,101);
            }
            Check(bounded.Attempts==RematchPlan.Limit,"bounded routes");
            var repeat=a with{Energy=RematchPlan.Limit};
            bounded.Avoid(new(),"fork",new(){repeat,x},out _);
            Check(bounded.Arm(b.Forecast,true,8,new(){repeat},200),"repeat weaker line");
            bounded.Enter(identity,201);
            Check(bounded.Attempts==RematchPlan.Limit && bounded.Furthest==10,"repeated line does not evict a better outcome");
            foreach(int turn in new[]{12,13}){
                var plan=new RematchPlan();plan.Enter(identity,1);
                foreach(var step in new[]{a,x}){
                    plan.Avoid(new(),"opening",options,out _);
                    plan.Avoid(new(){step},"next",options,out _);
                    var hit=b.Forecast with{Incoming=step==a?40:56};
                    Check(!plan.Arm(hit,false,12,new(){step,a},20),"do not infer failure while still playing");
                    Check(plan.Arm(hit,true,step==a?12:turn,new(){step,a},30),"confirmed loss path");
                    plan.Enter(identity,40);
                }
                var avoid=plan.Avoid(new(),"opening",options,out var kind);
                Check(avoid!=null && avoid.SetEquals(new[]{turn==12?x:a}),"earlier survival then overkill tie break");
                Check(kind==RetryFork.Later,"only a later fork is available");
                Check(plan.Avoid(new(),"changed hand",options,out var different)==null && different==RetryFork.Changed,"never apply a policy to a different position");
            }

            // A() and C() have the same card signature but different targets.
            // The normal button must keep target-only branches. The dedicated
            // button is shown only for a real card alternative.
            b=new Bridge();Start();Read(A(),C(),end);Played(new(p,strike,left));Risk();
            Check(b.rematch.CanExplore && !b.rematch.CanReorder &&
                !b.rematch.PreferReorder(b.rematch.PendingTicket),"another target is not another card");
            Start();Check(Read(A(),C(),end).SequenceEqual(new[]{C(),end}),"ordinary retry may still retarget");

            object FailedOpening(){
                b=new Bridge();Start();
                Read(A(),C(),B(),potion,end);Played(new(p,strike,left));Risk();
                return b.rematch.PendingTicket;
            }
            var ticket=FailedOpening();
            Check(b.rematch.CanReorder && !b.rematch.PreferReorder(null) &&
                !b.rematch.PreferReorder(new object()),"only a current receipt is eligible");
            Check(b.rematch.PreferReorder(ticket),"accept explicit reorder");
            b.rematch.CancelReorder(new object());
            Start();
            for(int i=0;i<3;i++)
                Check(Read(A(),Twin(),C(),B(),potion,end).SequenceEqual(new[]{B(),potion,end}),
                    "all matching copies and targets omitted; unrelated actions stay in order");
            Check(ReferenceEquals(ticket,b.rematch.MatchedTicket)&&!b.rematch.PreferReorder(ticket),
                "already matched ticket cannot be armed again");
            b.Unreadable=true;
            Check(Read(A(),C(),B(),end).Length==4,"unknown intent never loses self-rescue moves");
            b.Unreadable=false;b.InDanger=true;
            Check(Read(A(),C(),B(),end).Length==4,"lethal state preserves every option");
            b.InDanger=false;
            Check(Read(A(),C(),end).Length==3,"changed offer cannot inherit reorder");
            Check(Read(A(),C(),B(),end).SequenceEqual(new[]{B(),end}),"recheck an unchanged fork");
            // Ignore the hint and play the old opening. A duplicate route can
            // be deduplicated, but its historical preference must not persist.
            Played(new(p,strike,left));Risk();
            var second=b.rematch.PendingTicket;
            Check(!ReferenceEquals(ticket,second) && !b.rematch.PreferReorder(ticket),"old receipt rejected");
            Start();
            Check(Read(A(),C(),B(),end).SequenceEqual(new[]{C(),B(),end})&&b.rematch.Attempts==1,
                "ordinary restart after a dedicated retry does not inherit reorder");
            Played(new(p,strike,left));Risk();
            second=b.rematch.PendingTicket;
            Check(b.rematch.PreferReorder(second),"new consent can request a duplicate route");
            b.rematch.CancelReorder(ticket);
            Start();
            Check(Read(A(),C(),B(),end).SequenceEqual(new[]{B(),end}) &&
                ReferenceEquals(second,b.rematch.MatchedTicket),"deduplication retains new ticket identity");
            b.rematch.CancelReorder(second);
            Check(Read(A(),C(),B(),end).SequenceEqual(new[]{C(),B(),end}),"late failure revokes preference only");

            ticket=FailedOpening();Check(b.rematch.PreferReorder(ticket),"prepare then fail");
            b.rematch.CancelReorder(ticket);Start();
            Check(Read(A(),C(),B(),end).SequenceEqual(new[]{C(),B(),end}),"failed request followed by manual restart");
            ticket=FailedOpening();b.rematch.PreferReorder(ticket);Start();p.Creature.CurrentHp--;
            Check(Read(A(),C(),B(),end).Length==4&&b.rematch.MatchedTicket==null,"changed opening drops preference");
            ticket=FailedOpening();b.rematch.PreferReorder(ticket);RunSession.State.Seed++;Start();
            Check(Read(A(),C(),B(),end).Length==4&&b.rematch.MatchedTicket==null,"different run drops preference");
            ticket=FailedOpening();b.rematch.PreferReorder(ticket);Time.Now+=1200001;Start();
            Check(Read(A(),C(),B(),end).Length==4&&b.rematch.MatchedTicket==null,"expired preference cannot be consumed");
            ticket=FailedOpening();b.rematch.PreferReorder(ticket);b.rematch.Continued(12,1,true);Start();
            Check(Read(A(),C(),B(),end).Length==4,"manual rescue abandons preference");

            // First move can only change target. To change *cards* on the
            // second move, the previous exact target must remain available.
            b=new Bridge();Start();Read(A(),C(),end);Played(new(p,strike,left));
            Read(A(),C(),B(),end);Played(new(p,twin,right));Risk();
            Check(b.rematch.PreferReorder(b.rematch.PendingTicket),"later different-card fork");
            Start();
            Check(Read(A(),C(),end).SequenceEqual(new[]{A(),end})&&Caption("后续再分岔"),
                "do not steer toward a different target and miss the real fork");
            Played(new(p,strike,left));
            Check(Read(A(),B(),C(),end).SequenceEqual(new[]{B(),end})&&Caption("总第2步"),
                "preserve exact target prefix and change card at the first true fork");

            var other=a with{Target="1"};
            var mixed=new HashSet<ReplayMove>{a,other,x};
            var exhausted=new RematchPlan();exhausted.Enter(identity,1);
            foreach(var move in new[]{x,a,other}){
                exhausted.Avoid([],"fork",mixed,out _);
                Check(exhausted.Arm(b.Forecast,true,12,[move],10),"record visited action");
                if(move==a)Check(exhausted.CanExplore&&!exhausted.CanReorder,
                    "remaining target only cannot revive an already tried card");
                exhausted.Enter(identity,11);
            }
            Check(exhausted.Avoid([],"fork",mixed,out var done)==null && done==RetryFork.Exhausted,
                "no card restriction when exhausted");
            foreach(var variant in new[]{a with{Upgrade=1},a with{Effects="FIRE"},a with{Energy=1},a with{Stars=1}}){
                var variants=new RematchPlan();variants.Enter(identity,1);
                variants.Avoid([],"fork",[a,other,variant],out _);
                variants.Arm(b.Forecast,true,12,[a],2);
                Check(variants.PreferReorder(variants.PendingTicket),"different payable card variant is eligible");
                variants.Enter(identity,3);
                Check(variants.Avoid([],"fork",[a,other,variant],out _)?.SetEquals([a,other])==true,
                    "an independently modified variant is not a mere retarget");
            }

            var capped=new RematchPlan();capped.Enter(identity,1);
            for(int i=0;i<RematchPlan.Limit;i++){
                capped.Avoid([],i==0?"fork":"old"+i,mixed,out _);
                capped.Arm(b.Forecast,true,12,[x],2);
                capped.Enter(identity,3);
            }
            capped.Avoid([],"fork",mixed,out _);
            capped.Avoid([a],"later",mixed,out _);
            capped.Arm(b.Forecast,true,12,[a,a],4);
            Check(capped.Attempts==RematchPlan.Limit&&capped.PreferReorder(capped.PendingTicket),
                "an untried later branch survives a full history");
            capped.Enter(identity,5);
            Check(capped.Attempts==RematchPlan.Limit&&capped.Avoid([],"fork",mixed,out _)?.SetEquals([a,other])==true,
                "after oldest branch eviction use the first available card fork");

            var prefix=new RematchPlan();prefix.Enter(identity,1);
            var bottle=new ReplayMove("potion",0,"0",Potion:true);
            prefix.Avoid([bottle],"fork",mixed,out _);
            prefix.Arm(b.Forecast,true,12,[bottle,a],2);
            Check(prefix.PreferReorder(prefix.PendingTicket),"potions may precede a real decision");
            prefix.Enter(identity,3);
            Check(prefix.Avoid([bottle with{Target="1"}],"fork",mixed,out var off)==null && off==RetryFork.OffPath,
                "never apply a reorder after a different potion target");
            Check(prefix.Avoid([bottle],"fork",mixed,out _)?.SetEquals([a,other])==true,
                "exact potion prefix admits the later card fork");
            var boundary=new RematchPlan();boundary.Enter(identity,1);
            var forced=Enumerable.Repeat(a,RematchPlan.MaxSteps-1).ToList();
            boundary.Avoid(forced,"fork",mixed,out _);
            var full=forced.Append(a).ToList();
            Check(!boundary.Arm(b.Forecast,true,12,full.Append(x).ToList(),2) && !boundary.CanReorder,
                "overlong route cannot authorize a retry");
            Check(boundary.Arm(b.Forecast,true,12,full,3) && boundary.PreferReorder(boundary.PendingTicket),
                "last tracked play is still eligible");
            boundary.Enter(identity,4);
            Check(boundary.Avoid(forced,"fork",mixed,out _)?.SetEquals([a,other])==true &&
                boundary.Avoid(full,"fork",mixed,out _)==null,"last reachable index and exact step cap");

            // Reports are projections of history, not of the filtered menu.
            b=new Bridge();Start();strike.Display="快速打击";
            Read(A(),C(),B(),potion,end);
            Check(b.ReadAttemptDiff()==null,"no action from a recommendation alone");
            Played(new(p,block,IsAutoPlay:true));
            Played(new(p,strike,left));
            Played(new(p,strike,left,IsFirstInSeries:false));
            Check(b.ReadAttemptDiff()==null && b.played.Count==0,"view cannot consume a pending history entry");
            Read(A(),C(),B(),potion,end);
            var bottleModel=new Item("POTION_ID"){Display="火焰药水"};
            p.PlayerCombatState.TurnNumber=2;Read(A(),B(),potion,end);
            history.Add(new PotionUsedEntry{Actor=p.Creature,Potion=bottleModel,Target=right});
            Read(A(),B(),end);
            var firstRun=b.ReadAttemptDiff();
            Check(firstRun is {Matched:false,Pending:false,Rows.Length:2} &&
                firstRun.Rows[0].Current is {Name:"快速打击",Turn:1,Energy:1} &&
                firstRun.Rows[1].Current is {Name:"火焰药水",Potion:true,Turn:2},"actual player actions in order");
            Check(firstRun.Rows[0].Current.Target=="训练目标 · 位1" &&
                firstRun.Rows[1].Current.Target=="训练目标 · 位2","stable target slots");
            strike.Display="事后改名";bottleModel.Display="事后改名";
            Risk();
            var armed=b.rematch.PendingTicket;var beforeHistory=b.historyIndex;
            PilotGuard.InSettings=true;
            var open=b.ReadAttemptDiff();
            Check(open is {Pending:true,Matched:false,FirstDifference:0} && open.Rows[0].Previous==null &&
                open.Rows[0].Current.Name=="快速打击" && open.Rows[1].Current.Name=="火焰药水","frozen names before restart");
            Check(ReferenceEquals(b.rematch.PendingTicket,armed) && b.historyIndex==beforeHistory &&
                b.rematch.Attempts==0 && b.played.Count==2,"opening a page cannot arm, clear or confirm");
            PilotGuard.InSettings=false;
            Start();Check(b.ReadAttemptDiff()==null,"new battle must first match");
            left.CombatId=99;right.CombatId=100;strike.Display="快速打击";
            Read(A(),C(),B(),potion,end);
            var restarted=b.ReadAttemptDiff();
            Check(restarted is {Matched:true,Pending:false,FirstDifference:0,Rows.Length:2} &&
                restarted.Rows.All(r=>r.Current==null && r.Change=="尚未执行"),"no unexecuted follow-up as current");
            Check(ReferenceEquals(b.rematch.MatchedTicket,armed) && b.rematch.Attempts==1,"report is not a new retry");
            Played(new(p,strike,left));Read(A(),C(),B(),potion,end);
            Check(b.ReadAttemptDiff().FirstDifference==0,"renumbered combat ID is the same target");
            p.PlayerCombatState.TurnNumber=2;Read(A(),B(),potion,end);
            history.Add(new PotionUsedEntry{Actor=p.Creature,Potion=bottleModel,Target=left});
            Read(A(),B(),end);var compared=b.ReadAttemptDiff();
            Check(compared.FirstDifference==2 && compared.Rows[1].Change=="仅换目标" &&
                compared.Rows[1].Previous.Name=="火焰药水","changed potion target, old names retained");
            Risk();Check(b.ReadAttemptDiff() is {Matched:true,Pending:true},"new lethal record and previous coexist");
            Start();Read(A(),C(),B(),potion,end);
            Check(b.ReadAttemptDiff().Rows[1].Previous.Name=="事后改名","use immediately previous, not best historical");
            RunSession.State.Seed++;Check(b.ReadAttemptDiff()==null,"different run does not inherit");
            RunSession.State.Seed--;
            RunSession.State.TotalFloor++;Check(b.ReadAttemptDiff()==null,"floor mismatch");RunSession.State.TotalFloor--;
            PilotGuard.Moving=true;Check(b.ReadAttemptDiff()==null,"no stale report during transitions");PilotGuard.Moving=false;
            PilotGuard.InSettings=true;Check(b.ReadAttemptDiff()?.Matched==true,"report remains visible in a paused panel");
            PilotGuard.InSettings=false;
            Start();Read(A(),C(),B(),end);Check(b.ReadAttemptDiff()==null,"ordinary room without pending risk");
            strike.ThrowTitle=true;Played(new(p,strike,left));Read(A(),B(),end);
            Check(b.ReadAttemptDiff()?.Rows[0].Current.Name=="ID: 打击" && b.rematch.Active,
                "bad localization cannot disable rerouting");
            history[0]=new CardPlayStartedEntry(new Play(p,block));
            Check(b.ReadAttemptDiff()==null,"replaced history rejected before next read");
            return count;
        }
    }
}
