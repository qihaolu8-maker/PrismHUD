using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;
using Host = SpireHost.Driver;

namespace PrismHUD;

// Decision changes are confined to the adapter. SaveWindow only coordinates
// the start of its worker process with the lifetime of native file handles.
internal static partial class AdvisorCompat
{
    const string Owner="local.prismhud.advisor.v115";
    static readonly Harmony Hooks=new(Owner);
    static Bridge ui;
    static IScreenContext held, lastScreen;
    static bool itemHold;
    static object roomSessions;
    static MethodInfo findSession;
    static Type changed;
    static HashSet<string> knownRelics;
    static ModelVocabulary vocabulary;
    internal static bool? InVocabulary(string category,string entry)=>vocabulary?.Contains(category,entry);
    static ulong refreshShop, mismatchAt;
    static bool encoderReady, awaitingChestRead;
    internal static bool Ready=>encoderReady;
    static ulong showUntil;
    static RelicModel[] displayed = Array.Empty<RelicModel>();
    internal static bool Reviewing => IsBoss && held==null && Time.GetTicksMsec()<showUntil;
    static BossWatch watch;
    internal static BossGuide Guide=>watch?.Guide;
    internal static BloomNote Bloom {get;private set;}
    internal static bool BloomPaused=>Bloom?.Manual==true && ReferenceEquals(Current,lastScreen);
    internal static string Manual {get;private set;}="";
    internal static ShopSheet Shop {get;private set;}
    internal static bool IsBoss {get;private set;}
    internal static bool NeowFiltered {get;private set;}
    internal static EventSafety Events {get;private set;}
    static readonly CampGate camp=new();
    internal static string CampNote=>camp.Note;
    static IScreenContext Current => ActiveScreenContext.Instance?.GetCurrentScreen();

    internal static void Install(Bridge bridge,Assembly advisor)
    {
        ui=bridge;
        if(typeof(Decision).Assembly!=advisor)
            throw new InvalidOperationException("Unexpected advisor assembly context");
        MethodInfo Target(string type,string name) =>
            AccessTools.DeclaredMethod(advisor.GetType("AlphaDefectAdvisor."+type,true),name)
            ?? throw new MissingMethodException(type,name);
        HarmonyMethod Patch(string method) => new(typeof(AdvisorCompat),method);
        try
        {
            PilotGuard.Install(Hooks,Target,bridge);
            // Install the stop gates before enabling the extra encoder.
            Hooks.Patch(Target("RunPilot","Navigate"),prefix:Patch(nameof(AllowNavigation)));
            Hooks.Patch(Target("RunPilot","Apply"),prefix:Patch(nameof(AllowAction)));
            Hooks.Patch(AccessTools.DeclaredMethod(typeof(RunManager),nameof(RunManager.Proceed),Type.EmptyTypes),
                prefix:Patch(nameof(AllowProceed)));
            Hooks.Patch(Target("Screens","ReadForModel"),prefix:Patch(nameof(BeforeRead)),
                postfix:Patch(nameof(AfterRead)),finalizer:Patch(nameof(RecoverRead)));
            Hooks.Patch(Target("Controller","Error"),prefix:Patch(nameof(OnFailure)));
            Hooks.Patch(Target("Controller","ModelError"),prefix:Patch(nameof(OnFailure)));
            changed=advisor.GetType("AlphaDefectAdvisor.SelectionChanged",true);
            using var vocab=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(
                Path.GetDirectoryName(advisor.Location),"spirenet","vocab.json")));
            knownRelics=vocab.RootElement.GetProperty("categories").GetProperty("relic")
                .GetProperty("entries").EnumerateArray().Select(e=>e.GetString()).ToHashSet(StringComparer.Ordinal);
            vocabulary=new ModelVocabulary(vocab.RootElement);
            Hooks.Patch(Target("SpireNetObservation","CreateDecision"),prefix:Patch(nameof(EncodeChest)));
            if(advisor.ManifestModule.ModuleVersionId==PlayableEnergy.Adapter)
            {
                var encode=AccessTools.DeclaredMethod(typeof(SpireHost.Obs.Encoding.ObsEncoder),"EncodeCardRow");
                Hooks.Patch(encode,postfix:new HarmonyMethod(typeof(PlayableEnergy),nameof(PlayableEnergy.AfterCardRow)));
            }
            encoderReady=true;
            WinDock.Install(Hooks,Target,bridge);
            bridge.Stats.Bind(Hooks,Target);
            SaveWindow.Install(Hooks,Target("ClockedWorker","Start"),bridge.Stats);
            QuickWarm.Install(Hooks,Target,bridge);
            if(advisor.ManifestModule.ModuleVersionId==PlayableEnergy.Adapter){
                try{
                    ui.BindCandleClear(Target("RecommendationVisuals","ClearAdvice"));
                    Hooks.Patch(Target("RecommendationVisuals","Show"),postfix:Patch(nameof(AfterVisual)));
                }catch(Exception e){bridge.Stats.Issue("蓝蜡烛旧高光清理不可用",e);}
                try{
                    Hooks.Patch(Target("RecommendationVisuals","Show"),prefix:Patch(nameof(ShowTactic)));
                    Hooks.Patch(Target("RunReview","Observe"),prefix:Patch(nameof(RankBattle)));
                    bridge.PlannerReady=true;
                    GD.Print("[PrismHUD] ordered tactical comparison ready");
                }catch(Exception e){bridge.Stats.Issue("战术择优不可用，保留原模型与危险保护",e);}
                try{
                    Hooks.Patch(Target("MapRecommendation","Show"),prefix:Patch(nameof(MapPlan)));
                    Hooks.Patch(Target("RunReview","Observe"),postfix:Patch(nameof(ObservePlan)));
                    Hooks.Patch(Target("RecommendationVisuals","Show"),prefix:Patch(nameof(ShowPlan)));
                    bridge.CampaignReady=true;
                    GD.Print("[PrismHUD] deck, market and route comparison ready");
                }catch(Exception e){bridge.Stats.Issue("局内规划不可用，保留原模型",e);}
            }
            bridge.Stats.Log("接管保护和兼容模块已连接");
            GD.Print("[PrismHUD] advisor guards ready · chest encoder + Blitz inventory");
        }
        catch(Exception e)
        {
            // Earlier guards remain active even if an optional encoder cannot be installed.
            encoderReady=false;
            PilotGuard.Failed=true;
            bridge.Stats.Issue("加载保护模块",e);
            GD.PushError("[PrismHUD] Compatibility initialization failed: "+e);
        }
    }

    static void Enter(IScreenContext screen)
    {
        if(ReferenceEquals(screen,lastScreen))return;
        lastScreen=screen;
        held=null;
        itemHold=false;
        Bloom=null;
        NeowFiltered=false;
        Events=null;
        Manual="";
        Shop=null;
        IsBoss=false;
        displayed=Array.Empty<RelicModel>();
        watch=null;
        showUntil=mismatchAt=refreshShop=0;
    }

    static void Hold(IScreenContext screen,string why,bool item=false)
    {
        itemHold=item;
        watch=null;
        if(!ReferenceEquals(held,screen)||Manual!=why)
        {
            GD.Print("[PrismHUD] manual · "+why);
            ui.Stats.Log(why);
        }
        PilotGuard.Confirmation.Clear();
        held=screen;
        Manual=why;
        ui.StopForManual();
    }

    static bool Blitz(IScreenContext screen)
    {
        if(screen is not NMerchantInventory inventory || !inventory.IsOpen ||
            inventory.Inventory?.IsBlitzShop!=true) return false;
        // The stock model maps all Blitz goods to <UNK>. Do not let a bad tensor
        // trigger a purchase or resuming F7 after the player has entered the shop.
        PilotGuard.Confirmation.Clear();
        ui.StopForManual();
        var now=Time.GetTicksMsec();
        if(now>=refreshShop)
        {
            refreshShop=now+120;
            try
            {
                var updated=ShopSheet.Read(inventory,Shop);
                if(Shop==null && updated!=null)ui.Stats.Log("极速商店 · 已切换为手选");
                Shop=updated;
                Manual=Shop==null?"正在核对极速货位，请手动选择":"";
            }
            catch(Exception ex)
            {
                Shop=null;
                ui.Stats.Issue("极速商店",ex);
                if(Manual.Length==0)GD.PushWarning("[PrismHUD] Blitz: "+ex.Message);
                Manual="货物无法核对，请手动选择";
            }
        }
        return true;
    }

    internal static void Sync()
    {
        var screen=Current;
        Enter(screen);
        if(!ui.FullActive || screen is not (NRestSiteRoom or MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen))
            camp.Clear();
        if(!Blitz(screen))
        {
            Shop=null;
            if(held==null)
            {
                bool paused=BloomPaused;
                Manual=paused?Bloom.Reason:"";
                if(paused)ui.StopForManual();
            }
            else
            {
                ui.StopForManual();
                if(IsBoss && screen is NTreasureRoom room && watch!=null)
                {
                    try
                    {
                        if(!watch.Refresh(room))
                        {
                            watch=null;
                            Manual="接管已暂停，请手动完成结算";
                        }
                    }
                    catch(Exception e)
                    {
                        watch=null;
                        Manual="无法复核宝箱，请手动选择";
                        ui.Stats.Issue("复核遗物",e);
                    }
                }
            }
        }
    }

    static bool IsOverlay(IScreenContext screen) =>
        (screen is NTreasureRoom or NChooseARelicSelection) && RunSession.State?.CurrentRoom is not TreasureRoom;

    static void OnFailure(Exception __1)
    {
        var screen=Current;
        if(__1!=null)ui.Stats.Issue("原分析器",__1);
        if(ui.Driving)PilotGuard.Halt("分析异常 · 已停止接管");
        if(IsOverlay(screen))Hold(screen,"无法评估特殊奖励，请手动选择");
        // Do not swallow exceptions or replace the adapter's diagnostic UI.
    }

    // The unmodified controller calls Navigate before it builds a decision. In
    // particular it can open a chest here, so validating just Apply is too late.
    static bool AllowNavigation()
    {
        var screen=Current;
        Enter(screen);
        if(Blitz(screen)||BloomPaused)return false;
        if(!PilotGuard.Navigate(screen))return false;
        if(!IsOverlay(screen))return true;
        if(NGame.Instance?.Transition?.InTransition==true)return false;
        if(!Check(screen,null,out var chest))return false;
        // Navigate only handles the initial open; pick and proceed go through Apply.
        return !chest.Opened && !chest.Completed;
    }

    static bool BeforeRead(Player __0,bool __2,out ReadPoint __state)
    {
        __state=RunManager.Instance.IsSingleplayerOrFakeMultiplayer?PilotGuard.Sample(__0):default;
        awaitingChestRead=false;
        var screen=Current;
        Enter(screen);
        if(__state.Moving)return false;
        if(Blitz(screen))return false;
        if(!IsOverlay(screen))return true;
        if(NGame.Instance?.Transition?.InTransition==true)return false;
        if(!__2)
        {
            Hold(screen,"当前模型不支持特殊宝箱，请手动选择");
            return false;
        }
        awaitingChestRead=Check(screen,null,out _);
        return awaitingChestRead;
    }

    static Exception RecoverRead(Exception __exception,Player __0,ReadPoint __state,ref Decision __result)
    {
        if(__exception is not ObjectDisposedException || !ui.Driving || PilotGuard.Locked ||
           PilotGuard.Confirmation.Waiting || !RunManager.Instance.IsSingleplayerOrFakeMultiplayer ||
           !PilotGuard.Watch.Retry(__exception,__state,PilotGuard.Sample(__0),Time.GetTicksMsec()))return __exception;
        __result=null;
        ui.Stats.Log("旧界面已释放，等待下一次读取");
        return null;
    }

    static void AfterRead(Player __0,ref Decision __result,ReadPoint __state)
    {
        ui.ResetCandleMenu();
        bool solo=RunManager.Instance.IsSingleplayerOrFakeMultiplayer;
        if(solo && ui.Driving && PilotGuard.Watch.Expired(Time.GetTicksMsec())){
            PilotGuard.Halt("读取超时，已交还控制");
            __result=null;
            return;
        }
        if(solo && __result!=null && !__state.Same(PilotGuard.Sample(__0))){
            __result=null;
            PilotGuard.Watch.Invalidate();
            return;
        }
        FilterRead(__0,ref __result);
        if(!solo)return;
        bool filtered=NeowGuard.Filter(__0,__result);
        if(filtered && !NeowFiltered)ui.Stats.Log("涅奥开局 · 已排除额外跳过，重新比较奖励");
        NeowFiltered=filtered;
        if(__result!=null){
            try{
                if(ItemRules.Filter(__0,__result) is string problem){
                    Hold(Current,problem+"，请手动选择",true);
                    __result=null;
                }else if(itemHold && ReferenceEquals(held,Current)){
                    itemHold=false;held=null;Manual="";
                }
            }catch(Exception ex){
                __result=null;
                Hold(Current,"无法核对物品限制，请手动选择",true);
                ui.Stats.Issue("物品限制校验",ex);
            }
        }
        if(__result!=null && !CampReady(__0,__result,null))__result=null;
        if(__result!=null && !PilotGuard.FilterReserved(__0,__result))__result=null;
        if(CandleGuard.Filter(__0,__result)){
            bool manual=CandleGuard.NeedsReview(__result);
            ui.NoteCandleMenu(__state,manual);
            if(manual){
                if(ui.Driving || PilotGuard.Confirmation.Waiting)PilotGuard.Halt(CandleGuard.Manual);
                __result=null;
            }
        }
        ui.CompareRetry(__0,__result,__state);
        if(!PilotGuard.Watch.Observe(__state,PilotGuard.Sample(__0),__result))__result=null;
        ui.ObserveField(__state,__result);
    }

    static void AfterVisual(object __instance)
    {
        if(ui!=null && RunManager.Instance?.IsSingleplayerOrFakeMultiplayer==true)
            ui.DropCandleGlow(__instance);
    }

    static void FilterRead(Player __0,ref Decision __result)
    {
        var lastDanger=Events?.Reason;
        Events=null;
        if(__result?.Kind is DecisionKind.RestSite or DecisionKind.Event)
        {
            var previous=Bloom;
            try
            {
                bool local=RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
                    ReferenceEquals(__0,RunSession.TryAdvicePlayer(RunSession.State));
                Bloom=local?BloomGuard.Filter(__0,ref __result):null;
                if(local && __result?.Kind==DecisionKind.Event){
                    Events=EventSafety.Filter(__0,ref __result);
                    if(Events?.Manual==true)
                        Bloom=new("局面核对",Events.Reason,"接管已暂停，请核对选项","不自动跳过、弃药或确认。");
                    else if(Events!=null && Events.Reason!=lastDanger)ui.Stats.Log(Events.Reason);
                }
            }
            catch(Exception ex)
            {
                __result=null;
                Events=null;
                Bloom=new("局面核对","无法核对当前效果","已暂停接管","请手动选择。");
                ui.Stats.Issue("营火或事件安全校验",ex);
            }
            if(Bloom!=null && Bloom!=previous)
            {
                ui.Stats.Log(Bloom.Reason);
                GD.Print("[PrismHUD] "+Bloom.Site+" · "+Bloom.Reason);
            }
            if(Bloom?.Manual==true)PilotGuard.Halt("");
            return;
        }
        Bloom=null;
        if(awaitingChestRead && __result==null)
        {
            WaitForOptions(Current);
            return;
        }
        if(__result?.Kind!=DecisionKind.Treasure || RunSession.State?.CurrentRoom is TreasureRoom)return;
        var screen=Current;
        if(!Check(screen,null,out var chest)){__result=null;return;}
        if(chest.Completed)
        {
            // The native decision calls this SkipRelic even when it means Proceed.
            __result.Choices.RemoveAll(c=>c.Kind!=ActionKind.SkipRelic || !chest.Proceed);
            for(int i=0;i<__result.Choices.Count;i++)
                __result.Choices[i]=__result.Choices[i] with { Label="继续前进" };
        }
        else
        {
            __result.Choices.RemoveAll(c=>chest.Opened
                ? c.Kind!=ActionKind.PickRelic
                : c.Kind!=ActionKind.OpenChest);
        }
        if(__result.Choices.Count==0){WaitForOptions(screen);__result=null;return;}
        if(!Check(screen,__result,out _)){__result=null;return;}
        // At high game speed the adapter can select before a single frame shows
        // the recommendation. Give a new, verified set one short review window.
        if(chest.Opened && !chest.Completed && !Enumerable.SequenceEqual<RelicModel>(displayed,chest.Remaining,ReferenceEqualityComparer.Instance))
        {
            displayed=chest.Remaining;
            showUntil=Time.GetTicksMsec()+2000;
            GD.Print($"[PrismHUD] Boss reward candidates verified: {displayed.Length}");
        }
    }

    static bool AllowProceed(RunManager __instance)
    {
        // Only own the single-player F7 path. This is not a global change to
        // the proceed button, SpeedX settings, or a user's normal map input.
        if(ui==null || !ReferenceEquals(__instance,RunManager.Instance) ||
           __instance.NetService?.Type!=MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Singleplayer ||
           __instance.IsCleaningUp || !__instance.IsInProgress || !ui.FullActive ||
           RunSession.State is not {Players.Count:1} run)return true;
        if(camp.LateProceed(run,__instance.IsChangingRooms ||
            MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.IsTraveling==true,Time.GetTicksMsec())){
            Godot.GD.Print("[PrismHUD] F7 ignored delayed Proceed during room transition");
            return false;
        }
        if(run.CurrentRoom is not RestSiteRoom)return true;
        try{
            return RunSession.TrySoloPlayer(run) is { } p && CampGate.Receipt(p)!=null;
        }catch(Exception e){
            PilotGuard.Halt("营火结算记录未核实，请手动处理");
            ui.Stats.Issue("营火前进核验",e);
            return false;
        }
    }

    static bool CampReady(Player player,Decision menu,Choice submit)
    {
        if(menu.Kind is not (DecisionKind.RestSite or DecisionKind.Map) || !ui.FullActive)return true;
        try{
            if(camp.Check(player,Current,menu,submit,Time.GetTicksMsec()))return true;
            if(camp.Pause)PilotGuard.Halt(camp.Note+"，请手动处理");
            return false;
        }catch(Exception e){
            PilotGuard.Halt("无法核实营火操作，已暂停前进");
            ui.Stats.Issue("核对营火记录",e);
            return false;
        }
    }

    static bool AllowAction(Player __0,Decision __1,int __2)
    {
        var screen=Current;
        Enter(screen);
        if(Blitz(screen))return false;
        if(BloomPaused || __1==null || (uint)__2>=(uint)__1.Choices.Count ||
           !PilotGuard.CheckOption(__0,__1.Choices[__2]))return false;
        var selected=__1.Choices[__2];
        if(!CampReady(__0,__1,selected))return false;
        if(__1.Kind==DecisionKind.Map && selected.Kind==ActionKind.MapMove && ui.FullActive &&
           RunSession.State is { } run && ReferenceEquals(__0,RunSession.TrySoloPlayer(run)))
            camp.Depart(run,Time.GetTicksMsec());
        if(ItemRules.Pickup(selected) || ItemRules.MakeSpace(selected,__1.Kind) ||
            selected is {Kind:ActionKind.UsePotion,A:MegaCrit.Sts2.Core.Models.Potions.FoulPotion}){
            try{
                if((ItemRules.Conflict(__0,selected,__1.Kind)??FoulGuard.Block(__0,__1,selected)) is string reason){
                    PilotGuard.Halt(reason+"，已暂停");return false;
                }
                if(selected.Kind==ActionKind.Buy &&
                    (screen is not NMerchantInventory {IsOpen:true} store ||
                    !ReferenceEquals(store.Inventory?.Player,__0) ||
                    CueBindings.FindSlot(store,selected.A) is not {Hitbox.IsEnabled:true} slot ||
                    !CueBindings.PriceMatches(selected,slot.Entry,__0.Gold))){
                    PilotGuard.Halt("药水货位或价格已变化，请手动核对");return false;
                }
            }catch(Exception ex){
                PilotGuard.Halt("药水校验失败，未执行");ui.Stats.Issue("药水提交校验",ex);return false;
            }
        }
        if(__1.Kind!=DecisionKind.Treasure || RunSession.State?.CurrentRoom is TreasureRoom)return true;
        if(!Check(screen,__1,out var chest))return false;
        if(chest.Opened && !chest.Completed && Reviewing)return false;
        if(__2>=0 && __2<__1.Choices.Count && chest.Allows(__1.Choices[__2]))return true;
        Hold(screen,"奖励已经变化，请手动确认");
        return false;
    }

    // Use exactly the room object supplied by BetterExperience to NTreasureRoom.
    // Leave action mapping, the tensor, policy and original click checks untouched.
    static bool EncodeChest(Host.RunContext __0,Decision __2,IScreenContext __3,ref Host.Decision __result)
    {
        if(__2.Kind!=DecisionKind.Treasure || __0.Run.CurrentRoom is TreasureRoom)return true;
        if(ReferenceEquals(__0.Run,RunSession.State) && ReferenceEquals(Current,__3) &&
            Check(__3,__2,out var chest))
        {
            var relics=__2.Choices.Where(c=>c.Kind==ActionKind.PickRelic).Select(c=>(RelicModel)c.A).ToArray();
            var phase=__2.Choices.Any(c=>c.Kind==ActionKind.OpenChest) ? Host.TreasurePhase.Chest : Host.TreasurePhase.Relic;
            __result=new Host.Decision(Host.DecisionKind.Treasure,null,0,(int)phase,
                new Host.TreasureContext { Room=chest.Room, Relics=relics });
            return false;
        }
        // A screen changed between read and encode. Use the advisor's transient
        // invalidation path; never feed stale scores to a replacement room.
        Hold(Current,"宝箱界面已变化，请手动确认");
        throw (Exception)Activator.CreateInstance(changed,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
            null,new object[]{"Prism: chest context changed"},null);
    }

    sealed record Chest(TreasureRoom Room,bool Opened,bool Completed,bool Proceed,RelicModel[] Remaining)
    {
        public bool Allows(Choice c) => c.Kind switch {
            ActionKind.OpenChest => !Opened && !Completed,
            ActionKind.PickRelic => Opened && !Completed && Remaining.Any(r=>ReferenceEquals(r,c.A)),
            ActionKind.SkipRelic => Completed && Proceed,
            _ => false
        };
    }

    static bool Check(IScreenContext screen,Decision decision,out Chest chest)
    {
        chest=null;
        if(screen!=null && ReferenceEquals(held,screen)){ui.StopForManual();return false;}
        try
        {
            if(!encoderReady || screen is not NTreasureRoom room ||
               RunSession.State is not RunState run || run.CurrentRoom is not CombatRoom {RoomType:RoomType.Boss} ||
               !room.IsVisibleInTree() || !ReferenceEquals(AccessTools.Field(typeof(NTreasureRoom),"_runState").GetValue(room),run) ||
               AccessTools.Field(typeof(NTreasureRoom),"_room").GetValue(room) is not TreasureRoom actual ||
               !SessionFor(room,out var session))
            {
                Hold(screen,"未能核验特殊宝箱，请手动选择");
                return false;
            }
            if(!IsBoss)GD.Print("[PrismHUD] verified BetterExperience boss chest over CombatRoom");
            IsBoss=true;
            if(Read<bool>(session,"SelectionInProgress") || Read<bool>(session,"TransitionRequested"))return false;
            var rewards=Read<object>(session,"LocalRewards");
            var player=Read<Player>(rewards,"Player");
            if(!ReferenceEquals(player.RunState,run) || !ReferenceEquals(player,MegaCrit.Sts2.Core.Context.LocalContext.GetMe(run)))
            {
                Hold(screen,"奖励所属玩家不匹配，请手动选择");return false;
            }
            var opened=Read<bool>(session,"Opened");
            var completed=Read<bool>(session,"ChestCompleted");
            var proceed=Read<bool>(session,"ProceedAllowed");
            var options=Read<IReadOnlyList<RelicReward>>(rewards,"Options");
            var selected=Read<HashSet<int>>(rewards,"SelectedIndexes");
            var remaining=options.Where((_,i)=>!selected.Contains(i)).Select(o=>o.Relic).ToArray();
            if(opened && !completed && (remaining.Length==0 || remaining.Any(r=>r==null || !knownRelics.Contains(r.Id.Entry))))
            {
                Hold(screen,"含模型未识别的遗物，请手动选择");
                ui.Stats.UnknownCount+=remaining.Count(r=>r==null || !knownRelics.Contains(r.Id.Entry));
                if(remaining.Length is >=1 and <=4 && remaining.All(r=>r!=null))
                {
                    var next=new BossWatch(player,session,remaining);
                    if(next.Refresh(room))watch=next;
                }
                else Manual="候选不完整，请手动核对";
                return false;
            }
            chest=new Chest(actual,opened,completed,proceed,remaining);
            if(decision==null)return true;
            bool ok=decision.Choices.All(chest.Allows);
            if(!completed && opened)
            {
                var visible=decision.Choices.Select(c=>c.A).ToArray();
                ok&=visible.Length==remaining.Length && remaining.All(r=>visible.Count(a=>ReferenceEquals(a,r))==1);
            }
            if(ok){mismatchAt=0;return true;}
            WaitForOptions(screen);
            return false;
        }
        catch(Exception e)
        {
            GD.PushWarning("[PrismHUD] Boss chest not verified: "+e.Message);
            Hold(screen,"特殊宝箱不兼容，请手动选择");
            return false;
        }
    }

    static void WaitForOptions(IScreenContext screen)
    {
        ulong now=Time.GetTicksMsec();
        if(mismatchAt==0)mismatchAt=now;
        if(now-mismatchAt>=3000)Hold(screen,"遗物列表不同步，请手动选择");
    }

    static T Read<T>(object data,string key)=>(T)AccessTools.Property(data.GetType(),key).GetValue(data);

    static bool SessionFor(NTreasureRoom room,out object session)
    {
        session=null;
        if(roomSessions==null)
        {
            var mod=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="BetterExperience");
            var type=mod?.GetType("BetterExperience.BossRelicTreasureRoomPatches");
            if(type==null)return false;
            roomSessions=AccessTools.Field(type,"RoomSessions")?.GetValue(null);
            if(roomSessions==null)return false;
            findSession=roomSessions.GetType().GetMethod("TryGetValue");
        }
        object[] args={room,null};
        if(!(bool)findSession.Invoke(roomSessions,args))return false;
        session=args[1];
        return session!=null;
    }
}
