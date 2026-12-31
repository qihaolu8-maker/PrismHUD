using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Saves;

namespace PrismHUD;

// No save access here. On Windows, a redirected worker can inherit native
// handles that were open at CreateProcess, including transient Godot reads.
// Keep just process creation out of the three synchronous file-open windows.
internal static class SaveWindow
{
    static readonly ReaderWriterLockSlim latch=new(LockRecursionPolicy.SupportsRecursion);
    internal static bool Active {get;private set;}
    internal static bool RunPath(string path)
    {
        if(string.IsNullOrEmpty(path))return false;
        var file=path.AsSpan(Math.Max(path.LastIndexOf('/'),path.LastIndexOf('\\'))+1);
        return file.Equals("current_run.save",StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith("current_run.save.",StringComparison.OrdinalIgnoreCase);
    }

    internal static void Before(string __0,out bool __state)
    {
        __state=false;
        if(!Active||!RunPath(__0))return;
        latch.EnterReadLock();
        __state=true;
    }

    internal static void After(ref bool __state)
    {
        if(!__state)return;
        __state=false;
        latch.ExitReadLock();
    }

    internal static Process StartWorker(ProcessStartInfo info)
    {
        if(!Active)return Process.Start(info);
        if(latch.IsReadLockHeld || !latch.TryEnterWriteLock(3000))
            throw new TimeoutException("AI launch deferred: run save is busy");
        try{return Process.Start(info);}
        finally{latch.ExitWriteLock();}
    }

    // Change only the existing advisor launch call, never Process.Start globally.
    static IEnumerable<CodeInstruction> Launch(IEnumerable<CodeInstruction> instructions)
    {
        var start=AccessTools.Method(typeof(Process),nameof(Process.Start),new[]{typeof(ProcessStartInfo)});
        var wrap=AccessTools.Method(typeof(SaveWindow),nameof(StartWorker));
        int changed=0;
        foreach(var ins in instructions){
            if(ins.opcode==OpCodes.Call && Equals(ins.operand,start)){
                ins.operand=wrap;changed++;
            }
            yield return ins;
        }
        if(changed!=1)throw new InvalidOperationException("Unexpected advisor launch site");
    }

    internal static void Install(Harmony hooks,MethodInfo worker,Diagnostics log)
    {
        if(!OperatingSystem.IsWindows() || Active)return;
        try{
            if(worker.Module.ModuleVersionId!=PlayableEnergy.Adapter ||
               typeof(GodotFileIo).Module.ModuleVersionId!=new Guid("6672e056-6803-48b0-bd60-8036a84e7fbd"))
                throw new NotSupportedException("Save window requires verified game and adapter");
            var enter=new HarmonyMethod(typeof(SaveWindow),nameof(Before));
            var leave=new HarmonyMethod(typeof(SaveWindow),nameof(After));
            foreach(var name in new[]{"ReadFile","CopyBackup","StoreBufferToFile"}){
                var method=AccessTools.DeclaredMethod(typeof(GodotFileIo),name);
                if(method==null || method.GetParameters()[0].ParameterType!=typeof(string) ||
                   (method.ReturnType!=typeof(void)&&method.ReturnType!=typeof(string)))
                    throw new MissingMethodException(name);
                hooks.Patch(method,prefix:enter,finalizer:leave);
            }
            hooks.Patch(worker,transpiler:new HarmonyMethod(typeof(SaveWindow),nameof(Launch)));
            Active=true;
            GD.Print("[PrismHUD] save window ready: scoped file I/O and worker launch");
        }catch(Exception ex){
            // A partial setup stays inert. Never suppress or retry a failed save.
            log.Issue("存档占用预防未启用",ex);
        }
    }
}
