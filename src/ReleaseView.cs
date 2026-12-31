using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed partial class View
{
    readonly ReleaseFeed releaseFeed=new();
    bool browserFailed;
    void ReleasePress(int id)
    {
        if(id is 2 or 13){ShowPage(Page.Monitor);return;}
        if(id==251){releaseFeed.Start(Time.GetTicksMsec());browserFailed=false;return;}
        // Browser navigation is a separate explicit click. No arbitrary URLs
        // from the API and no loading, unpacking or running external code.
        string pageUrl=id==253?releaseFeed.CurrentPage:releaseFeed.LatestPage;
        browserFailed=OS.ShellOpen(pageUrl)!=Error.Ok;
    }

    void VersionsPage()
    {
        var state=releaseFeed.State;
        int left=releaseFeed.Cooldown(Time.GetTicksMsec());
        var color=state switch{
            ReleaseState.Newer=>Mint,ReleaseState.Unverified or ReleaseState.Offline or ReleaseState.Limited=>Amber,
            _=>Sky};
        string status=state switch{
            ReleaseState.Newer=>"发现新版本   "+releaseFeed.Status.Tag,
            ReleaseState.Current=>"已是最新正式版",
            ReleaseState.Ahead=>"本机版本较新 · 公开版 "+releaseFeed.Status.Tag,
            ReleaseState.Limited=>"GitHub 限流或拒绝访问，请稍后重试",
            ReleaseState.Offline=>"无法连接 GitHub · 仍可离线使用",
            ReleaseState.Unverified=>"无法核对正式版或安装包",
            ReleaseState.Checking=>"正在查询 GitHub…",
            _=>"尚未检查更新"};
        Text("版本与回退",18,128,W-148,19,White,heavy);
        Text("本机  "+releaseFeed.Local,W-147,128,128,15,Mint,heavy,HorizontalAlignment.Right);
        Box(new R(16,156,W-32,145),new("0C2533"),Edge,7);
        Rect(28,156,60,2,color);
        Text("PrismHUD    /    GitHub 正式版",31,182,W-62,14,Muted);
        Text(status,31,216,W-62,21,color,heavy);
        float half=(W-69)/2;
        Chip(251,new R(30,246,half,37),state==ReleaseState.Checking?"检查中…":left>0?$"{left} 秒后可重试":"检查更新",left==0,
            "只向 GitHub 查询公开发布信息，不发送存档、配置或账号。");
        Chip(252,new R(39+half,246,half,37),"打开发布页",state==ReleaseState.Newer,"用浏览器打开 GitHub，不下载或安装。");
        Text("仅点击时联网 · 不自动安装，不改动游戏文件",18,327,W-36,14,Muted);
        Box(new R(16,356,W-32,208),new("101E2D"),Edge,6);
        Text("离线回退",31,384,W-62,18,White,heavy);
        Text(releaseFeed.Local+"    →    v3.13.0",31,418,W-62,20,Amber,heavy);
        Text("在本版发布页下载独立回退工具，退出游戏后运行。",31,452,W-62,15,White);
        Text("确认游戏位置后，先备份当前模组，再恢复旧版。",31,480,W-62,15,Muted);
        Chip(253,new R(30,506,W-60,38),"查看本版回退工具  ·  GitHub",false,
            "仅打开本版发布页。工具单独下载，游戏运行时不能回退。");
        Text(browserFailed?"无法打开浏览器，请手动访问项目发布页。":"qihaolu8-maker / PrismHUD",18,591,W-36,14,
            browserFailed?Amber:Muted,sans,HorizontalAlignment.Center);
    }
}
