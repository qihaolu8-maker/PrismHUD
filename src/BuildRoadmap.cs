using System;
using System.Linq;

namespace PrismHUD;

// Explanatory only. No new score, simulated draw order or future rewards.
internal sealed record BuildRoadmap(string Stage,string Goal,string Gap,string Candidate,string Boss,string Preparation)
{
    internal static string IconKey(string path)
    {
        const string prefix="res://images/ui/run_history/";
        if(path==null || !path.StartsWith(prefix,StringComparison.Ordinal) ||
           !path.EndsWith("_boss.png",StringComparison.Ordinal))return null;
        string entry=path[prefix.Length..^4];
        return entry.Length>5 && entry.All(c=>c is >= 'a' and <= 'z' or '_')?entry.ToUpperInvariant():null;
    }
}

internal sealed partial class DeckProfile
{
    internal BuildRoadmap Roadmap(DeckOffers offers,int act,int row,int bossRow,string id,string title)
    {
        int left=bossRow>0 && row>=0 && row<=bossRow?bossRow-row:-1;
        bool late=left is >=0 and <=3;
        bool early=left>3 && row*3L<=bossRow;
        string stage=$"第 {act} 幕"+(left<0?"":left==0?" · 首领层":late?" · 收尾":early?" · 前段":" · 中段");
        bool limited=Limited || Count==0;
        string goal=limited?"效果待核对 · 暂不定型":
            Components==0 ? (late?"先补即战力，不追新流派":early?"先稳攻防，再选主轴":"先补短板，不强凑流派"):
            Main.Name+" · "+(late?"优先即用组件":early?"补齐启动与收益":"提高启动稳定性");

        var candidate=limited?null:offers?.Items.FirstOrDefault(x=>x.Card.Known &&
            x.Gain is {Reliable:true,Points:>0} && x.Fit.Level>=2 &&
            (x.Price==null || x.Price>=0 && x.Price<=offers.Gold));
        string link=candidate==null?"":candidate.Card.Name+" · "+candidate.Gain.Value.Reason;
        bool named=!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(id);
        return new(stage,goal,limited?$"牌组 {Count} 张 · 请先核实卡牌效果":NextPiece(late),link,
            named?title:"首领未确认",PrepareFor(named?id:null,!limited && ShortBlock,!limited && Heavy));
    }

    string NextPiece(bool late)
    {
        if(ShortBlock)return $"格挡 {Blocks}/{Count} · 找低费防守";
        if(ShortAttack)return $"攻击 {Axes[0]}/{Count} · 核对输出，别漏算非攻击伤害";
        if(Heavy)return $"高费 {Fees[2]+Fees[3]}/{Count} · 补低费或回能";
        if(ShortDraw)return $"已识别抽牌 {Draws}/{Count} · 补稳定过牌";
        if(choker && paths.Any(s=>s.Linked && s.Path.Chain))return "项圈限制连打 · 改看单卡收益";
        var engine=paths.FirstOrDefault(s=>s.Linked);
        if(engine!=null){
            if(engine.Sources==1)return $"仅 {engine.SourceName} 启动 · 找同类或检索";
            if(engine.Payoffs==1 && engine.Relics==0)return $"{engine.PayoffName} 是唯一收益牌 · 补检索";
            return $"{engine.Sources} 张启动 · 优先升级核心，少拿重复牌";
        }
        var start=paths.FirstOrDefault(s=>s.Sources>0 && s.Payoffs==0 && s.BeyondStarter);
        if(start!=null && !late)return $"{start.Path.Name} · 已有{start.SourceName}，找联动收益";
        return Need.Name+" · "+Need.Why;
    }

    static string PrepareFor(string id,bool shortBlock,bool heavy)=>id switch{
        "KAISER_CRAB_BOSS" or "THE_KIN_BOSS"=>shortBlock?"多目标 · 先补防守，再找群攻":"多目标 · 备群攻或单体集火",
        "WATERFALL_GIANT_BOSS"=>shortBlock?"蒸汽爆发 · 优先补大额格挡":"蒸汽爆发 · 预留大额减伤，核对倒计时",
        "TEST_SUBJECT_BOSS"=>heavy?"复起与连击 · 补低费防守":"多阶段 · 留持续输出，防多段攻击",
        "KNOWLEDGE_DEMON_BOSS" or "AEONGLASS_BOSS" or "THE_INSATIABLE_BOSS"=>
            shortBlock?"多段攻击 · 补持续格挡或虚弱":"多段攻击 · 备虚弱，核对总伤害",
        "LAGAVULIN_MATRIARCH_BOSS"=>"力敏削弱 · 趁沉睡完成启动",
        "SOUL_FYSH_BOSS"=>"易伤压力 · 补格挡或防负面效果",
        "CEREMONIAL_BEAST_BOSS" or "QUEEN_BOSS" or "VANTOM_BOSS"=>
            heavy?"力量增长 · 补低费牌，加快启动":"力量增长 · 准备爆发，避免拖长",
        _=>shortBlock?"通用 · 补低费格挡，入场核对意图":"通用 · 预留攻防手段，入场核对意图"
    };
}
