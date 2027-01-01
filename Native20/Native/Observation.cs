using System;
using System.Linq;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using PrismHUD.Fusion;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal bool FusionActive;
    internal bool MeterStyle=true;
    internal Godot.Rect2 RailFootprint;
    internal Godot.Rect2 EndBounds;
    internal readonly System.Collections.Generic.List<Godot.Rect2> Windows=new();
    internal bool Thinking,AwaitingScreen;
    internal bool PlannerReady;
    internal bool CampaignReady;
    internal CampaignNote Journey;
    internal string PlanHint="";
    internal int StoppedMode;
    internal bool ModelLoading;
    internal ulong ModelWaitMs,InferenceMs;
    internal PilotSignal Signal=new(PilotLight.Ready,"仅建议");
    internal Choice Lead,RunnerUp;
    bool PairCurrent(){
        if(!Display.Compare || Display.HintsOnly || Lead==null || RunnerUp==null ||
           Thinking || AwaitingScreen || Manual.Length!=0 || Shop!=null || AdvisorCompat.Events!=null ||
           Lead.Kind!=RunnerUp.Kind || Lead.Kind is not (ActionKind.PlayCard or ActionKind.PickCardReward or
               ActionKind.SelectCard or ActionKind.Buy))return false;
        var actor=RunSession.TryAdvicePlayer(RunSession.State);
        if(actor==null || PilotGuard.Watch.Peek(PilotGuard.Sample(actor)) is not Decision live)return false;
        var shown=CurrentAdvice();
        return shown?.Kind==Lead.Kind && ReferenceEquals(shown.A,Lead.A) && ReferenceEquals(shown.B,Lead.B)
            && MatchesOffer(live,Lead) && MatchesOffer(live,RunnerUp);
    }
    internal readonly DisplayPrefs Display=new();
    internal bool CanStartFromDesk(int i)=>PilotGuard.Installed && AdvisorCompat.Ready && !PilotGuard.Failed &&
        !Policy.NoDrive && Solo && !Driving && Manual.Length==0 && Shop==null &&
        !AdvisorCompat.BloomPaused && !PilotGuard.Confirmation.Waiting && !NativeRequired &&
        (i==0 || (i==1 && InCombat));

    static ActionLine Split(Row row)
    {
        int arrow=row.Text.IndexOf('→');
        return arrow<0?new(row.Text,"",row.Probability):
            new(row.Text[..arrow].Trim(),row.Text[(arrow+1)..].Trim(),row.Probability);
    }

    internal Situation FusionSnapshot(IScreenContext screen,ActionCue? cue,bool grid,bool forecast,
        bool abbreviated,string notice)
    {
        string location=string.IsNullOrWhiteSpace(Context)?"局面分析":Context;
        var intent=grid||screen is NCardRewardSelectionScreen?Intent.Grid:
            screen is NMerchantInventory?Intent.Shop:screen is NCombatRoom && InCombat?
            (cue?.Tone is CueTone.End or CueTone.Check or CueTone.Danger || CurrentAdvice()?.Kind==ActionKind.EndTurn ?
                Intent.End:Intent.Play):Intent.Other;
        int? price=null;
        string target="";
        uint? number=null;
        int gold=0;
        ActionLine[] actions;
        if(Shop is { } sheet)
        {
            // Rule scores never share the probability column of the AI.
            intent=Intent.Blitz;
            actions=sheet.Order.Concat(Enumerable.Range(0,sheet.Goods.Length).Except(sheet.Order))
                .Select(i=>{
                    var g=sheet.Goods[i];
                    bool available=sheet.Left>0 && g.Source.IsStocked;
                    var detail=available?g.Score.Why:g.Badge;
                    return new ActionLine($"{g.Place} {g.Name}".Trim(),detail,null,
                        available && g.Score.Points is int points?$"{g.Score.Letter}  {points}":"—");
                }).ToArray();
            notice=sheet.Left==0?"已选完 · 请返回并前进":sheet.Order.Length==0?"暂无优先项 · 请手选":"手动选择 · 选后重算";
        }
        else
        {
            actions=Rows.Take(4).Select(Split).ToArray();
            if(screen is NMerchantInventory market)
            {
                gold=market.Inventory?.Player?.Gold??0;
                if(productEntry!=null && ReferenceEquals(screen,choiceScreen) && StillOffered() && actions.Length>0){
                    price=(int)quotedPrice;
                    actions[0]=actions[0] with{Name=actions[0].Name.Split('·')[0].Trim(),Detail=price+" 金币"};
                }
            }
            if(actions.Length>0 && cue?.Tone==CueTone.Card && intent==Intent.Play &&
                enemyNode!=null && victim!=null && victim.IsAlive && FollowEnemy().HasValue)
            {
                number=victim.CombatId;
                target=Clean(victim.Name)+(number.HasValue?" #"+number.Value:"");
                actions[0]=actions[0] with{Name=cue.Value.Label,Detail=target};
            }
            else if(actions.Length>0 && actions[0].Detail.Length>0 && intent==Intent.Other)
                target=actions[0].Detail;
        }
        // Only a matched hand holder supplies a slot. No guessing from
        // localized titles, a cached row, the hovered card or a grid index.
        int slot=intent==Intent.Play && !AwaitingScreen && !Thinking && actions.Length>0 &&
            cue is {Tone:CueTone.Card,HandSlot:>0} hand ? hand.HandSlot:0;
        if(slot>0 && actions[0].Detail.Length==0)actions[0]=actions[0] with{Name=cue.Value.Label};
        bool potion=cue is {IsPotion:true};
        if(potion){
            target="";price=null;
            if(actions.Length>0)actions[0]=new ActionLine(cue.Value.Label,"",actions[0].Probability);
        }
        if(AwaitingScreen && Shop==null && !CandleReviewing){
            actions=new[]{new ActionLine("等待界面稳定","",null)};
            target="";price=null;
        }
        bool loading=ModelLoading && Shop==null;
        bool check=Policy.CheckingIntent && Driving && intent==Intent.End && Forecast.Level!=Danger.Lethal;
        if(loading){
            actions=new[]{new ActionLine($"模型加载中 · {ModelWaitMs/1000d:0.0} 秒","",null)};
            target="";price=null;slot=0;
        }
        if(check)notice="正在等意图更新 · 接管保持开启，暂不结束回合";
        if(StoppedMode!=0 && screen is NCombatRoom && !Driving){
            string key=Keys[StoppedMode-1];
            if(!Forecast.Complete)notice=$"意图未核实 · 请先手动处理，按 {key} 恢复";
            else if(Forecast.Level!=Danger.Lethal)notice=$"意图已更新 · 接管已暂停，按 {key} 恢复";
        }
        string tactic=screen is NCombatRoom && !AwaitingScreen && !Thinking && !loading && !check &&
            !grid && !string.IsNullOrEmpty(PlanHint)?PlanHint:"";
        bool practice=screen is NCombatRoom && InCombat && !grid && !loading && !Thinking && !AwaitingScreen &&
            Forecast is {Complete:true,PracticeTurns:>0,Level:Danger.Covered};
        var route=Policy.Campaign!=0 && screen is NMapScreen && !AwaitingScreen && !Thinking && !loading && !abbreviated &&
            notice.Length==0 ? Routes?.Preferred(RouteStyle) : null;
        var note=CampaignReady && Policy.Campaign!=0 && !loading && !Thinking && !AwaitingScreen &&
            !potion && Shop==null && actions.Length>0 && Journey!=null && (Journey.Topic switch{
                "路线"=>screen is NMapScreen,"购物"=>screen is NMerchantInventory,
                "构筑"=>screen is NCardRewardSelectionScreen,_=>false}) ? Journey:null;
        string path=route==null?null:route.First==Routes.Model?route.Line:
            $"参考第 {route.Stops[0].Col+1} 列 · {route.Line}";
        return new Situation(intent,location,ShowWin?Win:null,Forecast,actions,target,number,gold,price,Keys[0],Keys[1]){
            StoppedMode=StoppedMode,Rechecking=check,Loading=loading,LoadMs=ModelWaitMs,Latency=Stats.Latency,
            InferenceMs=InferenceMs,
            Tactic=tactic,Journey=note,
            Signal=Signal,Theme=Display.Theme,HandSlot=slot,Potion=potion?cue.Value.Tag:"",
            ProtectedEvent=screen is NEventRoom && AdvisorCompat.Events?.Fixed!=null,
            Compare=!abbreviated && !potion && PairCurrent(),
            Limit=SupplyNote,SelfHitPreview=SelfHitPreview,CandleCost=CandleCost,CandleReviewing=CandleReviewing,
            Blast=intent==Intent.Play && !loading && !Thinking && !AwaitingScreen &&
                !CandleReviewing && !PilotGuard.Confirmation.Waiting && actions.Length>0 ? BlastPreview:null,
            // Only the live combat pick can own a resource preview. A
            // replacement, stale loading row or grid selection cannot.
            CostPreview=intent==Intent.Play && !loading && !Thinking && !AwaitingScreen &&
                !CandleReviewing && !PilotGuard.Confirmation.Waiting && actions.Length>0 &&
                (SelfHitPreview || CandleCost) ? CostPreview:null,
            ThreatHint=forecast && intent is Intent.Play or Intent.End && Solo && !abbreviated &&
                !potion && !loading && !Thinking && !AwaitingScreen && Forecast.Complete &&
                Forecast.Level!=Danger.Lethal && Enemies is {Rows.Length:>1,Unknown:0,Incoming:>0} sorted &&
                sorted.Turn==Forecast.Turn && sorted.Incoming==Forecast.Incoming &&
                sorted.Rows.Length==Forecast.EnemyCount?sorted.Headline:"",
            Route=route!=null,
            BuildHint=practice?$"还剩 {Forecast.PracticeTurns} 回合（含本回合）· 无直接攻击":
                path??(!potion && !AwaitingScreen && !abbreviated && notice.Length==0 ? BuildHint : ""),
            Prompt=screen switch{
                NCrystalSphereScreen=>"占卜建议",NRestSiteRoom=>"营火建议",NMapScreen=>"路线建议",
                NEventRoom=>AdvisorCompat.Events?.Fixed!=null?"事件保护":"事件建议",NTreasureRoom or NChooseARelicSelection=>"遗物建议",
                NRewardsScreen=>"奖励建议",NChooseABundleSelectionScreen=>"卡包建议",_=>"行动建议"},
            TopWin=TopWin,Mode=Full?Keys[0]:Combat?Keys[1]:"",
            AllowFull=CanStartFromDesk(0),AllowBattle=CanStartFromDesk(1),
            SpeedStep=(int)Math.Round(Speed.Value),AllowSettings=true,Short=abbreviated,
            Picks=Shop?.Left??0,Notice=notice,ForecastEnabled=forecast,
            HasPick=Shop==null||Shop.Order.Length>0
        };
    }
}
