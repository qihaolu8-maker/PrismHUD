using System;

namespace PrismHUD;

// Public-to-the-HUD data contains only observed action text and paid resources.
// A missing side is not an end-turn action, nor an instruction to play a card.
internal sealed record AttemptAction(int Turn,string Name,string Target,bool Potion,int Energy,int Stars)
{
    internal string Label=>(Potion?"药水 · ":"")+Name+(Target.Length>0?" → "+Target:"");
}
internal sealed record AttemptStep(int Step,AttemptAction Previous,AttemptAction Current,string Change);

// Match by stable IDs and combat slots, never by localized text or a combat
// ID that can be reassigned on reload. Nothing here is an executable Choice.
internal readonly record struct AttemptFact(string Card,int Upgrade,string Target,string Effects,AttemptAction Action);

internal sealed record AttemptDiff(bool Matched,bool Pending,int FirstDifference,string Summary,AttemptStep[] Rows)
{
    internal static string Caption(string title,string id)
    {
        if(string.IsNullOrWhiteSpace(title) || title==id)return "ID: "+id;
        return title;
    }

    static string Difference(AttemptFact prior,AttemptFact current)
    {
        var a=prior.Action;var b=current.Action;
        if(a.Potion!=b.Potion)return b.Potion?"改用药水":"改为出牌";
        if(prior.Card!=current.Card)return b.Potion?"换药水":"换牌";
        bool target=prior.Target!=current.Target;
        bool time=a.Turn!=b.Turn;
        bool cost=a.Energy!=b.Energy || a.Stars!=b.Stars;
        if(prior.Upgrade!=current.Upgrade || prior.Effects!=current.Effects)return "牌面变化";
        if(time && cost)return "时机与代价变化";
        if(time)return target?"目标与时机变化":"时机变化";
        if(cost)return target?"目标与代价变化":"代价变化";
        return target?"仅换目标":"一致";
    }

    internal static AttemptDiff Compare(AttemptFact[] previous,AttemptFact[] current,bool pending)
    {
        int count=Math.Max(previous.Length,current.Length);
        if(count==0)return null;
        bool matched=previous.Length>0;
        var rows=new AttemptStep[count];
        int first=0;
        for(int i=0;i<count;i++){
            var a=i<previous.Length?previous[i].Action:null;
            var b=i<current.Length?current[i].Action:null;
            string change=b==null?"尚未执行":!matched?"本次记录":a==null?"本次新增":
                Difference(previous[i],current[i]);
            rows[i]=new(i+1,a,b,change);
            if(first==0 && matched && b!=null && change!="一致")first=i+1;
        }
        string summary=!matched ? pending?"已记致命风险 · 待重启核对开场":"本场实际操作 · 暂无匹配的上次记录":
            first>0?$"第 {first} 步首次不同 · {rows[first-1].Change}":
            current.Length==0?"同一开场 · 本次尚未执行":
            current.Length<previous.Length?$"前 {current.Length} 步相同 · 后续尚未执行":"已记录的步骤一致";
        return new(matched,pending,first,summary,rows);
    }
}
