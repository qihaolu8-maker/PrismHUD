using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

internal readonly record struct Grade(int? Points,string Why)
{
    internal string Letter=>Points switch{>=90=>"S",>=75=>"A",>=55=>"B",>=35=>"C",null=>"—",_=>"D"};
}
internal readonly record struct BlitzOffer(string Key,bool Stocked,bool Cursed=false,bool ExpandsBelt=false);
internal sealed record BlitzPlan(int[] Order,Grade[] Grades);

// A deterministic priority scale for the displayed offers; not trained values.
// No random reward is inspected in advance and no score is an action permission.
internal readonly record struct ShopFacts(int Hp,int MaxHp,int EmptyPotions,int Upgrades,int Basics,int Curses,
    int Cards,int Removable,int Transforms,int NonBasicUpgrades,int Attacks,int Expensive,int Enchanted,
    int Relics,int Act,int Energy,int Choices,string Character,bool Sozu,bool NoHeal=false)
{
    public Grade Rate(string key,bool cursed,bool expandsBelt=false)
    {
        int missing=MaxHp>0?Math.Clamp((int)(100L*(MaxHp-Hp)/MaxHp),0,100):0;
        int late=Math.Clamp(Act-1,0,2);
        int thin=Cards<=13?9:Cards>=25?-12:Cards>=20?-6:0;
        int room=Energy<=3&&Expensive*3>Cards?-7:0;
        int need=Attacks*3<Cards?6:0;
        int role=Character=="FOOL"&&Attacks<6?5:0;
        int card=thin+room+need+role;
        int improve=NonBasicUpgrades==0?0:15+Math.Min(8,NonBasicUpgrades);
        string deckWhy=thin<0?"牌组已厚，慎加牌":room<0?"高费牌较多":role>0?"愚者攻击牌偏少":
            need>0?"攻击牌占比较低":"按候选协同选择";
        (int value,string why)=key switch {
            "CardRemoval" when Removable==0 => (0,"没有可移除的牌"),
            "CardRemoval" when Curses>0 => (99,$"可移除诅咒 ×{Curses}"),
            "CardRemoval" when Basics>0 => (61+Math.Min(19,Basics*3)+late*4+(thin<0?6:0),$"可精简基础牌 ×{Basics}"),
            "CardRemoval" => (Cards>21?66:31,"确认是否有冗余牌"),
            "CardTransform" when Transforms==0 => (0,"无可变化目标"),
            "CardTransform" => (Basics>0?69+Math.Min(Basics,8):41,Basics>0?"优先考虑基础牌":"随机结果不确定"),
            "CardUpgrade" or "RandomUpgrades" when Upgrades==0 => (0,"没有可升级的牌"),
            "CardUpgrade" => (58+improve+late*4,$"可升级目标 ×{Upgrades}"),
            "RandomUpgrades" => (53+improve+Math.Min(12,Upgrades*2),"留意随机升级范围"),
            "CardEnchant" when Cards<=0 => (0,"没有可附魔的牌"),
            "CardEnchant" => (60+Math.Clamp(Cards-Enchanted,0,12),"先核对附魔目标"),
            "Potions" when Sozu => (0,"添水 · 无法获得药水"),
            "Potions" when expandsBelt => (52+Math.Clamp(EmptyPotions,0,1)*13+missing/4,"先增加 1 个药水槽，再分配药水奖励"),
            "Potions" when EmptyPotions<=0 => (0,"药水槽已满"),
            "Potions" => (39+Math.Min(28,EmptyPotions*13)+missing/4,$"空药水槽 ×{EmptyPotions}"),
            "FullHealAndMaxHp" when NoHeal => (27,"禁疗 · 仅计生命上限"),
            "FullHealAndMaxHp" => (27+missing+(missing>=60?34:0),$"已损失 {missing}% 生命"),
            "TwoMoreChoices" => (Choices<=1?107:94,"增加本店可选次数"),
            "Relic" or "TwoRelics" => (key=="TwoRelics"?109:82+Math.Max(0,7-Relics)+late*2,
                key=="TwoRelics"?"两件遗物，不增厚牌组":"遗物不占抽牌位"),
            "UpgradedRareCard" or "UpgradedRareCardReward" => (88+card,"升级稀有牌 · 看协同"),
            "RareCardReward" or "CardRewardOfEachRarity" => (76+card,deckWhy),
            "UpgradedCardReward" => (69+card+late*2,deckWhy),
            "EnchantedCardReward" => (69+card,"先核对附魔效果"),
            "CardRewards" => (62+card-late*4,deckWhy),
            "ColorlessCardReward" => (60+thin+room,"检查无色牌配合"),
            "PrismaticCardReward" => (52+thin+need,"跨角色联动不确定"),
            "Glam" => (59+thin,"查看华彩具体效果"),
            _ => (-1,"未知货物，手动核对")
        };
        if(value<0)return new Grade(null,why);
        if(cursed)
        {
            value-=24+Math.Min(12,Curses*5)+(Cards<=14?7:0);
            why="诅咒 · "+why;
        }
        return new Grade(Math.Clamp(value,0,100),why);
    }

    // A purchase consumes one choice, including TwoMoreChoices which first
    // grants two: net +1. An extension has no standalone utility. Score only
    // what it buys, so no recommendation to spend a pick on empty capacity.
    internal BlitzPlan Plan(BlitzOffer[] stock)
    {
        if(stock.Length is <1 or >6)return new(Array.Empty<int>(),Array.Empty<Grade>());
        var grades=new Grade[stock.Length];
        for(int i=0;i<stock.Length;i++){
            var item=stock[i];
            grades[i]=item.Stocked?Rate(item.Key,item.Cursed,item.ExpandsBelt):new Grade(null,"当前不可选");
        }
        int[] path=new int[stock.Length],best=new int[stock.Length];
        int bestScore=0,count=0,risk=0;
        bool Prefer(int n,int score,int curses){
            if(score!=bestScore)return score>bestScore;
            if(curses!=risk)return curses<risk;
            if(n!=count)return n<count;
            for(int i=0;i<n;i++){
                int a=path[i],b=best[i];if(a==b)continue;
                // Take high-value goods first; delay the extension until needed.
                int Priority(int j)=>stock[j].Key=="TwoMoreChoices"?0:grades[j].Points.GetValueOrDefault();
                if(Priority(a)!=Priority(b))return Priority(a)>Priority(b);
                return a<b;
            }
            return false;
        }
        void Visit(ShopFacts f,int used,int depth,int value,int curses){
            if(Prefer(depth,value,curses)){
                Array.Copy(path,best,depth);count=depth;bestScore=value;risk=curses;
            }
            if(f.Choices<=0 || depth==stock.Length)return;
            for(int i=0;i<stock.Length;i++){
                var item=stock[i];
                if(!item.Stocked || (used&(1<<i))!=0)continue;
                var grade=depth==0?grades[i]:f.Rate(item.Key,item.Cursed,item.ExpandsBelt);
                if(grade.Points is not int points || points<35)continue;
                int worth=points-34;
                var next=f with{Choices=f.Choices-1};
                switch(item.Key){
                    case "TwoMoreChoices":
                        if(f.Choices>=stock.Length-depth-1)continue;
                        worth=-2-(item.Cursed?24+Math.Min(12,f.Curses*5)+(f.Cards<=14?7:0):0);
                        next=next with{Choices=f.Choices+1};
                        break;
                    case "CardRemoval":
                        next=next with{Removable=f.Removable-1,Cards=Math.Max(0,f.Cards-1),
                            Curses=Math.Max(0,f.Curses-1),Basics=Math.Max(0,f.Basics-(f.Curses>0?0:1))};
                        break;
                    case "CardTransform":
                        next=next with{Transforms=f.Transforms-1,Basics=Math.Max(0,f.Basics-1)};
                        break;
                    case "RandomUpgrades":case "CardUpgrade":
                        int changed=item.Key=="RandomUpgrades"?2:1;
                        next=next with{Upgrades=Math.Max(0,f.Upgrades-changed),
                            NonBasicUpgrades=Math.Max(0,f.NonBasicUpgrades-changed)};
                        break;
                    case "FullHealAndMaxHp":next=next with{Hp=f.MaxHp};break;
                    case "Potions":
                        next=next with{EmptyPotions=Math.Max(0,f.EmptyPotions-(item.ExpandsBelt?1:2))};break;
                }
                path[depth]=i;
                Visit(next,used|(1<<i),depth+1,value+worth,curses+(item.Cursed?1:0));
            }
        }
        Visit(this,0,0,0,0);
        for(int i=0;i<stock.Length;i++){
            if(!stock[i].Stocked || stock[i].Key!="TwoMoreChoices")continue;
            int step=Array.IndexOf(best,i,0,count);
            string cost=stock[i].Cursed?"诅咒 · ":"";
            grades[i]=step<0?new Grade(0,cost+"次数已够或额外收益不足"):
                grades[i] with{Why=cost+(step==0?"净增 1 次，有可选货物":"计划第 "+(step+1)+" 步再扩充次数")};
        }
        return new(best[..count],grades);
    }

    public static int[] Priorities(IEnumerable<(int Id,int? Score,bool Stocked)> offers,int left)=>
        offers.Where(g=>g.Stocked && g.Score>=35).OrderByDescending(g=>g.Score).ThenBy(g=>g.Id)
              .Take(Math.Clamp(left,0,6)).Select(g=>g.Id).ToArray();
}
