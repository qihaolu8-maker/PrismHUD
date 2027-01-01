using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Sts2Headless;

namespace PrismHUD;

// Optional bridge to the *loaded* QuickRestart 2.0.0, not a second loader.
// A confirmed hub request and an explicit rail click share one send gate.
internal sealed class RoomRestart
{
    static readonly Guid Supported=new("726d9381-e101-4663-82cf-2131b6ec3fdb");
    const ulong ConfirmWindow=6000,MinDelay=350;
    sealed class Api
    {
        internal readonly Assembly Module;
        internal readonly Func<bool> CanRestart;
        internal readonly Func<Task> Restart;
        readonly Func<Key> key;
        readonly Func<int> duration;
        readonly FieldInfo holding,triggered,restarting;

        internal Api(Assembly mod){
            Module=mod;
            const BindingFlags flags=BindingFlags.Static|BindingFlags.Public;
            Type Get(string name)=>mod.GetType("QuickRestart.QuickRestartCode."+name,true);
            var api=Get("Restarter");var config=Get("Config");var input=Get("Keybind");
            CanRestart=api.GetMethod("CanRestart",flags).CreateDelegate<Func<bool>>();
            Restart=api.GetMethod("RestartRoomAsync",flags).CreateDelegate<Func<Task>>();
            key=config.GetProperty("RestartKey",flags).GetMethod.CreateDelegate<Func<Key>>();
            duration=config.GetProperty("HoldDur",flags).GetMethod.CreateDelegate<Func<int>>();
            holding=input.GetField("IsHolding",flags);
            triggered=input.GetField("Triggered",flags);
            restarting=api.GetField("_isRestarting",BindingFlags.NonPublic|BindingFlags.Static);
            if(holding?.FieldType!=typeof(bool)||triggered?.FieldType!=typeof(bool)||restarting?.FieldType!=typeof(bool))
                throw new MissingFieldException("QuickRestart state");
        }
        internal bool Holding=>holding.GetValue(null) is true || triggered.GetValue(null) is true;
        internal bool Restarting=>restarting.GetValue(null) is true;
        internal string Shortcut(){
            var code=key();int ms=duration();
            if(code==Key.None || ms<0)return "未设置快捷键";
            string name=OS.GetKeycodeString(code);
            return ms==0?"按 "+name:$"长按 {name} {ms/1000m:0.###} 秒";
        }
    }

    readonly record struct Scene(ReadPoint At,RunState Run,CombatState Battle,uint Action,int HP,int Block,int Energy,
        Window Focus=null,object Store=null,int Profile=0,Task Save=null,object Hand=null,int Stars=0)
    {
        internal bool Same(Scene now)=>At.Same(now.At) && ReferenceEquals(Run,now.Run) &&
            ReferenceEquals(Battle,now.Battle) && Action==now.Action && HP==now.HP &&
            Block==now.Block && Energy==now.Energy && ReferenceEquals(Focus,now.Focus) &&
            ReferenceEquals(Store,now.Store) && Profile==now.Profile && ReferenceEquals(Save,now.Save) &&
            ReferenceEquals(Hand,now.Hand) && Stars==now.Stars;
    }
    sealed record RailClick(Bridge Owner,object Route,Scene At);
    RailClick rail;

    Api plugin;
    string unavailable;
    Scene? pending;
    ulong armedAt,noticeUntil;
    string notice;
    bool sending,checking;
    Task request;
    internal Task LastRequest=>request;
    WeakReference<CombatState> prior;

    static Assembly Loaded()=>AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a=>
        !a.IsDynamic && a.GetName().Name=="QuickRestart");

    void Bind()
    {
        if(plugin!=null || unavailable!=null)return;
        unavailable="重开接口不兼容";
        var assembly=Loaded();
        if(assembly==null){unavailable="未加载 Quick Restart";return;}
        if(assembly.ManifestModule.ModuleVersionId==Supported)plugin=new Api(assembly);
    }

    // The hub and rail have opposite settings requirements. In neither
    // case can the button act while the pilot is still driving.
    static string Check(Bridge b,bool onRail,out Scene scene)
    {
        scene=default;
        if(PilotGuard.InSettings==onRail)return onRail?"请先关闭战术中枢":"请在战术中枢确认";
        if(b.UnsafeSave || b.Stats.SaveProblem || b.NativeRequired || PilotGuard.Failed ||
           !PilotGuard.Installed || !AdvisorCompat.Ready)return "存档或诊断状态异常，暂停重开";
        if(b.Driving || PilotGuard.Confirmation.Waiting)return "请先停止接管并处理待确认动作";
        var manager=RunManager.Instance;
        var run=RunSession.State;
        if(!b.Solo || manager?.NetService?.Type!=NetGameType.Singleplayer || run?.Players.Count!=1)
            return "仅限单人对局";
        if(!manager.IsInProgress || manager.IsGameOver || manager.IsCleaningUp || manager.HasRunEnded ||
           manager.IsChangingRooms || manager.IsPaused || PilotGuard.Moving || b.AwaitingScreen)
            return "等待当前房间稳定";
        if(SaveManager.Instance is not { } saves)return "存档服务未就绪";
        if(saves.CurrentRunSaveTask is {IsCompletedSuccessfully:false} saving)
            return saving.IsCompleted?"上次存档未成功，禁止重开":"等待本局存档完成";
        if(b.Thinking || b.ModelLoading || PilotGuard.Watch.Waiting || NModalContainer.Instance?.OpenModal!=null)
            return "请先完成当前操作";
        var combat=CombatManager.Instance;
        if(!b.InCombat || run.CurrentRoom is not CombatRoom {CombatState:{ } state} ||
           state.Players.Count!=1 || !ReferenceEquals(state.RunState,run) ||
           !combat.IsInProgress || combat.IsOverOrEnding || combat.IsStarting || combat.IsPaused ||
           combat.IsAboutToLose || combat.IsEnemyTurnStarted || combat.PlayerActionsDisabled ||
           combat.EndingPlayerTurnPhaseOne || combat.EndingPlayerTurnPhaseTwo || state.CurrentSide!=CombatSide.Player)
            return "仅在自己的战斗回合可重开";
        var player=RunSession.TryAdvicePlayer(run);
        if(player==null || !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(state.Players[0],player) ||
           !ReferenceEquals(player.Creature.CombatState,state) || !player.Creature.IsAlive ||
           player.PlayerCombatState is not {Phase:PlayerTurnPhase.Play,TurnNumber:>0} turn)
            return "请等待玩家行动阶段";
        var at=PilotGuard.Sample(player);
        if(at.Screen is not NCombatRoom screen || !ReferenceEquals(NCombatRoom.Instance,screen) ||
           !GodotObject.IsInstanceValid(screen) || !screen.IsVisibleInTree() || screen.IsQueuedForDeletion() ||
           !ReferenceEquals(at.Room,run.CurrentRoom) || at.Moving)return "请返回当前战斗画面";
        if(screen.Ui?.Hand is not {InCardPlay:false,IsInCardSelection:false} ||
           NTargetManager.Instance?.IsInSelection==true || manager.ActionExecutor is not {IsRunning:false} ||
           manager.ActionQueueSet is not {IsEmpty:true} queue)return "先完成选牌、瞄准或动作结算";
        scene=new(at,run,state,queue.NextActionId,player.Creature.CurrentHp,player.Creature.Block,turn.Energy);
        if(onRail){
            if(!saves.IsProfileInitialized)return "存档档案未就绪";
            if(!ReferenceEquals(player,RunSession.TrySoloPlayer(run)) || manager.NetService.IsGameLoading ||
               manager.IsAbandoned || screen.Ui.Hand.PeekButton?.IsPeeking!=false ||
               PilotGuard.KeepingPotions || b.PulseRefreshing || !b.Layer.Visible ||
               NDevConsole.IsConsoleVisible)return "请返回当前玩家的行动画面";
            var window=b.Layer.GetWindow();
            if(!GodotObject.IsInstanceValid(window) || !window.HasFocus() ||
               window.GuiGetFocusOwner() is LineEdit or TextEdit)return "请先聚焦战斗窗口";
            scene=scene with{Focus=window,Store=saves,Profile=saves.CurrentProfileId,
                Save=saves.CurrentRunSaveTask,Hand=turn,Stars=turn.Stars};
        }
        return null;
    }

    internal void ClearRail()=>rail=null;
    internal void Cancel(){pending=null;ClearRail();}

    void Warn(string text,ulong now){
        Cancel();notice=text;noticeUntil=now+3500;
    }

    internal RestartStatus Read(Bridge b)=>Inspect(b,out _);

    RestartStatus Inspect(Bridge b,out Scene scene,object route=null,RailClick clicked=null)
    {
        scene=default;
        bool onRail=route!=null;
        if(!onRail)ClearRail();
        string shortcut="";
        RestartStatus Stop(string reason,bool busy=false){
            if(onRail)ClearRail();else Cancel();
            return new(false,false,busy,reason,shortcut);
        }
        ulong now=Time.GetTicksMsec();
        try{
            if(onRail && (PilotGuard.InSettings || pending.HasValue))return Stop("请在战术中枢完成确认");
            Bind();
            if(plugin==null)return Stop(unavailable);
            if(!onRail)shortcut=plugin.Shortcut();
            if(sending || checking || request is {IsCompleted:false} || plugin.Restarting)return Stop("重开请求处理中",true);
            if(request!=null){
                // The plugin handles some failures internally. Even a completed
                // task is not evidence of a successful reload of this room.
                var completed=request;request=null;
                if(!completed.IsCompletedSuccessfully)Failed(b,completed.Exception);
                else if(prior.TryGetTarget(out var previous) &&
                    RunSession.State?.CurrentRoom is CombatRoom room && ReferenceEquals(previous,room.CombatState))
                    Warn("未检测到战斗切换，请核对现场",now);
            }
            if(plugin.Holding)return Stop("请先松开重开快捷键",true);
            if(now<noticeUntil)return Stop(notice);
            if(Check(b,onRail,out scene) is string reason)return Stop(reason);
            if(onRail){
                // A completed task (even a successful one) doesn't prove
                // the previous combat was replaced. Never retry it by rail.
                if(prior!=null && prior.TryGetTarget(out var sent) && ReferenceEquals(sent,scene.Battle))
                    return Stop("本场已请求重开，请核对结果");
                if(rail!=null && (!ReferenceEquals(rail.Owner,b) || !ReferenceEquals(rail.Route,route) ||
                   !rail.At.Same(scene)))ClearRail();
                if(clicked!=null && !ReferenceEquals(clicked,rail))return Stop("战况或存档已变化，请重新选择");
                // No repeated CanRestart (which may check disk) during paint.
                if(rail!=null && clicked==null)return new(true,false,false,"","");
                if(!ReferenceEquals(Loaded(),plugin.Module))return Stop("重开接口已变化");
            }
            checking=true;
            try{
                if(!plugin.CanRestart())return Stop("插件未就绪或没有可用检查点");
            }finally{checking=false;}
            if(onRail){
                // The optional probe is outside our control. It is not
                // permission to dispatch into a changed profile or window.
                if(Check(b,true,out var latest)!=null || !scene.Same(latest) || plugin.Holding || plugin.Restarting ||
                   clicked!=null && !ReferenceEquals(clicked,rail))return Stop("当前重开条件已变化");
                rail??=new(b,route,scene);
                return new(true,false,false,"","");
            }
            if(pending is Scene original){
                if(!original.Same(scene))Warn("战况已变化，请重新选择",now);
                else if(now-armedAt>=ConfirmWindow)Warn("确认已超时，请重新选择",now);
                else return new(true,true,false,"读取现有检查点，将丢失之后的操作",shortcut);
                return Stop(notice);
            }
            return new(true,false,false,"重载现有检查点，不自动恢复接管",shortcut);
        }catch(Exception e){
            b.Stats.Issue("重开状态核验失败",e);
            return Stop("无法核验重开条件，请检查日志");
        }
    }

    internal bool Arm(Bridge b){
        if(Inspect(b,out var scene) is not {Ready:true,Armed:false})return false;
        pending=scene;armedAt=Time.GetTicksMsec();
        return true;
    }

    internal bool Confirm(Bridge b)
    {
        if(!pending.HasValue || !Inspect(b,out var scene).Armed || Time.GetTicksMsec()-armedAt<MinDelay)return false;
        return Send(b,scene);
    }

    internal object RailOffer(Bridge b,object route,out string reason)
    {
        if(route==null){ClearRail();reason="未确认可换线路线";return null;}
        var status=Inspect(b,out _,route);
        reason=status.Hint;
        return status.Ready?rail:null;
    }

    internal bool RailSend(Bridge b,object route,object ticket,out string reason)
    {
        if(ticket is not RailClick seen || !ReferenceEquals(seen,rail)){
            reason="重开按钮已失效";return false;
        }
        if(!ReferenceEquals(route,seen.Route)){ClearRail();reason="换线依据已变化";return false;}
        var status=Inspect(b,out var scene,route,seen);
        if(!status.Ready){reason=status.Hint;return false;}
        bool accepted=Send(b,scene);
        reason=accepted?"":notice;
        return accepted;
    }

    bool Send(Bridge b,Scene scene)
    {
        Cancel();
        sending=true;
        try{
            prior=new(scene.Battle);
            request=plugin.Restart();
            if(request==null)throw new InvalidOperationException("Missing restart task");
            if(request.IsCompleted && !request.IsCompletedSuccessfully){
                Failed(b,request.Exception);
                return false;
            }
            return true;
        }catch(Exception e){
            Failed(b,e);return false;
        }finally{sending=false;}
    }

    void Failed(Bridge b,Exception error){
        request=null;
        Warn("重开请求失败，请检查日志",Time.GetTicksMsec());
        if(error!=null)b.Stats.Issue("重开请求失败",error);
    }
}
