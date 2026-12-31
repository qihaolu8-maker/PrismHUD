using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // v0.115.0: CardModel.EnergyCost, BaseStarCost and DynamicVars lazily
    // construct and write state. Only inspect already populated fields.
    // Never request a live spending quote, an enchanted preview or a clone.
    const BindingFlags LensFields=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly FieldInfo LensEnergy=typeof(CardModel).GetField("_energyCost",LensFields);
    static readonly FieldInfo LensBase=typeof(CardEnergyCost).GetField("_base",LensFields);
    static readonly FieldInfo LensStarSet=typeof(CardModel).GetField("_starCostSet",LensFields);
    static readonly FieldInfo LensStars=typeof(CardModel).GetField("_baseStarCost",LensFields);
    static readonly FieldInfo LensCardVars=typeof(CardModel).GetField("_dynamicVars",LensFields);
    static readonly FieldInfo LensPotionVars=typeof(PotionModel).GetField("_dynamicVars",LensFields);

    static bool CoreModel(object model)=>model?.GetType().Assembly==typeof(CardModel).Assembly;
    static string Origin(object model)=>model.GetType().Assembly.GetName().Name;
    static string LensName(string table,string id)=>Clean(new LocString(table,id+".title").GetFormattedText());
    static EffectRow ForeignEffect(string scope,object item)=>new(scope,item.GetType().Name,
        "未知 · "+Origin(item),"非原生效果","未读取模组计算逻辑，请核对实际说明。",true);

    static LensBonus ReadBonus(CardModel c,DynamicVarSet vars,IEnumerable<EnchantmentModel> extras)
    {
        var primary=c.Enchantment;
        LensBonus invalid=new(0,0,0,"附魔列表缺失或冲突",false);
        if(extras==null)return invalid;
        var unique=new List<EnchantmentModel>(3);
        if(primary!=null)unique.Add(primary);
        int read=0;
        foreach(var extra in extras){
            if(++read>6 || primary==null || extra==null)return invalid;
            // Do not count the primary twice. Equal names or values alone
            // do NOT make separate applied enchantments the same instance.
            if(unique.Any(previous=>ReferenceEquals(previous,extra)))continue;
            if(unique.Count>=3)return invalid;
            unique.Add(extra);
        }
        if(unique.Count==0)return new(0,0,0,"",true);
        var parts=new List<string>(unique.Count);
        bool trusted=vars!=null;
        for(int i=0;i<unique.Count;i++){
            var e=unique[i];
            string label=i==0?"主附魔 ":"追加 ";
            if(!CoreModel(e)){
                parts.Add(label+Origin(e)+" / "+e.GetType().Name);trusted=false;continue;
            }
            if(!ReferenceEquals(e.Card,c))return invalid;
            parts.Add(label+LensName("enchantments",e.Id.Entry));
        }
        string note=string.Join(" · ",parts);
        if(!trusted)return new(unique.Count,0,0,note,false);
        // ModFacts reads the primary from c, so feed it only the extras.
        var fx=ModFacts.Describe(c,unique.Skip(1),true);
        bool complete=fx.Complete && !fx.Unknown && fx.Count==unique.Count;
        if(complete)for(int i=0;i<unique.Count;i++)parts[i]+=$" +{unique[i].Amount}";
        return new(unique.Count,fx.Damage,fx.Block,string.Join(" · ",parts),complete);
    }

    internal static EffectRow ReadEffectCard(CardModel c,string scope,bool candle,IEnumerable<EnchantmentModel> extras)
    {
        if(!CoreModel(c))return ForeignEffect(scope,c);
        string name=LensName("cards",c.Id.Entry);
        if(c.CurrentUpgradeLevel>0)name+=c.CurrentUpgradeLevel==1?"+":"+"+c.CurrentUpgradeLevel;
        var cost=LensEnergy?.GetValue(c) as CardEnergyCost;
        int? stars=LensStarSet?.GetValue(c) is true?LensStars?.GetValue(c) as int?:c.CanonicalStarCost;
        var facts=new LensCost(cost==null?null:LensBase?.GetValue(cost) as int?,cost?.CostsX==true,
            cost?.HasLocalModifiers==true || c.TemporaryStarCost!=null,stars,c.HasStarCostX);
        var vars=LensCardVars?.GetValue(c) as DynamicVarSet;
        decimal? damage=null,block=null;
        int? hits=null;
        bool variable=vars==null || c.Affliction!=null || c.BaseReplayCount!=0 || c.ExtraReplayThisTurn!=0;
        if(vars!=null){
            if(vars.TryGetValue("Damage",out var hit)){
                if(hit?.GetType()==typeof(DamageVar) && hit.BaseValue is >=0 and <=1000000)damage=hit.BaseValue;
                else variable=true;
            }
            if(vars.TryGetValue("Block",out var guard)){
                if(guard?.GetType()==typeof(BlockVar) && guard.BaseValue is >=0 and <=1000000)block=guard.BaseValue;
                else variable=true;
            }
            if(vars.TryGetValue("HitCount",out var n)){
                if(n?.GetType()==typeof(HitCountVar) && n.BaseValue is >=1 and <=100 &&
                    decimal.Truncate(n.BaseValue)==n.BaseValue)hits=(int)n.BaseValue;
                else variable=true;
            }
            variable|=vars.TryGetValue("CalculatedDamage",out _) || vars.TryGetValue("CalculationBase",out _);
        }
        var bonus=ReadBonus(c,vars,extras);
        return EffectLens.Card(scope,name,facts,damage,block,hits,bonus,variable,candle && c.Type==CardType.Curse);
    }

    static EffectRow LensBottle(PotionModel item,int slot,HashSet<string> active)
    {
        if(!CoreModel(item))return ForeignEffect("药水",item);
        string id=item.Id.Entry;
        string field=id switch{
            "BLOCK_POTION"=>"Block","FIRE_POTION" or "EXPLOSIVE_AMPOULE"=>"Damage",
            "BLOOD_POTION"=>"HealPercent","ENERGY_POTION"=>"Energy",_=>null
        };
        decimal? amount=field!=null && LensPotionVars?.GetValue(item) is DynamicVarSet vars &&
            vars.TryGetValue(field,out var x) && CoreModel(x)?x.BaseValue:null;
        return EffectLens.Potion($"{slot+1} · "+LensName("potions",id),id,amount,active);
    }

    // This supplemental view cannot grant any AdaptiveFacts permission.
    internal EffectLens ReadEffects(Player player)
    {
        try{
            if(!Solo || PilotGuard.Moving || player==null ||
               RunManager.Instance?.NetService?.Type!=NetGameType.Singleplayer ||
               RunSession.State is not {Players.Count:1} run || !ReferenceEquals(run,player.RunState) ||
               !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(RunSession.TrySoloPlayer(run),player))
                return EffectLens.Unavailable;
            var room=run.CurrentRoom;
            var hand=player.PlayerCombatState;
            if(room is CombatRoom fight && (hand==null || fight.CombatState is not {Players.Count:1} state ||
               !ReferenceEquals(state.RunState,run) || !ReferenceEquals(state.Players[0],player) ||
               !ReferenceEquals(player.Creature.CombatState,state) ||
               CombatManager.Instance is not {IsInProgress:true,IsOverOrEnding:false}))
                return EffectLens.Unavailable;
            string group=room is CombatRoom?"手牌":"牌组";
            var cards=room is CombatRoom?hand.Hand.Cards:player.Deck.Cards;
            var active=new HashSet<string>(StringComparer.Ordinal);
            var relics=new List<(RelicModel Item,string Key)>();
            foreach(var item in player.Relics){
                if(item==null || item.IsMelted || item.HasBeenRemovedFromState)continue;
                if(!ReferenceEquals(item.Owner,player))return EffectLens.Unavailable;
                string key=ModFacts.RelicKey(item);
                if(key.Length>0 && item.GetType().FullName=="BetterExperience.MedicalKit")key="MEDICAL_KIT";
                if(key.Length>0)active.Add(key);
                relics.Add((item,key));
            }
            var rows=new List<EffectRow>();
            foreach(var card in cards){
                if(card==null || !ReferenceEquals(card.Owner,player))return EffectLens.Unavailable;
                rows.Add(CoreModel(card)?ReadEffectCard(card,group,active.Contains("BLUE_CANDLE"),
                    ModFacts.ExtraEnchantments(card)):ForeignEffect(group,card));
            }
            for(int i=0;i<player.PotionSlots.Count;i++){
                var item=player.PotionSlots[i];
                if(item==null || item.IsQueued || item.HasBeenRemovedFromState)continue;
                if(!ReferenceEquals(item.Owner,player))return EffectLens.Unavailable;
                rows.Add(LensBottle(item,i,active));
            }
            foreach(var (item,key) in relics){
                if(key.Length==0){rows.Add(ForeignEffect("遗物",item));continue;}
                var name=CoreModel(item)?LensName("relics",item.Id.Entry):item.GetType().Name;
                rows.Add(EffectLens.Relic(name,key,CoreModel(item),active));
            }
            if(PilotGuard.Moving || !ReferenceEquals(run,RunSession.State) || !ReferenceEquals(room,run.CurrentRoom) ||
               !ReferenceEquals(hand,player.PlayerCombatState))return EffectLens.Unavailable;
            return EffectLens.Collect(group,rows,run.GameMode!=GameMode.Standard || run.Modifiers.Count>0);
        }catch(Exception ex){
            Stats.Issue("效果分解暂不可用",ex);
            return EffectLens.Unavailable;
        }
    }
}
