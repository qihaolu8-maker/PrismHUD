using System;
using System.Linq;

namespace PrismHUD;

// One scale for the entire mixed chest, never spliced into a model softmax.
// Only use information the local player can see. No future rewards or RNG.
internal readonly record struct RelicRating(int? Score,string Summary,string Detail)
{
    public static RelicRating Unrated=>new(null,"效果未核验，请看游戏说明","未收录这件遗物的规则，不对整箱指定首选。");
    public static int Lead(RelicRating[] items)
    {
        if(items.Length==0 || items.Any(x=>x.Score==null))return -1;
        int first=0;
        for(int i=1;i<items.Length;i++)if(items[i].Score>items[first].Score)first=i;
        return items[first].Score>=45 ? first : -1;
    }
}

internal sealed record BossFacts(int Hp,int MaxHp,int Cards,int Attacks,int Basics,int Curses,
    int TransformBasics,int Upgrades,int Cheap,int Expensive,int Energy,int Potions,int Capacity,
    int Act,bool Blitz,string[] Owned,bool NoHeal=false,int MultiEnchanted=0,bool Guard=false)
{
    public RelicRating Rate(string id)
    {
        bool Has(string key)=>Array.IndexOf(Owned,key)>=0;
        bool fragile=MaxHp>0 && Hp*3L<=MaxHp;
        bool hunt=Has("WHITE_STAR")||Has("BLACK_STAR");
        int cost=Expensive*3>=Cards?10:Expensive*5>=Cards?5:0;
        int mana=(Energy<=3?8:0)+cost;
        bool fast=Cheap*3>=Cards*2;
        int finesse=Math.Min(2,Basics+Curses);
        int late=Math.Clamp(Act-1,0,2);
        RelicRating R(int n,string why,string more)=>new(Math.Clamp(n,0,100),why,more);

        switch(id)
        {
            case "SLING_OF_COURAGE":
                return R(51+Math.Min(25,Attacks*45/Math.Max(1,Cards))+(hunt?9:0)+(Has("BAG_OF_MARBLES")?6:0),
                    "精英和 Boss 战开场 +3 力量",
                    $"牌组中有 {Attacks} 张攻击牌。"+(hunt?"已有精英奖励遗物，打精英更划算。":"普通战斗不触发。"));
            case "EMPTY_CAGE":
                return R(finesse==0?29:45+finesse*11+Math.Min(Basics,8)+Math.Min(Curses,2)*13,
                    Curses>0?$"可优先移除诅咒 ×{Curses}":Basics>=2?$"删 2 张牌 · 基础牌有 {Basics} 张":"先确认是否有两张想删的牌",
                    $"可精简基础牌 {Basics} 张，持久可移除诅咒 {Curses} 张。删除前注意保留防御。");
            case "RUNIC_DOME":
                return R(37+mana-(fragile?14:0)-(Guard?20:0),
                    "+1 能量 · 隐藏意图，影响接管",
                    "无法按可见意图估损。开启危险暂停时，AI 可能停在结束回合前。");
            case "COFFEE_DRIPPER":
                if(Has("FUSION_HAMMER"))return R(38+mana-(fragile&&!NoHeal?24:0),
                    "已有熔融之锤 · 营火双受限","休息和锻造都将受限，除非有其他营火收益，否则谨慎。");
                if(NoHeal)return R(70+mana,"+1 能量 · 已有禁疗",
                    "本就不能回血，但仍会失去休息触发的其他效果。");
                return R(61+mana-(fragile?31:0)+(Has("ETERNAL_FEATHER")?9:0),
                    fragile?"生命偏低 · 营火不能休息":"+1 能量 · 营火不能休息",
                    $"当前生命 {Hp}/{MaxHp}。失去营火休息选项，先确认其他回复来源。");
            case "FUSION_HAMMER":
                return R(73+mana-Math.Min(30,Upgrades*4)-(Has("COFFEE_DRIPPER")||NoHeal?20:0),
                    $"+1 能量 · 营火不能升级",
                    Has("COFFEE_DRIPPER")||NoHeal?"休息已受限或无法回血，再失去锻造会降低营火价值。":
                        $"有 {Upgrades} 张非基础牌可升级。核心牌已升级时损失较小。");
            case "BUSTED_CROWN":
                return R(51+mana+late*8+(Has("QUESTION_CARD")?7:0)-(Basics>=6?9:0),
                    "+1 能量 · 奖励少选项",
                    $"每次卡牌奖励少 1 个选项。当前有 {Basics} 张可移除基础牌，未成型时慎选。");
            case "CURSED_KEY":
                return R(61+mana+late*5-Math.Min(Curses,2)*8,
                    "+1 能量 · 开宝箱有诅咒",
                    "后续宝箱会增加诅咒风险，留出删牌机会。");
            case "SACRED_BARK":
                return R((Has("SOZU")?14:45)+Math.Min(Potions,3)*10+(Has("SOZU")?0:Math.Min(Capacity,5)*3),
                    Has("SOZU")?"已有添水 · 药水难补充":$"药效翻倍 · 现有药水 {Potions} 瓶",
                    $"可收益药水 {Potions} 瓶。"+(NoHeal?"已排除禁疗下的纯回复药水。":"收益取决于药水类型和补充机会。"));
            case "SOZU":
                return R(55+mana+Math.Min(Potions,3)*5-Math.Max(0,Capacity-Potions)*7-
                    (Has("SACRED_BARK")?22:0),"+1 能量 · 不能再获得药水",
                    $"当前药水 {Potions}/{Capacity}，无法再补充。已有药水相关遗物时损失更大。");
            case "RUNIC_PYRAMID":
                return R(78+(fast?6:0)-Math.Min(25,Curses*10)-(Has("SNECKO_EYE")?25:0),
                    "回合结束保留手牌","便于留牌配合。诅咒和难打出的高费牌可能占满手牌。");
            case "SNECKO_EYE":
                return R(59+cost*3-(fast?22:0)-(Has("RUNIC_PYRAMID")?24:0),
                    $"额外抽牌，费用随机 · 高费 {Expensive}",
                    "额外抽 2 张牌；费用随机化对低费连打不利。");
            case "VELVET_CHOKER":
                return R(62+mana-(fast?25:0),"+1 能量 · 每回合最多出 6 张",
                    $"基础 0–1 费牌有 {Cheap} 张。依靠连打或生成牌时慎选。");
            case "ASTROLABE":
                return R(34+Math.Min(TransformBasics,3)*16,"变化 3 张牌并升级",
                    $"有 {TransformBasics} 张可变化的基础牌。变化结果不确定。");
            case "PANDORAS_BOX":
                if(MultiEnchanted>0 && TransformBasics>0)
                    return R(24+Math.Min(8,TransformBasics)*8-(fragile?9:0)-Math.Min(30,MultiEnchanted*10),
                        "变化基础牌 · 先核对附魔",
                        $"含 {MultiEnchanted} 张可变化的多附魔基础牌。先核对是否愿意失去附魔，不预估随机结果。");
                return R(24+Math.Min(8,TransformBasics)*8-(fragile?9:0),
                    $"变化打击和防御 · 基础目标 {TransformBasics}",
                    "替换多张基础牌的收益较大，但可能失去稳定防御。");
            case "BLACK_STAR":
                return R(71-late*17-(fragile?16:0)+(Has("SLING_OF_COURAGE")?9:0),
                    "精英额外掉遗物","后续需要打精英才能回本，本身不立即增加战力。");
            case "CALLING_BELL":
                return R(80-Math.Min(Curses*8,24)-(Cards<14?10:0),
                    "三件遗物 · 代价是诅咒","短期提升较大，代价是铃铛诅咒。不预测具体掉落。");
            case "PHILOSOPHERS_STONE":
                return R(55+mana-(fragile?19:0),"+1 能量 · 敌人 +1 力量",
                    "多段攻击与多敌人战斗更危险，先考虑防御。");
            case "ECTOPLASM":
                return R(49+mana+(Blitz?17:late*6),"+1 能量 · 不再获得金币",
                    Blitz?"极速商店按次数选货，损失通常较小。":"仍可花已有金币，后续商店购买力下降。");
            default:return RelicRating.Unrated;
        }
    }
}
