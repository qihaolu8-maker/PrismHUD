using System;
using System.Globalization;

namespace PrismHUD;

internal enum PilotLevel { Ready, Info, Wait, Review, Stop }
internal sealed record PilotCheck(string Label,string Detail,string Next,PilotLevel Level);
internal enum PilotSession { Missing, Network, Transition, Finished, Ready }
internal enum PilotStorage { Unavailable, Saving, Failed, Conflict, Clear }
internal enum PilotInput { Clear, Unfocused, Console, Editing, Modal, Selecting, Busy, Screen }

// Snapshot of observations, not a capability token. No live control, card,
// save, process or input handler is retained by the report.
internal sealed record PilotFacts
{
    internal PilotSession Session {get;init;}
    internal PilotStorage Storage {get;init;}
    internal PilotInput Input {get;init;}
    internal bool Desk {get;init;}
    internal bool Full {get;init;}
    internal bool Combat {get;init;}
    internal string FullKey {get;init;}="";
    internal string BattleKey {get;init;}="";
    internal string Collision {get;init;}="";
    internal bool KeysUnknown {get;init;}
    internal bool Ready {get;init;}
    internal bool Analysis {get;init;}
    internal bool Manual {get;init;}
    internal bool NativeAlert {get;init;}
    internal bool Consent {get;init;}
    internal Preset Mode {get;init;}
    internal Channel? Action {get;init;}
    internal Rule ActionRule {get;init;}
    internal bool Loading {get;init;}
    internal bool Thinking {get;init;}
    internal bool Reading {get;init;}
    internal bool Worker {get;init;}
    internal bool Loaded {get;init;}
    internal bool ModelCheckFailed {get;init;}
    internal ulong WaitMs {get;init;}
    internal bool InCombat {get;init;}
    internal bool Acting {get;init;}
    internal bool Guard {get;init;}
    internal bool CheckingIntent {get;init;}
    internal string SelfHit {get;init;}="";
    internal bool End {get;init;}
    internal Threat Forecast {get;init;}
    internal int Stopped {get;init;}
    internal string Previous {get;init;}="";
}

internal sealed record PilotDiagnosis(string Headline,string Advice,string Full,string Battle,
    string LastPause,PilotCheck[] Rows,bool Warning=false)
{
    static readonly string[] Labels={"单人环境","接管策略","输入联动","存档保护","模型响应","战斗复核"};
    internal static PilotDiagnosis Unavailable(){
        var items=Array.ConvertAll(Labels,name=>new PilotCheck(name,"本次未读取","等待界面稳定后重新查看",PilotLevel.Info));
        return new("诊断信息暂不可用","请先手动操作，稍后重新查看。","全程 · 未核实","战斗 · 未核实","未读取",items,true);
    }

    internal static PilotDiagnosis From(PilotFacts f)
    {
        // Explicit priorities select the explanation, never the action. An
        // unrelated key collision must not outrank a real save or lethal alert.
        int priority=0;
        var items=new PilotCheck[Labels.Length];
        PilotCheck main=null;
        void Put(int i,int weight,PilotLevel level,string text,string hint){
            items[i]=new(Labels[i],text,hint,level);
            if(weight>priority){main=items[i];priority=weight;}
        }
        bool active=f.Full||f.Combat;
        bool ready=f.Session==PilotSession.Ready;
        bool assist=f.Mode is Preset.Assist or Preset.Learn;
        bool duplicate=f.FullKey.Length>0 && f.FullKey.Equals(f.BattleKey,StringComparison.OrdinalIgnoreCase);
        switch(f.Session){
            case PilotSession.Ready:Put(0,0,PilotLevel.Ready,"已核对单人对局","全程跨房间，战斗模式仅在战斗内启动");break;
            case PilotSession.Network:Put(0,97,PilotLevel.Stop,"非单人或席位未核实","仅支持本地单人接管，不向联机房间提交动作");break;
            case PilotSession.Finished:Put(0,96,PilotLevel.Stop,"本局已结束或正在清理","请等待本局结算，不要重复启停");break;
            case PilotSession.Transition:Put(0,80,PilotLevel.Wait,"房间切换或游戏暂停","等待载入完成，返回正常操作界面");break;
            default:Put(0,91,PilotLevel.Wait,"等待有效对局","进入单人房间后再检查接管");break;
        }
        if(!f.Ready)Put(1,98,PilotLevel.Stop,"接管保护未就绪","先手动操作，到运行监控核对联动状态");
        else if(assist)Put(1,90,PilotLevel.Stop,f.Mode==Preset.Learn?"学习模式不接管":"辅助模式不接管",
            "需要自动操作时，在接管策略中切换模式");
        else if(f.Consent)Put(1,89,PilotLevel.Review,"等待本次确认","核对动作再决定，不要重复按接管键");
        else if(f.Manual)Put(1,88,PilotLevel.Review,"当前界面要求手动处理","先完成当前选择，再查看后续建议");
        else if(f.NativeAlert)Put(1,87,PilotLevel.Review,"原模组正在接管界面","先检查原模组警告或详情");
        else if(f.Action is Channel channel && f.ActionRule!=Rule.Auto){
            string category=Policy.Channels[(int)channel];
            if(f.ActionRule==Rule.Manual)Put(1,65,PilotLevel.Review,category+" · 手动","这一类操作需自己完成，可在接管策略中调整");
            else Put(1,0,PilotLevel.Info,category+" · 询问","仅出现确认提示时才需要批准");
        }else Put(1,0,PilotLevel.Ready,Policy.Profiles[(int)f.Mode]+" · "+(f.Guard?"危险暂停开":"危险暂停关"),
            f.Desk?"打开中枢本身会暂停接管":"策略不是动作已执行的证明");

        switch(f.Input){
            case PilotInput.Console:Put(2,72,PilotLevel.Wait,"控制台已打开","关闭控制台，让游戏接收快捷键");break;
            case PilotInput.Unfocused:Put(2,72,PilotLevel.Wait,"游戏窗口未聚焦","切回游戏窗口后操作");break;
            case PilotInput.Editing:Put(2,72,PilotLevel.Wait,"输入框持有焦点","先退出文本编辑");break;
            case PilotInput.Modal:Put(2,73,PilotLevel.Review,"有游戏弹窗待处理","先核对弹窗，不会代替确认");break;
            case PilotInput.Selecting:Put(2,71,PilotLevel.Wait,"选牌、查看或瞄准中","先完成或取消当前操作");break;
            case PilotInput.Busy:Put(2,45,PilotLevel.Wait,"动作正在结算","等待队列清空，不要连按");break;
            case PilotInput.Screen:Put(2,46,PilotLevel.Wait,"战术条入口暂不可用","先返回可操作的游戏界面");break;
            default:
                if(duplicate)Put(2,60,PilotLevel.Review,"全程与战斗绑定相同","在原模组为两种模式分别绑定按键");
                else if(f.FullKey.Length==0 || f.BattleKey.Length==0)
                    Put(2,59,PilotLevel.Review,"接管按键未绑定或无效","在原模组设置有效快捷键");
                else if(f.Collision.Length>0)Put(2,28,PilotLevel.Review,"可能同键 · "+f.Collision,"检查联动设置，按键重复不一定会阻止接管");
                else if(f.KeysUnknown)Put(2,0,PilotLevel.Info,"联动按键未核实","到运行监控查看接口状态");
                else Put(2,0,PilotLevel.Ready,"已识别的接管按键无冲突","仅核对已适配模组，不检测系统级占用");
                break;
        }
        switch(f.Storage){
            case PilotStorage.Conflict:Put(3,100,PilotLevel.Stop,"存档保护已触发","不要覆盖或重开；先查看原模组存档告警");break;
            case PilotStorage.Failed:Put(3,100,PilotLevel.Stop,"最近存档任务未成功","先手动核对存档状态，不要重开");break;
            case PilotStorage.Saving:Put(3,83,PilotLevel.Wait,"本局正在保存","等待保存完成后再操作战术条");break;
            case PilotStorage.Clear:Put(3,0,PilotLevel.Ready,"未收到存档告警","仅观察任务状态，不验证存档内容");break;
            default:Put(3,77,PilotLevel.Wait,"存档服务未就绪","等待档案初始化，不自动读写存档");break;
        }
        if(!f.Analysis)Put(4,92,PilotLevel.Stop,"原模组分析已关闭","在原模组开启分析，再查看建议");
        else if(f.Loading || f.Thinking){
            string time=(f.WaitMs/1000d).ToString("0.0",CultureInfo.InvariantCulture);
            Put(4,52,PilotLevel.Wait,(f.Loading?"模型初始化":"推理中")+" · "+time+" 秒",
                f.WaitMs>=5000?"等待较久可查运行监控，不要重复启停":"等当前计算结束，无需重复按键");
        }else if(f.Reading)Put(4,51,PilotLevel.Wait,"等待局面重新读取","界面稳定后重新核对当前建议");
        else if(f.ModelCheckFailed)Put(4,22,PilotLevel.Review,"上次模型核验未通过","到运行监控重新核验，不等同当前推理失败");
        else if(!f.Loaded)Put(4,0,PilotLevel.Info,f.Worker?"进程就绪，模型未加载":"暂未观察到推理进程","按需启动，不能仅凭进程状态判断故障");
        else Put(4,0,PilotLevel.Ready,"模型已加载","推理统计见运行监控");

        var hit=f.Forecast;
        bool stopped=!active && f.Stopped is 1 or 2;
        if(!ready || !f.InCombat)Put(5,0,PilotLevel.Info,"当前无可核对战斗","战斗接管仅在战斗内启动");
        else if(!f.Acting)Put(5,42,PilotLevel.Wait,"等待玩家行动阶段","先等待回合交接或动画结束");
        else if(f.SelfHit.Length>0)Put(5,94,PilotLevel.Stop,"自伤风险待复核",f.SelfHit);
        else if(hit.Level==Danger.Lethal)
            Put(5,95,PilotLevel.Stop,stopped?"致命风险 · 接管已暂停":"结束回合有致命风险","先别结束回合，核对防守、药水和当前血量");
        else if(f.CheckingIntent || hit.UpdatingIntent || hit.RespawnFading)
            Put(5,55,PilotLevel.Wait,"敌方意图更新中","等待图标稳定，不要反复切换接管");
        else if(!hit.Complete)
            Put(5,stopped||f.End?86:48,PilotLevel.Review,stopped?"意图未明 · 接管已暂停":"敌方来袭未核实",
                f.Guard?"先核对意图；这不等于不能出牌":"危险暂停已关，未知伤害不按零计算");
        else if(stopped)Put(5,67,PilotLevel.Review,"保护暂停 · 战况已更新","确认当前战况后再手动恢复");
        else Put(5,0,PilotLevel.Info,$"当前来袭 {hit.Incoming} · 格挡 {hit.Block}","本次估计不保证回合结束安全");

        string Mode(bool fight){
            string key=fight?f.BattleKey:f.FullKey;
            string state=(fight?f.Combat&&!f.Full:f.Full)?"接管中":
                !ready?"待核对":fight&&!f.InCombat?"仅战斗内":key.Length==0?"未绑定":duplicate?"同键":
                assist?"仅建议":!active&&f.InCombat&&f.Stopped==(fight?2:1)?"保护暂停":
                f.Desk?"中枢内暂停":"未开启";
            return (key.Length==0?"—":key)+(fight?" 战斗 · ":" 全程 · ")+state;
        }
        string headline=main?.Detail??(active?"接管中":"未发现持续阻塞");
        string advice=main?.Next??(active?"继续观察当前动作，不必重复按键":
            f.Desk?"关闭中枢后手动开启所需接管":"按对应快捷键开启所需接管");
        return new(headline,advice,Mode(false),Mode(true),
            string.IsNullOrWhiteSpace(f.Previous)||f.Previous=="打开控制中心，接管已暂停"?"暂无记录":f.Previous,
            items,main?.Level is PilotLevel.Review or PilotLevel.Stop);
    }
}
