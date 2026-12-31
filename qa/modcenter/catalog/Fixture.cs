#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Godot {
    static class Time {
        internal static ulong Now;
        internal static ulong GetTicksMsec()=>Now;
    }
}
namespace MegaCrit.Sts2.Core.Modding {
    internal enum ModLoadState {None,Loaded,Failed,Disabled,DisabledDuplicate,AddedAtRuntime}
    internal enum ModManagerState {None,Initialized,Skipped}
    internal class ModManifest {
        internal string id,name,version;
        internal bool hasDll;
    }
    internal class Mod {
        internal ModManifest manifest;
        internal List<Assembly> assemblies=[];
        internal ModLoadState state=ModLoadState.Loaded;
        internal string path=>throw new Exception("never inspect physical paths");
    }
    internal static class ModManager {
        internal static ModManagerState State=ModManagerState.Initialized;
        internal static List<Mod> Mods=[];
        internal static int Reads;
        internal static bool Fail;
        internal static IEnumerable<Mod> GetLoadedMods(){
            Reads++;
            if(Fail)throw new InvalidOperationException("registry changing");
            return Mods.Where(x=>x.state==ModLoadState.Loaded);
        }
    }
}
namespace PrismHUD {
    internal static class ModFacts {
        internal static int Refreshes;
        internal static void RecheckExtras()=>Refreshes++;
        internal static bool HasExtraInterface(Assembly assembly)=>assembly is Sample {Supported:true};
    }
    internal static class AppDomain {
        internal static class CurrentDomain {
            internal static Assembly[] Loaded=[];
            internal static Assembly[] GetAssemblies()=>Loaded;
        }
    }
    internal sealed class Sample(string name):Assembly {
        sealed class ModuleInfo(Guid build):Module {
            public override Guid ModuleVersionId=>build;
        }
        internal Guid Build=Guid.NewGuid();
        internal bool Fail,Dynamic,Supported;
        public override bool IsDynamic=>Dynamic;
        public override AssemblyName GetName()=>Fail?throw new Exception("invalid module"):new(name);
        public override Module ManifestModule=>new ModuleInfo(Build);
        public override string Location=>throw new Exception("do not inspect location");
    }
    internal readonly record struct LinkRow(string Name,string Status,string Keys,bool Problem);
    internal sealed record LinkReport(LinkRow[] Rows,string[] Conflicts);
    internal static class LinkHealth {
        internal static int Reads;
        internal static bool Fail;
        internal static LinkReport Report=new([],[]);
        internal static LinkReport Inspect(string fullKey,string combatKey,bool refresh=false){
            Reads++;
            if(!refresh || fullKey!="Ctrl+F8" || combatKey!="F9")throw new Exception("stale key report");
            if(Fail)throw new InvalidOperationException();
            return Report;
        }
    }
    internal sealed partial class Bridge {
        readonly string[] Keys=["Ctrl+F8","F9"];
        Bridge Stats=>this;
        internal int Errors;
        void Issue(string label,Exception e)=>Errors++;
    }
}
