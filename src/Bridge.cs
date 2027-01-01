using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

[assembly: AssemblyVersion("6.2.0.0")]
namespace PrismHUD;

[ModInitializer(nameof(Init))]
public static class Plugin
{
    static SceneTree tree;
    static Bridge source;
    static View view;
    static ulong next;
    static int attempts;

    public static void Init()
    {
        tree = (SceneTree)Engine.GetMainLoop();
        tree.ProcessFrame += Tick;
        tree.Root.TreeExiting += Stop;
        GD.Print("[PrismHUD] "+typeof(Plugin).Assembly.GetName().Version+" · waiting for advisor");
    }

    static void Stop()
    {
        tree.ProcessFrame -= Tick;
        source?.CancelHandoff();
        source?.Victories.Dispose();
        view?.Release();
        view = null;
        source = null;
    }

    internal static void Fail(Exception ex)
    {
        PilotGuard.Failed=true;
        if(source!=null && PilotGuard.Installed)PilotGuard.Halt("面板异常，已停止接管");
        if (GodotObject.IsInstanceValid(view?.Surface)) view.Surface.Hide();
        if (GodotObject.IsInstanceValid(source?.Native)) source.Native.Visible = source.Native.Modulate.A > 0;
        Stop();
        GD.PushError("[PrismHUD] Restoring original advisor: " + ex);
    }

    static void Tick()
    {
        var now = Time.GetTicksMsec();
        try
        {
            // The original hotkeys can re-show the old panel between two HUD
            // updates. Suppress duplicates without throttling real diagnostics.
            if(now<next)
            {
                if(source!=null && source.Native.Visible && (view.Surface.Visible||source.FusionActive) && source.Layer.Visible)
                {
                    if(source.NativeRequired){view.Suspend();view.Surface.Hide();}
                    else source.Native.Hide();
                }
                // Only the small pass-through marker needs the engine's frame
                // cadence. AI, diagnostics and the main panel remain throttled.
                view?.AnimateCue();
                return;
            }
            if (source == null)
            {
                next = now + 250;
                var layer = tree.Root.GetChildren().OfType<CanvasLayer>()
                    .FirstOrDefault(x => x.GetType().FullName == "AlphaDefectAdvisor.AdvisorInputLayer");
                if (layer == null)
                {
                    if (++attempts > 160) throw new InvalidOperationException("Advisor input layer unavailable.");
                    return;
                }
                source = new Bridge(layer);
                view = new View(source);
                AdvisorCompat.Install(source,layer.GetType().Assembly);
                source.Victories.Attach();
                GD.Print("[PrismHUD] attached · " + source.Version + " · " + source.Keys[0] + "/" + source.Keys[1]);
            }
            next = now + 45;
            QuickWarm.Observe();
            source.ObserveDefeat();
            source.PollRailRestart(now);
            if (!source.Layer.Visible)
            {
                source.TickHandoff(now);
                view.Suspend();
                source.WarmAtMenu();
                next = now + 160;
                return;
            }
            // Hand exceptional states to the original panel, including copyable diagnostics.
            if (source.NativeRequired)
            {
                source.CancelHandoff();
                view.Suspend();
                if(PilotGuard.Confirmation.Waiting)PilotGuard.Halt("诊断界面已接管，请手动处理");
                view.Surface.Hide();
                source.Native.Visible = source.Native.Modulate.A > 0;
                return;
            }
            source.Read();
            source.TickHandoff(now);
            view.Refresh(now);
            source.Native.Hide();
        }
        catch (Exception e) { Fail(e); }
    }

    internal static bool EscapeHub(InputEvent e)
    {
        if(view==null||e is not InputEventKey {Pressed:true,Echo:false} k ||
           (k.Keycode!=Key.Escape && k.PhysicalKeycode!=Key.Escape))return false;
        try{
            if(!view.EscapeFusion())return false;
            source.Layer.GetViewport().SetInputAsHandled();
            return true;
        }
        catch(Exception ex){Fail(ex);return false;}
    }
}

internal sealed record Row(string Text, double? Probability, Texture2D Picture = null);
internal sealed partial class Bridge
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    readonly Dictionary<(Type,string),MemberInfo> members = new();
    internal object Value(object target, string name)
    {
        var type = target as Type ?? target.GetType();
        if (!members.TryGetValue((type,name), out var m))
        {
            m = (MemberInfo)type.GetField(name, Flags) ?? type.GetProperty(name, Flags)
                ?? throw new MissingMemberException(type.FullName,name);
            members[(type,name)] = m;
        }
        return m is FieldInfo f ? f.GetValue(target) : ((PropertyInfo)m).GetValue(target);
    }

    readonly object controller, panel, pilot, full;
    readonly Type settings;
    readonly Label best, others, scene, warning, pause;
    readonly ColorRect metrics;
    readonly Action<InputEvent> dispatch;
    readonly int[] chords = new int[2];
    object scoresSeen;
    object warmed;
    string previous, previousOthers;
    internal readonly CanvasLayer Layer;
    internal readonly Panel Native;
    internal readonly HSlider Speed;
    internal readonly List<Row> Rows = new();
    internal readonly string[] Keys = new string[2];
    internal readonly string Version;
    internal string Context = "", Family = "", Paused = "";
    internal string Manual = "";
    internal ShopSheet Shop;
    internal BossGuide Guide;
    internal BloomNote Bloom;
    internal bool Full, Combat, Solo, InCombat, ShowWin;
    internal bool TopWin=true;
    internal double? Win;
    internal readonly Policy Policy=new();
    internal readonly Diagnostics Stats;
    internal readonly LastVictory Victories;
    internal FightRecap? PriorFight=>Victories.Read();
    internal Threat Forecast=Threat.Waiting;
    ulong loadingSince,inferenceSince;
    readonly ForecastCadence forecastClock=new();
    Task inference;
    internal object Controller=>controller;
    internal bool FullActive=>(bool)Value(full,"Active");
    internal bool Driving=>FullActive || (bool)Value(pilot,"Active");
    internal bool ReviewEnabled=>(bool)Value(settings,"EnableReview");
    internal static string Clean(string label)=>Tags.Replace(label??"","").Replace('\n',' ').Trim();
    internal Threat CurrentThreat(MegaCrit.Sts2.Core.Entities.Players.Player player,bool forDisplay=false)
    {
        var live=forDisplay?CombatReadout.ReadWithOrder(player,out Enemies):CombatReadout.Read(player);
        live=WithDread(player,live);
        if(!live.Complete || !Solo || Value(controller,"lastKey") is not object key ||
            Value(key,"Kind") is not Sts2Headless.DecisionKind.Combat || !ReferenceEquals(Value(key,"Run"),player.RunState) ||
            best.Text!=(string)Value(controller,"lastBest") || others.Text!=(string)Value(controller,"lastOther") ||
            Value(key,"Frame") is not byte[] frame)return live;
        var calc=Projection.Read(frame,live,player.RunState.TotalFloor,player.Creature.CombatState.RoundNumber);
        return live with { Details=calc };
    }
    internal object FrameIdentity(Sts2Headless.Decision decision)=>
        decision.Choices.Count>1 ? Value(controller,"lastKey") : null;

    internal Bridge(CanvasLayer layer)
    {
        Layer = layer;
        dispatch = (Action<InputEvent>)Value(layer,"OnInput");
        controller = dispatch.Target;
        Stats=new Diagnostics(this,System.IO.Path.GetDirectoryName(controller.GetType().Assembly.Location));
        Victories=new LastVictory(Stats.Issue,ObservePilotPlay);
        panel = Value(controller,"panel");
        pilot = Value(controller,"pilot");
        full = Value(controller,"full");
        settings = panel.GetType().Assembly.GetType("AlphaDefectAdvisor.AdvisorSettings", true);
        Native = (Panel)Value(panel,"panel");
        best = (Label)Value(panel,"best");
        others = (Label)Value(panel,"others");
        scene = (Label)Value(panel,"context");
        warning = (Label)Value(panel,"saveWarning");
        pause = (Label)Value(panel,"cardPause");
        Speed = (HSlider)Value(panel,"speed");
        metrics = (ColorRect)Value(panel,"metricRule");
        Version = panel.GetType().Assembly.GetName().Name;
        UpdateChords();
    }

    internal bool UnsafeSave=>(bool)Value(controller,"unsafeSave");
    internal bool NativeRequired => warning.Visible || UnsafeSave || Native.Modulate.A <= 0 ||
        (metrics.Visible && AdvisorCompat.Shop==null && AdvisorCompat.Manual.Length==0) ||
        Value(panel, "diagnostic") != null;

    // Spawn the existing pipe worker before Continue opens current_run.save. On
    // Windows a redirected child started during a read can inherit the file lock.
    // ClockedWorker.Start is gated, reuses an existing process, and loads no weights.
    internal void WarmAtMenu()
    {
        if (!OperatingSystem.IsWindows() || NRun.Instance!=null || NGame.Instance?.MainMenu==null) return;
        var worker=Value(controller,"worker");
        if(worker==null || ReferenceEquals(warmed,worker) ||
            !((bool)Value(settings,"EnableAnalysis") || (bool)Value(settings,"EnableReview"))) return;
        warmed=worker;
        var start=worker.GetType().GetMethod("Start",Type.EmptyTypes);
        if(start==null)return;
        _=Task.Run(() => {
            try
            {
                start.Invoke(worker,null);
                GD.Print("[PrismHUD] advisor worker started at menu");
            }
            catch(Exception e)
            {
                if(e.GetBaseException() is not OperationCanceledException)
                    GD.PushWarning("[PrismHUD] Using normal on-demand worker: "+e.GetBaseException().Message);
            }
        });
    }

    void UpdateChords()
    {
        for (int i=0;i<2;i++)
        {
            int key=(int)Value(settings,i==0?"FullRunHotkey":"CombatHotkey");
            if (chords[i]==key) continue;
            chords[i]=key;
            Keys[i]=OS.GetKeycodeString((Key)key);
        }
    }

    internal bool CanUse(int i) => !PilotGuard.Locked && Manual.Length==0 && Shop==null && Solo && (i==0 || (!Full && (Combat || InCombat)));

    internal void StopForManual()
    {
        if((bool)Value(full,"Active"))
        {
            full.GetType().GetMethod("SetActive",Flags).Invoke(full,new object[]{false});
            panel.GetType().GetMethod("SetFullControl",Flags).Invoke(panel,new object[]{false});
        }
        if((bool)Value(pilot,"Active")) pilot.GetType().GetMethod("Stop",Flags).Invoke(pilot,null);
    }

    // Send only the configured shortcut to the advisor's own handler. It retains all of
    // its solo, focus, input-capture and combat checks. No global OS key injection.
    internal void Toggle(int i)
    {
        UpdateChords();
        if (!CanUse(i)) return;
        var c=chords[i];
        using var k=new InputEventKey {
            Keycode=(Key)(c & 0x7fffff),
            CtrlPressed=(c & (int)KeyModifierMask.MaskCtrl)!=0,
            ShiftPressed=(c & (int)KeyModifierMask.MaskShift)!=0,
            AltPressed=(c & (int)KeyModifierMask.MaskAlt)!=0,
            MetaPressed=(c & (int)KeyModifierMask.MaskMeta)!=0, Pressed=true
        };
        try { dispatch(k); }
        finally { k.Pressed=false; dispatch(k); }
        GD.Print($"[PrismHUD] shortcut={Keys[i]} full={Value(full,"Active")} combat={Value(pilot,"Active")}");
    }

    static readonly Regex Tags = new(@"\[/?[a-zA-Z_][^\]]*\]");
    static readonly Regex Percent = new(@"(?:\n|（|\()([0-9]+(?:[.,][0-9]+)?)%[）)]?\s*$");
    static readonly Regex Prefix = new(@"^(?:备选|Alt )\d+\s+");
    static Row Parse(string text)
    {
        var m=Percent.Match(text);
        if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double p))
            return new Row(Prefix.Replace(text[..m.Index],"").Trim(), p/100);
        return new Row(text.Replace('\n',' ').Trim(),null);
    }

    void Collect(string primary,string alternatives,double[] scores)
    {
        Rows.Clear();
        Lead=RunnerUp=null;
        // Only pair the tensor with actions when the advisor still owns that exact decision.
        var key=Value(controller,"lastKey");
        int promoted=Journey!=null?journey.Plan.Index:ShowingPlan(scores)?selectedPlan.Rank.Index:-1;
        if (scores.Length>0 && key!=null && primary==(string)Value(controller,"lastBest") &&
            alternatives==(string)Value(controller,"lastOther") &&
            (Journey!=null?journey.Menu.Choices:promoted>=0?selectedPlan.Menu.Choices:Value(key,"Targets")) is IList choices &&
            choices.Count==scores.Length)
        {
            var labels=new HashSet<string>();
            foreach (var idx in Enumerable.Range(0,scores.Length).OrderByDescending(i=>i==promoted).ThenByDescending(i=>scores[i]))
            {
                var choice=choices[idx];
                string title=Tags.Replace((string)Value(choice,"Label"),"").Replace('\n',' ');
                if (!labels.Add(title)) continue;
                if(Rows.Count==0)Lead=choice as Sts2Headless.Choice;
                if(Rows.Count==1)RunnerUp=choice as Sts2Headless.Choice;
                // Resolve the currently loaded card at draw time; no copied game assets.
                var item=Value(choice,"A");
                Texture2D portrait = null;
                if (item is CardModel or RelicModel)
                {
                    try { portrait=item is CardModel card ? card.Portrait : ((RelicModel)item).Icon; }
                    catch (Exception e) { GD.PushWarning("[PrismHUD] Thumbnail unavailable: "+e.Message); }
                }
                Rows.Add(new Row(title,scores[idx],portrait));
                if(Rows.Count==4) break;
            }
        }
        // Some screens publish only localized labels. Never fabricate a fourth score.
        if (Rows.Count==0)
        {
            Rows.Add(Parse(primary.Length>0?primary:"正在读取局面…"));
            foreach (var option in alternatives.Split('\n',StringSplitOptions.RemoveEmptyEntries).Take(3))
                Rows.Add(Parse(option));
        }
    }

    internal ActionCost? CostPreview {get;private set;}
    internal BlastReport BlastPreview {get;private set;}

    internal void Read()
    {
        CostPreview=null;
        BlastPreview=null;
        CandleCost=CandleReviewing=false;
        PlanHint="";
        bool hadJourney=Journey!=null;
        Journey=null;
        UpdateChords();
        AdvisorCompat.Sync();
        PilotGuard.Sync();
        ulong now=Time.GetTicksMsec();
        Stats.Poll(now);
        Shop=AdvisorCompat.Shop;
        ClearSupply();
        Manual=AdvisorCompat.Manual;
        Bloom=AdvisorCompat.Bloom;
        Guide=Manual.Length>0 ? AdvisorCompat.Guide : null;
        Full=(bool)Value(full,"Active");
        // Full-run control also starts the combat pilot internally, not two user modes.
        Combat=!Full && (bool)Value(pilot,"Active");
        Solo=RunManager.Instance.IsSingleplayerOrFakeMultiplayer;
        InCombat=CombatManager.Instance.IsInProgress;
        ModelLoading=Value(controller,"preparing") is Task {IsCompleted:false};
        var active=Value(controller,"pending") is Task {IsCompleted:false} task?task:null;
        if(!ReferenceEquals(active,inference)){inference=active;inferenceSince=now;}
        InferenceMs=active==null?0:now-inferenceSince;
        Thinking=active!=null || ModelLoading;
        if(!ModelLoading)loadingSince=0;
        else if(loadingSince==0)loadingSince=now;
        ModelWaitMs=ModelLoading?now-loadingSince:0;
        AwaitingScreen=PilotGuard.Moving || PilotGuard.Watch.Waiting;
        PulseStep(now);
        var combatRoom=InCombat?MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance:null;
        var end=combatRoom?.Ui?.EndTurnButton;
        EndBounds=Live(end)?Bounds(end):default;
        if(!InCombat){Forecast=Threat.Waiting;Enemies=null;forecastClock.Clear();ClearSequence();ResetCandleMenu();}
        else
        {
            try{
                var p=Sts2Headless.RunSession.TryAdvicePlayer(Sts2Headless.RunSession.State);
                var hand=p?.PlayerCombatState;
                var hero=p?.Creature;
                var state=hero?.CombatState;
                if(combatRoom==null || hand==null || state==null){
                    Forecast=Threat.Waiting;Enemies=null;forecastClock.Clear();
                }else{
                    bool acting=state.CurrentSide==CombatSide.Player && hand.Phase==PlayerTurnPhase.Play &&
                        !CombatManager.Instance.IsOverOrEnding && !CombatManager.Instance.IsEnemyTurnStarted;
                    var stamp=new ForecastStamp(combatRoom,state,p,hand.TurnNumber,state.RoundNumber,acting,
                        hero.CurrentHp,hero.MaxHp,hero.Block,hand.Energy,hand.Stars,hand.Hand.Cards.Count,
                        RunManager.Instance.ActionQueueSet?.NextActionId,Thinking || AwaitingScreen);
                    if(forecastClock.Due(stamp,now,Forecast.UpdatingIntent || Forecast.RespawnFading || Policy.CheckingIntent)){
                        Enemies=null;
                        Forecast=CurrentThreat(p,Solo);
                        forecastClock.Accept(stamp,now);
                        if(Solo && !Thinking && !AwaitingScreen && Forecast.Complete){
                            if(Forecast.Level==Danger.Lethal){
                                if(CurrentAdvice()?.Kind==Sts2Headless.ActionKind.EndTurn)RememberLethal(p,Forecast);
                            }else if(rematch.Armed && battle!=null && battle.TryGetTarget(out var tracked) &&
                                ReferenceEquals(state,tracked))rematch.Continued(0,0,safe:true);
                        }
                    }
                }
            }
            catch(Exception ex){forecastClock.Clear();Forecast=Threat.Waiting;Enemies=null;Stats.Issue("读取战况",ex);}
        }
        Signal=PilotSignal.Read(Driving,Thinking,AwaitingScreen||Forecast.RespawnFading||Policy.CheckingIntent,Manual.Length>0||Shop!=null,
            PilotGuard.Confirmation.Waiting,StoppedMode!=0||PilotGuard.Notice.Length>0||Stats.SaveProblem||PilotGuard.Failed);
        if(Driving && Signal.Light!=PilotLight.Intervention){
            if(Policy.CheckingIntent)Signal=new(PilotLight.Waiting,"复核意图");
            else if(PulseRefreshing)Signal=new(PilotLight.Thinking,"重算中");
        }
        if (Shop!=null || Manual.Length!=0)
        {
            Lead=RunnerUp=null;
            InCombat=false;
            Win=null;ShowWin=false;Paused="";
            Context=Shop!=null?"极速商店":Bloom?.Site??(combatRoom!=null?"战斗 · 手动":AdvisorCompat.IsBoss?"Boss 遗物宝箱":SupplyScene() switch{
                Sts2Headless.DecisionKind.Shop=>"商店 · 手动",Sts2Headless.DecisionKind.Rewards=>"奖励 · 手动",_=>"特殊奖励"});
            Family=Shop!=null?"BLITZ":Guide!=null?"RULES":"MANUAL";
            Rows.Clear();
            Rows.Add(new Row(Shop!=null?$"极速商店 · 还可选 {Shop.Left} 件":Manual,null));
            scoresSeen=null;
            previous=previousOthers=null;
            return;
        }
        ShowWin=(bool)Value(settings,"ShowWinEstimate");
        Win=ShowWin ? (double?)Value(controller,"displayedWin") : null;
        Paused=pause.Visible?pause.Text:"";
        if(Paused.Length==0 && AdvisorCompat.CampNote.Length>0)Paused=AdvisorCompat.CampNote;
        if(Paused.Length==0 && HandoffStatus.Length>0)Paused=HandoffStatus;
        if(PilotGuard.Watch.Recovering)Paused="正在重新读取界面 · 未提交动作";
        if(Bloom!=null)Paused=Bloom.Reason;
        if(Solo && InCombat &&
           CurrentAdvice() is {Kind:Sts2Headless.ActionKind.PlayCard,A:CardModel card} && PlayableEnergy.Candle(card)){
            CandleCost=true;
            ReadCostPreview();
            if(Paused.Length==0)Paused=CostPreview?.Line??"蓝蜡烛 · 打出诅咒另受 1 点不可格挡伤害";
        }
        if(Full && AdvisorCompat.Reviewing)Paused="正在复核遗物 · 可按 "+Keys[0]+" 停止接管";
        if(Solo && InCombat && Paused.Length==0 && !AwaitingScreen)Paused=RetryCaption(now);
        var text=scene.Text;
        var cut=text.IndexOf(" · ",StringComparison.Ordinal);
        if(cut>0) text=text[..cut];
        int family=text.IndexOfAny(new[]{'（','('});
        Context=family>0?text[..family].Trim():text;
        if(AdvisorCompat.IsBoss && (Context.Contains("宝箱") || Context.Contains("Treasure"))) Context="Boss 遗物宝箱";
        if(ShowEventRule()){scoresSeen=null;previous=previousOthers=null;return;}
        if(ShowCandleReview()){
            if(CandleReviewing)CostPreview=null;
            else ReadCostPreview();
            return;
        }
        if(ShowPulse())return;
        if(PilotGuard.KeepingPotions && (Thinking || AwaitingScreen ||
           Value(Value(controller,"visuals"),"previous") is Sts2Headless.Choice {
               Kind:Sts2Headless.ActionKind.UsePotion or Sts2Headless.ActionKind.DiscardPotion})){
            Rows.Clear();Rows.Add(new Row("留药中 · 正在重新选牌",null));
            Lead=RunnerUp=null;Win=null;ShowWin=false;
            scoresSeen=null;previous=previousOthers=null;
            return;
        }
        if(AdvisorCompat.NeowFiltered && (Thinking || AwaitingScreen || NeowGuard.Skip(CurrentAdvice()))){
            Rows.Clear();Rows.Add(new Row("正在重新比较涅奥奖励…",null));
            scoresSeen=null;previous=previousOthers=null;
            return;
        }
        if(AdvisorCompat.NeowFiltered && Paused.Length==0)Paused="仅比较涅奥奖励 · 仍可手动跳过";
        var model=Value(controller,"displayedModel");
        Family=model==null?"LOCAL AI":(string)Value(model,"Family")=="spirenet"?"SPIRENET 2.2":"ALPHADEFECT";
        string primary=best.Text, alternatives=others.Text;
        var scores=(double[])Value(controller,"lastScores");
        if((VisibleCampaign(scores)>=0)!=hadJourney)scoresSeen=null;
        if(ShowingPlan(scores))PlanHint=selectedPlan.Rank.Reason;
        if(Solo && SupplyScene().HasValue){
            var key=Value(controller,"lastKey");
            var targets=key!=null && primary==(string)Value(controller,"lastBest") &&
                alternatives==(string)Value(controller,"lastOther")?Value(key,"Targets") as IList:null;
            if(SupplyFallback(targets?.Count==scores.Length?targets:null)){
                Journey=null;
                Lead=RunnerUp=null;
                scoresSeen=null;previous=previousOthers=null;
                return;
            }
        }
        ReadBottleWarning(now);
        if(SelfHitPreview)ReadCostPreview();
        PreviewExplosions();
        if(InCombat && Paused.Length==0 && string.IsNullOrEmpty(SupplyNote) && !SelfHitPreview &&
           !Thinking && !AwaitingScreen)Paused=Forecast.DreadNote;
        if(ReferenceEquals(scoresSeen,scores) && previous==primary && previousOthers==alternatives) return;
        Collect(primary,alternatives,scores);
        previous=primary;
        previousOthers=alternatives;
        scoresSeen=scores;
        if(Rows[0].Probability.HasValue)
            GD.Print($"[PrismHUD] {Context} rows={Rows.Count} top={Rows[0].Probability:P1} win={Win:P1} full={Full} combat={Combat}");
    }

    void ReadCostPreview()
    {
        if(!Solo || !InCombat || Thinking || AwaitingScreen || PulseRefreshing ||
           !(CandleCost || SelfHitPreview) || Sts2Headless.RunSession.State is not { } run)return;
        CostPreview=CostProof.Read(Sts2Headless.RunSession.TryAdvicePlayer(run),Forecast,CurrentAdvice());
        if(CostPreview is {Curse:false} cost && !PilotGuard.Confirmation.Waiting)SupplyNote=cost.Line;
    }

    void PreviewExplosions()
    {
        if(!Solo || !InCombat || Thinking || AwaitingScreen || PulseRefreshing ||
           !Forecast.InDread || !Forecast.PlayerTurn || PilotGuard.Confirmation.Waiting ||
           Forecast.MaxBlast<=0 && !Forecast.UnclearDread ||
           CurrentAdvice() is not {Kind:Sts2Headless.ActionKind.PlayCard or Sts2Headless.ActionKind.UsePotion} pick ||
           Sts2Headless.RunSession.State is not { } run ||
           Sts2Headless.RunSession.TrySoloPlayer(run) is not { } p)return;
        var input=BlastReader.Read(p,pick);
        if(input==null || input.Hp!=Forecast.HP || input.Block!=Forecast.Block ||
           BlastRisk.Evaluate(input) is not {Stale:false} preview)return;
        BlastPreview=preview;
        // The combined value already includes the bottle's own cost.
        CostPreview=null;
        if(Paused.Length==0)Paused=preview.Summary;
    }
}
