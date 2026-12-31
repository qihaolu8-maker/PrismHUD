using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace PrismHUD;

internal readonly record struct FloorLine(int Floor,int Act,string Kind,int HP,int MaxHP,int Gold,
    int Hurt,int Heal,int Spent,int Cards,int Removed,int Smith,int Potions,int Turns,bool Current=false)
{
    internal static bool IsFight(string kind)=>kind is "战斗" or "精英" or "首领";
    internal bool HighLoss=>Hurt>=10;
    public bool Key=>HighLoss || Spent>0 || Removed>0 || Smith>0 || Kind is "首领" or "精英";
    // Only ignore the initial full health grant on an undamaged first floor.
    internal int Recovered=>Floor==1 && Kind=="先祖" && Hurt==0 && MaxHP>0 && HP==MaxHP && Heal==MaxHP ? 0 : Heal;
    public string Summary{
        get{
            var parts=new List<string>();
            if(Turns>0)parts.Add($"{Turns} 回合");
            if(Spent>0)parts.Add($"消费 {Spent} 金");
            if(Recovered>0)parts.Add($"回血 {Recovered}");
            if(Cards>0)parts.Add($"拿牌 {Cards}");
            if(Removed>0)parts.Add($"删牌 {Removed}");
            if(Smith>0)parts.Add($"升级 {Smith}");
            if(Potions>0 || HighLoss && !Current && IsFight(Kind))parts.Add($"用药 {Potions} 次");
            return parts.Count>0?string.Join(" · ",parts):$"持有 {Gold} 金币";
        }
    }
}

// A zero-damage fight still counts. A live fight, an event's HP cost and a
// heal on another floor never enter this window of completed fights.
internal readonly record struct RecentFights(int Count,long Hurt,int HighLoss,long Potions)
{
    internal int ForRoute=>Count<2?0:(int)(Hurt/Count);
    internal string Caption=>Count switch{
        0=>"等待首场战斗结算",
        1=>$"上场受伤 {Hurt}",
        _=>$"近 {Count} 战 · 场均受伤 "+((double)Hurt/Count).ToString("0.#",CultureInfo.InvariantCulture)
    };
    internal static RecentFights Read(FloorLine[] lines)
    {
        int n=0,high=0;
        long hurt=0,used=0;
        for(int i=lines.Length-1;i>=0 && n<3;i--){
            var line=lines[i];
            if(line.Current || !FloorLine.IsFight(line.Kind))continue;
            n++;
            hurt+=Math.Max(0,line.Hurt);
            used+=Math.Max(0,line.Potions);
            if(line.HighLoss)high++;
        }
        return new(n,hurt,high,used);
    }
}

internal readonly record struct ReviewPick(int Floor,bool Auto,string Actual,string First,double Selected,double Top,
    bool? SameOption=null)
{
    internal bool Match=>Top-Selected<1e-8;
    internal bool Tied=>Match && !(SameOption??(Actual==First));
    internal string Gap=>!Match && Top-Selected<.001?"不到 0.1 个百分点":
        ((Top-Selected)*100).ToString("0.0",CultureInfo.InvariantCulture)+" 个百分点";
    internal string Comparison=>!Match?"相差 "+Gap:
        Tied?"并列最高":SameOption==true?"与首选一致":"获最高分";
}

// Decisions are copied only from the existing review callback. Keep no
// player identifier, seed, run file, raw frame, or executable Choice here.
internal sealed class ReviewBook
{
    internal FloorLine[] Floors {get;private set;}=Array.Empty<FloorLine>();
    internal FloorLine[] KeyFloors {get;private set;}=Array.Empty<FloorLine>();
    internal long Damage,Healed,Cost;
    internal int PeakFloor,PeakHurt;
    internal RecentFights Recent {get;private set;}
    internal int Manual,Agreed,Automatic,AutoAgreed;
    internal ReviewPick? LargestGap {get;private set;}
    internal ReviewPick[] Picks {get;private set;}=Array.Empty<ReviewPick>();
    internal ReviewPick[] Different {get;private set;}=Array.Empty<ReviewPick>();
    readonly object gate=new();
    readonly Queue<ReviewPick> buffer=new();
    internal void Import(FloorLine[] lines)
    {
        Floors=lines;
        Damage=lines.Sum(x=>(long)Math.Max(0,x.Hurt));
        Healed=lines.Sum(x=>(long)x.Recovered);Cost=lines.Sum(x=>(long)x.Spent);
        KeyFloors=lines.Where(x=>x.Key).ToArray();
        var peak=Damage==0?default:lines.MaxBy(x=>x.Hurt);
        PeakFloor=peak.Floor;PeakHurt=peak.Hurt;
        Recent=RecentFights.Read(lines);
    }
    internal void Track(ReviewPick pick)
    {
        if(pick.Floor<0 || !double.IsFinite(pick.Top) || !double.IsFinite(pick.Selected) ||
           pick.Selected<0 || pick.Top<pick.Selected || pick.Top>1 || pick.Top<=0 ||
           string.IsNullOrWhiteSpace(pick.First) || string.IsNullOrWhiteSpace(pick.Actual))return;
        lock(gate){
            if(buffer.Count==256)buffer.Dequeue();
            buffer.Enqueue(pick);
            var entries=buffer.Reverse().ToArray();
            Manual=entries.Count(x=>!x.Auto);
            Agreed=entries.Count(x=>!x.Auto&&x.Match);
            Automatic=entries.Length-Manual;
            AutoAgreed=entries.Count(x=>x.Auto&&x.Match);
            Picks=entries;
            Different=entries.Where(x=>!x.Auto&&!x.Match).ToArray();
            LargestGap=Different.Length==0?null:Different.MaxBy(x=>x.Top-x.Selected);
        }
    }
    internal void Clear()
    {
        lock(gate){
            buffer.Clear();Manual=Agreed=Automatic=AutoAgreed=0;LargestGap=null;
            Picks=Different=Array.Empty<ReviewPick>();
        }
        Import(Array.Empty<FloorLine>());
    }
}
