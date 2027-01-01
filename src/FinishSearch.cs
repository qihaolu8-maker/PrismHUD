using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

internal sealed record FinishEnemy(int Id,string Name,int HP,int Block,int Incoming,bool Vulnerable=false,
    int Slippery=0,int Cap=0,int Explosive=0,bool Revives=false,int Artifact=0,bool Verified=true);

// Target is the real combat ID, or -1 for a self / all-enemy action. Damage
// is per hit, before strength, weakness and vulnerability. Debuffs follow it.
internal sealed record FinishCard(int ChoiceIndex,int Slot,string Name,int Cost,int Stars,int Target,int Damage,
    int Hits=1,int Block=0,int Strength=0,bool ApplyVulnerable=false,bool All=false,bool Verified=true);

internal sealed record FinishInput(Threat Hit,int Stars,int CardLimit,int Strength,FinishEnemy[] Enemies,
    FinishCard[] Cards,bool Complete=true,bool Weak=false,string Dominion="")
{
    internal bool Same(FinishInput b)=>b!=null && Hit==b.Hit && Complete==b.Complete && Weak==b.Weak &&
        Dominion==b.Dominion && Strength==b.Strength && Stars==b.Stars && CardLimit==b.CardLimit &&
        Enemies.AsSpan().SequenceEqual(b.Enemies) && Cards.AsSpan().SequenceEqual(b.Cards);
}

internal sealed record FinishLine(TurnLine Line,int ThreatRemoved,bool Full)
{
    internal int Index=>Line.Steps[0].ChoiceIndex;
    internal bool Verified=>Line.Verified;
}

// No live actions, future cards, target-selection hooks or game objects.
// Each legal root gets its own share of the same total exploration budget.
internal sealed class FinishSearch
{
    internal const int MaxDepth=6,MaxRows=48,MaxEnemies=8,MaxSeen=16384,MaxChecks=98304;
    readonly FinishLine[] rows;
    readonly FinishInput snapshot;
    internal bool Matches(FinishInput input)=>snapshot?.Same(input)==true;
    readonly bool lethal;
    internal int Seen {get;}
    internal int Checks {get;}
    internal int Depth {get;}
    internal bool Truncated {get;}
    internal bool Complete {get;}
    internal bool Tied {get;}
    internal string Status {get;}
    static FinishLine Copy(FinishLine row)=>row==null?null:row with{
        Line=row.Line with{Steps=(HandStep[])row.Line.Steps.Clone()}};
    internal FinishLine Best=>Copy(rows.FirstOrDefault());
    internal FinishLine[] Rows=>Array.ConvertAll(rows,Copy);
    internal FinishLine ForChoice(int index)=>Copy(Array.Find(rows,r=>r.Index==index));

    FinishSearch(string status,bool truncated=false,FinishLine[] ranked=null,bool complete=false,
        bool lethal=false,int seen=0,int checks=0,int depth=0,FinishInput source=null)
    {
        Status=status;Truncated=truncated;Complete=complete;this.lethal=lethal;
        rows=ranked??[];Seen=seen;Checks=checks;Depth=depth;
        snapshot=source;
        bool dread=source?.Hit.InDread==true;
        Tied=rows.Length>1 && Rank(rows[0],dread)==Rank(rows[1],dread);
    }

    internal FinishLine Recommend(int model)
    {
        if(!Complete || Truncated || Tied || lethal || rows.Length<2 || snapshot.Hit.InDread)return null;
        var top=rows[0];
        if(top.Index==model || !top.Verified || top.Line.Remaining<=0 ||
           Array.Find(rows,r=>r.Index==model) is not {Verified:true} prior || prior.Full ||
           prior.Line.Remaining<=0 ||
           top.Line.Remaining<prior.Line.Remaining &&
               !(top.Full && top.Line.Steps.Length==1 && top.Line.BlastLoss==0 && top.Line.BlastSpent==0) ||
           !top.Full && top.ThreatRemoved<=prior.ThreatRemoved)return null;
        return Copy(top);
    }

    // Killing a more dangerous enemy is a preference, NOT permission to
    // erase its outgoing attack. Remaining always charges the original hit.
    // With Dread, prefer blocking a blast before it happens. For equal
    // survival and threat, retain real damage after breaking Slippery.
    static (bool,bool,int,int,int,int,int,int,int,int,int) Rank(int left,bool full,int removed,int kills,
        int length,int cost,int stars,int damage,int blast,bool dread)=>
        (left>0,full,removed,left,kills,dread?-blast:0,dread?damage:0,-length,-cost,-stars,damage);
    static (bool,bool,int,int,int,int,int,int,int,int,int) Rank(FinishLine row,bool dread)=>Rank(row.Line.Remaining,
        row.Full,row.ThreatRemoved,row.Line.Reached,row.Line.Steps.Length,row.Line.Cost,row.Line.Stars,row.Line.Damage,
        row.Line.BlastLoss,dread);

    struct Body
    {
        internal int HP,Block,Slippery,Artifact;
        internal bool Vulnerable;
    }

    struct State
    {
        internal ulong Used;
        internal int Cost,Stars,Strength,Block,Damage,Down,Kills,Removed,Slipped,Spent,BlastLoss;
        internal bool Verified;
    }

    static bool Valid(FinishCard c,Threat hit,int stars)
    {
        if(c==null || c.ChoiceIndex<0 || c.Slot is <0 or >=64 || c.Cost<0 || c.Cost>hit.Energy ||
           c.Stars<0 || c.Stars>stars || c.Target< -1 || c.All && c.Target>=0 ||
           c.Damage is <0 or >100000 || c.Hits is <1 or >100 || c.Damage==0 && c.Hits!=1 ||
           c.Block is <0 or >100000 || c.Strength is <0 or >100000)return false;
        if(c.Target>=0 || c.All)return (c.Damage>0 || c.ApplyVulnerable) && c.Block==0 && c.Strength==0;
        return c.Damage==0 && !c.ApplyVulnerable && (c.Strength>0)!=(c.Block>0);
    }

    static void HitEnemy(ref Body target,FinishEnemy enemy,int damage,int block,ref State state)
    {
        int spent=Math.Min(damage,target.Block);
        target.Block-=spent;
        damage-=spent;
        state.Damage+=spent;
        if(damage==0)return;
        if(enemy.Cap>0)damage=Math.Min(damage,enemy.Cap);
        if(target.Slippery>0){target.Slippery--;state.Slipped++;damage=1;}
        int loss=Math.Min(target.HP,damage);
        target.HP-=loss;state.Damage+=loss;
        if(target.HP>0)return;
        state.Down++;
        if(!enemy.Revives){state.Kills++;state.Removed+=enemy.Incoming;}
        int absorbed=(int)Math.Min(enemy.Explosive,(long)block+state.Block-state.Spent);
        state.Spent+=absorbed;
        state.BlastLoss+=enemy.Explosive-absorbed;
    }

    internal static FinishSearch Build(FinishInput input)
    {
        if(input is not {Enemies.Length:>0,Cards.Length:>0})return new("没有可核实的出牌候选");
        var hit=input.Hit;
        if(!hit.Complete || hit.UpdatingIntent || hit.RespawnFading || hit.PracticeTurns!=0 ||
           hit.HP>hit.MaxHP || hit.Block<0 || hit.Energy<0 || hit.Incoming<0 || hit.Loss is not int forecast ||
           forecast<0 || hit.EndDamage<0 || hit.EndLoss<0 || hit.DreadLimit<0 ||
           hit.EnemyCount!=input.Enemies.Length || input.Strength is < -100000 or >100000 ||
           input.CardLimit<0 || input.Stars<0)return new("战况或结算未核实");
        if(input.Cards.Length>MaxRows || input.Enemies.Length>MaxEnemies)return new("候选或目标超限",true);
        int limit=Math.Min(input.CardLimit,hit.DreadLimit??int.MaxValue);
        if(limit==0)return new("本回合不能继续出牌");
        var enemies=(FinishEnemy[])input.Enemies.Clone();
        var cards=(FinishCard[])input.Cards.Clone();
        var ids=new Dictionary<int,int>();
        long total=0;
        var bodies=new Body[MaxDepth+1][];
        for(int depth=0;depth<=MaxDepth;depth++)bodies[depth]=new Body[enemies.Length];
        for(int i=0;i<enemies.Length;i++){
            var e=enemies[i];
            if(e==null || e.Id<0 || !ids.TryAdd(e.Id,i) || e.HP<=0 || e.Block<0 || e.HP>int.MaxValue-e.Block ||
               e.Incoming<0 || e.Slippery<0 || e.Artifact<0 || e.Cap<0 || e.Explosive is <0 or >1000000)
                return new("敌方身份或效果未核实");
            total+=e.Incoming;
            bodies[0][i]=new(){HP=e.HP,Block=e.Block,Slippery=e.Slippery,Artifact=e.Artifact,Vulnerable=e.Vulnerable};
        }
        if(total!=hit.Incoming)return new("各目标来袭与当前总数不符");
        var choices=new HashSet<int>();
        for(int i=0;i<cards.Length;i++){
            var c=cards[i];
            if(!Valid(c,hit,input.Stars) || !choices.Add(c.ChoiceIndex) || c.Target>=0 && !ids.ContainsKey(c.Target))
                return new("手牌费用、索引或目标未核实");
            for(int j=0;j<i;j++){
                var other=cards[j];
                if(c.Slot==other.Slot && (c.Target<0 || other.Target<0 || c.Target==other.Target ||
                   (c with{Target=other.Target,ChoiceIndex=other.ChoiceIndex})!=other))
                    return new("手牌实体与目标不一致");
            }
        }
        Array.Sort(cards,(a,b)=>a.ChoiceIndex.CompareTo(b.ChoiceIndex));
        var targets=Array.ConvertAll(cards,c=>c.Target<0?-1:ids[c.Target]);
        int direct=hit.DirectLoss();
        bool hidden=hit.Details?.Lethal==true && direct<hit.HP;
        bool exact=forecast==direct && !hidden;
        bool known=exact && input.Complete && enemies.All(e=>e.Verified && !e.Revives);
        bool complete=known && cards.All(c=>c.Verified);
        int seen=0,checks=0,longest=0,maxChecks=0,maxSeen=0;
        bool cut=false;
        var path=new HandStep[MaxDepth];
        var lines=new FinishLine[cards.Length];
        FinishLine best=null;

        void Explore(State state,int depth,int begin,int end){
            if(depth>=limit)return;
            for(int i=begin;i<end;i++){
                if(checks>=maxChecks || seen>=maxSeen){cut=true;return;}
                checks++;
                var c=cards[i];
                int one=targets[i];
                ulong bit=1UL<<c.Slot;
                if((state.Used&bit)!=0 || c.Cost>hit.Energy-state.Cost || c.Stars>input.Stars-state.Stars ||
                   one>=0 && bodies[depth][one].HP==0)continue;
                int work=(c.All?enemies.Length:1)*c.Hits;
                if(depth==MaxDepth || work>maxChecks-checks){cut=true;return;}
                checks+=work;seen++;longest=Math.Max(longest,depth+1);
                var live=bodies[depth+1];
                bodies[depth].CopyTo(live,0);
                var next=state;
                next.Used|=bit;next.Cost+=c.Cost;next.Stars+=c.Stars;
                next.Block+=c.Block;next.Strength+=c.Strength;next.Verified&=c.Verified;
                int raw=c.Damage>0?Math.Max(0,c.Damage+state.Strength):0;
                int per=input.Weak?raw*3/4:raw;
                int from=one>=0?one:0,to=one>=0?one+1:c.All?enemies.Length:0;
                for(int k=0;k<c.Hits && next.BlastLoss<hit.HP;k++){
                    for(int t=from;t<to && next.BlastLoss<hit.HP;t++){
                        ref var target=ref live[t];
                        if(target.HP==0)continue;
                        int amount=target.Vulnerable?per+per/2:per;
                        if(input.Weak && target.Vulnerable && amount!=raw*9/8){
                            // The two possible rounding orders differ. Show
                            // the lower estimate only; no control authority.
                            next.Verified=false;complete=false;
                        }
                        HitEnemy(ref target,enemies[t],amount,hit.Block,ref next);
                    }
                }
                if(c.ApplyVulnerable)for(int t=from;t<to;t++){
                    if(live[t].HP==0)continue;
                    if(live[t].Artifact>0)live[t].Artifact--;
                    else live[t].Vulnerable=true;
                }
                var before=one>=0?bodies[depth][one]:default;
                var foe=one>=0?enemies[one]:null;
                path[depth]=new(c.Slot,c.Name,c.Cost,c.Stars,per,c.Block,c.Target,foe?.Name??(c.All?"全体":""),
                    before.HP+before.Block,c.Hits,c.ApplyVulnerable,before.Vulnerable,Verified:next.Verified,
                    ChoiceIndex:c.ChoiceIndex,TargetBlock:before.Block,Slippery:before.Slippery,
                    Explosive:foe?.Explosive??0,Cap:foe?.Cap??0);
                int endLoss=Math.Max(exact?0:forecast,hit.DirectLoss(next.Block-next.Spent));
                int loss=(int)Math.Min(int.MaxValue,(long)next.BlastLoss+endLoss);
                int left=hidden?0:Math.Max(0,hit.HP-loss);
                bool full=next.Kills==enemies.Length && next.BlastLoss<hit.HP;
                var rank=Rank(left,full,next.Removed,next.Kills,depth+1,next.Cost,next.Stars,next.Damage,next.BlastLoss,hit.InDread);
                if(best==null || rank.CompareTo(Rank(best,hit.InDread))>0){
                    var line=new TurnLine(path[..(depth+1)],next.Cost,next.Stars,next.Block,next.Damage,loss,next.Kills){
                        Remaining=left,Slipped=next.Slipped,BlastSpent=next.Spent,BlastLoss=next.BlastLoss,
                        Verified=next.Verified};
                    best=new(line,next.Removed,full);
                }
                if(next.Down<enemies.Length && next.BlastLoss<hit.HP)Explore(next,depth+1,0,cards.Length);
            }
        }
        for(int i=0;i<cards.Length;i++){
            maxChecks=checks+MaxChecks/cards.Length;maxSeen=seen+MaxSeen/cards.Length;
            best=null;
            Explore(new(){Strength=input.Strength,Verified=known},0,i,i+1);
            lines[i]=best;
        }
        Array.Sort(lines,(a,b)=>{
            int order=Rank(b,hit.InDread).CompareTo(Rank(a,hit.InDread));
            return order!=0?order:a.Index.CompareTo(b.Index);
        });
        string status=cut?"搜索已截断 · 仅供试算":!complete?"效果或候选未核实 · 仅供试算":
            hit.Level==Danger.Lethal || lines[0].Line.Remaining==0?"本轮有致命风险 · 不自动改荐":
            lines[0].Full?"基础伤害可覆盖全场":lines[0].Line.Reached>0?"部分目标可达线 · 未扣来袭":"未找到可核实的击杀";
        return new(status,cut,lines,complete,hit.Level==Danger.Lethal,seen,checks,longest,
            input with{Enemies=enemies,Cards=input.Cards.ToArray()});
    }
}
