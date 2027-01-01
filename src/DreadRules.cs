using System;

namespace PrismHUD;

internal sealed record DominionRule(string Key,string Name,string Effect,string Advice);

// Text explains the mechanic. It never supplies a damage number or creates
// a power. Combat estimates only use the current read of visible entities.
internal static class DreadRules
{
    internal static readonly DominionRule[] All=[
        new("KinDominion","同族小队","开局获得虚弱和脆弱，攻击和格挡都会打折。","按当前数值分配能量，优先考虑不依赖面板的减伤。"),
        new("CeremonialBeastDominion","仪式兽","敌人带仪式，拖得越久，攻击压力越大。","优先解决成长中的敌人，不为多叠一点格挡耗尽输出。"),
        new("VantomDominion","墨影幻灵","滑溜把每次穿盾伤害压至 1，消耗一层。","先用小伤害或连击破层，再出高伤牌。"),
        new("WaterfallGiantDominion","瀑布巨兽","带爆炸的敌人死亡时造成伤害，数值因敌而异。","先垫格挡再击杀。连续击杀前逐个核对爆炸值。"),
        new("KaiserCrabDominion","帝皇蟹","敌人开场带覆甲，后续会获得格挡。","留意敌方格挡增长，集中火力而不是分散伤害。"),
        new("TestSubjectDominion","实验体","敌人开场获得力量，多段攻击压力更大。","先核对多段来袭，优先削弱或解决连击目标。"),
        new("LagavulinMatriarchDominion","乐加维林族母","首回合结束时失去力量和敏捷。","趁属性未降尽早输出，后续按实际格挡值重算。"),
        new("SoulFyshDominion","灵魂异鱼","呼唤留在手中到回合末会失去生命，格挡无效。","尽量在结算前弃掉或消耗呼唤；不要只堆格挡。"),
        new("InsatiableDominion","无厌沙虫","回合末受到随回合数增长的伤害，可以格挡。","即使敌人没有攻击意图，也要给回合末伤害留盾。"),
        new("KnowledgeDemonDominion","知识恶魔","开局选择懒惰或失忆，分别限制出牌或影响起手。","懒惰时按剩余次数安排关键牌，零费牌也占次数。"),
        new("AeonglassDominion","永世沙漏","回合开始时加入凋萎。手中凋萎在回合末造成伤害。","先处理手中的凋萎，再按余下伤害补格挡。"),
        new("QueenDominion","女王","第二回合开始时获得虚弱、易伤和脆弱。","首回合尽早启动，下一回合重新核对伤害和格挡。")
    ];
    internal static DominionRule Find(string key)=>Array.Find(All,r=>r.Key==key);

    internal static Threat Apply(Threat live,DreadFacts data)
    {
        if(data==null || !live.PlayerTurn)return live;
        bool unknown=data.Uncertain || data.Hunger<0 || data.Wither<0 || data.Beckon<0 || data.Sloth<0 ||
            (long)data.Hunger+data.Wither>int.MaxValue || data.Boss && !string.IsNullOrEmpty(data.Dominion) ||
            !data.Boss && Find(data.Dominion)==null;
        int blast=0;bool slippery=false;
        foreach(var foe in data.Enemies){
            blast=Math.Max(blast,foe.Explosive);
            slippery|=foe.Slippery>0;
        }
        var hit=live with{InDread=true,UnclearDread=unknown,MaxBlast=blast,Slippery=slippery,
            EndDamage=unknown?0:data.Hunger+data.Wither,EndLoss=unknown?0:data.Beckon,
            DreadLimit=data.Sloth is >=0?data.Sloth:null};
        return hit;
    }

    // This is a reason to ask, not proof of a kill. Don't count a later
    // block, a delayed heal or an assumed victory as an answer to a blast.
    internal static bool ReviewKill(Threat hit,HandStep step)=>
        hit.InDread && hit.Complete && step is {Potion:false,Explosive:>0,Target:>=0,Damage:>0} &&
        step.Endurance>step.TargetBlock && step.Explosive>=(long)hit.HP+hit.Block-step.HpCost &&
        step.HitTarget(true,step.Endurance,step.Vulnerable,out _)==step.Endurance;
}
