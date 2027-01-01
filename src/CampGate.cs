using System;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using Sts2Headless;

namespace PrismHUD;

// A visible proceed button, an accepted request, or an empty selector is
// not evidence that the player completed a camp action. The game appends
// RestSiteChoices to the current floor only after OnSelect succeeds.
internal sealed class CampGate
{
    internal const ulong Settle=1500,Timeout=3000;
    object location,actor;
    ulong since;
    string receipt;
    internal string Note {get;private set;}="";
    internal bool Pause {get;private set;}
    WeakReference<object> travelling;
    ulong departure;

    // Record the adapter's actual map submission, never just a suggestion.
    // A delayed Proceed from another mod can arrive during the next room's
    // preload. RunManager.Proceed would immediately re-enable and open the map.
    internal void Depart(object run,ulong now){
        travelling=new(run);departure=now;
    }
    internal bool LateProceed(object run,bool transitioning,ulong now)=>
        transitioning && now>=departure && now-departure<15000 &&
        travelling!=null && travelling.TryGetTarget(out var owner) && ReferenceEquals(owner,run);

    internal static string Receipt(Player player){
        var floor=player.RunState.CurrentMapPointHistoryEntry;
        var choices=floor?.GetEntry(player.NetId)?.RestSiteChoices;
        return choices is {Count:>0} && !string.IsNullOrWhiteSpace(choices[^1])?choices[^1]:null;
    }

    internal void Clear(){
        location=actor=null;receipt=null;since=0;Note="";Pause=false;
    }

    bool Wait(string text,ulong now){
        if(Note!=text || now<since)since=now;
        Note=text;
        Pause=now-since>=Timeout;
        return false;
    }

    // For fresh menus, filter BEFORE scoring. On submission do not mutate
    // any list: the index and any confirmation refer to the original menu.
    internal bool Check(Player p,object screen,Decision menu,Choice submit,ulong now)
    {
        Pause=false;
        if(menu?.Kind is not (DecisionKind.Map or DecisionKind.RestSite))return true;
        var run=RunSession.State;
        var floor=run?.CurrentMapPointHistoryEntry;
        var room=run?.CurrentRoom as RestSiteRoom;
        if(room==null && floor?.MapPointType!=MapPointType.RestSite && menu.Kind!=DecisionKind.RestSite){
            Clear();return true;
        }
        if(!ReferenceEquals(location,floor) || !ReferenceEquals(actor,p)){
            Clear();location=floor;actor=p;
        }
        if(p==null || run==null || !ReferenceEquals(p.RunState,run) ||
           !ReferenceEquals(p,RunSession.TrySoloPlayer(run)) || floor==null)
            return Wait("营火 · 正在核对本层记录",now);
        if(Receipt(p) is string id){
            if(receipt!=id){
                receipt=id;since=now;
                Note=id switch{
                    "HEAL"=>"营火已完成 · 休息",
                    "SMITH"=>"营火已完成 · 锻造",
                    "TOKE"=>"营火已完成 · 移除卡牌",
                    _=>"营火已完成 · 已核实本层操作"
                };
            }
            if(now<since || now-since<Settle)return false;
            Note="";
            return true;
        }
        receipt=null;
        if(menu.Kind==DecisionKind.Map || screen is NMapScreen)
            return Wait("营火尚未完成 · 请关闭地图核对",now);
        if(room==null || screen is not NRestSiteRoom view || !ReferenceEquals(view,NRestSiteRoom.Instance))
            return Wait("营火 · 等待选项就绪",now);
        bool Offered(Choice option)=>option is {Kind:ActionKind.RestOption,A:RestSiteOption {IsEnabled:true} live} &&
            room.Options.Any(o=>ReferenceEquals(o,live));
        if(submit!=null){
            if(submit.Kind==ActionKind.Leave || submit.Kind==ActionKind.RestOption && !Offered(submit))
                return Wait("营火操作未核实 · 已拦截前进",now);
            return true;
        }
        if(!menu.Choices.Any(Offered))return Wait("营火 · 等待可用操作，不自动跳过",now);
        menu.Choices.RemoveAll(c=>c.Kind==ActionKind.Leave || c.Kind==ActionKind.RestOption && !Offered(c));
        Note="";since=0;
        return true;
    }
}
