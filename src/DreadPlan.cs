using System;
using System.Linq;

namespace PrismHUD;

// A view over one already finished search. Rows contain complete candidate
// sequences for inspection, not a queue. Only the first move may be proposed.
internal sealed record DreadPlan(FinishLine[] Rows,FinishLine Model,FinishLine Pick,
    bool Complete,bool Truncated,bool Tied,string Status,string Reason)
{
    const string Blast="WaterfallGiantDominion",Slip="VantomDominion",
        Limit="KnowledgeDemonDominion",Hunger="InsatiableDominion",
        Wither="AeonglassDominion",Beckon="SoulFyshDominion";

    internal FinishLine Best=>Rows.Length==0?null:Rows[0];

    // This is deliberately narrower than an ordinary Dread improvement.
    // Do not extend the exemption to a different card, setup or follow-up.
    internal bool CanPrioritizeBlast(FinishInput input)=>
        Complete && !Truncated && !Tied && input.Dominion==Blast &&
        Model!=null && Pick!=null && Retarget(Model,Pick) &&
        Pick.Line.BlastSpent<=Model.Line.BlastSpent && Pick.Line.BlastLoss<=Model.Line.BlastLoss &&
        Pick.Line.Loss<=Model.Line.Loss && Pick.Line.Remaining>=Model.Line.Remaining;

    // A shield played after a kill can give the same final HP but cannot
    // prevent an earlier loss trigger. Never deduct the victim's intent.
    static (int,int,bool,int,int,int,int,int,int) Rank(FinishLine r)=>
        (r.Line.Remaining,-r.Line.BlastLoss,r.Full,r.ThreatRemoved,r.Line.Reached,
         r.Line.Damage,-r.Line.Cost,-r.Line.Stars,-r.Line.Steps.Length);

    static bool Active(FinishInput input)
    {
        var hit=input.Hit;
        if(hit.MaxBlast!=input.Enemies.Max(e=>e.Explosive) ||
           hit.Slippery!=input.Enemies.Any(e=>e.Slippery>0))return false;
        // A cost from a different rule cannot establish this rule. Don't
        // reinterpret a mixed or stale snapshot as the current dominion.
        if(hit.MaxBlast>0 && input.Dominion!=Blast || hit.Slippery && input.Dominion!=Slip ||
           hit.DreadLimit.HasValue && input.Dominion!=Limit ||
           hit.EndDamage>0 && input.Dominion is not (Hunger or Wither) ||
           hit.EndLoss>0 && input.Dominion!=Beckon)return false;
        return input.Dominion switch{
            Blast=>hit.MaxBlast>0 && input.Enemies.All(e=>e.Explosive>0),
            Slip=>hit.Slippery,
            Limit=>hit.DreadLimit is >0 && input.CardLimit>=hit.DreadLimit.Value,
            Hunger or Wither=>hit.EndDamage>0,
            Beckon=>hit.EndLoss>0,
            _=>false
        };
    }

    // Overkill is capped in TurnLine.Damage. A single, identical attack
    // killing either enemy may therefore report less output against the
    // more dangerous one, despite using precisely the same card and cost.
    static bool Retarget(FinishLine before,FinishLine after)
    {
        var a=before.Line;var b=after.Line;
        return after.ThreatRemoved>before.ThreatRemoved && a.Reached==1 && b.Reached==1 &&
            a.Steps is [{Target:>=0} x] && b.Steps is [{Target:>=0} y] && x.Target!=y.Target &&
            x.Slot==y.Slot && x.Damage==y.Damage && x.Hits==y.Hits && a.Cost==b.Cost && a.Stars==b.Stars;
    }

    static bool KeepsTargets(TurnLine prior,TurnLine next)
    {
        foreach(var attack in prior.Steps){
            if(attack.Damage<=0)continue;
            if(!Array.Exists(next.Steps,s=>s.Damage>0 && (s.Target<0 || s.Target==attack.Target)))return false;
        }
        return true;
    }

    static bool AddedGuard(TurnLine prior,TurnLine next)
    {
        // One extra energy is allowed only to put a real shield in front
        // of exactly the same attacks, with all other costs unchanged.
        if(next.Steps.Length!=prior.Steps.Length+1 || next.Steps[0] is not {Block:>0,Cost:1,Stars:0} ||
           next.Cost-1!=prior.Cost || next.BlastLoss>=prior.BlastLoss)return false;
        for(int i=0;i<prior.Steps.Length;i++)
            if(next.Steps[i+1].ChoiceIndex!=prior.Steps[i].ChoiceIndex)return false;
        return true;
    }

    static string Improvement(FinishInput input,FinishLine prior,FinishLine next)
    {
        var a=prior.Line;var b=next.Line;
        if(b.Loss>a.Loss || b.BlastLoss>a.BlastLoss || b.Stars>a.Stars || b.Reached<a.Reached ||
           next.ThreatRemoved<prior.ThreatRemoved || prior.Full && !next.Full)return null;
        if(Retarget(prior,next))return $"同牌换目标 · 威胁 {prior.ThreatRemoved} → {next.ThreatRemoved}";
        if(b.Damage<a.Damage || !KeepsTargets(a,b) ||
           b.Cost>a.Cost && (input.Dominion!=Blast || !AddedGuard(a,b)))return null;
        switch(input.Dominion){
            case Blast when b.Steps[0].Block>0 && b.BlastSpent>0 && b.BlastLoss<a.BlastLoss:
                return $"先垫盾 · 爆炸失血 {a.BlastLoss} → {b.BlastLoss} · 总估损 {a.Loss} → {b.Loss}";
            case Slip when b.Slipped>0 && b.Damage>a.Damage &&
                b.Steps[0].Damage>0 && a.Steps[0].Damage>0 &&
                (b.Steps[0].Damage<a.Steps[0].Damage || b.Steps[0].Hits>a.Steps[0].Hits):
                return $"先破滑溜 · 输出 {a.Damage} → {b.Damage}";
            case Limit when b.Steps.Length<=a.Steps.Length && a.Steps.Length==input.Hit.DreadLimit &&
                (b.Damage>a.Damage || b.Loss<a.Loss || b.Steps.Length<a.Steps.Length || b.Reached>a.Reached):
                return $"余 {input.Hit.DreadLimit} 次 · 输出 {a.Damage} → {b.Damage} · 估损 {a.Loss} → {b.Loss}";
            case Hunger or Wither when b.Steps[0].Block>0 && b.Block>a.Block && b.Loss<a.Loss:
                return $"先挡回合末伤害 · 总估损 {a.Loss} → {b.Loss}";
            default:return null;
        }
    }

    internal static DreadPlan Build(FinishInput input,FinishSearch search,int? model=null)
    {
        DreadPlan Empty(string why)=>new([],null,null,false,search?.Truncated==true,false,why,"不改荐");
        if(input is not {Hit.InDread:true} || search==null)return Empty("等待恐惧战斗");
        if(!search.Matches(input))return Empty("战况已变，等待重新读取");
        var rows=search.Rows;
        if(rows.Length==0)return Empty(search.Status);
        Array.Sort(rows,(a,b)=>{
            int order=Rank(b).CompareTo(Rank(a));
            return order==0?a.Index.CompareTo(b.Index):order;
        });
        var top=rows[0];
        var baseline=Array.Find(rows,r=>r.Index==model);
        bool tied=rows.Length>1 && Rank(top)==Rank(rows[1]);
        bool known=input.Complete && search.Complete && !search.Truncated && Active(input) &&
            rows.Length==input.Cards.Length && rows.All(r=>r.Verified);
        DreadPlan Result(string message,string reason,FinishLine pick=null)=>
            new(rows,baseline,pick,known,search.Truncated,tied,message,reason);
        if(search.Truncated)return Result("已截断 · 只读试算","候选未比较完");
        if(!known)return Result("领地或效果待核实","仅展示已知路线");
        if(input.Dominion==Beckon)return Result($"回合末穿盾失血 {input.Hit.EndLoss}","格挡无效 · 仅展示，不改荐");
        if(input.Hit.Level is Danger.Heavy or Danger.Lethal || top.Line.Remaining<=0 ||
           baseline?.Line.Remaining==0 || top.Line.Loss*4L>=input.Hit.HP)
            return Result("有高危或致命风险","保留原有安全复核");
        if(tied)return Result("多种首步并列","不以菜单顺序选牌");
        if(baseline==null)return Result("恐惧压力试算","未匹配当前模型首步");
        if(top.Index==baseline.Index)return Result("模型首步不变","当前首步已在首位");
        var reason=Improvement(input,baseline,top);
        return reason==null?Result("模型首步不变","没有核实到无损提升"):
            Result("恐惧压力优选",reason,top);
    }
}
