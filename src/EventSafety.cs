using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

// The game marks DOUBLE_DOWN as fatal but not the first REJECT that
// leads there. Only the two exact Trial pages get a deterministic route.
internal sealed record EventSafety(string Reason,Choice Fixed,EventOption[] Excluded,bool Manual=false)
{
    internal const string RejectFirst="TRIAL.pages.INITIAL.options.REJECT";
    internal const string RejectAgain="TRIAL.pages.REJECT.options.DOUBLE_DOWN";
    internal const string AcceptFirst="TRIAL.pages.INITIAL.options.ACCEPT";
    internal const string AcceptAgain="TRIAL.pages.REJECT.options.ACCEPT";

    static bool Trap(EventOption o)=>o.TextKey is RejectFirst or RejectAgain;
    internal static bool Forbidden(Choice c)=>c?.Kind==ActionKind.EventOption && c.A is EventOption o && Trap(o);
    static bool Live(EventModel e,Player p,EventOption o)=>e!=null && !e.IsFinished &&
        ReferenceEquals(e.Owner,p) && !o.IsLocked && !o.WasChosen &&
        e.CurrentOptions.Any(item=>ReferenceEquals(item,o));

    // The safety notice must not turn into a stale highlight while a new
    // result is pending. Matching is by instance, never by a translated verb.
    internal bool Blocks(Choice c)=>c?.A is EventOption o &&
        (Manual || Fixed!=null && !ReferenceEquals(o,Fixed.A) ||
         Excluded.Any(old=>ReferenceEquals(o,old)));

    internal Rule Protect(Rule original)=>original==Rule.Auto?Rule.Ask:original;

    internal static bool Reject(Player p,Choice c)
    {
        if(c?.Kind!=ActionKind.EventOption || c.A is not EventOption o)return false;
        if(Trap(o))return true;
        bool trial=o.TextKey is AcceptFirst or AcceptAgain;
        if(!trial && o.WillKillPlayer==null)return false;
        if(p==null || !ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)))return true;
        var e=RunManager.Instance?.EventSynchronizer?.GetEventForPlayer(p);
        return !Live(e,p,o) || (trial && e is not Trial) || o.WillKillPlayer?.Invoke(p)==true;
    }

    // Only mutate the adapter's fresh list, not the event. An unverified
    // page must not be reduced to a forced leave/discard. Delegate failures
    // are handled at the read boundary and stop control rather than guessing.
    internal static EventSafety Filter(Player p,ref Decision decision)
    {
        if(decision?.Kind!=DecisionKind.Event)return null;
        var choices=decision.Choices;
        if(!choices.Exists(c=>c.Kind==ActionKind.EventOption && c.A is EventOption o &&
            (Trap(o)||o.WillKillPlayer!=null)))return null;
        if(p==null || !ReferenceEquals(p,RunSession.TryAdvicePlayer(RunSession.State)))
            return Stop(ref decision,"请核对事件所属玩家");
        var e=RunManager.Instance?.EventSynchronizer?.GetEventForPlayer(p);
        if(e==null || !ReferenceEquals(e.Owner,p) || e.IsFinished)
            return Stop(ref decision,"事件已变化，请手动核对");
        var unsafeOptions=new List<EventOption>();
        string accept=null;
        foreach(var choice in choices){
            if(choice.Kind!=ActionKind.EventOption)continue;
            if(choice.A is not EventOption o || !Live(e,p,o))return Stop(ref decision,"选项已变化，请手动核对");
            if(Trap(o)){
                if(e is not Trial || accept!=null)return Stop(ref decision,"无法核对审判页面");
                accept=o.TextKey==RejectFirst?AcceptFirst:AcceptAgain;
                unsafeOptions.Add(o);
            }
            else if(o.WillKillPlayer?.Invoke(p)==true)unsafeOptions.Add(o);
        }
        if(unsafeOptions.Count==0)return null;
        bool Unsafe(Choice c)=>c.Kind==ActionKind.EventOption &&
            unsafeOptions.Any(o=>ReferenceEquals(c.A,o));
        var safe=choices.Where(c=>c.Kind==ActionKind.EventOption && !Unsafe(c)).ToArray();
        if(safe.Length==0)return Stop(ref decision,"未找到可确认安全的事件选项");
        var exclude=unsafeOptions.ToArray();
        if(accept!=null){
            if(safe.Length!=1 || safe[0].A is not EventOption good || good.TextKey!=accept || good.IsProceed)
                return Stop(ref decision,"审判选项不匹配，请手选");
            // Do not substitute a potion action for accepting the trial.
            choices.RemoveAll(c=>!ReferenceEquals(c,safe[0]));
            return new(accept==AcceptFirst?"拒绝会进入放弃本局的分支":"继续拒绝将弹出放弃本局确认",
                safe[0],exclude);
        }
        choices.RemoveAll(Unsafe);
        return new($"已排除 {exclude.Length} 个游戏判定致死的选项",null,exclude);
    }

    static EventSafety Stop(ref Decision d,string note)
    {
        d=null;
        return new(note,null,Array.Empty<EventOption>(),true);
    }
}

internal sealed partial class Bridge
{
    // A forced safe route is not a 100% model prediction. Drop both the old
    // action score and the unrelated, potentially stale run estimate.
    internal bool ShowEventRule()
    {
        if(AdvisorCompat.Events is not {Manual:false} risk)return false;
        Paused=risk.Reason;
        if(risk.Fixed==null && CurrentAdvice()!=null)return false;
        ShowWin=false;Win=null;Family="安全校验";
        Rows.Clear();Rows.Add(new Row(risk.Fixed!=null?Clean(risk.Fixed.Label):"正在核对事件选项…",null));
        return true;
    }
}
