using System;
using System.Collections.Generic;

namespace PrismHUD;

internal sealed record StyleRoute(string Style,TurnLine Line,int EquivalentTo=-1)
{
    // Verified describes the inputs, not the future combat result.
    internal bool Verified=>Line.Verified;
    internal bool Survives=>Line.Remaining>0;
    internal string Status=>!Survives?"仍有致命风险":Verified?"基础值已核对":"仅为估算";
}

// A value-only, display-only result. Reading a different opening does not run
// another search or expose the automatic retry selection API.
internal sealed class StyleComparison
{
    static readonly string[] styles={"稳血","抢攻","留药"};
    readonly TurnLine[][] openings;
    readonly TurnLine[] overall;
    internal int Count=>openings.Length;
    internal int Seen {get;}
    internal int Checks {get;}
    internal int Depth {get;}
    internal bool Truncated {get;}
    internal string Status {get;}
    internal HandStep[] Openings=>Array.ConvertAll(openings,row=>row[0].Steps[0]);

    internal StyleComparison(BranchSearch search,TurnLine[][] lines,TurnLine[] winners)
    {
        openings=lines;overall=winners;
        Seen=search.Seen;Checks=search.Checks;Depth=search.Depth;
        Truncated=search.Truncated;Status=search.Status;
        if(Count>0 && overall[0].Remaining==0)
            Status=Truncated?"搜索已截断 · 暂未找到生存路线":"已比较路线均有致命风险";
    }

    // Bind by the current decision index, not a card name, slot or array
    // offset. In particular, an expired index must not return global winners.
    internal StyleRoute[] Lines(int? choiceIndex=null)
    {
        if(Count==0)return [];
        var chosen=overall;
        if(choiceIndex.HasValue){
            chosen=Array.Find(openings,row=>row[0].Steps[0].ChoiceIndex==choiceIndex.Value);
            if(chosen==null)return [];
        }
        var output=new StyleRoute[styles.Length];
        for(int i=0;i<output.Length;i++){
            var line=chosen[i];
            int equivalent=-1;
            for(int j=0;j<i;j++){
                // Equal aggregate damage alone cannot conflate a different
                // enemy, bottle, physical card, or ordering.
                if(!line.Steps.AsSpan().SequenceEqual(chosen[j].Steps))continue;
                equivalent=j;break;
            }
            output[i]=new(styles[i],line with{Steps=(HandStep[])line.Steps.Clone()},equivalent);
        }
        return output;
    }
}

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

    readonly record struct State(ulong Cards,ulong Bottles,ulong Rows,int HP,int Block,Score Value,TurnImpact Impact=default);

    static TurnLine Materialize(State state,HandStep[] path)
    {
        var s=state.Value;
        return new TurnLine(path[..s.Length],s.Cost,s.Stars,state.Block,s.Damage,s.Loss,s.Reached){
            Remaining=s.Remaining,Potions=s.Potions,Verified=s.Verified,
            Slipped=state.Impact.Slipped,BlastSpent=state.Impact.Spent,BlastLoss=state.Impact.Loss};
    }

    // Optional two extra frontiers. The original Score is already the
    // health-first objective. Never prune a branch using a style preference.
    sealed class Styles
    {
        readonly List<TurnLine[]> roots=new();
        readonly TurnLine[] winners=new TurnLine[3];
        readonly HandStep[] attackPath=new HandStep[MaxDepth],savePath=new HandStep[MaxDepth];
        State attack,save;

        static bool Better(Score candidate,Score best,int style){
            if(best.Length==0)return true;
            if((candidate.Remaining>0)!=(best.Remaining>0))return candidate.Remaining>0;
            if(style==1 && candidate.Damage!=best.Damage)return candidate.Damage>best.Damage;
            if(style==2 && candidate.Potions!=best.Potions)return candidate.Potions<best.Potions;
            return candidate.CompareTo(best)>0;
        }

        internal void Observe(State next,HandStep[] path){
            if(Better(next.Value,attack.Value,1)){
                attack=next;Array.Copy(path,attackPath,next.Value.Length);
            }
            if(Better(next.Value,save.Value,2)){
                save=next;Array.Copy(path,savePath,next.Value.Length);
            }
        }

        internal void FinishRoot(TurnLine health){
            TurnLine[] lines=[health,Materialize(attack,attackPath),Materialize(save,savePath)];
            roots.Add(lines);
            for(int i=0;i<lines.Length;i++)
                if(winners[i]==null || Better(Score.Of(lines[i]),Score.Of(winners[i]),i))winners[i]=lines[i];
            attack=save=default;
        }
        internal StyleComparison Result(BranchSearch search)=>new(search,roots.ToArray(),winners);
    }

    internal static StyleComparison Compare(Threat hit,int stars,IReadOnlyList<HandStep> offers,int cardLimit,
        int depth=MaxDepth,int reserve=0,bool noPotions=false)
    {
        var styles=new Styles();
        return styles.Result(Search(hit,stars,offers,cardLimit,depth,styles,reserve,noPotions));
    }

    internal static BranchSearch Build(Threat hit,int stars,IReadOnlyList<HandStep> offers,int cardLimit,int depth=MaxDepth)=>
        Search(hit,stars,offers,cardLimit,depth,null);

    static BranchSearch Search(Threat hit,int stars,IReadOnlyList<HandStep> offers,int cardLimit,int depth,
        Styles styles,int reserve=0,bool noPotions=false)
    {
        if(!hit.Complete || hit.UpdatingIntent || hit.RespawnFading || hit.PracticeTurns!=0 ||
           hit.HP>hit.MaxHP || hit.Energy<0 || stars<0 || hit.Block<0 || hit.Incoming<0 ||
           hit.Loss is not int forecast || forecast<0 || cardLimit<0 || depth<1 || offers==null)
            return new("战况未核实 · 不推演");
        if(reserve is <0 or >2)return new("预留能量超出范围");
        if(hit.DreadLimit is int cap)cardLimit=Math.Min(cardLimit,cap);
        if(offers.Count>MaxRows)return new("候选超限 · 未比较",true);
        depth=Math.Min(depth,MaxDepth);
        var hand=new HandStep[offers.Count];
        int count=0;
        bool additive=true;
        var foes=new Dictionary<int,(int Life,bool Vulnerable,int Shield,int Slippery,int Explosive,int Cap)>();
        for(int i=0;i<hand.Length;i++){
            var s=offers[i];
            if(!s.Valid(hit.Energy,stars) || s.Target< -1 || s.ChoiceIndex<0 ||
                s.Target<0 && (s.Endurance!=0 || s.Vulnerable))return new("候选数据不完整 · 不推演");
            if(!s.Potion && cardLimit==0)continue;
            if(s.Target>=0){
                var target=(s.Endurance,s.Vulnerable,s.TargetBlock,s.Slippery,s.Explosive,s.Cap);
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
            additive&=s.Additive(hit.InDread);
        }
        if(count==0)return new("没有可推演动作");
        // Preview budgets never change the live threat, menu or automatic
        // recommendation. Validate all rows before narrowing the local copy.
        int spendable=Math.Max(0,hit.Energy-reserve);
        if(reserve!=0 || noPotions){
            int kept=0;
            additive=true;
            for(int i=0;i<count;i++){
                var step=hand[i];
                if(step.Cost>spendable || noPotions && step.Potion)continue;
                hand[kept++]=step;
                additive&=step.Additive(hit.InDread);
            }
            if(kept==0)return new("当前预算下没有可推演的首步");
            count=kept;
        }
        Array.Sort(hand,0,count,Comparer<HandStep>.Create((a,b)=>a.ChoiceIndex.CompareTo(b.ChoiceIndex)));
        int direct=hit.DirectLoss();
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
        // Dynamic vulnerability, mixed HP costs, shields before an explosion
        // and Slippery stacks all require preserving action order.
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
                if(s.Cost>spendable-score.Cost || s.Stars>stars-score.Stars || s.HpCost>=state.HP)continue;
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
                int amount=s.HitTarget(hit.InDread,left,estimate,out int slipped);
                bool killed=amount>0 && amount==left;
                int hp=state.HP-s.HpCost;
                var impact=state.Impact.Apply(hit,s,state.Block,slipped,killed,ref hp);
                if(hp>0)hp=(int)Math.Min(hit.MaxHP,(long)hp+s.Heal);
                int block=state.Block+s.Block;
                // Never remove anticipated attacks on the strength of a
                // projected kill. Keep unresolved loss and lethal signals.
                int atEnd=Math.Max(plain?0:forecast,hit.DirectLoss(block-impact.Spent));
                var value=new Score(hiddenLethal?0:Math.Max(0,hp-atEnd),score.Damage+amount,impact.Total(atEnd),
                    score.Reached+(killed?1:0),score.Potions+(s.Potion?1:0),
                    score.Cost+s.Cost,score.Stars+s.Stars,n+1,
                    score.Verified && s.Verified && !estimate && s.Additive(hit.InDread));
                var next=new State(s.Potion?state.Cards:state.Cards|bit,s.Potion?state.Bottles|bit:state.Bottles,
                    rows,hp,block,value,impact);
                path[n]=s;damage[n]=amount;
                if(best.Value.Length==0 || value.CompareTo(best.Value)>0){
                    best=next;
                    Array.Copy(path,saved,n+1);
                }
                styles?.Observe(next,path);
                if(hp>0 && value.Reached<hit.EnemyCount)Explore(next,0,count);
            }
        }

        var start=new State(0,0,0,hit.HP,0,new Score{Verified=plain});
        for(int root=0;root<count;root++){
            // Independent quotas allow even the last legal root to compete.
            maxChecks=checks+MaxChecks/count;maxSeen=seen+MaxSeen/count;
            best=default;subsets?.Clear();
            Explore(start,root,root+1);
            if(best.Value.Length>0){
                var line=Materialize(best,saved);
                lines.Add(line);
                styles?.FinishRoot(line);
            }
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
