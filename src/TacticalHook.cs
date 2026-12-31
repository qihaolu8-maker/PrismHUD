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
            ui.MarkTactic(pick,d,scores,model,p);
        }catch(Exception e){ui.ClearTactic();ui.Stats.Issue("战术比较不可用，保留模型结果",e);}
    }

    static void ShowTactic(ref Choice __0){
        if(ui!=null && ui.PlannerReady && __0!=null)__0=ui.TacticalVisual(__0);
    }
}

internal sealed partial class Bridge
{
    sealed record Selection(TacticalChoice Rank,Decision Menu,double[] Scores,int Model,ReadPoint Origin,
        Choice Original,Choice[] Actions)
    {
        internal bool Intact(){
            if(Menu.Choices.Count!=Scores.Length || !ReferenceEquals(Menu.Choices[Model],Original))return false;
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
    internal void MarkTactic(TacticalChoice pick,Decision menu,double[] scores,int model,Player player){
        if(selectedPlan?.Rank.Index!=pick.Index)scoresSeen=null;
        selectedPlan=new(pick,menu,scores,model,PilotGuard.Sample(player),menu.Choices[model],
            pick.Line.Steps.Select(step=>menu.Choices[step.ChoiceIndex]).ToArray());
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
        var hit=CombatReadout.Read(p);
        if(!hit.Complete || hit.Turn!=p.PlayerCombatState.TurnNumber)return null;
        var details=Projection.Read(frame,hit,p.RunState.TotalFloor,p.Creature.CombatState.RoundNumber);
        if(details==null)return null;
        hit=hit with{Details=details};
        bool ending=d.Choices[model].Kind==ActionKind.EndTurn;
        if(hit.Level!=Danger.Lethal && (ending || Policy.Tactics<2 ||
           !scores.Where((v,i)=>i!=model && v>=.025 && scores[model]-v<=.10000001).Any()))return null;
        var plan=PlanTurn(p,room,d,hit,false);
        return TacticalChoice.Choose(Policy.Tactics,plan,scores,model,ending);
    }

    // Never change a game action in place. Only select another index in the
    // exact validated list, then run the ordinary consent and submission gates.
    internal bool ValidateTactic(Player p,Decision d,ref int requested,out bool rescue)
    {
        rescue=false;
        if(d.Kind!=DecisionKind.Combat || d.Choices.Count<=1 || selectedPlan is not { } chosen)return true;
        if(!chosen.Intact() || !ReferenceEquals(Value(controller,"lastScores"),chosen.Scores) ||
           !chosen.Origin.Same(PilotGuard.Sample(p)) || !ReferenceEquals(chosen.Menu,d) ||
           requested!=chosen.Model || d.Choices.Count!=chosen.Scores.Length ||
           Value(controller,"lastKey") is not object key || Value(key,"Frame") is not byte[] frame)return false;
        var fresh=StudyDecision(p,d,chosen.Scores,chosen.Model,frame);
        if(fresh==null || fresh.Rescue!=chosen.Rank.Rescue || fresh.Index!=chosen.Rank.Index ||
           !fresh.Line.Steps.SequenceEqual(chosen.Rank.Line.Steps))return false;
        rescue=fresh.Rescue;
        requested=fresh.Index;
        return true;
    }
}
