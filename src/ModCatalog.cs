using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

internal sealed record ModRow(string Id,string Name,string Version,string Status,string Detail,
    bool Problem,bool Changed)
{
    internal bool Verified {get;init;}
}

internal sealed record ModCatalog(string Summary,ModRow[] Rows,string[] Conflicts);

// The first unambiguous observation of each ID is the reference for this
// session only. Keep value data, never Mod objects, assemblies, paths or users.
internal sealed class CatalogBaseline
{
    readonly Dictionary<string,(string Version,string Build)> first=new(StringComparer.OrdinalIgnoreCase);

    internal ModRow Compare(ModRow current,string build)
    {
        if(!first.TryGetValue(current.Id,out var prior)){
            first.Add(current.Id,(current.Version,build));
            return current;
        }
        if(prior.Version==current.Version && prior.Build==build)return current;
        string change=prior.Version==current.Version?"版本号相同，程序集已变化":
            $"{prior.Version} → {current.Version}";
        return current with{Changed=true,Problem=true,Verified=false,Status="版本变化",
            Detail=$"与本次会话首次核对相比：{change} · {current.Status} · {current.Detail}"};
    }

    internal static ModCatalog Snapshot(ModRow[] rows,string[] conflicts)
    {
        int changed=rows.Count(r=>r.Changed),verified=rows.Count(r=>r.Verified);
        string summary=$"已加载 {rows.Length} · 接口已核对 {verified} · 变化 {changed}";
        return new(summary,rows,conflicts);
    }
}
