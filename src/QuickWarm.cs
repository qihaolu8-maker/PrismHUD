using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// The verified advisor resets its entire controller on a room reload. Keep
// that reset (including both pilots, every action and every pending key).
// Only the two worker-lifetime operations may be skipped, as a pair.
internal static class QuickWarm
{
    static readonly Guid RestarterId=new("726d9381-e101-4663-82cf-2131b6ec3fdb");
    static Bridge ui;
    static FieldInfo restarting;
    static object fresh;
    static WeakReference<RunState> restartingRun;
    static long lastRestart;

    internal static bool Idle(bool quick,bool safe,Task pending,Task preparing,bool closed,
        bool loaded,int permits,Process process)
        =>quick && safe && !closed && loaded && permits==1 &&
          (pending==null || pending.IsCompletedSuccessfully) &&
          (preparing==null || preparing.IsCompletedSuccessfully) &&
          process!=null && !process.HasExited;

    // Some clients finish the restart task before the next advisor update.
    // Remember only the exact previous run; never treat a regular load as a retry.
    internal static void Observe()
    {
        if(restarting==null)return;
        try{
            if(restarting.GetValue(null) is not true)return;
            if(ui.Value(ui.Controller,"previousRun") is not RunState run)return;
            if(restartingRun==null || !restartingRun.TryGetTarget(out var prior) || !ReferenceEquals(run,prior))
                restartingRun=new(run);
            lastRestart=Environment.TickCount64;
        }catch(Exception ex){restarting=null;ui.Stats.Issue("重开检测不可用，沿用原加载",ex);}
    }

    static bool Keep(object controller)
    {
        fresh=null;
        try{
            if(restarting==null || !ReferenceEquals(controller,ui.Controller) || !ui.Solo ||
               ui.UnsafeSave || ui.Stats.SaveProblem || PilotGuard.Failed || !SaveWindow.Active ||
               ui.Value(controller,"previousRun") is not RunState prior || prior.Players.Count!=1)return false;
            bool quick=restarting.GetValue(null) is true;
            if(!quick && restartingRun!=null && Environment.TickCount64-lastRestart<3500 &&
               restartingRun.TryGetTarget(out var previous) && ReferenceEquals(prior,previous) &&
               RunSession.State is RunState next && !ReferenceEquals(prior,next) && next.Players.Count==1)
                quick=prior.Rng.Seed==next.Rng.Seed && prior.CurrentActIndex==next.CurrentActIndex &&
                    prior.TotalFloor==next.TotalFloor && Equals(prior.CurrentMapCoord,next.CurrentMapCoord);
            restartingRun=null;
            if(!quick)return false;
            var worker=ui.Value(controller,"worker");
            if(worker==null || ui.Value(worker,"commands") is not SemaphoreSlim queue)return false;
            if(!Idle(quick,ui.Value(controller,"loadError")==null && ui.Value(controller,"failedModel")==null,
                ui.Value(controller,"pending") as Task,ui.Value(controller,"preparing") as Task,
                (bool)ui.Value(worker,"closed"),ui.Value(worker,"loaded")!=null,
                queue.CurrentCount,ui.Value(worker,"process") as Process))return false;
            // ReadyFor/EnsureLoaded are NOT changed: a different role, family
            // or model path still requires the original prepare call.
            ui.Stats.Log("重启房间 · 保留模型，重新分析");
            Godot.GD.Print("[PrismHUD] QuickRestart: idle worker retained; controller reset");
            fresh=worker;
            return true;
        }catch(Exception ex){ui.Stats.Issue("模型复用检查失败，沿用原加载",ex);return false;}
    }

    // The worker's measured path bypasses the last-frame cache.
    internal static void Refresh(object __instance,ref bool __3)
    {
        if(ReferenceEquals(Interlocked.CompareExchange(ref fresh,null,__instance),__instance))__3=true;
    }

    internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,
        ILGenerator generator,MethodBase __originalMethod)
    {
        var il=instructions.ToList();
        var controller=__originalMethod.DeclaringType;
        var worker=AccessTools.Field(controller,"worker");
        var retire=AccessTools.Method(worker.FieldType,"Retire",Type.EmptyTypes);
        var ctor=AccessTools.Constructor(worker.FieldType,new[]{typeof(string)});
        int stop=il.FindIndex(i=>i.Calls(retire)),make=il.FindIndex(i=>i.opcode==OpCodes.Newobj && Equals(i.operand,ctor));
        if(__originalMethod.Module.ModuleVersionId!=PlayableEnergy.Adapter ||
           stop<2 || make<stop+5 || make+2>=il.Count || il.Count(i=>i.Calls(retire))!=1 ||
           il.Count(i=>i.opcode==OpCodes.Newobj && Equals(i.operand,ctor))!=1 ||
           il[stop-2].opcode!=OpCodes.Ldarg_0 || !il[stop-1].LoadsField(worker) ||
           il[make-3].opcode!=OpCodes.Ldarg_0 || il[make-2].opcode!=OpCodes.Ldarg_0 ||
           !il[make-1].LoadsField(AccessTools.Field(controller,"runtimeDirectory")) ||
           !il[make+1].StoresField(worker) ||
           il.GetRange(stop-2,3).Concat(il.GetRange(make-3,5)).Any(i=>i.labels.Count!=0 || i.blocks.Count!=0))
            throw new NotSupportedException("Unknown worker reset layout");
        var keep=generator.DeclareLocal(typeof(bool));
        var kept=generator.DefineLabel();var ready=generator.DefineLabel();
        il[stop+1].labels.Add(kept);il[make+2].labels.Add(ready);
        il.InsertRange(make-3,new[]{new CodeInstruction(OpCodes.Ldloc,keep),new CodeInstruction(OpCodes.Brtrue,ready)});
        il.InsertRange(stop-2,new[]{new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(QuickWarm),nameof(Keep))),
            new CodeInstruction(OpCodes.Dup),new CodeInstruction(OpCodes.Stloc,keep),new CodeInstruction(OpCodes.Brtrue,kept)});
        return il;
    }

    internal static void Install(Harmony hooks,Func<string,string,MethodInfo> target,Bridge bridge)
    {
        if(!SaveWindow.Active)return;
        try{
            var type=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>!a.IsDynamic &&
                a.GetName().Name=="QuickRestart" && a.ManifestModule.ModuleVersionId==RestarterId)?
                .GetType("QuickRestart.QuickRestartCode.Restarter");
            var active=type?.GetField("_isRestarting",BindingFlags.Static|BindingFlags.NonPublic);
            if(active?.FieldType!=typeof(bool))return;
            var end=target("Controller","EndAnalysis");var infer=target("ClockedWorker","Infer");
            if(end.Module.ModuleVersionId!=PlayableEnergy.Adapter || infer.GetParameters().Length!=4 ||
               infer.GetParameters()[3].ParameterType!=typeof(bool))return;
            ui=bridge;
            hooks.Patch(infer,prefix:new HarmonyMethod(typeof(QuickWarm),nameof(Refresh)));
            hooks.Patch(end,transpiler:new HarmonyMethod(typeof(QuickWarm),nameof(Rewrite)));
            restarting=active;
            Godot.GD.Print("[PrismHUD] QuickRestart: warm handoff ready");
        }catch(Exception e){bridge.Stats.Issue("快速重开不可用，沿用原加载",e);}
    }
}
