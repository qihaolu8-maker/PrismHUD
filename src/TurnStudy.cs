using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// Legal actions from a single visible decision. Damage is per hit, before
// vulnerability. A newly applied debuff only affects subsequent attacks.
internal readonly record struct HandStep(int Slot,string Name,int Cost,int Stars,int Damage,int Block,
    int Target,string Enemy,int Endurance,int Hits=1,bool AppliesVulnerable=false,bool Vulnerable=false,
    bool Potion=false,int Heal=0,int HpCost=0,bool Verified=false,int ChoiceIndex=-1,
    int TargetBlock=0,int Slippery=0,int Explosive=0,int Cap=0)
{
    public string Label=>Name+(Target<0?"":" → "+Enemy);
    internal bool Valid(int energy,int stars)=>Slot is >=0 and <64 && Cost>=0 && Cost<=energy &&
        Stars>=0 && Stars<=stars && Damage is >=0 and <=100000 && Block is >=0 and <=100000 &&
        Hits is >=1 and <=100 && Heal is >=0 and <=100000 && HpCost>=0 &&
        (Damage>0 || Block>0 || Heal>0 || AppliesVulnerable) &&
        TargetBlock>=0 && Slippery>=0 && Cap>=0 && Explosive is >=0 and <=1000000 &&
        (Target>=0 ? Endurance>TargetBlock : !AppliesVulnerable && Damage==0 && TargetBlock==0 && !Reactive);
    internal bool Reactive=>Slippery>0 || Explosive>0 || Cap>0;
    internal bool Additive(bool dread)=>!AppliesVulnerable && HpCost==0 && !(dread && Reactive);

    // Endurance is HP + block. Only hits *through* the shield spend a layer.
    // Until depleted each such hit removes exactly one HP, so prior capped
    // hits can be recovered from damage already applied to this target alone.
    internal int HitTarget(bool dread,int left,bool boosted,out int slipped){
        slipped=0;
        int per=boosted?Damage+Damage/2:Damage;
        if(per==0)return 0;
        if(dread && (Slippery>0 || Cap>0)){
            int prior=Endurance-left;
            int shield=Math.Max(0,TargetBlock-prior);
            int layers=Slippery-Math.Max(0,prior-TargetBlock);
            int through=Hits-shield/per;
            if(through<=0)return Math.Min(left,per*Hits);
            // Hard to Kill caps each HP hit, not the portion spent on block.
            // The first penetrating strike may already have paid some shield.
            int capped=Cap>0?Math.Min(Cap,per):per;
            slipped=Math.Min(left-shield,Math.Min(Math.Max(0,layers),through));
            int loss=slipped>0?slipped+(through-slipped)*capped:
                Math.Min(capped,per-shield%per)+(through-1)*capped;
            return shield+Math.Min(left-shield,loss);
        }
        return Math.Min(left,per*Hits);
    }
}

// Explosion occurs on this kill, not at turn end. A later guard (or an
// unproven block component of this attack itself) cannot retroactively help.
internal readonly record struct TurnImpact(int Slipped,int Spent,int Loss)
{
    internal TurnImpact Apply(in Threat hit,in HandStep step,int block,int slipped,bool killed,ref int hp){
        int blast=hit.InDread && killed?step.Explosive:0;
        if(blast==0 && slipped==0)return this;
        int spent=(int)Math.Min(blast,(long)hit.Block+block-Spent);
        int loss=blast-spent;
        hp=Math.Max(0,hp-loss);
        return new(Slipped+slipped,Spent+spent,Loss+loss);
    }
    internal int Total(int atEnd)=>(int)Math.Min(int.MaxValue,(long)atEnd+Loss);
}

internal sealed record TurnLine(HandStep[] Steps,int Cost,int Stars,int Block,int Damage,int Loss,int Reached)
{
    internal int BlastLoss {get;init;}
    internal int BlastSpent {get;init;}
    internal int Slipped {get;init;}
    internal int Remaining {get;init;}
    internal int Potions {get;init;}
    internal bool Verified {get;init;}
    public string Route=>Steps.Length==0?"不再出牌":string.Join("  ›  ",Steps.Select(s=>s.Label));
}

internal sealed class TurnStudy
{
    internal readonly Threat Hit;
    internal readonly int Turn,Stars,Count,Bottles,Seen;
    internal readonly bool Truncated;
    internal readonly TurnLine[] Results=new TurnLine[3];
    // Keys are the exact live action indices, not card names or hand slots.
    // Do not reuse these dictionaries across decisions.
    internal readonly Dictionary<int,TurnLine> Frontiers=new();
    internal readonly Dictionary<int,TurnLine> VerifiedFrontiers=new();
    internal TurnLine Rescue {get;private set;}
    internal static readonly string[] Styles={"稳防","进攻","留能"};
    const int MaxRows=48,Depth=3;

    internal TurnStudy(Threat hit,int turn,int stars,IEnumerable<HandStep> offers,int cardLimit=Depth,int firstOnly=-1)
    {
        Hit=hit;Turn=turn;Stars=stars;
        if(!hit.Complete || hit.Energy<0 || stars<0 || hit.Incoming<0 || hit.Block<0 || hit.MaxHP<hit.HP)return;
        if(hit.DreadLimit is int cap)cardLimit=Math.Min(cardLimit,cap);
        var hand=offers.Where(s=>s.Valid(hit.Energy,stars) && (s.Potion || cardLimit>0)).Distinct()
            .OrderByDescending(s=>s.Verified).ThenBy(s=>s.Potion).ThenBy(s=>s.Slot).ThenBy(s=>s.Target)
            .Take(MaxRows+1).ToArray();
        Truncated=hand.Length>MaxRows;
        if(Truncated)hand=hand[..MaxRows];
        if(hit.InDread && hand.Where(x=>x.Target>=0).GroupBy(x=>x.Target).Any(group=>
            group.Select(x=>(x.Endurance,x.TargetBlock,x.Slippery,x.Explosive,x.Vulnerable,x.Cap)).Distinct().Skip(1).Any()))return;
        Count=hand.Where(s=>!s.Potion).Select(s=>s.Slot).Distinct().Count();
        Bottles=hand.Where(s=>s.Potion).Select(s=>s.Slot).Distinct().Count();
        var line=new HandStep[Depth];
        var active=new int[Depth];
        int direct=hit.DirectLoss();
        // Never turn a projection-specific lethal warning into a safe result.
        bool extraLethal=hit.Details?.Lethal==true && direct<hit.HP;
        bool plain=hit.Loss==direct && !extraLethal;
        bool mapped=!Truncated && hand.Where(s=>s.ChoiceIndex>=0).GroupBy(s=>s.ChoiceIndex).All(g=>g.Count()==1);
        int seen=0;
        TurnLine front=null,checkedFront=null;

        void Visit(int depth,ulong used,ulong bottles,int drinks,int energy,int starsUsed,int block,
            int damage,int reached,int hp,bool verified,bool defensive,TurnImpact impact){
            if(depth>0){
                seen++;
                int atEnd=hit.DirectLoss(block-impact.Spent);
                if(!plain)atEnd=Math.Max(atEnd,hit.Loss.Value);
                int remaining=extraLethal?0:Math.Max(0,hp-atEnd);
                int loss=impact.Total(atEnd);
                // Materialise a line only if it improves an existing result.
                TurnLine best=null;
                TurnLine Save()=>best??=new TurnLine(line[..depth],energy,starsUsed,block,damage,loss,reached){
                    Remaining=remaining,Potions=drinks,Verified=verified&&plain,
                    BlastLoss=impact.Loss,BlastSpent=impact.Spent,Slipped=impact.Slipped
                };
                bool Better(TurnLine prev,bool attack){
                    if(prev==null)return true;
                    if((remaining>0)!=(prev.Remaining>0))return remaining>0;
                    if(attack && damage!=prev.Damage)return damage>prev.Damage;
                    if(remaining!=prev.Remaining)return remaining>prev.Remaining;
                    if(damage!=prev.Damage)return damage>prev.Damage;
                    if(loss!=prev.Loss)return loss<prev.Loss;
                    if(reached!=prev.Reached)return reached>prev.Reached;
                    if(drinks!=prev.Potions)return drinks<prev.Potions;
                    if(energy!=prev.Cost)return energy<prev.Cost;
                    if(starsUsed!=prev.Stars)return starsUsed<prev.Stars;
                    return depth<prev.Steps.Length;
                }
                for(int rule=0;rule<3;rule++){
                    if(rule==2 && energy>=hit.Energy)continue;
                    if(Better(Results[rule],rule==1))Results[rule]=Save();
                }
                if(mapped && line[0].ChoiceIndex>=0){
                    if(Better(front,false))front=Save();
                    if(verified && plain){
                        if(Better(checkedFront,false))checkedFront=Save();
                        // Manual advice only. Never assume an enemy's forecast
                        // disappears, even if the damage estimate reaches zero HP.
                        if(defensive && direct>=hit.HP && remaining>0 &&
                            (Rescue==null || drinks<Rescue.Potions || drinks==Rescue.Potions && Better(Rescue,false)))
                            Rescue=Save();
                    }
                }
            }
            if(depth==Depth || hp==0 || hit.InDread && reached>=hit.EnemyCount)return;
            // Ordered search: at most 48 + 48*47 + 48*47*46 visits. A potion
            // and a card may share a slot number; each has its own usage mask.
            foreach(ref readonly var next in hand.AsSpan()){
                // A hand cue only needs continuations of the already chosen
                // action. Never run the other root searches for a badge.
                if(depth==0 && firstOnly>=0 && next.ChoiceIndex!=firstOnly)continue;
                ulong bit=1UL<<next.Slot;
                if(next.Potion ? (bottles&bit)!=0 : (used&bit)!=0 || depth-drinks>=cardLimit)continue;
                if(next.Cost>hit.Energy-energy || next.Stars>stars-starsUsed || next.HpCost>=hp)continue;
                int targetLife=next.Endurance;
                bool vulnerable=next.Vulnerable;
                if(next.Target>=0){
                    for(int j=0;j<depth;j++)if(next.Target==line[j].Target){
                        targetLife-=active[j];
                        vulnerable|=line[j].AppliesVulnerable;
                    }
                    if(targetLife<=0)continue;
                }
                // The default 1.5x per hit is for the preview only. Relics,
                // powers and mods can alter this value or block the debuff.
                bool estimate=vulnerable && !next.Potion && next.Damage>0;
                int dmg=next.HitTarget(hit.InDread,targetLife,estimate,out int slipped);
                bool killed=dmg>0 && dmg==targetLife;
                int health=hp-next.HpCost;
                var after=impact.Apply(hit,next,block,slipped,killed,ref health);
                if(health>0)health=(int)Math.Min(hit.MaxHP,(long)health+next.Heal);
                line[depth]=next;active[depth]=dmg;
                if(depth==0)front=checkedFront=null;
                Visit(depth+1,next.Potion?used:used|bit,next.Potion?bottles|bit:bottles,drinks+(next.Potion?1:0),
                    energy+next.Cost,starsUsed+next.Stars,block+next.Block,damage+dmg,
                    reached+(killed?1:0),health,
                    verified&&next.Verified&&!estimate&&next.ChoiceIndex>=0&&!(hit.InDread&&next.Reactive),
                    defensive&&next.HpCost==0&&(next.Block>0 || health>hp),after);
                // DFS finishes a root's full subtree before changing its
                // first move. Publish each frontier once, not at every leaf.
                if(depth==0 && front!=null){
                    Frontiers[next.ChoiceIndex]=front;
                    if(checkedFront!=null)VerifiedFrontiers[next.ChoiceIndex]=checkedFront;
                }
            }
        }
        Visit(0,0,0,0,0,0,0,0,0,hit.HP,true,true,default);
        Seen=seen;
    }
}
