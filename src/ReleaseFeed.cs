using System;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PrismHUD;

internal enum ReleaseState { Idle, Checking, Current, Newer, Ahead, Offline, Limited, Unverified }
internal readonly record struct ReleaseStatus(ReleaseState State,string Tag="");

// The host receives no game objects, credentials, install location or save
// data. Only the explicit Check button creates a task. No update is executed.
internal sealed class ReleaseFeed
{
    internal const string Project="https://github.com/qihaolu8-maker/PrismHUD/releases";
    const string Endpoint="https://api.github.com/repos/qihaolu8-maker/PrismHUD/releases/latest";
    const int MaxBytes=524288;
    readonly Version current;
    readonly Func<Task<ReleaseStatus>> fetch;
    Task<ReleaseStatus> pending;
    ulong retry;
    internal ReleaseStatus Status {get;private set;}
    internal ReleaseState State=>Status.State;
    internal string Local=>"v"+current;
    internal string CurrentPage=>Project+"/tag/"+Local;
    internal string LatestPage=>Project+(string.IsNullOrEmpty(Status.Tag)?"/latest":"/tag/"+Status.Tag);

    internal ReleaseFeed(Version version=null,Func<Task<ReleaseStatus>> request=null){
        var installed=version??typeof(ReleaseFeed).Assembly.GetName().Version;
        current=new Version(installed.Major,installed.Minor,installed.Build);
        fetch=request??(()=>Request(current));
    }
    internal bool Start(ulong now){
        if(pending!=null || now<retry)return false;
        retry=now+15000;
        Status=new(ReleaseState.Checking);
        pending=Task.Run(fetch);
        return true;
    }
    internal void Poll(){
        if(pending is not {IsCompleted:true} task)return;
        pending=null;
        if(task.IsCompletedSuccessfully)Status=task.Result;
        else{
            _=task.Exception;
            Status=new(ReleaseState.Offline);
        }
    }
    internal int Cooldown(ulong now)=>now>=retry?0:(int)((retry-now+999)/1000);

    internal static async Task<ReleaseStatus> Request(Version local,HttpMessageHandler testHandler=null){
        try{
            using var http=new HttpClient(testHandler??new HttpClientHandler{
                AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
            }){Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=MaxBytes};
            http.DefaultRequestHeaders.UserAgent.ParseAdd("PrismHUD-ReleaseCheck");
            using var result=await http.GetAsync(Endpoint).ConfigureAwait(false);
            if((int)result.StatusCode is 403 or 429)return new(ReleaseState.Limited);
            if((int)result.StatusCode!=200)return new(ReleaseState.Offline);
            var bytes=await result.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            return Parse(bytes,local);
        }catch(Exception e) when(e is HttpRequestException or OperationCanceledException or System.IO.IOException){
            return new(ReleaseState.Offline);
        }
    }

    internal static ReleaseStatus Parse(byte[] bytes,Version local){
        var bad=new ReleaseStatus(ReleaseState.Unverified);
        if(bytes==null || bytes.Length==0 || bytes.Length>MaxBytes)return bad;
        try{
            using var json=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=24});
            var root=json.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return bad;
            static bool Has(JsonElement o,string name,JsonValueKind kind)=>o.TryGetProperty(name,out var v)&&v.ValueKind==kind;
            static string Read(JsonElement o,string name)=>o.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
            var tag=Read(root,"tag_name");
            if(tag==null || tag.Length>24 || !Regex.IsMatch(tag,@"\Av(0|[1-9]\d{0,5})(\.(0|[1-9]\d{0,5})){2}\z") ||
               !Version.TryParse(tag[1..],out var remote) || "v"+remote!=tag ||
               !Has(root,"draft",JsonValueKind.False) || !Has(root,"prerelease",JsonValueKind.False) ||
               Read(root,"html_url")!=Project+"/tag/"+tag || !Has(root,"assets",JsonValueKind.Array))return bad;
            var file="PrismHUD-"+tag+".zip";
            bool found=false;
            foreach(var asset in root.GetProperty("assets").EnumerateArray()){
                if(asset.ValueKind!=JsonValueKind.Object)return bad;
                if(Read(asset,"name")!=file)continue;
                if(found || Read(asset,"state")!="uploaded" || !Has(asset,"size",JsonValueKind.Number) ||
                   !asset.GetProperty("size").TryGetInt64(out long size) || size<=0 ||
                   Read(asset,"browser_download_url")!=Project+"/download/"+tag+"/"+file)return bad;
                found=true;
            }
            return !found?bad:new(remote>local?ReleaseState.Newer:remote==local?ReleaseState.Current:ReleaseState.Ahead,tag);
        }catch(JsonException){return bad;}
    }
}
