using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal static partial class AdvisorCompat
{
    // Controller.Update has already compared the position and validated the
    // score count here. Keep both the controller and review's scores original.
    static void RankBattle(Decision __1,double[] __3)
    {
        if(ui==null)return;
        var d=__1;var scores=__3;
        try{
            if(!ui.PlannerReady || d?.Kind!=DecisionKind.Combat || ui.Policy.Tactics==0 ||
               scores==null || d.Choices.Count!=scores.Length || scores.Length<2 ||
               !ui.Solo || ui.UnsafeSave || ui.Stats.SaveProblem || PilotGuard.Failed || PilotGuard.InSettings ||
               !RunManager.Instance.IsSingleplayerOrFakeMultiplayer || RunSession.State?.CurrentRoom is not CombatRoom ||
               !ReferenceEquals(ui.Value(ui.Controller,"lastScores"),scores)){
                ui.ClearTactic();return;
            }
            var p=RunSession.TryAdvicePlayer(RunSession.State);
            if(p==null || !ReferenceEquals(PilotGuard.Watch.Peek(PilotGuard.Sample(p)),d) ||
               ui.Value(ui.Controller,"lastBestIndex") is not int model || (uint)model>=scores.Length ||
               ui.Value(ui.Controller,"lastKey") is not object key || !ReferenceEquals(ui.Value(key,"Run"),p.RunState) ||
               ui.Value(key,"Frame") is not byte[] frame){
                ui.ClearTactic();return;
            }
            var pick=ui.StudyDecision(p,d,scores,model,frame);
            if(pick==null){ui.ClearTactic();return;}
            ui.MarkTactic(pick,d,scores,model,p,frame);
        }catch(Exception e){ui.ClearTactic();ui.Stats.Issue("战术比较不可用，保留模型结果",e);}
    }

    static void ShowTactic(ref Choice __0){
        if(ui!=null && ui.PlannerReady && __0!=null)__0=ui.TacticalVisual(__0);
    }
}

internal sealed partial class Bridge
{
    // Only a longer retry line needs a receipt for all the competing roots.
    // The adapter owns the original arrays and may reuse them on a later read.
    sealed record RetryReceipt(byte[] Frame,double[] Weights,Choice[] Candidates);
    sealed record Selection(TacticalChoice Rank,Decision Menu,double[] Scores,int Model,ReadPoint Origin,
        Choice Original,Choice[] Actions,RetryReceipt Retry)
    {
        internal bool Intact(){
            if(Menu.Choices.Count!=Scores.Length || !ReferenceEquals(Menu.Choices[Model],Original))return false;
            if(Retry!=null){
                for(int i=0;i<Scores.Length;i++)
                    if(Scores[i]!=Retry.Weights[i] || !ReferenceEquals(Menu.Choices[i],Retry.Candidates[i]))return false;
            }
            for(int i=0;i<Actions.Length;i++)
                if(!ReferenceEquals(Menu.Choices[Rank.Line.Steps[i].ChoiceIndex],Actions[i]))return false;
            return true;
        }
    }
    Selection selectedPlan;

    internal void ClearTactic(){
        if(selectedPlan!=null)scoresSeen=null;
        selectedPlan=null;PlanHint="";
    }
    internal void MarkTactic(TacticalChoice pick,Decision menu,double[] scores,int model,Player player,byte[] frame){
        if(selectedPlan?.Rank.Index!=pick.Index)scoresSeen=null;
        var receipt=pick.Line.Steps.Length>3?new RetryReceipt(frame,scores.ToArray(),menu.Choices.ToArray()):null;
        selectedPlan=new(pick,menu,scores,model,PilotGuard.Sample(player),menu.Choices[model],
            pick.Line.Steps.Select(step=>menu.Choices[step.ChoiceIndex]).ToArray(),receipt);
    }
    internal Choice TacticalVisual(Choice original)
    {
        var plan=selectedPlan;
        if(plan==null || !ReferenceEquals(original,plan.Original) || !plan.Intact())return original;
        return plan.Actions[0];
    }
    bool ShowingPlan(double[] scores)=>selectedPlan is { } stored && ReferenceEquals(scores,stored.Scores) &&
        stored.Intact() && ReferenceEquals(CurrentAdvice(),stored.Actions[0]) && !Thinking && !AwaitingScreen;

    internal TacticalChoice StudyDecision(Player p,Decision d,double[] scores,int model,byte[] frame)
    {
        if(!Policy.Guard || Policy.Mode==Preset.Learn || PilotGuard.Moving ||
           PilotGuard.Sample(p).Screen is not NCombatRoom room || p.PlayerCombatState==null ||
           d.Choices[model].Kind is not (ActionKind.EndTurn or ActionKind.PlayCard))return null;
        var hit=WithDread(p,CombatReadout.Read(p));
        if(!hit.Complete || hit.Turn!=p.PlayerCombatState.TurnNumber)return null;
        var details=Projection.Read(frame,hit,p.RunState.TotalFloor,p.Creature.CombatState.RoundNumber);
        if(details==null)return null;
        hit=hit with{Details=details};
        bool ending=d.Choices[model].Kind==ActionKind.EndTurn;
        if(hit.Level!=Danger.Lethal && (ending || Policy.Tactics<2 ||
           !scores.Where((v,i)=>i!=model && v>=.025 && scores[model]-v<=.10000001).Any()))return null;
        var input=ReadTurn(p,room,d,hit,false);
        var plan=input?.Study();
        var original=TacticalChoice.Choose(Policy.Tactics,plan,scores,model,ending);
        // Existing rescue and ordinary near-score paths keep their original
        // authority. A matched retry is the only place to consider a longer
        // line. Never make a missing/unsupported card a zero-score opponent.
        if(ending || hit.Level==Danger.Lethal || Policy.Tactics!=2 || Policy.NoDrive ||
           Policy[Channel.Battle]!=Rule.Auto || input==null || input.Limit<4 || input.Actions.Count<4 ||
           plan.Truncated || plan.VerifiedFrontiers.Count!=input.Actions.Count ||
           input.Actions.Count!=d.Choices.Count(c=>c.Kind==ActionKind.PlayCard) ||
           hit.Details?.KillCount>0 || scores.Any(v=>!double.IsFinite(v)||v<0||v>1||v>scores[model]) ||
           !RetryEligible(p,d))return original;
        var near=input.Actions.Where(a=>scores[a.ChoiceIndex]>=.025 &&
            scores[model]-scores[a.ChoiceIndex]<=.10000001).Select(a=>a.ChoiceIndex).ToArray();
        if(near.Length<2)return original;
        var search=input.Explore();
        if(search.Recommend(near) is not int index || index==model ||
           search.ForChoice(index) is not {Steps.Length:>3} line || search.ForChoice(model) is not { } baseline)
            return original;
        // Same Pareto and minimum-gain requirements as TacticalChoice.Choose.
        bool Dominates(TurnLine other)=>line.Remaining>=other.Remaining && line.Damage>=other.Damage &&
            line.Cost<=other.Cost && line.Stars<=other.Stars;
        if(!Dominates(baseline) ||
           line.Remaining-baseline.Remaining<3 && line.Damage-baseline.Damage<5)return original;
        if(original!=null && (!Dominates(original.Line) || !Dominates(search.ForChoice(original.Index))))return original;
        string gain=line.Remaining>baseline.Remaining?$"预计少损 {line.Remaining-baseline.Remaining} 血":
            $"预计多打 {line.Damage-baseline.Damage} 伤害";
        return new(index,false,line,$"同房换线 · {line.Steps.Length} 步{gain} · 仅改首步");
    }

    // Never change a game action in place. Only select another index in the
    // exact validated list, then run the ordinary consent and submission gates.
    internal bool ValidateTactic(Player p,Decision d,ref int requested,out bool rescue)
    {
        rescue=false;
        if(d.Kind!=DecisionKind.Combat || selectedPlan is not { } chosen)return true;
        if(d.Choices.Count<=1)return chosen.Retry==null || !ReferenceEquals(chosen.Menu,d);
        if(!chosen.Intact() || !ReferenceEquals(Value(controller,"lastScores"),chosen.Scores) ||
           !chosen.Origin.Same(PilotGuard.Sample(p)) || !ReferenceEquals(chosen.Menu,d) ||
           requested!=chosen.Model || d.Choices.Count!=chosen.Scores.Length ||
           Value(controller,"lastKey") is not object key || Value(key,"Frame") is not byte[] frame)return false;
        if(chosen.Retry is { } retry && (!ReferenceEquals(retry.Frame,frame) ||
           !ReferenceEquals(Value(key,"Run"),p.RunState) ||
           Value(controller,"lastBestIndex") is not int model || model!=chosen.Model ||
           !ReferenceEquals(PilotGuard.Watch.Peek(chosen.Origin),d)))return false;
        var fresh=StudyDecision(p,d,chosen.Scores,chosen.Model,frame);
        if(fresh==null || fresh.Rescue!=chosen.Rank.Rescue || fresh.Index!=chosen.Rank.Index ||
           !fresh.Line.Steps.SequenceEqual(chosen.Rank.Line.Steps))return false;
        // Compare the numeric outcome as well as the step values, not a
        // localized explanation. Record equality alone compares array identity.
        if(chosen.Retry!=null && (fresh.Line with{Steps=chosen.Rank.Line.Steps})!=chosen.Rank.Line)return false;
        rescue=fresh.Rescue;
        requested=fresh.Index;
        return true;
    }
}
