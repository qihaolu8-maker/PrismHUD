using System;
using System.Collections.Generic;

namespace PrismHUD;

// Preview values only. No game objects, action delegates, draws or RNG.
// A line describes a continuation of one observed first move. It is never
// a queue: the owner must re-read and re-validate after every actual move.
internal sealed class BranchSearch
{
    internal const int MaxRows=48,MaxDepth=6,MaxChecks=98304,MaxSeen=16384;
    readonly TurnLine[] ranked;
    readonly bool comparable;
    internal int Count=>ranked.Length;
    internal int Seen {get;}
    internal int Checks {get;}
    internal int Depth {get;}
    internal bool Truncated {get;}
    internal string Status {get;}

    BranchSearch(string status,bool truncated=false,TurnLine[] lines=null,int seen=0,int checks=0,
        int depth=0,bool comparable=false)
    {
        Status=status;Truncated=truncated;ranked=lines??Array.Empty<TurnLine>();
        Seen=seen;Checks=checks;Depth=depth;this.comparable=comparable;
    }

    // TurnLine predates this search and contains an array. Do not expose the
    // engine's private copy even when a caller wants to reorder a UI preview.
    static TurnLine Snapshot(TurnLine line)=>line with{Steps=(HandStep[])line.Steps.Clone()};
    internal TurnLine[] Lines=>Array.ConvertAll(ranked,Snapshot);
    internal TurnLine ForChoice(int index){
        foreach(var line in ranked)if(line.Steps[0].ChoiceIndex==index)return Snapshot(line);
        return null;
    }

    // Only consider indices still allowed by the caller's live retry rules.
    // An unmodelled alternative is not a zero; ties belong to the original AI.
    internal int? Recommend(IReadOnlyCollection<int> allowed)
    {
        if(!comparable || Truncated || allowed==null || allowed.Count<2 || allowed.Count>Count)return null;
        ulong used=0;
        int n=0;
        TurnLine winner=null;
        bool tie=false;
        foreach(int index in allowed){
            if(++n>Count)return null;
            int i=0;
            while(i<Count && ranked[i].Steps[0].ChoiceIndex!=index)i++;
            if(i==Count || (used&(1UL<<i))!=0)return null;
            used|=1UL<<i;
            var r=ranked[i];
            if(!r.Verified || r.Potions!=0 || r.Reached!=0)return null;
            int cmp=winner==null?1:Score.Of(r).CompareTo(Score.Of(winner));
            if(cmp>0){winner=r;tie=false;}
            else if(cmp==0)tie=true;
        }
        return !tie && n==allowed.Count && winner is {Remaining:>0}?winner.Steps[0].ChoiceIndex:null;
    }

    // Prefer survival, then actual (capped) damage, then lower resource use.
    // Extra block above the known incoming damage does not improve a result.
    readonly record struct Score(int Remaining,int Damage,int Loss,int Reached,int Potions,int Cost,
        int Stars,int Length,bool Verified)
    {
        internal static Score Of(TurnLine l)=>new(l.Remaining,l.Damage,l.Loss,l.Reached,
            l.Potions,l.Cost,l.Stars,l.Steps.Length,l.Verified);
        internal int CompareTo(Score b){
            if(Remaining!=b.Remaining)return Remaining.CompareTo(b.Remaining);
            if(Damage!=b.Damage)return Damage.CompareTo(b.Damage);
            if(Loss!=b.Loss)return b.Loss.CompareTo(Loss);
            if(Reached!=b.Reached)return Reached.CompareTo(b.Reached);
            if(Potions!=b.Potions)return b.Potions.CompareTo(Potions);
            if(Cost!=b.Cost)return b.Cost.CompareTo(Cost);
            if(Stars!=b.Stars)return b.Stars.CompareTo(Stars);
            if(Length!=b.Length)return b.Length.CompareTo(Length);
            return Verified.CompareTo(b.Verified);
        }
    }

    readonly record struct State(ulong Cards,ulong Bottles,ulong Rows,int HP,int Block,Score Value);

    internal static BranchSearch Build(Threat hit,int stars,IReadOnlyList<HandStep> offers,int cardLimit,int depth=MaxDepth)
    {
        if(!hit.Complete || hit.UpdatingIntent || hit.RespawnFading || hit.PracticeTurns!=0 ||
           hit.HP>hit.MaxHP || hit.Energy<0 || stars<0 || hit.Block<0 || hit.Incoming<0 ||
           hit.Loss is not int forecast || forecast<0 || cardLimit<0 || depth<1 || offers==null)
            return new("战况未核实 · 不推演");
        if(offers.Count>MaxRows)return new("候选超限 · 未比较",true);
        depth=Math.Min(depth,MaxDepth);
        var hand=new HandStep[offers.Count];
        int count=0;
        bool additive=true;
        var foes=new Dictionary<int,(int Life,bool Vulnerable)>();
        for(int i=0;i<hand.Length;i++){
            var s=offers[i];
            if(!s.Valid(hit.Energy,stars) || s.Target< -1 || s.ChoiceIndex<0 ||
                s.Target<0 && (s.Endurance!=0 || s.Vulnerable))return new("候选数据不完整 · 不推演");
            if(!s.Potion && cardLimit==0)continue;
            if(s.Target>=0){
                var target=(s.Endurance,s.Vulnerable);
                if(!foes.TryAdd(s.Target,target) && foes[s.Target]!=target || foes.Count>hit.EnemyCount)
                    return new("目标状态不一致 · 不推演");
            }
            bool duplicate=false;
            for(int j=0;j<count;j++){
                ref readonly var other=ref hand[j];
                if(other==s){duplicate=true;break;}
                if(other.ChoiceIndex==s.ChoiceIndex)return new("候选索引冲突 · 不推演");
                if(other.Potion!=s.Potion || other.Slot!=s.Slot)continue;
                // A single physical card may have many target rows, but
                // cannot be two different cards or have two prices at once.
                if(other.Target==s.Target || other.Name!=s.Name || other.Cost!=s.Cost ||
                   other.Stars!=s.Stars || other.HpCost!=s.HpCost)
                    return new("槽位映射冲突 · 不推演");
            }
            if(duplicate)continue;
            hand[count++]=s;
            additive&=!s.AppliesVulnerable && s.HpCost==0;
        }
        if(count==0)return new("没有可推演动作");
        Array.Sort(hand,0,count,Comparer<HandStep>.Create((a,b)=>a.ChoiceIndex.CompareTo(b.ChoiceIndex)));
        int direct=Math.Max(0,hit.Incoming-hit.Block);
        bool hiddenLethal=hit.Details?.Lethal==true && direct<hit.HP;
        bool plain=direct==forecast && !hiddenLethal;
        int seen=0,checks=0,longest=0;
        bool cut=false;
        var lines=new List<TurnLine>(count);
        var path=new HandStep[depth];
        var damage=new int[depth];
        var saved=new HandStep[depth];
        // For purely additive effects the exact *row* subset, including
        // target assignment, identifies all remaining costs, HP and damage.
        // Dynamic vulnerability and mixed HP costs keep every ordering.
        var subsets=additive?new HashSet<ulong>():null;
        int maxSeen=0,maxChecks=0;
        State best=default;

        void Explore(State state,int first,int end){
            var score=state.Value;
            int n=score.Length;
            for(int i=first;i<end;i++){
                if(checks>=maxChecks || seen>=maxSeen){cut=true;return;}
                checks++;
                ref readonly var s=ref hand[i];
                ulong bit=1UL<<s.Slot;
                if(s.Potion?(state.Bottles&bit)!=0:(state.Cards&bit)!=0 || n-score.Potions>=cardLimit)continue;
                if(s.Cost>hit.Energy-score.Cost || s.Stars>stars-score.Stars || s.HpCost>=state.HP)continue;
                int left=s.Endurance;
                bool vulnerable=s.Vulnerable;
                if(s.Target>=0){
                    for(int j=0;j<n;j++)if(path[j].Target==s.Target){
                        left-=damage[j];vulnerable|=path[j].AppliesVulnerable;
                    }
                    if(left<=0)continue;
                }
                if(n>=depth){cut=true;return;}
                ulong rows=state.Rows|(1UL<<i);
                if(subsets!=null && !subsets.Add(rows))continue;
                seen++;longest=Math.Max(longest,n+1);
                bool estimate=vulnerable && !s.Potion && s.Damage>0;
                int amount=Math.Min(left,(s.Damage+(estimate?s.Damage/2:0))*s.Hits);
                int hp=(int)Math.Min(hit.MaxHP,(long)state.HP-s.HpCost+s.Heal);
                int block=state.Block+s.Block;
                // Never remove anticipated attacks on the strength of a
                // projected kill. Keep unresolved loss and lethal signals.
                int loss=Math.Max(plain?0:forecast,direct-block);
                var value=new Score(hiddenLethal?0:Math.Max(0,hp-loss),score.Damage+amount,loss,
                    score.Reached+(amount>0 && amount==left?1:0),score.Potions+(s.Potion?1:0),
                    score.Cost+s.Cost,score.Stars+s.Stars,n+1,
                    score.Verified && s.Verified && !estimate && !s.AppliesVulnerable && s.HpCost==0);
                var next=new State(s.Potion?state.Cards:state.Cards|bit,s.Potion?state.Bottles|bit:state.Bottles,
                    rows,hp,block,value);
                path[n]=s;damage[n]=amount;
                if(best.Value.Length==0 || value.CompareTo(best.Value)>0){
                    best=next;
                    Array.Copy(path,saved,n+1);
                }
                if(value.Reached<hit.EnemyCount)Explore(next,0,count);
            }
        }

        var start=new State(0,0,0,hit.HP,0,new Score{Verified=plain});
        for(int root=0;root<count;root++){
            // Independent quotas allow even the last legal root to compete.
            maxChecks=checks+MaxChecks/count;maxSeen=seen+MaxSeen/count;
            best=default;subsets?.Clear();
            Explore(start,root,root+1);
            var s=best.Value;
            if(s.Length>0)lines.Add(new TurnLine(saved[..s.Length],s.Cost,s.Stars,best.Block,s.Damage,s.Loss,s.Reached){
                Remaining=s.Remaining,Potions=s.Potions,Verified=s.Verified});
        }
        lines.Sort((a,b)=>{
            int cmp=Score.Of(b).CompareTo(Score.Of(a));
            return cmp!=0?cmp:a.Steps[0].ChoiceIndex.CompareTo(b.Steps[0].ChoiceIndex);
        });
        string status=cut?"已限深或截断 · 仅供参考":lines.Count==0?"没有可推演动作":
            !plain?"保留原估损 · 仅供参考":"仅推演当前可见效果";
        return new(status,cut,lines.ToArray(),seen,checks,longest,
            plain && hit.Level!=Danger.Lethal && hit.Details?.KillCount is not >0);
    }
}
