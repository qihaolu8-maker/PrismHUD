using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace PrismHUD;

internal sealed partial class Bridge
{
    readonly CatalogBaseline modBaseline=new();
    ModCatalog cachedCatalog;
    ulong catalogAt;
    Assembly observedExtras;

    // Main-thread only. Do not enumerate files, load assemblies, call mod
    // initializers, consult Workshop or start update checks from this page.
    internal ModCatalog ReadModCatalog(bool refresh=false)
    {
        ulong now=Time.GetTicksMsec();
        if(!refresh && cachedCatalog!=null && now>=catalogAt && now-catalogAt<1000)return cachedCatalog;
        catalogAt=now;
        try{
            if(ModManager.State!=ModManagerState.Initialized)
                return cachedCatalog=new("模组列表尚未就绪",[],[]);
            // The game filters out disabled, failed and merely discovered mods.
            var mods=ModManager.GetLoadedMods().ToArray();
            var duplicate=mods.Select(m=>m.manifest?.id?.Trim()).Where(id=>!string.IsNullOrEmpty(id))
                .GroupBy(id=>id,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1)
                .Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var loaded=new HashSet<Assembly>(AppDomain.CurrentDomain.GetAssemblies(),ReferenceEqualityComparer.Instance);
            Assembly currentExtras=null;
            try{
                var extra=loaded.Where(a=>!a.IsDynamic && a.GetName().Name=="BetterExperience").Take(2).ToArray();
                if(extra.Length==1)currentExtras=extra[0];
            }catch(Exception e){Stats.Issue("附魔接口来源未核实",e);}
            if(refresh || !ReferenceEquals(observedExtras,currentExtras)){
                observedExtras=currentExtras;
                ModFacts.RecheckExtras();
            }
            var owners=new Dictionary<Assembly,Mod>(ReferenceEqualityComparer.Instance);
            foreach(var m in mods){
                if(m.assemblies==null)continue;
                foreach(var module in m.assemblies){
                    if(module!=null && !owners.TryAdd(module,m) && !ReferenceEquals(owners[module],m))
                        owners[module]=null;
                }
            }
            // Bind the MVID and key diagnostics from the same sampling pass.
            // A matching display name or manifest ID alone is not an interface.
            LinkReport links=null;
            try{links=LinkHealth.Inspect(Keys[0],Keys[1],true);}
            catch(Exception e){Stats.Issue("联动接口暂不可核对",e);}
            var rows=new ModRow[mods.Length];
            for(int i=0;i<rows.Length;i++)
                rows[i]=ReadCatalogRow(mods[i],duplicate,loaded,owners,links);
            return cachedCatalog=CatalogBaseline.Snapshot(rows,links?.Conflicts??[]);
        }catch(Exception e){
            Stats.Issue("模组目录暂不可用",e);
            return cachedCatalog=new("读取失败 · 请重新核对",[],[]);
        }
    }

    // Normalize only displayed text. Never use a truncated ID as a key.
    static string CatalogText(string text)
    {
        if(string.IsNullOrWhiteSpace(text))return "";
        if(text.Length>128)text=text[..(char.IsHighSurrogate(text[127])?127:128)]+"…";
        return new string(text.Where(c=>!char.IsControl(c) &&
            char.GetUnicodeCategory(c)!=UnicodeCategory.Format).ToArray()).Trim();
    }

    ModRow ReadCatalogRow(Mod mod,HashSet<string> duplicate,HashSet<Assembly> loaded,
        Dictionary<Assembly,Mod> owners,LinkReport links)
    {
        var manifest=mod.manifest;
        string id=CatalogText(manifest?.id),name=CatalogText(manifest?.name),version=CatalogText(manifest?.version);
        if(name.Length==0)name=id.Length==0?"未命名模组":id;
        ModRow Row(string status,string detail,bool problem=true,bool verified=false)=>
            new(id,name,version.Length==0?"—":version,status,detail,problem,false){Verified=verified};
        if(id.Length==0 || version.Length==0 || manifest.id.Trim()!=id || manifest.version.Trim()!=version ||
           id.Length>128 || version.Length>128)
            return Row("信息不全","未取得可靠的清单标识和版本，不做版本比较。");
        if(duplicate.Contains(id))return Row("重复标识","有多个加载项使用同一标识，无法确认对应关系。");

        try{
            if(mod.assemblies==null)return Row("未验证","未取得程序集关联。");
            var builds=new List<string>();
            string link=null;
            bool extraApi=false;
            bool self=false;
            var seen=new HashSet<Assembly>(ReferenceEqualityComparer.Instance);
            foreach(var module in mod.assemblies){
                if(module==null || !loaded.Contains(module) || module.IsDynamic)
                    return Row("未验证","挂接程序集与当前进程不一致。");
                if(!seen.Add(module))continue;
                Guid build=module.ManifestModule.ModuleVersionId;
                if(build==Guid.Empty)return Row("未验证","无法识别当前程序集版本。");
                builds.Add(build.ToString("N"));
                self|=ReferenceEquals(module,typeof(Bridge).Assembly);
                string match=module.GetName().Name switch{
                    "AlphaDefectAdvisor"=>"AlphaDefectAdvisor","DamageMeter"=>"Skada",
                    "SpeedX"=>"SpeedX","QuickRestart"=>"QuickRestart","BetterExperience"=>"BetterExperience",_=>null};
                if(match==null)continue;
                if(!ReferenceEquals(owners[module],mod))
                    return Row("关联不明","有多个加载项关联同一联动程序集。");
                if(link!=null)return Row("关联不明","包含多个已知联动程序集，需逐项核对。");
                link=match;
                if(match=="BetterExperience")
                    extraApi=ReferenceEquals(module,observedExtras) && ModFacts.HasExtraInterface(module);
            }
            if(manifest.hasDll && builds.Count==0)return Row("未验证","未找到与此清单对应的已加载程序集。");
            ModRow current;
            if(self){
                if(link!=null || !ReferenceEquals(owners[typeof(Bridge).Assembly],mod))
                    return Row("关联不明","棱镜程序集与清单没有一一对应。");
                string actual=typeof(Bridge).Assembly.GetName().Version?.ToString(3);
                current=version==actual?Row("本模组","当前运行的棱镜组件。",false):
                    Row("版本不符","当前棱镜程序集版本与清单不同。");
            }else if(link=="BetterExperience"){
                current=extraApi?Row("接口匹配","已核对额外附魔读取接口 · 不代表所有功能均已启用",false,true):
                    Row("未验证","附魔读取接口或程序集版本未核实");
            }else if(link==null){
                current=Row("未验证",builds.Count==0?"资源模组 · 无可核对的程序集":
                    "没有对应的联动检测规则，不代表不兼容。",false);
            }else if(links?.Rows.SingleOrDefault(x=>x.Name==link) is LinkRow row && row.Name==link){
                bool verified=row.Status is "接口匹配" or "按键冲突";
                string detail=verified?$"{link} · 快捷键 {row.Keys}":$"{link} · 接口或构建版本未核对";
                current=Row(row.Status,detail,row.Problem||!verified,verified);
            }else current=Row("未验证","联动信息不可用，请重新核对。");
            builds.Sort(StringComparer.Ordinal);
            return modBaseline.Compare(current,string.Join("/",builds));
        }catch(Exception e){
            Stats.Issue("模组信息暂不可用",e);
            return Row("未验证","此项元数据无法读取。");
        }
    }
}
