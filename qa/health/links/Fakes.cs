#pragma warning disable CS0649,CS0169
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace Godot {
    public enum Key {None,F7,F8,F9,F10,F11,F12,Space,R,Unknown}
    static class OS {
        public static string GetKeycodeString(Key k)=>k.ToString();
    }
    static class Time {
        internal static ulong Now;
        public static ulong GetTicksMsec()=>Now;
    }
    class InputEvent {}
    class Panel {}
    class Control {}
    class CanvasLayer {}
}
namespace PrismHUD {
    static class AppDomain {
        internal static class CurrentDomain {
            public static Assembly[] Loaded;
            public static int Reads;
            public static Assembly[] GetAssemblies(){Reads++;return Loaded;}
        }
    }
    static class PlayableEnergy {
        internal static readonly Guid Adapter=new("94549245-72d1-4266-9a06-84e5ac784ddf");
    }
    sealed class FakeAssembly(string name,Guid expected):Assembly {
        sealed class Manifest(Guid mvid):Module {
            public override Guid ModuleVersionId=>mvid;
        }
        public bool Dynamic;
        public string Missing,Incomplete;
        public Guid Id=expected;
        public int TypesRead;
        public override bool IsDynamic=>Dynamic;
        public override AssemblyName GetName()=>new(name);
        public override Module ManifestModule=>new Manifest(Id);
        public override Type GetType(string type,bool required,bool ignoreCase){
            TypesRead++;
            if(type==Missing)throw new TypeLoadException();
            if(type==Incomplete)return typeof(object);
            return typeof(FakeAssembly).Assembly.GetType(type,required,ignoreCase);
        }
    }
    static class Writes {
        internal static int Count;
        internal static Exception Forbidden(){Count++;return new Exception("unexpected access");}
    }
}
namespace AlphaDefectAdvisor {
    static class AdvisorSettings {
        public static int FullRunHotkey=>throw PrismHUD.Writes.Forbidden();
        public static int CombatHotkey=>throw PrismHUD.Writes.Forbidden();
    }
    class Controller {
        void OnInput(InputEvent e)=>throw PrismHUD.Writes.Forbidden();
    }
}
namespace DamageMeter.Scripts {
    static class DamageMeterSettings {
        public static bool CompactMode=>throw PrismHUD.Writes.Forbidden();
        public static bool UiEnabled=>throw PrismHUD.Writes.Forbidden();
    }
    static class DamageMeterUI {
        static List<DamageMeter.Networking.LogicalClient> treeProfilers;
    }
    static class InputHandler {
        internal static Key ToggleKey,RecoverWindowsKey;
    }
}
namespace DamageMeter.Networking {
    class LogicalClient { Panel joinedClient; }
}
namespace QuickRestart.QuickRestartCode {
    static class Config {
        public static int HoldDur {get;set;}=2000;
        public static Key RestartKey {get;set;}=Key.R;
    }
    static class Keybind {public static bool IsHolding,Triggered;}
    static class Restarter {
        static bool _isRestarting;
        public static bool CanRestart()=>throw PrismHUD.Writes.Forbidden();
        public static Task RestartRoomAsync()=>throw PrismHUD.Writes.Forbidden();
    }
}
namespace SpeedX.Scripts {
    class TurboMenu:CanvasLayer {
        static TurboMenu Instance=>throw PrismHUD.Writes.Forbidden();
        bool _isOpen;
        Control _root;
        void Toggle()=>throw PrismHUD.Writes.Forbidden();
    }
    static class TurboSettings {
        public static bool TurboEnabled=>throw PrismHUD.Writes.Forbidden();
        public static float SpeedMultiplier=>throw PrismHUD.Writes.Forbidden();
        public static Key MenuKey {get;set;}=Key.F9;
        public static Key SpeedDirectKey {get;set;}
        public static Key HitStopDirectKey {get;set;}
        public static Key AutoEndDirectKey {get;set;}
        public static bool QuickPlayEnabled {get;set;}
        internal static bool Fail;
        internal static int Reads;
        public static Key QuickPlayKey {
            get{Reads++;return Fail?throw new InvalidOperationException():Key.Space;}
        }
    }
}
