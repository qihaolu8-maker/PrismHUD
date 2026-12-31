using System;

namespace PrismHUD;

// Comparing an observed opening is a different capability from reloading
// a particular snapshot. QuickRestart 2.0.0 accepts no snapshot argument.
internal readonly record struct CheckpointProof(bool CanCompare,string Reason)
{
    internal bool QuickCompatible {get;private init;}
    // The public API can only ask if *a* save (or backup) exists. It cleans
    // up before reading the current path. Even a completed save task cannot
    // pin that later read. Never grant an unattended restart on this path.
    internal bool CanAuto=>false;

    internal static CheckpointProof Compared(Guid? module,bool ambiguous)
    {
        if(ambiguous)return new(true,"重开插件重复加载 · 仅可比对开场");
        if(module==null)return new(true,"未加载重开插件 · 仅可比对开场");
        if(module!=new Guid("726d9381-e101-4663-82cf-2131b6ec3fdb"))
            return new(true,"重开版本未核实 · 仅可比对开场");
        return new(true,"已记开场 · 无法锁定存档，重开需手动确认"){QuickCompatible=true};
    }
}
