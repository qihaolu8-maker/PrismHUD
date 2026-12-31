using System;
using System.Collections.Generic;
using System.Linq;
using static PrismHUD.MarketKind;
namespace PrismHUD;

public static class MarketCases
{
    public static int Run()
    {
        int checks=0;
        void Check(bool ok,string test){ if(!ok)throw new Exception(test);checks++; }
        MarketPlan Pick(MarketOffer[] offers,int gold=230,int slots=1,bool sozu=false,bool remove=true,
            string[] owned=null,int reserve=0,Func<int,int,int> pair=null)=>
            MarketPlan.Build(offers,gold,slots,sozu,remove,owned,reserve,pair);
        var relic=new MarketOffer(11,Relic,"RELIC","遗物",210,.55);
        var card=new MarketOffer(5,Card,"CARD","核心牌",90,.24,3,Why:"技能联动");
        var removal=new MarketOffer(25,Removal,"","删牌",75,.16,2);
        var potion=new MarketOffer(3,Potion,"P","药水",50,.05);
        var list=new[]{relic,card,removal,potion};
        var bundle=Pick(list);
        Check(bundle.Spent==165&&bundle.Balance==65&&bundle.FirstIndex==5&&bundle.Picks[1].Index==25,
            "two better purchases than a high-probability single relic");
        Check(bundle.Reason=="技能联动" && bundle.Line.Contains("165") && bundle.Line.Contains("65"),"honest rationale and arithmetic");
        var discounted=card with{Price=73,Name="活跃气氛",Probability=.999};
        var deal=Pick(new[]{discounted},107);
        Check(deal.Spent==73&&deal.Balance==34&&deal.Picks[0]==discounted,"107 minus actual sale price 73");
        Check(Pick(new[]{discounted},72).FirstIndex==-1,"unaffordable");
        Check(Pick(list,reserve:140).Picks.Single()==card,"respect savings reserve");
        Check(Pick(new[]{relic with{Probability=.01}}).Line.Contains("留金"),"skip beats overspending");
        Check(Pick(new[]{card with{Price=0}},0).FirstIndex==5,"legitimate free offer");
        Check(Pick(new[]{card with{Price=-1}}).FirstIndex==-1,"negative price");
        Check(Pick(new[]{card with{Available=false}}).FirstIndex==-1,"out of stock");
        Check(Pick(new[]{removal},remove:false).FirstIndex==-1,"nothing removable");
        Check(Pick(new[]{removal,removal with{Index=4}}).Picks.Length==1,"one removal in a quote");
        var pot=potion with{Probability=.5};
        Check(Pick(new[]{pot},sozu:true).Picks.Length==0&&Pick(new[]{pot},owned:new[]{"SOZU"}).Picks.Length==0,"cannot procure");
        Check(Pick(new[]{pot},slots:0).Picks.Length==0,"no free slot");
        Check(Pick(new[]{pot,pot with{Index=2}}).Picks.Length==1,"capacity across bundle");
        Check(Pick(new[]{pot,pot with{Index=2}},slots:2).Picks.Length==2,"available slots");
        Check(Pick(new[]{pot},owned:new[]{"SACRED_BARK"}).Value>Pick(new[]{pot}).Value,"existing potion synergy");
        Check(Pick(new[]{pot,relic with{Id="SOZU",Price=80}}).Picks.Length==1,"future prohibition conflict");
        var member=relic with{Id="MEMBERSHIP_CARD",Price=70};
        Check(Pick(new[]{member,card}).FirstIndex==11 && Pick(new[]{member,card},gold:149).Picks.Length==1,
            "discount first but don't assume unquoted prices");
        Check(Pick(new[]{card,card with{Price=0}}).FirstIndex==-1,"ambiguous decision indexes rejected");
        Check(Pick(new[]{card with{Probability=double.NaN}}).Picks.Length==0,"invalid model score");
        Check(Pick(new[]{card with{Probability=null}}).FirstIndex==5,"fit-only manual preview");
        var twin=card with{Index=7,Id="ALTERNATE",Price=80};
        Check(Pick(new[]{card,twin},90).FirstIndex==7,"same labels don't alias");
        var synergy=Pick(new[]{card,twin},pair:(x,y)=>x==5&&y==7?2:throw new Exception("wrong indexes"));
        Check(synergy.Value==Pick(new[]{card,twin}).Value+6,"original action pair gets a bounded bonus");
        Check(Pick(Enumerable.Range(0,25).Select(i=>card with{Index=i}).ToArray()).FirstIndex==-1,"bounded candidate list");
        Check(Pick(new[]{card with{Price=int.MaxValue}},int.MaxValue).FirstIndex==-1,"no price overflow");
        var random=new Random(3506);
        for(int test=0;test<120;test++){
            int gold=random.Next(520),reserve=random.Next(gold+1),slots=random.Next(4);
            var pool=Enumerable.Range(0,14).Select(i=>new MarketOffer(i*5,(MarketKind)random.Next(4),
                "id"+i,"test",random.Next(220),random.NextDouble(),random.Next(-1,4),random.Next(4)>0)).ToArray();
            var plan=Pick(pool,gold,slots,reserve:reserve);
            Check(plan.Spent==plan.Picks.Sum(x=>x.Price)&&plan.Balance==gold-plan.Spent&&plan.Balance>=reserve&&
                plan.Picks.Length<=3&&plan.Picks.Distinct().Count()==plan.Picks.Length&&plan.Picks.All(x=>x.Available)&&
                plan.Picks.Count(x=>x.Kind==Potion)<=slots&&plan.Picks.Count(x=>x.Kind==Removal)<=1,"budget / slots / unique");
            var reverse=Pick(pool.Reverse().ToArray(),gold,slots,reserve:reserve);
            Check(reverse.Picks.SequenceEqual(plan.Picks),"deterministic ties under stock reorder");
        }
        var f=new ShopFacts(42,77,1,7,3,0,16,15,11,4,7,3,2,6,1,3,1,"IRONCLAD",false);
        var more=new BlitzOffer("TwoMoreChoices",true);
        var a=new BlitzOffer("Relic",true);
        var b=new BlitzOffer("TwoRelics",true);
        var c=new BlitzOffer("CardRemoval",true);
        Check(f.Plan(new[]{more}).Order.Length==0,"no purchase for phantom capacity");
        Check(f.Plan(new[]{more,a}).Order.SequenceEqual(new[]{1}),"one useful slot already reachable");
        Check(f.Plan(new[]{more,a,b}).Order.SequenceEqual(new[]{0,2,1}),"one choice buys two goods");
        Check((f with{Choices=2}).Plan(new[]{more,a,b,c}).Order.SequenceEqual(new[]{2,0,1,3}),
            "take top item, then extend before running out");
        Check((f with{Choices=5}).Plan(new[]{more,a,b,c}).Grades[0].Points==0,"already enough choices");
        Check(f.Plan(new[]{more,a,b with{Stocked=false},new BlitzOffer("mod:unknown",true)}).Order.SequenceEqual(new[]{1}),
            "used or unknown rewards do not justify extension");
        Check((f with{Choices=0}).Plan(new[]{more,b}).Order.Length==0,"zero choices cannot restart");
        Check((f with{Choices=2,Removable=1}).Plan(new[]{c,c}).Order.Length==1,"one removable left");
        var belt=new BlitzOffer("Potions",true,ExpandsBelt:true);
        Check((f with{EmptyPotions=0}).Plan(new[]{belt}).Order.Length==1,"native belt grants one slot");
        Check((f with{EmptyPotions=0}).Plan(new[]{belt with{ExpandsBelt=false}}).Order.Length==0,"no fabricated modded slot");
        Check((f with{Sozu=true}).Plan(new[]{belt,more}).Order.Length==0,"no potion with Sozu");
        Check((f with{Choices=2,Upgrades=1}).Plan(new[]{new BlitzOffer("CardUpgrade",true),
            new BlitzOffer("RandomUpgrades",true)}).Order.Length==1,"upgrade slots shared");
        var stock=new[]{more,b,a,c,belt,new BlitzOffer("FullHealAndMaxHp",true)};
        for(int mask=0;mask<64;mask++)for(int k=0;k<=6;k++){
            var cfg=f with{Choices=k};
            var offers=stock.Select((item,i)=>item with{Stocked=(mask&(1<<i))!=0}).ToArray();
            var plan=cfg.Plan(offers);
            int left=k;var seen=new HashSet<int>();
            bool valid=true;
            foreach(int id in plan.Order){
                if(left--<=0||!seen.Add(id)||!offers[id].Stocked)valid=false;
                if(offers[id].Key=="TwoMoreChoices")left+=2;
            }
            Check(valid && (!seen.Contains(0)||seen.Count-1>k),"Blitz capacity, inventory and useful extension");
        }
        return checks;
    }
}
