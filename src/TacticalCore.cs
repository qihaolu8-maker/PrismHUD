using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PrismHUD;

// No game references: these decisions can be replayed without a running client.
internal enum Danger { Waiting, Unknown, Covered, Exposed, Heavy, Lethal }

// Immediate, base-value cost only. This is not an end-turn simulation:
// the bottle can change both the player's block and the attacking enemies.
internal readonly record struct ActionCost(int Before,int After,int Spent,bool Curse)
{
    internal bool Risk=>After<=1;
    internal string Compact=>$"自伤后约 {After} 血";
    internal string Line=>Curse?$"蓝蜡烛 · 无视格挡 · 生命约 {Before} → {After}":
        $"污浊 · 耗 {Spent} 挡 · 生命约 {Before} → {After}";

    internal static ActionCost? Candle(int hp,int block)=>hp>0 && block>=0?
        new(hp,hp-1,0,true):null;
    internal static ActionCost? Foul(int hp,int block,decimal damage)
    {
        // Do not guess the game's rounding for a modded fractional amount.
        if(hp<=0 || block<0 || damage<=0 || damage>int.MaxValue || damage!=decimal.Truncate(damage))return null;
        int spent=Math.Min(block,(int)damage);
        return new(hp,Math.Max(0,hp-((int)damage-spent)),spent,false);
    }
}

internal readonly record struct Threat(int HP,int MaxHP,int Block,int Energy,int Incoming,
    int EnemyCount,int Attacks,int Unreadable,bool PlayerTurn)
{
    public static Threat Waiting => new(0,0,0,0,0,0,0,0,false);
    public bool Complete => PlayerTurn && EnemyCount>0 && Unreadable==0 && HP>0 && !UnclearDread;
    public Projection? Details {get;init;}
    public bool RespawnFading {get;init;}
    public bool UpdatingIntent {get;init;}
    public int PracticeTurns {get;init;}
    public int Turn {get;init;}
    public string Sources {get;init;}
    // Incoming remains the sum of visible enemy intents. These are separate
    // turn-end costs. Don't add them again to an opaque model loss estimate.
    internal bool InDread {get;init;}
    internal bool UnclearDread {get;init;}
    internal int? DreadLimit {get;init;}
    internal int EndDamage {get;init;}
    internal int EndLoss {get;init;}
    internal int MaxBlast {get;init;}
    internal bool Slippery {get;init;}
    internal bool HasEndCost=>EndDamage>0 || EndLoss>0;
    internal string DreadNote=>!InDread?"":UnclearDread?"恐惧 · 领地或结算未核实，先核对现场":
        HasEndCost?$"恐惧 · 回合末可挡 {EndDamage} · 失血 {EndLoss}"+(Complete?" · 已计入估损":""):
        DreadLimit is int cap?$"恐惧 · 懒惰限制 · 本回合还能出 {cap} 张牌":
        MaxBlast>0?$"恐惧 · 单次爆炸最高 {MaxBlast} · 击杀前先留盾":
        Slippery?"恐惧 · 先用小伤害破除滑溜，再打重击":"";
    internal int DirectLoss(int extraBlock=0)=>(int)Math.Min(int.MaxValue,
        Math.Max(0L,(long)Incoming+EndDamage-Block-extraBlock)+EndLoss);
    public int? Loss => !Complete?null:HasEndCost?Math.Max(Details?.Loss??0,DirectLoss()):
        Details?.Loss??DirectLoss();
    public int? Remaining => Loss is int n ? Math.Max(0,HP-n) : null;
    public Danger Level => !PlayerTurn ? Danger.Waiting : !Complete ? Danger.Unknown :
        Remaining==0 || Details?.Lethal==true ? Danger.Lethal : Loss==0 ? Danger.Covered :
        (long)Loss*4>=HP ? Danger.Heavy : Danger.Exposed;
    public string Caption => Level switch {
        Danger.Waiting=>"等待行动", Danger.Unknown=>UnclearDread?"领地待核":"意图不明", Danger.Covered=>"已覆盖",
        Danger.Exposed=>"将损血", Danger.Heavy=>"高危", _=>"致命风险"
    };
    public string Damage => !PlayerTurn?"—":Complete?Incoming.ToString():Incoming>0?$"{Incoming} + ?":"?";
    public string LossText => Loss is int n ? n==0?"0":"−"+n : "—";

    static readonly Regex Visible=new(@"^\s*(\d{1,7})(?:\s*[xX×*＊]\s*(\d{1,4}))?\s*$",
        RegexOptions.CultureInvariant);
    public static int? Attack(string text,bool multi)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>64)return null;
        var match=Visible.Match(text);
        if(!match.Success || (multi && !match.Groups[2].Success) ||
           !int.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int damage))return null;
        int repeat=1;
        if(match.Groups[2].Success && (!int.TryParse(match.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out repeat) || repeat<1))return null;
        long sum=(long)damage*repeat;
        return sum>int.MaxValue ? null : (int)sum;
    }
}

internal enum Channel { Battle, Cards, Route, Buy, Potion, Relic, Event, Camp, Loot, Discard }
internal enum Rule { Manual, Ask, Auto }
internal enum Preset { Auto, Careful, Assist, Learn, Custom }
internal enum LayoutMode { Smart, Fixed, Strip }
internal readonly record struct PotionOpinion(string Reason,bool Ask);

internal sealed class Policy
{
    public static readonly string[] Channels={"战斗出牌","选牌与跳过","地图选路","普通商店","使用药水","领取遗物","事件选择","营火操作","其他领奖","丢弃药水"};
    public static readonly string[] Profiles={"全自动","谨慎","辅助","学习","自定"};
    public static readonly string[] States={"手动","询问","自动"};
    readonly Rule[] rules=new Rule[Channels.Length];
    public Preset Mode {get;private set;}
    public bool Guard=true;
    // Opt-in exception to the score margin only, never to the safety gates.
    public bool BlastPriority {get;set;}
    // 0: raw model, 1: review lethal lines only, 2: compare close calls too.
    public int Tactics=2;
    // Non-combat planning: model only, display comparisons, or ask on a change.
    public int Campaign=2;
    public int Reserve=0;
    ulong intentUntil;
    object waitingRoom,waitingPlayer,waitingOrigin;
    int waitingTurn;
    public bool CheckingIntent=>intentUntil!=0;
    public void ClearWait(){intentUntil=0;waitingRoom=waitingPlayer=waitingOrigin=null;waitingTurn=0;}
    bool SameWait(object room,object player,int turn,object origin)=>
        ReferenceEquals(room,waitingRoom) && ReferenceEquals(player,waitingPlayer) &&
        turn==waitingTurn && ReferenceEquals(origin,waitingOrigin);
    public bool IntentDue(ulong now,object room,object player,int turn,object origin=null){
        if(!SameWait(room,player,turn,origin))ClearWait();
        return CheckingIntent && now>=intentUntil;
    }
    public bool WaitForIntent(Threat live,ulong now,object room,object actor,object origin=null)
    {
        bool respawn=live.RespawnFading && live.EnemyCount==1 && live.Unreadable==1;
        if(!Guard || this[Channel.Battle]!=Rule.Auto || (!respawn&&!live.UpdatingIntent) ||
           !live.PlayerTurn || live.EnemyCount<1 || live.Unreadable<1 || live.HP<=0 || live.Complete ||
           room==null || actor==null){
            ClearWait();
            return false;
        }
        if(!CheckingIntent || !SameWait(room,actor,live.Turn,origin)){
            intentUntil=now+1250;waitingRoom=room;waitingPlayer=actor;waitingTurn=live.Turn;waitingOrigin=origin;
        }
        return now<intentUntil;
    }
    public bool NoDrive=> Mode is Preset.Assist or Preset.Learn;
    public Policy(){Set(Preset.Auto);}
    public Rule this[Channel c]=>rules[(int)c];
    public void Set(Preset p)
    {
        Mode=p;
        if(p==Preset.Custom)return;
        Guard=true;
        foreach(Channel c in Enum.GetValues<Channel>())
            rules[(int)c]=NoDrive?Rule.Manual:
                p==Preset.Careful && c is not (Channel.Battle or Channel.Loot) ? Rule.Ask : Rule.Auto;
    }
    public void Change(Channel c,Rule r)
    {
        Mode=Preset.Custom;
        rules[(int)c]=Enum.IsDefined(r)?r:Rule.Manual;
    }
    static Rule SemiRule(Channel ch)=>ch switch{
        Channel.Battle or Channel.Potion or Channel.Loot=>Rule.Auto,
        Channel.Buy=>Rule.Manual,
        _=>Rule.Ask
    };
    public bool IsSemiAuto {
        get{
            if(Mode!=Preset.Custom || !Guard)return false;
            for(int i=0;i<rules.Length;i++)if(rules[i]!=SemiRule((Channel)i))return false;
            return true;
        }
    }
    public void SemiAuto()
    {
        Mode=Preset.Custom;
        Guard=true;
        for(int i=0;i<rules.Length;i++)rules[i]=SemiRule((Channel)i);
    }
    public Rule Effective(Channel c,bool endingTurn,Threat threat)
    {
        if(NoDrive || endingTurn && Guard && (!threat.Complete || threat.Level==Danger.Lethal))
            return Rule.Manual;
        return this[c];
    }
    public bool CanClaim(Channel c,bool originallyAllowed)=>originallyAllowed && !NoDrive && this[c]==Rule.Auto;
}

// Compact, immutable explanation. Never retain a game object in the journal.
internal sealed record DecisionBrief(int Floor,int Turn,string Subject,string Original,string Action,string Why);

internal sealed record ActionStamp(object Screen,object Room,object Actor,object Item,object Target,object Frame,
    string Key,int Selected,int Turn,int Hp,int Block,int Energy,int Left,int Count,int BottleSlot=-1,bool Discard=false)
{
    public DecisionBrief Brief {get;init;}
    public bool CanReserve {get;init;}
    public string Prompt(string kind,string action)=>BottleSlot>=0?$"第 {BottleSlot+1} 槽 · {action}":$"{kind} · {action}";
    public bool Same(ActionStamp o)=>o!=null && ReferenceEquals(Screen,o.Screen) &&
        ReferenceEquals(Room,o.Room) && ReferenceEquals(Actor,o.Actor) && ReferenceEquals(Item,o.Item) &&
        ReferenceEquals(Target,o.Target) && ReferenceEquals(Frame,o.Frame) && Key==o.Key &&
        Selected==o.Selected && Turn==o.Turn && Hp==o.Hp && Block==o.Block && Energy==o.Energy && Left==o.Left && Count==o.Count &&
        BottleSlot==o.BottleSlot && Discard==o.Discard && Brief==o.Brief && CanReserve==o.CanReserve;
}

// A consent token allows exactly one subsequent matching native submission.
// No button invokes the game action itself or permanently grants permission.
internal sealed class Consent
{
    public ActionStamp Pending {get;private set;}
    public string Description {get;private set;}="";
    ulong validUntil;
    public bool Waiting => Pending!=null;
    public bool Armed => Waiting && validUntil!=0;
    public void Expire(ulong now){if(Armed && now>validUntil)validUntil=0;}
    public void Clear(){Pending=null;Description="";validUntil=0;}
    public bool Approve(ActionStamp seen,ulong now)
    {
        if(seen==null || !ReferenceEquals(seen,Pending)||Armed)return false;
        validUntil=now+3500;
        return true;
    }
    public bool Request(ActionStamp action,string description,ulong now)
    {
        if(action.Same(Pending) && Description==description)
        {
            if(Armed && now<=validUntil){Clear();return true;}
            validUntil=0;
            return false;
        }
        Pending=action;
        Description=description;
        validUntil=0;
        return false;
    }
}

internal readonly record struct Region(float X,float Y,float W,float H,float Weight=1)
{
    public float Penalty(float x,float y,float w,float h)
    {
        float dx=Math.Max(0,Math.Min(X+W,x+w)-Math.Max(X,x));
        float dy=Math.Max(0,Math.Min(Y+H,y+h)-Math.Max(Y,y));
        return dx*dy*Weight/Math.Max(1,Math.Min(W*H,w*h));
    }
}

internal static class Avoidance
{
    // Blitz uses two rows with the outer goods near the quarter points.
    // Budget a side gutter, preserving the chosen font scale instead of
    // stretching a normal panel or covering the outer goods and back arrow.
    public static float ShopLane(float viewport,float zoom,float width)
    {
        float gutter=viewport*.15f/zoom;
        return gutter>=width ? 0 : Math.Clamp(MathF.Floor(gutter),246,320);
    }

    // Rank only a small set of dock points. Never mutate the user's saved anchor.
    public static (float x,float y,float penalty) Best(float vw,float vh,float w,float h,float px,float py,
        IReadOnlyList<Region> occupied,bool keepSide=false)
    {
        float xmax=Math.Max(0,vw-w), ymax=Math.Max(0,vh-h);
        px=Math.Clamp(px,0,xmax);py=Math.Clamp(py,0,ymax);
        float left=Math.Min(12,xmax),right=Math.Max(0,xmax-12),top=Math.Min(vh*.114f,ymax);
        float bottom=Math.Max(top,ymax-12);
        float bx=px,by=py,cost=float.MaxValue,penalty=0;
        void Try(float x,float y)
        {
            float blocked=0;
            for(int i=0;i<occupied.Count;i++)blocked+=occupied[i].Penalty(x,y,w,h);
            float distance=(Math.Abs(x-px)+Math.Abs(y-py))/Math.Max(1,vw+vh);
            float score=blocked+distance*.40f;
            if(score<cost){cost=score;penalty=blocked;bx=x;by=y;}
        }
        Try(px,py);
        // The comparison card often needs only a small vertical nudge past
        // the meter, not a jump to a different side of the chest.
        if(keepSide)
            foreach(var r in occupied){
                if(r.Penalty(px,py,w,h)<=0)continue;
                Try(px,Math.Clamp(r.Y+r.H+1,0,ymax));
                Try(px,Math.Clamp(r.Y-h-1,0,ymax));
            }
        foreach(float x in new[]{left,right,xmax*.5f}){
            Try(x,top); Try(x,bottom); Try(x,(top+bottom)/2);
        }
        return(bx,by,penalty);
    }
}
