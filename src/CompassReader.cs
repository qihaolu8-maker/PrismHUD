using System;
using System.Linq;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Store identity only while the comparison tab is open. A new wrapper
    // for the same hand is fine; a different card in the same slot is not.
    readonly record struct OfferedMove(ActionKind Kind,object Item,object Target);
    sealed record PlanSource(ReadPoint At,HandStep[] Steps,OfferedMove[] Menu,HandStep[] Openings,
        int Stars,int Limit,object Run,object Queue,uint Serial);
    PlanSource planSource;
    Horizon horizonPreview;
    Robust robustPreview;
    int? robustLead;
    ulong pollPlan;

    internal void DropCompass(){
        Plans=null;planSource=null;horizonPreview=null;robustPreview=null;pollPlan=0;
    }
    internal Robust ReadRobust(ulong now,int reserve,bool noPotions){
        ReadComparison(now,reserve,noPotions);
        if(Plans?.Options==null)return null;
        if(robustPreview!=null && robustLead==Plans.Lead)return robustPreview;
        // The comparison budget removes known actions intentionally. Only
        // actual gaps in ReadTurn coverage should count against confidence.
        int offered=planSource.Menu.Count(c=>c.Kind is ActionKind.PlayCard or ActionKind.UsePotion);
        int missing=Math.Max(0,offered-planSource.Steps.Length);
        var snapshot=new Horizon(Plans.Hit,Plans.Options,Plans.Options.Count+missing);
        robustLead=Plans.Lead;
        return robustPreview=Robust.Compare(snapshot,robustLead,noPotions,reserve);
    }
    internal Horizon ReadHorizon(ulong now){
        // Reuse the same live identity checks and search. Single-turn
        // preview budgets are local to that tab, not real restrictions.
        ReadComparison(now);
        if(Plans?.Options==null)return null;
        return horizonPreview??=new Horizon(Plans.Hit,Plans.Options,
            planSource.Menu.Count(c=>c.Kind is ActionKind.PlayCard or ActionKind.UsePotion));
    }
    static bool SameOffers(OfferedMove[] seen,Decision menu){
        if(seen.Length!=menu.Choices.Count)return false;
        for(int i=0;i<seen.Length;i++){
            var c=menu.Choices[i];
            if(seen[i].Kind!=c.Kind || !ReferenceEquals(seen[i].Item,c.A) ||
               !ReferenceEquals(seen[i].Target,c.B))return false;
        }
        return true;
    }
    int? ComparisonLead(Decision menu,HandStep[] openings){
        if(CurrentAdvice() is not {Kind:ActionKind.PlayCard or ActionKind.UsePotion} advice)return null;
        int? lead=null;
        for(int i=0;i<menu.Choices.Count;i++){
            var c=menu.Choices[i];
            if(c.Kind!=advice.Kind || !ReferenceEquals(c.A,advice.A) || !ReferenceEquals(c.B,advice.B))continue;
            if(lead.HasValue)return null;
            lead=i;
        }
        foreach(var opening in openings)if(opening.ChoiceIndex==lead)return lead;
        return null;
    }
    internal void ReadComparison(ulong now,int reserve=0,bool noPotions=false)
    {
        void EmptyComparison(string detail){
            DropCompass();
            Plans=new(Forecast,null,null,detail,reserve,noPotions);
        }
        try{
            if(!Solo || !InCombat || PilotGuard.Moving || Thinking || AwaitingScreen || PulseRefreshing ||
               UnsafeSave || Stats.SaveProblem || RunSession.State is not { } run ||
               RunSession.TrySoloPlayer(run) is not { } p || reading is not {Kind:DecisionKind.Combat} menu ||
               observed.Screen is not NCombatRoom room || !observed.Same(PilotGuard.Sample(p)) ||
               !ReferenceEquals(PilotGuard.Watch.Peek(observed),menu) ||
               MegaCrit.Sts2.Core.Runs.RunManager.Instance.ActionQueueSet is not {IsEmpty:true} queue){
                EmptyComparison("仅在单人战斗的稳定出牌阶段比较");return;
            }
            if(!Forecast.Complete || Forecast.UpdatingIntent || Forecast.RespawnFading){
                EmptyComparison("意图未核实 · 暂不估计余血");return;
            }
            var at=observed;
            var serial=queue.NextActionId;
            var prev=planSource;
            bool same=prev!=null && Plans?.Reserve==reserve && Plans.NoPotions==noPotions &&
                ReferenceEquals(prev.Run,run) && ReferenceEquals(prev.Queue,queue) &&
                prev.At.Same(at) && prev.Serial==serial && SameOffers(prev.Menu,menu);
            var moves=same?prev.Menu:menu.Choices.Select(c=>new OfferedMove(c.Kind,c.A,c.B)).ToArray();
            bool Current()=>ReferenceEquals(run,RunSession.State) && ReferenceEquals(RunSession.TrySoloPlayer(run),p) &&
                ReferenceEquals(queue,MegaCrit.Sts2.Core.Runs.RunManager.Instance.ActionQueueSet) &&
                queue.IsEmpty && queue.NextActionId==serial && at.Same(PilotGuard.Sample(p)) &&
                ReferenceEquals(reading,menu) && ReferenceEquals(PilotGuard.Watch.Peek(at),menu) && SameOffers(moves,menu);
            if(same && now<pollPlan && Plans?.Hit==Forecast){
                var pick=ComparisonLead(menu,prev.Openings);
                if(!Current())EmptyComparison("局面变化 · 正在重新读取");
                else if(pick!=Plans.Lead)Plans=Plans with{Lead=pick};
                return;
            }
            var hit=CurrentThreat(p,true);
            if(!hit.Complete || hit.Turn!=observed.Turn || hit.UpdatingIntent || hit.RespawnFading ||
               ReadTurn(p,room,menu,hit,true) is not { } data){
                EmptyComparison("选牌或结算期间不沿用上一次结果");return;
            }
            // Unknown mechanics are preview-only and explicitly unverified.
            var facts=ReadAdaptive(p);
            if(!facts.CanDeepen)for(int i=0;i<data.Actions.Count;i++)
                data.Actions[i]=data.Actions[i] with{Verified=false};
            if(!same || Plans?.Hit!=hit || prev.Stars!=data.Stars || prev.Limit!=data.Limit ||
               !prev.Steps.SequenceEqual(data.Actions)){
                var options=BranchSearch.Compare(hit,data.Stars,data.Actions,data.Limit,reserve:reserve,noPotions:noPotions);
                horizonPreview=null;robustPreview=null;
                planSource=new(at,data.Actions.ToArray(),moves,options.Openings,data.Stars,data.Limit,run,queue,serial);
                Plans=new(hit,options,null,"",reserve,noPotions);
            }
            var lead=ComparisonLead(menu,planSource.Openings);
            if(!Current()){EmptyComparison("局面变化 · 正在重新读取");return;}
            int offered=menu.Choices.Count(c=>c.Kind is ActionKind.PlayCard or ActionKind.UsePotion);
            string scope=offered>data.Actions.Count?$"已纳入 {data.Actions.Count}/{offered} 项 · 其余效果未建模":"";
            if(planSource.Openings.Length==0 && (noPotions || reserve!=0))
                scope="调整预留能量或允许用药后再比较";
            Plans=Plans with{Lead=lead,Message=hit.InDread && hit.DreadNote.Length>0?hit.DreadNote:
                !facts.CanDeepen?"模组或效果未核实 · 仅按基础值估算":scope};
            pollPlan=now+350;
        }catch(Exception e){
            EmptyComparison("未能核对手牌与目标，请查看游戏实况");
            Stats.Issue("指挥台打法对比",e);
        }
    }
}
