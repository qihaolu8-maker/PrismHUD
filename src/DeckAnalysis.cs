using System;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

// No live card objects, probabilities, callback delegates or controller references.
// A line is evidence about the permanent deck, not an estimate of a run's odds.
internal enum DeckKind { Other, Attack, Skill, Power, Curse }
internal readonly record struct DeckCard(string Id,string Name,DeckKind Kind,int Energy,
    bool X=false,bool Blocks=false,bool Basic=false,bool Upgraded=false,bool Enchanted=false,
    bool Removable=false,bool Upgradable=false,bool Native=true,bool Uncertain=false)
{
    internal bool PlayableType=>Kind is DeckKind.Attack or DeckKind.Skill or DeckKind.Power;
    internal bool Known=>Native && !Uncertain && PlayableType && !string.IsNullOrWhiteSpace(Id);
    internal int Bucket=>X?4:Energy<0?5:Math.Min(Energy,3);
    internal string Fee=>X?"X 费":Energy<0?"—":Energy+" 费";
}

internal sealed record Fit(string Tag,string Reason,int Level=0,int? BaseGain=null);
internal readonly record struct DeckGain(int Points,string Reason,bool Reliable)
{
    internal string Delta=>Points.ToString("+0;-0;0");
    internal string Label=>Reliable?"构筑 "+Delta:"未计分";
}
internal sealed record DeckPick(DeckCard Card,Fit Fit,bool Model,int? Price=null,string Upgrade="",DeckGain? Gain=null);
internal sealed record DeckPlan(string Name,string Why);
internal sealed record DeckOffers(string Title,DeckPick[] Items,int Gold);

// Conservative, version-specific pairs. A starter attack or a generic skill
// is not an engine. An enabling card should not be counted as its own payoff.
internal sealed partial class DeckProfile
{
    sealed record Path(string Name,HashSet<string> Inputs,HashSet<string> Outputs,HashSet<string> Gear,bool Zero,bool Chain)
    {
        internal bool Input(DeckCard c)=>Inputs.Contains(c.Id) && (!Zero || c.Bucket==0);
    }
    sealed record Link(Path Path,int Sources,int Payoffs,int Relics,int Cards,string SourceName,string PayoffName,
        int Distinct,bool BeyondStarter)
    {
        public bool Linked=>Sources>0 && (Relics>0 || Payoffs>0 && Distinct>=2 && BeyondStarter);
        // Distinct pieces carry more evidence than repeated copies.
        public int Weight=>Distinct*3+Math.Min(Cards-Distinct,2)+(Linked?12:0)+Math.Min(Relics,2);
        public string Detail=>$"启动牌 {Sources} 张  ·  联动牌 {Payoffs} 张"+(Relics>0?$"  ·  遗物 {Relics} 件":"");
    }
    static HashSet<string> Keys(string s)=>new(s.Split(' ',StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
    static Path Pair(string name,string sources,string gains,string gear="",bool zero=false,bool chain=false)
        =>new(name,Keys(sources),Keys(gains),Keys(gear),zero,chain);
    static readonly HashSet<string> Starter=Keys("BASH NEUTRALIZE SURVIVOR ZAP DUALCAST BODYGUARD UNLEASH FALLING_STAR VENERATE FOOLISH_SHOT");
    static readonly Path[] Paths={
        Pair("消耗循环","BURNING_PACT CINDER CORRUPTION FIEND_FIRE HAVOC SECOND_WIND STOKE TRUE_GRIT PURITY",
            "ASHEN_STRIKE DARK_EMBRACE EVIL_EYE FEEL_NO_PAIN FORGOTTEN_RITUAL PACTS_END"),
        Pair("失血联动","BLOODLETTING BLOOD_WALL BRAND BREAKTHROUGH CRIMSON_MANTLE HEMOKINESIS INFERNO OFFERING",
            "RUPTURE INFERNO SPITE TEAR_ASUNDER"),
        Pair("格挡转攻","BARRICADE IMPERVIOUS SHRUG_IT_OFF SECOND_WIND UNMOVABLE FLAME_BARRIER FEEL_NO_PAIN",
            "BODY_SLAM JUGGERNAUT"),
        Pair("小刀连击","BLADE_DANCE BLADE_OF_INK BLADE_SYMPHONY CLOAK_AND_DAGGER FAN_OF_KNIVES HIDDEN_DAGGERS INFINITE_BLADES LEADING_STRIKE STORM_OF_STEEL THE_MOON UP_MY_SLEEVE",
            "ACCURACY KNIFE_TRAP PHANTOM_BLADES FAN_OF_KNIVES FINISHER AFTERIMAGE","KUNAI SHURIKEN ORNAMENTAL_FAN",chain:true),
        Pair("弃牌循环","ACROBATICS CALCULATED_GAMBLE DAGGER_THROW HIDDEN_DAGGERS PREPARED SHADOW_STEP STORM_OF_STEEL SURVIVOR TOOLS_OF_THE_TRADE",
            "REFLEX TACTICIAN HAND_TRICK MASTER_PLANNER","TINGSHA TOUGH_BANDAGES"),
        Pair("中毒叠加","BOUNCING_FLASK CORROSIVE_WAVE DEADLY_POISON ENVENOM HAZE NOXIOUS_FUMES OUTBREAK POISONED_STAB SNAKEBITE",
            "ACCELERANT BUBBLE_BUBBLE MIRAGE OUTBREAK","SNECKO_SKULL"),
        Pair("充能球","BALL_LIGHTNING CHAOS CHILL COLD_SNAP COOLHEADED CONSUMING_SHADOW DARKNESS GLACIER HIBERNATE ICE_LANCE LIGHTNING_ROD RAINBOW SHADOW_SHIELD STORM TEMPEST ZAP",
            "BARRAGE BIASED_COGNITION CAPACITOR COMPILE_DRIVER DEFRAGMENT DUALCAST FOCUSED_STRIKE HOTFIX LOOP MODDED MULTI_CAST QUADCAST SYNCHRONIZE","DATA_DISK GOLD_PLATED_CABLES"),
        Pair("状态牌联动","BOOST_AWAY GUNK_UP OVERCLOCK TURBO",
            "COMPACT FLAK_CANNON ITERATION ROCKET_PUNCH SMOKESTACK TRASH_TO_TREASURE"),
        Pair("厄运累积","BLIGHT_STRIKE COUNTDOWN DEATH DEATHBRINGER END_OF_DAYS NEGATIVE_PULSE NO_ESCAPE OBLIVION REAPER_FORM SCOURGE UNDERWORLD",
            "DEATHS_DOOR NO_ESCAPE SHROUD TIMES_UP"),
        Pair("灵魂循环","CAPTURE_SPIRIT DIRGE GLIMPSE_BEYOND GRAVE_WARDEN REAVE SEANCE SEVERANCE",
            "DEVOUR_LIFE HAUNT SOUL_STORM"),
        Pair("铸造巨剑","BEAT_INTO_SHAPE BIG_BANG BULWARK CONQUEROR FURNACE REFINE_BLADE SPOILS_OF_BATTLE SUMMON_FORTH THE_SMITH WROUGHT_IN_WAR",
            "PARRY SEEKING_EDGE SWORD_SAGE CONQUEROR"),
        Pair("星辰供给","BIG_BANG CONVERGENCE GATHER_LIGHT GENESIS GLOW HIDDEN_CACHE KNOCKOUT_BLOW ROYAL_GAMBLE SHINING_STRIKE SOLAR_STRIKE THE_SEALED_THRONE VENERATE",
            "ALIGNMENT ASTRAL_PULSE BLACK_HOLE CLOAK_OF_STARS COMET CONSTELLATION CRESCENT_SPEAR DYING_STAR GAMMA_BLAST GUIDING_STAR METEOR_SHOWER NEUTRON_AEGIS RADIATE REFLECT RESONANCE SEVEN_STARS STARDUST"),
        Pair("旋律联动","CHO_BARBS CHO_FIRM CHO_KI CHO_READY KI_CHANT KI_HOP KI_VERSE KI_WHIP WAH_BLAST WAH_CHO WAH_CHO_KI WAH_HAMMER WAH_KI WAH_SWEEP WAH_TOUCH",
            "CODA CHO_LIMBS HARMONIC_SHIELD KI_REST LULLABY MELODIC_SHOT MOTIF RHYTHM_STRIKE STEADY_CADENCE TUNE VIOLENT_CHORD"),
        Pair("瞄准射击","ARCHERY BRACE CHO_READY HONING NOCK SHOW_OFF",
            "BLOSSOM_SHOT DIVINE_SHOT HEAVY_SHOT MELODIC_SHOT RAIN_SHOT REPEAT_SHOT SKY_SHOT TWIN_SHOT"),
        // Additional complementary roles verified against the bundled catalog.
        // No class lock: an Ancient or a mod may offer another hero's card.
        Pair("力量多段","INFLAME DEMON_FORM FIGHT_ME PROWESS STRENGTH",
            "TWIN_STRIKE SWORD_BOOMERANG WHIRLWIND FIGHT_ME"),
        Pair("易伤追击","BASH BREAK THUNDERCLAP UPPERCUT DOMINATE",
            "CRUELTY VICIOUS BULLY DISMANTLE DOMINATE","PAPER_PHROG"),
        Pair("敏捷防线","FOOTWORK PROWESS",
            "BACKFLIP BLUR CLOAK_AND_DAGGER DEFLECT DODGE_AND_ROLL LEG_SWEEP FINESSE"),
        Pair("冰霜风暴","CHILL COLD_SNAP COOLHEADED GLACIER HIBERNATE ICE_LANCE RAINBOW","HAILSTORM"),
        Pair("闪电引爆","BALL_LIGHTNING LIGHTNING_ROD RAINBOW STORM TEMPEST ZAP","TESLA_COIL VOLTAIC"),
        Pair("零费回收","BEAM_CELL CLAW FTL GO_FOR_THE_EYES CHILL TURBO BOOST_AWAY BOOT_SEQUENCE HOTFIX OVERCLOCK SLICE",
            "ALL_FOR_ONE SCRAPE",zero:true,chain:true),
        Pair("能力引擎","CREATIVE_AI MACHINE_LEARNING ECHO_FORM LOOP CAPACITOR DEFRAGMENT BUFFER COOLANT",
            "STORM SIGNAL_BOOST"),
        Pair("召唤协击","AFTERLIFE BODYGUARD DIRGE LEGION_OF_BONE NECRO_MASTERY PULL_AGGRO REANIMATE",
            "BONE_SHARDS PROTECTOR SACRIFICE UNLEASH"),
        Pair("造牌联动","MANIFEST_AUTHORITY BUNDLE_OF_JOY QUASAR SPECTRUM_SHIFT DISCOVERY",
            "ARSENAL PILLAR_OF_CREATION SUPERMASSIVE"),
        Pair("悲喜转换","BRIGHTEN_UP ENNUI JEST MOURNING_BLOW RUMMAGE SELF_DEPRECATE SORROWFUL_STRIKE VITRIOL",
            "ALL_IS_WELL ANGUISH ECSTASY GROWTH OPTIMISM PUNCH_OF_JOY")
    };
    static readonly HashSet<string> Draw=Keys(
        "ACROBATICS ADRENALINE BACKFLIP BATTLE_TRANCE BIG_BANG BURNING_PACT CALCULATED_GAMBLE COMPILE_DRIVER COOLHEADED DAGGER_THROW DARK_EMBRACE DEEP_STRETCH ESCAPE_PLAN EXPERTISE FETCH FINESSE FLASH_OF_STEEL FTL GLIMMER GLOW GUIDING_STAR IMPATIENCE ITERATION KI_HOP MACHINE_LEARNING MASTER_OF_STRATEGY MODDED MOTIF NEUROSURGE OFFERING OVERCLOCK POMMEL_STRIKE PREDATOR PREPARED REBOOT REFLEX ROCKET_PUNCH SCRAPE SCRAWL SHRUG_IT_OFF SKIM SOUL SPOILS_OF_BATTLE STEADY_CADENCE SWEEPING_BEAM THINKING_AHEAD TOOLS_OF_THE_TRADE TRICK_SHOT");
    // Useful stand-alone cards (e.g. Backflip without Dexterity) still fill
    // holes. Only penalize missing prerequisites for dedicated payoff cards.
    static readonly HashSet<string> Dependent=Keys(
        "DARK_EMBRACE FEEL_NO_PAIN RUPTURE ACCURACY KNIFE_TRAP REFLEX TACTICIAN ACCELERANT BUBBLE_BUBBLE DEFRAGMENT TRASH_TO_TREASURE HAUNT SOUL_STORM SWORD_SAGE BLACK_HOLE CRUELTY VICIOUS HAILSTORM VOLTAIC SIGNAL_BOOST ARSENAL PILLAR_OF_CREATION ALL_IS_WELL ECSTASY OPTIMISM");
    static bool DrawsCard(DeckCard card)=>card.Known && Draw.Contains(card.Id);
    readonly DeckCard[] deck;
    readonly Link[] paths;
    readonly bool confused,choker;
    internal readonly string Name;
    internal readonly int Energy,Relics,Blocks,Draws,Special;
    internal readonly int[] Axes=new int[6],Fees=new int[6];
    internal int Count=>deck.Length;
    bool Limited=>Count>0 && Special*2>=Count;
    internal readonly DeckPlan Main,Need,Remove,Forge;
    internal readonly string Secondary;
    internal readonly int Components;
    internal bool Heavy=>!confused && Energy>0 && Energy<=3 && Fees[2]+Fees[3]>=3 && 3*(Fees[2]+Fees[3])>=Count;
    internal bool ShortBlock=>Count>=8 && 5*Blocks<Count;
    internal bool ShortDraw=>Count>=12 && 10*Draws<Count;
    internal bool ShortAttack=>Count>=8 && 4*Axes[0]<Count;
    internal DeckProfile(string name,int energy,int relics,DeckCard[] cards,string[] gear)
    {
        Name=name;Energy=energy;Relics=relics;deck=cards;
        var active=gear.ToHashSet(StringComparer.Ordinal);
        confused=active.Contains("SNECKO_EYE");
        choker=active.Contains("VELVET_CHOKER");
        foreach(var c in cards){
            Fees[c.Bucket]++;
            if(c.Kind==DeckKind.Attack)Axes[0]++;
            if(c.Kind==DeckKind.Skill)Axes[1]++;
            if(c.Kind==DeckKind.Power)Axes[2]++;
            if(c.Bucket<2)Axes[3]++;
            if(c.Upgraded)Axes[4]++;
            if(c.Enchanted)Axes[5]++;
            if(c.Blocks)Blocks++;
            if(DrawsCard(c))Draws++;
            if(!c.Native || c.Uncertain)Special++;
        }
        paths=Paths.Where(f=>!(confused&&f.Zero)).Select(f=>{
            int a=0,b=0,n=0;
            bool beyond=false;
            var pieces=new HashSet<string>(StringComparer.Ordinal);
            string start=null,payoff=null;
            foreach(var c in cards){
                if(!c.Known)continue;
                bool x=f.Input(c),y=f.Outputs.Contains(c.Id);
                if(x){a++;start??=c.Name;}
                if(y){b++;payoff??=c.Name;}
                if(x||y){n++;pieces.Add(c.Id);beyond|=!c.Basic&&!Starter.Contains(c.Id);}
            }
            return new Link(f,a,b,f.Gear.Count(active.Contains),n,start,payoff,pieces.Count,beyond);
        }).OrderByDescending(s=>s.Weight).ToArray();
        var tracks=Limited?Array.Empty<Link>():paths.Where(s=>s.Linked).Take(2).ToArray();
        Components=tracks.Length==0?0:tracks[0].Distinct+tracks[0].Relics;
        Main=tracks.Length==0?new("尚未定型",Limited?"至少半数牌效果未核实":"先看即时输出、格挡与过牌"):new(tracks[0].Path.Name,tracks[0].Detail);
        Secondary=tracks.Length<2?"":tracks[1].Path.Name;
        Need=Priority();
        Remove=Removal();
        Forge=Upgrade();
    }

    DeckPlan Priority()
    {
        if(ShortBlock)return new("补格挡",$"{Count} 张牌中，{Blocks} 张标有格挡");
        if(ShortAttack)return new("看输出",$"攻击牌仅 {Axes[0]} 张，核对其他伤害来源");
        if(Heavy)return new("降费用",$"{Energy} 能量，已有 {Fees[2]+Fees[3]} 张固定 2 费以上牌");
        if(ShortDraw)return new("补过牌",$"{Count} 张牌中识别到 {Draws} 张抽牌组件");
        if(choker && paths.Any(s=>s.Linked&&s.Path.Chain))return new("控制连打","天鹅绒项圈限制出牌次数，优先单卡收益");
        if(Components==0){
            var half=paths.FirstOrDefault(s=>s.Sources>0&&s.Payoffs==0&&s.Distinct>=2&&s.BeyondStarter);
            if(half!=null)return new("找联动",$"{half.Path.Name} · 已有 {half.Sources} 张启动牌，尚缺收益牌");
        }
        if(confused)return new("看联动","异蛇之眼在场，不用原费判断卡手");
        if(Count>=22)return new("控厚度","优先能补短板或接上已有联动的牌");
        return new("看联动","比较本轮收益，不必提前锁定流派");
    }
    DeckPlan Removal()
    {
        bool Plain(DeckCard c)=>c.Native && !c.Uncertain && c.Removable && !c.Upgraded && !c.Enchanted;
        foreach(var c in deck)if(Plain(c)&&c.Kind==DeckKind.Curse&&c.Id!="GUILTY")
            return new(c.Name,"先核对诅咒副作用");
        foreach(var kind in new[]{DeckKind.Attack,DeckKind.Skill}){
            if(kind==DeckKind.Attack?Axes[0]<4 || (Axes[0]-1)*4<Count-1:Blocks<4 || (Blocks-1)*5<Count-1)continue;
            foreach(var c in deck)if(Plain(c)&&c.Basic&&c.Kind==kind)
                return new(c.Name,kind==DeckKind.Attack?"精简基础攻击":"精简基础防御");
        }
        return new("先保留","没有明显的精简目标");
    }
    DeckPlan Upgrade()
    {
        var best=deck.Where(c=>c.Known && c.Upgradable)
            .Select(c=>(Card:c,Rank:Evaluate(c,true))).OrderByDescending(x=>x.Rank.Level)
            .ThenBy(x=>x.Card.Basic).FirstOrDefault();
        return best.Rank==null?new("暂不指定","无已识别的可升级目标"):
            new(best.Card.Name,best.Rank.Level>0?best.Rank.Reason:"对照锻造预览再定");
    }

    // Only a source and a different payoff score as a two-card purchase.
    // Avoid overvaluing a pair when the same engine is already online.
    internal int CandidatePair(DeckCard a,DeckCard b)
    {
        if(!a.Known || !b.Known || a.Id==b.Id || Count==0 || Limited)return 0;
        int best=0;
        foreach(var side in paths){
            var f=side.Path;
            if(f.Input(a)&&f.Outputs.Contains(b.Id) || f.Input(b)&&f.Outputs.Contains(a.Id))
                best=Math.Max(best,side.Linked?1:2);
        }
        return best;
    }

    // Incremental evidence for ONE candidate, independent of price and model
    // probability. A synergy, a gap and a penalty are each counted at most once.
    internal DeckGain Gain(DeckCard card)
    {
        if(!card.Known || Count==0 || Limited)
            return new(0,card.Uncertain?"附魔未完全核实":"无法可靠比较构筑",false);
        var fit=Evaluate(card);
        int points=fit.BaseGain??fit.Level;
        string why=fit.Reason;
        if(fit.Level==3 && (ShortBlock&&card.Blocks || ShortDraw&&DrawsCard(card) || ShortAttack&&card.Kind==DeckKind.Attack)){
            points++;why+=" · 补短板";
        }
        if(choker && paths.Any(s=>s.Path.Chain && s.Path.Input(card))){
            points-=2;why="项圈限制连打 · "+why;
        }
        if(Heavy && card.Bucket is 2 or 3){
            points-=2;
            if(fit.Level>=0)why="高费压力 · "+why;
        }
        if(deck.Count(d=>d.Native&&d.Id==card.Id)>=2){
            points-=2;
            if(fit.Level>=0)why="已有同名牌 · "+why;
        }
        if(Count>=22 && points<=0 && fit.Level==0){points--;why="牌组偏厚，先核对是否值得加入";}
        return new(Math.Clamp(points,-6,6),why,true);
    }

    internal Fit Evaluate(DeckCard c,bool owned=false)
    {
        if(!c.Known)return new("待核对",c.Uncertain?"附魔效果未完全核实":"仅统计属性，未推断特殊卡牌效果");
        string missing=null;
        string Links(string example,int count)=>count>1?$"与{example}等 {count} 张联动":$"与{example}联动";
        foreach(var s in paths){
            bool start=s.Path.Input(c),end=s.Path.Outputs.Contains(c.Id);
            if(!start&&!end)continue;
            if(start&&end&&s.Relics==0&&!deck.Any(x=>x.Known&&x.Id!=c.Id &&
                (s.Path.Input(x)||s.Path.Outputs.Contains(x.Id))))continue;
            int sources=s.Sources-(owned&&start?1:0),payoffs=s.Payoffs-(owned&&end?1:0);
            if(end && sources>0){
                string reason=owned&&start?$"另有 {sources} 张启动牌":Links(s.SourceName,sources);
                return new("联动",s.Path.Name+" · "+reason,3,s.Linked?3:5);
            }
            if(start && (payoffs>0 || s.Relics>0))
                return new("联动",s.Path.Name+" · "+(s.Relics>0?$"有 {s.Relics} 件相关遗物":Links(s.PayoffName,payoffs)),3,s.Linked?3:5);
            if(end&&!start && Dependent.Contains(c.Id))missing??=s.Path.Name;
        }
        if(missing!=null)return new("看前置",missing+" · 尚未识别到启动牌",-1,-2);
        if(ShortBlock && c.Blocks)return new("补位",$"补格挡 · 现有 {Blocks} 张格挡牌",2,3);
        if(ShortDraw && DrawsCard(c))return new("补位",$"补过牌 · 现有 {Draws} 张抽牌组件",2,3);
        if(ShortAttack && c.Kind==DeckKind.Attack)return new("补位",$"补输出 · 现有 {Axes[0]} 张攻击牌",2,3);
        if(DrawsCard(c))return new("过牌","抽牌组件 · 留意触发条件",1);
        if(!owned && Heavy && c.Bucket is 2 or 3)return new("高费","已有多张高费牌，留意卡手",-1,0);
        if(!owned && !string.IsNullOrEmpty(c.Id)){
            int copies=deck.Count(x=>x.Native&&x.Id==c.Id);
            if(copies>=2)return new("重复",$"已有同名牌 {copies} 张，比较新增收益",-1,0);
        }
        if(c.Blocks)return new("防守","可提供格挡，核对费用与时机",1);
        if(Heavy && c.Bucket<2)return new("低费","可缓解当前费用压力",1);
        return new("常规",c.X?"X 费牌 · 效果随可用能量变化":"未发现直接联动，按即时收益权衡");
    }
}
