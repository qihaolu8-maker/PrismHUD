using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// A display-only snapshot. Seen is the sum of validated damage labels for
// this enemy, not loss after block or a prediction of future attacks.
internal readonly record struct EnemyThreat(string Name,uint? Id,int Seen,string Detail,
    bool Multi=false,bool Unknown=false,bool NoAttack=false)
{
    internal string Label=>Id is uint id?$"{Name} #{id}":Name;
    internal int? Damage=>Unknown?null:Seen;
    internal string Amount=>Unknown?Seen>0?$"{Seen} + ?":"?":NoAttack?"—":Seen.ToString();
}

internal sealed record ThreatOrder(int Turn,int Incoming,EnemyThreat[] Rows)
{
    internal int Unknown=>Rows.Count(row=>row.Unknown);

    // Verify uncertain enemies first. For visible attacks compare totals,
    // not one hit of a multi-attack. Preserve encounter order on equal totals.
    internal static ThreatOrder Create(int turn,int incoming,List<EnemyThreat> rows)=>
        rows.Count==0?null:new(turn,incoming,rows.OrderByDescending(row=>row.Unknown)
            .ThenBy(row=>row.NoAttack).ThenByDescending(row=>row.Seen).ToArray());

    internal string Headline{
        get{
            if(Rows.Length==0)return "";
            var first=Rows[0];
            if(first.Unknown)return $"先核对 · {first.Label} · {Unknown} 敌意图未明";
            if(first.NoAttack)return "当前无可见直接攻击";
            string amount=first.Multi?$"{first.Detail} = {first.Amount}":first.Amount;
            return $"最高来袭 · {first.Label} · {amount}";
        }
    }
}
