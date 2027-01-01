using System;
using System.Collections.Generic;

namespace PrismHUD;

internal sealed record TempoRow(DecisionBrief Detail,bool Full,bool Robust,int Gain);

// A proposal, a permit and an actual play are three different things.
// Keep only the last four matched changes plus per-session totals.
internal sealed class TempoLog
{
    sealed record Ticket(TempoRow Row,WeakReference<object> Battle,WeakReference<object> Card,
        WeakReference<object> Target);
    Ticket pending;
    readonly List<TempoRow> rows=new();
    internal IReadOnlyList<TempoRow> Rows=>rows;
    internal int Reused {get;private set;}
    internal int Searches {get;private set;}
    internal int Rechecks {get;private set;}
    internal int Changed {get;private set;}
    internal int RobustCount {get;private set;}
    internal long Gain {get;private set;}
    internal void Sample(bool reused,bool submitting){
        if(submitting)Rechecks++;
        else if(reused)Reused++;
        else Searches++;
    }
    internal void Clear(){
        pending=null;rows.Clear();Reused=Searches=Rechecks=Changed=RobustCount=0;Gain=0;
    }
    internal void Cancel()=>pending=null;
    internal void Arm(TempoRow row,object battle,object card,object target){
        pending=new(row,new(battle),new(card),target==null?null:new(target));
    }
    internal void Played(object battle,int turn,object card,object target){
        var t=pending;pending=null;
        if(t==null || t.Row.Detail.Turn!=turn ||
           !t.Battle.TryGetTarget(out var fight) || !ReferenceEquals(fight,battle) ||
           !t.Card.TryGetTarget(out var expected) || !ReferenceEquals(expected,card) ||
           (t.Target==null?target!=null:!t.Target.TryGetTarget(out var foe) || !ReferenceEquals(foe,target)))return;
        Changed++;
        if(t.Row.Robust){RobustCount++;Gain+=t.Row.Gain;}
        if(rows.Count==4)rows.RemoveAt(3);
        rows.Insert(0,t.Row);
    }

    internal static string Recovery(string reason){
        if(string.IsNullOrWhiteSpace(reason) || reason=="暂无记录")return "关闭中枢后，按需要手动开启接管";
        if(reason.Contains("存档") || reason.Contains("原档"))return "先核对存档保护，不要覆盖或强制继续";
        if(reason.Contains("致命") || reason.Contains("爆炸") || reason.Contains("自伤"))
            return "先检查格挡、药水和自伤，别急着结束回合";
        if(reason.Contains("意图"))return "等敌方意图稳定，再核对来袭伤害";
        if(reason.Contains("未推进") || reason.Contains("超时"))return "等动画与队列结束，核对上一张牌是否已打出";
        if(reason.Contains("变化") || reason.Contains("改变") || reason.Contains("失效"))
            return "放弃旧建议，等新手牌和目标更新后再接管";
        return "先处理暂停原因，再按对应快捷键恢复";
    }
}
