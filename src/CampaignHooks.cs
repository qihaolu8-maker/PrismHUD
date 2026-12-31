using System;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal static partial class AdvisorCompat
{
    static void ObservePlan(Decision __1,double[] __3)
    {
        if(ui==null || !ui.CampaignReady)return;
        try{
            if(!RunManager.Instance.IsSingleplayerOrFakeMultiplayer){
                ui.ClearCampaign();return;
            }
            ui.ObserveCampaign(__1,__3);
        }catch(Exception ex){
            ui.ClearCampaign();ui.Stats.Issue("规划比较失败，保留原模型",ex);
        }
    }

    static void ShowPlan(ref Choice __0)
    {
        if(ui!=null && ui.CampaignReady && __0!=null)__0=ui.CampaignVisual(__0);
    }

    // The map has its own indicator, painted before review and general visuals.
    static void MapPlan(RunState __0,ref MapPoint __1)
    {
        if(ui==null || !ui.CampaignReady || __1==null || !ReferenceEquals(__0,RunSession.State))return;
        try{
            var p=RunSession.TryAdvicePlayer(__0);
            if(p==null || PilotGuard.Watch.Peek(PilotGuard.Sample(p)) is not Decision d ||
               d.Kind!=DecisionKind.Map || ui.Value(ui.Controller,"lastBestIndex") is not int i ||
               (uint)i>=d.Choices.Count || !ReferenceEquals(d.Choices[i].A,__1) ||
               ui.Value(ui.Controller,"lastScores") is not double[] scores)return;
            ObservePlan(d,scores);
            if(ui.CampaignVisual(d.Choices[i]).A is MapPoint point)__1=point;
        }catch(Exception ex){
            ui.ClearCampaign();ui.Stats.Issue("路线标识不可用，保留原入口",ex);
        }
    }
}
