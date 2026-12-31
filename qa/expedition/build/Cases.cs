using System;
using System.Linq;

namespace PrismHUD;

public static class RoadmapCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);n++;}
        DeckProfile Deck(params DeckCard[] cards)=>new("战士",3,0,cards,Array.Empty<string>());
        DeckCard attack=new("STRIKE","打击",DeckKind.Attack,1,Basic:true);
        DeckCard block=new("DEFEND","防御",DeckKind.Skill,1,Blocks:true,Basic:true);
        DeckCard grit=new("TRUE_GRIT","坚毅",DeckKind.Skill,1,Blocks:true);
        DeckCard embrace=new("DARK_EMBRACE","黑暗之拥",DeckKind.Power,2);
        var deck=Deck(attack,attack,attack,block,block,grit,block,block);
        DeckPick Pick(DeckCard card,int? price=null)=>new(card,deck.Evaluate(card),false,price,Gain:deck.Gain(card));
        var before=deck.Gain(embrace);
        var offer=new DeckOffers("商店卡牌",new[]{Pick(embrace,81),Pick(embrace with {Name="模组",Native=false}),Pick(embrace,80)},80);
        var early=deck.Roadmap(offer,1,2,15,"WATERFALL_GIANT_BOSS","瀑布巨人");
        Check(early.Stage=="第 1 幕 · 前段" && early.Gap.Contains("坚毅"),"early engine source");
        Check(early.Candidate.Contains("黑暗之拥") && early.Candidate.Contains("坚毅"),"specific candidate link");
        Check(early.Boss=="瀑布巨人" && early.Preparation.Contains("蒸汽"),"visible boss");
        Check(deck.Gain(embrace)==before && !offer.Items[2].Model,"explanation did not rerank");
        var hidden=deck.Roadmap(offer with {Gold=79},2,14,15,"WATERFALL_GIANT_BOSS","");
        Check(hidden.Candidate=="" && hidden.Boss=="首领未确认" && hidden.Preparation.StartsWith("通用"),"budget and hidden identity");
        Check(hidden.Stage.EndsWith("收尾") && hidden.Goal.Contains("即战力"),"late plan");
        var upgrade=new DeckOffers("可选升级",new[]{new DeckPick(embrace,deck.Evaluate(embrace),true)},0);
        var main=Deck(attack,attack,attack,grit,embrace,block,block,block);
        var mid=main.Roadmap(upgrade,2,7,15,"TEST_SUBJECT_BOSS","实验体");
        Check(mid.Goal.Contains("消耗循环") && mid.Gap.Contains("坚毅") && mid.Stage.EndsWith("中段"),"identified engine");
        Check(mid.Candidate=="" && mid.Preparation.Contains("多阶段"),"no upgrade as new candidate");
        var unknown=main.Roadmap(null,3,-1,-1,"MOD_BOSS","模组");
        Check(unknown.Stage=="第 3 幕" && unknown.Preparation.StartsWith("通用"),"unknown mechanics");
        var partial=Deck(attack,attack with {Native=false}).Roadmap(offer,1,1,15,null,null);
        Check(partial.Candidate=="" && partial.Goal.Contains("核对"),"insufficient evidence");
        var weak=Deck(Enumerable.Repeat(attack,8).ToArray());
        var advice=weak.Roadmap(null,3,15,15,"KAISER_CRAB_BOSS","双敌");
        Check(advice.Gap.Contains("0/8") && advice.Preparation.Contains("先补防守"),"specific gap changes boss priorities");
        Check(advice.Stage.EndsWith("首领层"),"boss row");
        const string icon="res://images/ui/run_history/";
        Check(BuildRoadmap.IconKey(null)==null && BuildRoadmap.IconKey(icon+"unknown.png")==null,"hidden icon");
        Check(BuildRoadmap.IconKey(icon+"mod/queen_boss.png")==null &&
              BuildRoadmap.IconKey("res://other/queen_boss.png")==null,"replacement icon");
        foreach(var id in "AEONGLASS CEREMONIAL_BEAST KAISER_CRAB KNOWLEDGE_DEMON LAGAVULIN_MATRIARCH QUEEN SOUL_FYSH TEST_SUBJECT THE_INSATIABLE THE_KIN VANTOM WATERFALL_GIANT".Split(' ')){
            Check(BuildRoadmap.IconKey(icon+id.ToLowerInvariant()+"_boss.png")==id+"_BOSS","icon "+id);
            var known=main.Roadmap(null,3,9,15,id+"_BOSS","可见");
            Check(!known.Preparation.StartsWith("通用"),id);
        }
        return n;
    }
}
