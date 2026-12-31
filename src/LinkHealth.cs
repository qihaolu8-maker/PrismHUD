using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace PrismHUD;

internal readonly record struct LinkRow(string Name,string Status,string Keys,bool Problem);
internal sealed record LinkReport(LinkRow[] Rows,string[] Conflicts);

// Inspect only assemblies already in this process. A known interface does not
// mean the current room permits an action. Never call a toggle or restart here.
internal static class LinkHealth
{
    const BindingFlags Settings=BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly;
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.DeclaredOnly;
    const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly;
    static readonly Guid Skada=new("b99bb4d7-0da8-41bd-9423-8415bf115224");
    static readonly Guid Turbo=new("86d3198a-1ebd-42da-ad84-1f66c7094376");
    static readonly Guid Restart=new("726d9381-e101-4663-82cf-2131b6ec3fdb");
    static LinkReport cached;
    static ulong checkedAt;

    static PropertyInfo Property<T>(Type type,string name){
        var prop=type.GetProperty(name,Settings);
        return prop?.PropertyType==typeof(T) && prop.GetMethod?.IsPublic==true?prop:
            throw new MissingMemberException(type.Name,name);
    }
    static string Label(Key key)=>key is Key.None or Key.Unknown?"":OS.GetKeycodeString(key);
    static string Setting(Type type,string name)=>Label((Key)Property<Key>(type,name).GetValue(null));

    readonly record struct Binding(string Action,string Key);

    static Binding[] AdvisorKeys(Assembly mod,string full,string combat)
    {
        var settings=mod.GetType("AlphaDefectAdvisor.AdvisorSettings",true);
        Property<int>(settings,"FullRunHotkey");
        Property<int>(settings,"CombatHotkey");
        if(mod.GetType("AlphaDefectAdvisor.Controller",true).GetMethod("OnInput",Instance,null,
            new[]{typeof(InputEvent)},null)?.ReturnType!=typeof(void))throw new MissingMethodException("OnInput");
        // The bridge already resolves actual custom chords, including modifiers.
        return [new("全程接管",full),new("战斗接管",combat)];
    }

    static Binding[] MeterKeys(Assembly mod)
    {
        var settings=mod.GetType("DamageMeter.Scripts.DamageMeterSettings",true);
        Property<bool>(settings,"CompactMode");
        Property<bool>(settings,"UiEnabled");
        var list=mod.GetType("DamageMeter.Scripts.DamageMeterUI",true).GetField("treeProfilers",Hidden);
        var panel=mod.GetType("DamageMeter.Networking.LogicalClient",true).GetField("joinedClient",Instance);
        if(!typeof(IList).IsAssignableFrom(list?.FieldType) || panel?.FieldType!=typeof(Panel))
            throw new MissingFieldException("Skada");
        var input=mod.GetType("DamageMeter.Scripts.InputHandler",true);
        string Read(string name)=>input.GetField(name,Hidden)?.GetValue(null) is Key key?
            Label(key):throw new MissingFieldException(name);
        return [new("Skada 显示",Read("ToggleKey")),new("Skada 找回",Read("RecoverWindowsKey"))];
    }

    static Binding[] SpeedKeys(Assembly mod)
    {
        var menu=mod.GetType("SpeedX.Scripts.TurboMenu",true);
        if(!typeof(CanvasLayer).IsAssignableFrom(menu) ||
           menu.GetProperty("Instance",Hidden)?.PropertyType!=menu ||
           menu.GetField("_root",Instance)?.FieldType!=typeof(Control) ||
           menu.GetField("_isOpen",Instance)?.FieldType!=typeof(bool) ||
           menu.GetMethod("Toggle",Instance,null,Type.EmptyTypes,null)?.ReturnType!=typeof(void))
            throw new MissingMemberException("TurboMenu");
        var settings=mod.GetType("SpeedX.Scripts.TurboSettings",true);
        Property<float>(settings,"SpeedMultiplier");
        Property<bool>(settings,"TurboEnabled");
        var quickKey=Property<Key>(settings,"QuickPlayKey");
        bool quick=(bool)Property<bool>(settings,"QuickPlayEnabled").GetValue(null);
        return [new("加速菜单",Setting(settings,"MenuKey")),new("速度切换",Setting(settings,"SpeedDirectKey")),
            new("顿帧切换",Setting(settings,"HitStopDirectKey")),new("自动结束",Setting(settings,"AutoEndDirectKey")),
            new("快速出牌",quick?Label((Key)quickKey.GetValue(null)):"")];
    }

    static Binding[] RestartKeys(Assembly mod)
    {
        const string path="QuickRestart.QuickRestartCode.";
        var restarter=mod.GetType(path+"Restarter",true);
        var input=mod.GetType(path+"Keybind",true);
        if(restarter.GetMethod("CanRestart",Settings,null,Type.EmptyTypes,null)?.ReturnType!=typeof(bool) ||
           restarter.GetMethod("RestartRoomAsync",Settings,null,Type.EmptyTypes,null)?.ReturnType!=typeof(Task) ||
           restarter.GetField("_isRestarting",Hidden)?.FieldType!=typeof(bool) ||
           input.GetField("IsHolding",Settings)?.FieldType!=typeof(bool) ||
           input.GetField("Triggered",Settings)?.FieldType!=typeof(bool))
            throw new MissingMemberException("QuickRestart");
        var config=mod.GetType(path+"Config",true);
        var key=Property<Key>(config,"RestartKey");
        int ms=(int)Property<int>(config,"HoldDur").GetValue(null);
        return [new("重启房间",ms<0?"":Label((Key)key.GetValue(null)))];
    }

    internal static LinkReport Inspect(string fullKey,string combatKey,bool refresh=false)
    {
        ulong now=Time.GetTicksMsec();
        if(!refresh && cached!=null && now>=checkedAt && now-checkedAt<1000)return cached;
        var loaded=AppDomain.CurrentDomain.GetAssemblies().Where(a=>!a.IsDynamic)
            .ToLookup(a=>a.GetName().Name,StringComparer.Ordinal);
        var rows=new LinkRow[4];
        var keys=new List<(int Row,string Action,string Key)>();
        LinkRow Scan(int index,string module,string label,Guid expected,Func<Assembly,Binding[]> read){
            LinkRow Error(string reason)=>new(label,reason,"—",true);
            try{
                var modules=loaded[module].ToArray();
                if(modules.Length==0)return index==0?Error("未加载"):new(label,"可选未加载","—",false);
                if(modules.Length!=1)return Error("重复加载");
                var mod=modules[0];
                if(mod.ManifestModule.ModuleVersionId!=expected)return Error("版本未核对");
                var active=read(mod).Select(b=>b with{Key=b.Key?.Trim()})
                    .Where(b=>!string.IsNullOrEmpty(b.Key) && b.Key is not ("—" or "未绑定") &&
                        !b.Key.Equals("None",StringComparison.OrdinalIgnoreCase) &&
                        !b.Key.Equals("Unknown",StringComparison.OrdinalIgnoreCase)).ToArray();
                foreach(var b in active)keys.Add((index,b.Action,b.Key));
                return new(label,"接口匹配",active.Length==0?"—":string.Join(" / ",active.Select(b=>b.Key)),false);
            }catch(Exception ex) when(ex is MissingMemberException or TypeLoadException){return Error("接口不符");}
            catch(Exception){return Error("读取异常");}
        }
        rows[0]=Scan(0,"AlphaDefectAdvisor","AlphaDefectAdvisor",PlayableEnergy.Adapter,a=>AdvisorKeys(a,fullKey,combatKey));
        rows[1]=Scan(1,"DamageMeter","Skada",Skada,MeterKeys);
        rows[2]=Scan(2,"SpeedX","SpeedX",Turbo,SpeedKeys);
        rows[3]=Scan(3,"QuickRestart","QuickRestart",Restart,RestartKeys);
        var conflicts=new List<string>();
        foreach(var set in keys.GroupBy(k=>k.Key,StringComparer.OrdinalIgnoreCase)){
            if(set.Count()<2)continue;
            conflicts.Add(set.Key+"："+string.Join(" / ",set.Select(k=>k.Action)));
            foreach(var action in set)rows[action.Row]=rows[action.Row] with{Problem=true,Status="按键冲突"};
        }
        checkedAt=now;
        return cached=new(rows,conflicts.ToArray());
    }
}
