using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;
namespace PrismHUD;

public static class CandleReceiptCases
{
    public static int Run(){
        int count=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);count++;}
        var p=RunSession.State;
        var candle=new BetterExperience.BlueCandle();
        p.Relics.Add(candle);
        var curse=new CardModel(p,CardType.Curse);
        Choice play=new(ActionKind.PlayCard,curse,"进阶之灾");
        Choice other=new(ActionKind.PlayCard,new CardModel(p,CardType.Attack),"节奏打击");
        Choice end=new(ActionKind.EndTurn,null,"结束回合");
        p.Cards.Add(curse);
        var b=new Bridge{Lead=play,RunnerUp=other};
        b.BindCandleClear(typeof(Visuals).GetMethod(nameof(Visuals.ClearAdvice)));
        var at=PilotGuard.Sample(p);
        var live=new Decision([play,other,end]);
        var old=live.Choices.ToList();
        Check(CandleGuard.Filter(p,live) && live.Choices.SequenceEqual([other,end]),"only lethal play removed");
        Check(old[0]==play && p.Cards.Single()==curse && curse.EnergyCost.Canonical==-1,"no edits to hand or costs");
        b.NoteCandleMenu(at,false);b.OldTargets=old;
        PilotGuard.Watch.Observe(at,at,live);
        b.Visual.previous=play;b.Thinking=true;
        Check(b.Paint()&&b.CandleReviewing&&b.Visual.Clears==1&&b.Visual.previous==null,"clear dragged glow");
        Check(b.Lead==null&&b.RunnerUp==null&&b.scoresSeen==null&&b.previous==null&&b.previousOthers==null&&b.Win==null&&!b.ShowWin,"all stale receipts invalidated");
        Check(b.Rows.Count==1&&b.Rows[0].Probability==null&&!b.Rows[0].Text.Contains("进阶之灾")&&b.SequenceClears==1,"old 80.9% never displayed");
        b.Thinking=false;b.Visual.previous=other;
        Check(b.Paint()&&b.Lead==other&&!b.CandleReviewing&&b.Rows[0].Text=="节奏打击"&&b.Rows[0].Probability==null,"fresh safe option only");
        b.Visual.previous=other with{};
        Check(b.Paint()&&b.Lead==null,"unrelated stale wrapper");
        b.ResetCandleMenu();b.Visual.previous=null;
        Check(b.Paint()&&b.CandleReviewing,"old score vector alone");
        b.OldTargets=null;
        b.NoteCandleMenu(at,true);b.AwaitingScreen=true;
        PilotGuard.Watch.Invalidate();
        Check(b.Paint()&&b.Rows[0].Text.Contains("手动")&&b.Lead==null,"no implicit auto end");
        Check(b.Signal.Light==PilotLight.Intervention,"manual fallback does not present as an endless transition");
        b.AwaitingScreen=false;
        PilotGuard.Turn++;
        Check(!b.Paint(),"no stale manual hold after turn change");
        b.ResetCandleMenu();
        b.Visual.previous=play;
        p.CurrentHp=2;Check(!b.Paint()&&!CandleGuard.Fatal(p,play),"2 HP");
        p.CurrentHp=1;p.Block=999;
        b.DropCandleGlow(new Visuals());
        Check(b.Visual.previous==play,"foreign visual untouched");
        b.DropCandleGlow(b.Visual);
        Check(b.Visual.previous==null&&b.Visual.Clears==2,"1 HP after stale score even with 999 block");
        b.ResetCandleMenu();b.Visual.previous=play;
        candle.IsMelted=true;Check(!b.Paint()&&!CandleGuard.Fatal(p,play),"melted candle");
        p.Relics.Clear();p.Relics.Add(new OtherMod.BlueCandle());
        Check(!CandleGuard.Fatal(p,play),"other mod with same name");
        p.Relics.Add(candle);candle.IsMelted=false;
        var select=play with{Kind=ActionKind.SelectCard};
        b.Visual.previous=select;
        Check(!b.Paint()&&!CandleGuard.Filter(p,new([select],DecisionKind.CardSelect)),"select for discard is not play");
        b.DropCandleGlow(b.Visual);Check(b.Visual.previous==select,"selection marker retained");
        b.Visual.previous=play;b.Solo=false;
        Check(!b.Paint(),"no multiplayer scoring edits");
        b.Solo=true;PilotGuard.Scene=new object();
        Check(!b.Paint(),"do not bleed into other screens");
        return count;
    }
}
