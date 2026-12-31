#pragma warning disable CS0649
using System;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace Godot {
    public enum Key {None,F9,F10,Unknown}
    static class OS {public static string GetKeycodeString(Key key)=>key.ToString();}
    static class GodotObject {public static bool IsInstanceValid(Node n)=>n!=null && n.Valid;}
    class Node {
        static ulong last;
        readonly ulong id=++last;
        public bool Valid=true,Inside=true,Queued;
        public Node Parent;
        public ulong GetInstanceId()=>id;
        public bool IsInsideTree()=>Inside;
        public bool IsQueuedForDeletion()=>Queued;
        public bool IsAncestorOf(Node c)=>c.Parent==this;
    }
    class CanvasLayer:Node {}
    class Control:Node {
        public bool Visible;
        public bool IsVisibleInTree()=>Visible;
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    enum NetGameType { Singleplayer,Host,Client,Replay }
    class Service { public NetGameType Type;public bool IsGameLoading; }
}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public Service NetService=new();
        public bool IsGameOver;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.CommonUi {
    class NModalContainer {
        public static NModalContainer Instance=new();
        public object OpenModal;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {
    class ActiveScreenContext {
        public static ActiveScreenContext Instance=new();
        public Node Current=new();
        public object GetCurrentScreen()=>Current;
    }
}
namespace Sts2Headless {
    class RunSession {
        public static RunSession State=new();
        public System.Collections.Generic.List<int> Players=[0];
        public object CurrentRoom=new();
    }
}
namespace SpeedX.Scripts {
    static class TurboSettings {
        internal static bool Enabled=true,Fail;
        internal static float Multiplier=3f;
        internal static Key Shortcut=Key.F10;
        public static bool TurboEnabled=>!Fail?Enabled:throw new InvalidOperationException();
        public static float SpeedMultiplier=>Multiplier;
        public static Key MenuKey=>Shortcut;
    }
    class TurboMenu:CanvasLayer {
        internal static TurboMenu Instance {get;set;}=new();
        bool _isOpen;
        Control _root;
        internal bool Fail,Ignore;
        internal int Calls;
        internal Control Root=>_root;
        internal void Replace()=>_root=new(){Parent=this};
        internal TurboMenu()=>Replace();
        internal void OpenFlag(bool flag)=>_isOpen=flag;
        internal void Toggle(){
            Calls++;
            if(Fail)throw new InvalidOperationException();
            if(!Ignore)_root.Visible=_isOpen=!_isOpen;
        }
    }
}
namespace PrismHUD {
    class Guard {public bool Waiting;}
    static class PilotGuard {
        public static Guard Confirmation=new();
        public static bool Moving,InSettings,Failed;
    }
    class Bridge {
        public bool Solo=true,Driving,NativeRequired,SaveProblem;
        public int Errors;
        public Bridge Stats=>this;
        public void Issue(string context,Exception ex)=>Errors++;
    }
    // Stub discovery, keeping the production metadata check and real reflection
    // on TurboMenu/TurboSettings. No source replacement or assembly loading.
    class AppDomain {
        public static AppDomain CurrentDomain=new();
        public AppDomain[] Modules=[];
        public bool IsDynamic;
        public AppDomain[] GetAssemblies()=>Modules;
        public AppDomain GetName()=>this;
        public string Name="SpeedX";
        public AppDomain ManifestModule=>this;
        public Guid ModuleVersionId=new("86d3198a-1ebd-42da-ad84-1f66c7094376");
        public string Missing;
        public Type GetType(string name)=>Missing==name?null:typeof(AppDomain).Assembly.GetType(name);
    }
}
