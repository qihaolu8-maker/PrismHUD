using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// SpeedX 0.11.12 owns the settings, key bindings and menu. No input synthesis,
// time-scale writes or loading an optional DLL from disk.
internal sealed class SpeedPanel
{
    static readonly Guid Supported=new("86d3198a-1ebd-42da-ad84-1f66c7094376");
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
    const BindingFlags PublicStatic=BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly;
    readonly record struct Ticket(ulong Screen,ulong Menu,ulong Root);
    Ticket? shown;

    static bool Live(Node node)=>GodotObject.IsInstanceValid(node) && node.IsInsideTree() && !node.IsQueuedForDeletion();

    static SpeedStatus Inspect(Bridge b,out Ticket? ticket,out CanvasLayer menu,out MethodInfo toggle)
    {
        ticket=null;menu=null;toggle=null;
        string key="—",caption="状态不可用";
        SpeedStatus Disabled(string reason)=>new(false,caption,reason,key);
        try{
            var mod=AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a=>!a.IsDynamic && a.GetName().Name=="SpeedX");
            if(mod==null)return new(false,"未加载","需要先启用 SpeedX",key);
            if(mod.ManifestModule.ModuleVersionId!=Supported)
                return new(false,"版本未核对","请使用 SpeedX 菜单键（默认 F9）",key);
            var settings=mod.GetType("SpeedX.Scripts.TurboSettings");
            if(settings?.GetProperty("MenuKey",PublicStatic)?.GetValue(null) is not Key shortcut)
                return Disabled("无法读取菜单键，请检查 SpeedX");
            key=shortcut is Key.None or Key.Unknown?"未绑定":OS.GetKeycodeString(shortcut);
            if(string.IsNullOrWhiteSpace(key))key="—";
            if(settings.GetProperty("TurboEnabled",PublicStatic)?.GetValue(null) is not bool active ||
               settings.GetProperty("SpeedMultiplier",PublicStatic)?.GetValue(null) is not float speed ||
               !float.IsFinite(speed) || speed<=0)return Disabled("无法核实倍率，请使用菜单键");
            caption=active?"已启用 · "+speed.ToString("0.##",CultureInfo.InvariantCulture)+"×":"已关闭";
            if(!b.Solo || RunSession.State is not {Players.Count:1,CurrentRoom:not null} ||
               RunManager.Instance is not {IsGameOver:false,NetService:{Type:NetGameType.Singleplayer,IsGameLoading:false}})
                return Disabled("仅单人对局可打开");
            if(b.Driving || PilotGuard.Confirmation.Waiting)return Disabled("请先停止接管并处理确认");
            if(PilotGuard.Failed || PilotGuard.Moving || b.NativeRequired || b.Stats.SaveProblem ||
               NModalContainer.Instance?.OpenModal!=null ||
               ActiveScreenContext.Instance?.GetCurrentScreen() is not Node screen || !Live(screen))
                return Disabled("请先返回稳定的游戏界面");
            var type=mod.GetType("SpeedX.Scripts.TurboMenu");
            if(type?.GetProperty("Instance",Private|BindingFlags.Static)?.GetValue(null) is not CanvasLayer panel ||
               !Live(panel) || type.GetField("_root",Private|BindingFlags.Instance)?.GetValue(panel) is not Control root ||
               !Live(root) || !panel.IsAncestorOf(root))return Disabled("菜单未就绪，请使用菜单键");
            if(type.GetField("_isOpen",Private|BindingFlags.Instance)?.GetValue(panel) is not false ||
               root.IsVisibleInTree())return Disabled("菜单已打开或正在切换");
            toggle=type.GetMethod("Toggle",Private|BindingFlags.Instance,null,Type.EmptyTypes,null);
            if(toggle?.ReturnType!=typeof(void))return Disabled("请使用 SpeedX 菜单键");
            ticket=new(screen.GetInstanceId(),panel.GetInstanceId(),root.GetInstanceId());
            menu=panel;
            return new(true,caption,"在 SpeedX 面板调整倍速",key);
        }catch(Exception ex){
            b.Stats.Issue("读取 SpeedX 菜单",ex);
            return Disabled("请使用 SpeedX 菜单键");
        }
    }

    internal SpeedStatus Read(Bridge b)=>Inspect(b,out shown,out _,out _);

    // Toggle can close an existing menu. Never retry or invoke after a scene
    // change, and consume the click before calling into the foreign assembly.
    internal bool Open(Bridge b)
    {
        var expected=shown;
        shown=null;
        if(expected==null || PilotGuard.InSettings ||
           !Inspect(b,out var current,out var menu,out var toggle).Ready || current!=expected)return false;
        try{
            toggle.Invoke(menu,null);
            var type=menu.GetType();
            return Live(menu) && type.GetField("_isOpen",Private|BindingFlags.Instance)?.GetValue(menu) is true &&
                type.GetField("_root",Private|BindingFlags.Instance)?.GetValue(menu) is Control root &&
                Live(root) && root.GetInstanceId()==expected.Value.Root && root.IsVisibleInTree();
        }catch(Exception ex){
            b.Stats.Issue("打开 SpeedX 菜单",ex);
            return false;
        }
    }
}
