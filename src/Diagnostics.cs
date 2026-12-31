using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// No game state is accessed on background threads. Only durations, not frames
// or account/save data, are kept in memory for the current session.
internal sealed class Diagnostics
{
    static Diagnostics active;
    readonly Bridge bridge;
    readonly string modelRoot;
    readonly Queue<string> events=new();
    static long recentMs=-1;
    ulong refreshAt,learningUntil;
    string lastIssue="",learning="";
    Task<string> modelCheck;
    object latest;
    public bool ReviewConnected,LatencyConnected,Worker,Loaded,SaveProblem;
    public int UnknownCount,Compared,Agreed;
    public string LearnNote => Time.GetTicksMsec()<learningUntil?learning:"";
    public string LastLesson=>learning;
    public string LastIssue=>lastIssue;
    public string[] Recent => events.Reverse().Take(4).ToArray();
    public string Latency => !LatencyConnected||Interlocked.Read(ref recentMs)<0?"未采集":$"{Interlocked.Read(ref recentMs)} ms";
    public bool Checking=>modelCheck!=null && !modelCheck.IsCompleted;
    public string ModelStatus => modelCheck==null?"点击核验":Checking?"正在读取…":
        modelCheck.IsCompletedSuccessfully?modelCheck.Result:"读取失败";
    public bool BadModels => modelCheck!=null && !Checking && ModelStatus!="6 / 6 一致";

    public Diagnostics(Bridge b,string folder)
    {
        bridge=b;modelRoot=Path.Combine(folder,"spirenet","models");
        active=this;
    }

    public void Bind(Harmony hooks,Func<string,string,MethodInfo> target)
    {
        HarmonyMethod Patch(string method)=>new(typeof(Diagnostics),method);
        try
        {
            hooks.Patch(target("ClockedWorker","Infer"),prefix:Patch(nameof(Start)),postfix:Patch(nameof(Finish)));
            LatencyConnected=true;
        }
        catch(Exception e){Issue("响应计时",e);}
        try
        {
            hooks.Patch(target("RunReview","Append"),postfix:Patch(nameof(Lesson)));
            ReviewConnected=true;
        }
        catch(Exception e){Issue("学习记录",e);}
    }

    static void Start(out long __state)=>__state=Stopwatch.GetTimestamp();
    static void Finish(long __state,Task __result)
    {
        if(__result==null)return;
        _=__result.ContinueWith(done=>{
            if(done.IsCompletedSuccessfully)
                Interlocked.Exchange(ref recentMs,(long)Math.Ceiling(Stopwatch.GetElapsedTime(__state).TotalMilliseconds));
        },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }
    static void Lesson(object __1)
    {
        if(active==null || !active.bridge.Solo)return;
        try{active.Record(__1);}
        catch(Exception e){active.Issue("学习记录",e);}
    }
    void Record(object review)
    {
        object Read(object o,string key)=>bridge.Value(o,key);
        if(ReferenceEquals(latest,review) || !(bool)Read(review,"Scored"))return;
        latest=review;
        var options=(Array)Read(review,"Options");
        int selected=(int)Read(review,"Selected");
        if(options.Length<2||selected<0||selected>=options.Length)return;
        var scores=options.Cast<object>().Select(o=>(double)Read(o,"Score")).ToArray();
        if(scores.Any(x=>!double.IsFinite(x)||x<0))return;
        var best=Array.IndexOf(scores,scores.Max());
        string NameAt(int i)=>Bridge.Clean((string)Read(options.GetValue(i),"Name"));
        bool match=Math.Abs(scores[best]-scores[selected])<1e-8;
        bool auto=(bool)Read(review,"Auto");
        bridge.Book.Track(new ReviewPick((int)Read(review,"Floor"),auto,NameAt(selected),NameAt(best),
            scores[selected],scores[best],selected==best));
        if(auto || bridge.Policy.Mode!=Preset.Learn)return;
        Compared++;
        if(match)Agreed++;
        learning=match?"选择一致 · "+NameAt(best):$"你选 {NameAt(selected)} ｜ AI {NameAt(best)}";
        learningUntil=Time.GetTicksMsec()+11000;
        Log(learning);
    }
    public void ResetRun()
    {
        latest=null;learning="";learningUntil=0;
        Agreed=Compared=UnknownCount=0;
        Interlocked.Exchange(ref recentMs,-1);
    }
    public void Log(string text)
    {
        if(events.Count==5)events.Dequeue();
        events.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+text);
    }
    public void Issue(string area,Exception ex)
    {
        var problem=area+" · "+ex.GetBaseException().GetType().Name;
        if(problem!=lastIssue){Log(problem);GD.PushWarning("[PrismHUD] "+problem);}
        lastIssue=problem;
    }

    public void Poll(ulong now)
    {
        if(now<refreshAt)return;
        refreshAt=now+900;
        try{
            var worker=bridge.Value(bridge.Controller,"worker");
            var proc=bridge.Value(worker,"process") as Process;
            Worker=proc!=null && !proc.HasExited;
            Loaded=Worker && bridge.Value(worker,"loaded")!=null;
            SaveProblem=(bool)bridge.Value(bridge.Controller,"unsafeSave");
        }
        catch(Exception e){Worker=Loaded=false;Issue("进程状态",e);}
    }
    public void VerifyModels()
    {
        if(Checking)return;
        modelCheck=Task.Run(()=>Verify(modelRoot));
    }
    internal static string Verify(string directory)
    {
        const string expected="367670BCD5AAA618B5BEAC629371E73D4E0E968B104F8DA86B2CFA68C5C4F448";
        if(!Directory.Exists(directory) || (File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)return "目录异常";
        byte[] manifest=File.ReadAllBytes(Path.Combine(directory,"SHA256SUMS"));
        if(Convert.ToHexString(SHA256.HashData(manifest))!=expected)return "清单不符";
        int count=0;
        foreach(string row in System.Text.Encoding.ASCII.GetString(manifest).Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair=row.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(pair.Length!=2||Path.GetFileName(pair[1])!=pair[1])return "清单异常";
            string path=Path.Combine(directory,pair[1]);
            if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
            using var input=new FileStream(path,FileMode.Open,System.IO.FileAccess.Read,FileShare.Read,128*1024,FileOptions.SequentialScan);
            if(Convert.ToHexString(SHA256.HashData(input)).Equals(pair[0],StringComparison.OrdinalIgnoreCase))count++;
        }
        return $"{count} / 6 一致";
    }
}
