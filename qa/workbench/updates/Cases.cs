using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PrismHUD;
public static class ReleaseTests
{
    sealed class Reply(HttpStatusCode code,byte[] body):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel){
            if(message.Method!=HttpMethod.Get || message.Content!=null || message.Headers.Authorization!=null ||
               message.Headers.Contains("Cookie") || message.RequestUri.ToString()!=
               "https://api.github.com/repos/qihaolu8-maker/PrismHUD/releases/latest")throw new Exception("unexpected request");
            return Task.FromResult(new HttpResponseMessage(code){Content=new ByteArrayContent(body)});
        }
    }

    public static int Run(){
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        var local=new Version(3,14,0);
        string Body(string tag)=>"""
        {"tag_name":"TAG","draft":false,"prerelease":false,"html_url":"ROOT/tag/TAG","assets":[
          {"name":"SHA256SUMS.txt"},{"name":"PrismHUD-TAG.zip","state":"uploaded","size":120,
          "browser_download_url":"ROOT/download/TAG/PrismHUD-TAG.zip"}]}
        """.Replace("ROOT",ReleaseFeed.Project).Replace("TAG",tag);
        ReleaseState Parse(string text)=>ReleaseFeed.Parse(Encoding.UTF8.GetBytes(text),local).State;
        string good=Body("v3.14.1");
        Check(Parse(good)==ReleaseState.Newer,"patch");
        Check(Parse(Body("v3.100.0"))==ReleaseState.Newer,"numeric comparison");
        Check(Parse(Body("v3.14.0"))==ReleaseState.Current,"current");
        Check(Parse(Body("v3.9.1"))==ReleaseState.Ahead,"no accidental downgrade");
        foreach(var tag in new[]{"3.15.0","v3.15","v3.015.0","v3.15.0-rc1","v1.2.3.4","v4.0.0/path","v3.0.0?x"})
            Check(Parse(Body(tag))==ReleaseState.Unverified,"tag "+tag);
        foreach(var sample in new[]{"null","{","[]","{}",good.Replace("false","true"),good.Replace("uploaded","open"),
            good.Replace("github.com","other.invalid"),good.Replace("120","0"),good.Replace("120","null"),
            good.Replace("/download/","/redirect/"),good.Replace(".zip",".exe")})
            Check(Parse(sample)==ReleaseState.Unverified,"reject untrusted payload");
        Check(ReleaseFeed.Parse(new byte[524289],local).State==ReleaseState.Unverified,"large");
        ReleaseStatus Get(int code,byte[] bytes)=>ReleaseFeed.Request(local,new Reply((HttpStatusCode)code,bytes)).GetAwaiter().GetResult();
        Check(Get(200,Encoding.UTF8.GetBytes(good)).State==ReleaseState.Newer,"offline transport");
        Check(Get(403,[]).State==ReleaseState.Limited && Get(429,[]).State==ReleaseState.Limited,"rate limit");
        Check(Get(502,[]).State==ReleaseState.Offline && Get(302,[]).State==ReleaseState.Offline,"server and redirect");
        Check(Get(200,new byte[524289]).State==ReleaseState.Offline,"transport size cap");
        var response=new TaskCompletionSource<ReleaseStatus>();
        var feed=new ReleaseFeed(new Version(3,14,0,0),()=>response.Task);
        Check(feed.State==ReleaseState.Idle && feed.Local=="v3.14.0","no initial contact");
        Check(feed.Start(0)&&feed.State==ReleaseState.Checking&&!feed.Start(20000),"one in flight");
        response.SetResult(ReleaseFeed.Parse(Encoding.UTF8.GetBytes(good),local));
        Check(SpinWait.SpinUntil(()=>{feed.Poll();return feed.State==ReleaseState.Newer;},2000),"completion");
        Check(feed.LatestPage==ReleaseFeed.Project+"/tag/v3.14.1" && feed.CurrentPage.EndsWith("/v3.14.0"),"safe pages");
        Check(!feed.Start(14500)&&feed.Cooldown(14500)==1&&feed.Start(15000),"cooldown");
        return n;
    }
}
