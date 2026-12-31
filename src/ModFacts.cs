using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;

namespace PrismHUD;

// Damage/Block are additions to the raw base variable, NOT the displayed
// preview. Unknown means the enchantment list is known but not fully modelled;
// a null Key means that even its identity could not be established.
internal readonly record struct EnchantFacts(string Key,int Count,int Damage,int Block,bool Unknown)
{
    public bool Complete=>Key!=null;
    public static EnchantFacts Unavailable=>new(null,0,0,0,true);
}

internal readonly record struct RelicFacts(string[] ActiveIds)
{
    internal bool Has(string id)=>ActiveIds!=null && Array.IndexOf(ActiveIds,id)>=0;
    internal bool NoHeal=>Has("MARK_OF_THE_BLOOM");
    internal bool NoPotions=>Has("SOZU");
    internal bool NoRest=>Has("COFFEE_DRIPPER");
    internal bool NoSmith=>Has("FUSION_HAMMER");
    internal bool HiddenIntent=>Has("RUNIC_DOME");
}

internal static class ModFacts
{
    // Match runtime relics, not translated titles or config switches. Keep the
    // original IDs for unrelated relics, including duplicates in the player list.
    internal static string Id(RelicModel relic)=>relic switch{
        Sozu=>"SOZU",
        VelvetChoker=>"VELVET_CHOKER",
        _=>relic.GetType().FullName switch{
            "BetterExperience.MarkOfTheBloom"=>"MARK_OF_THE_BLOOM",
            "BetterExperience.CoffeeDripper"=>"COFFEE_DRIPPER",
            "BetterExperience.FusionHammer"=>"FUSION_HAMMER",
            "BetterExperience.RunicDome"=>"RUNIC_DOME",
            "BetterExperience.BustedCrown"=>"BUSTED_CROWN",
            "BetterExperience.CursedKey"=>"CURSED_KEY",
            "BetterExperience.SacredBark"=>"SACRED_BARK",
            "BetterExperience.BlueCandle"=>"BLUE_CANDLE",
            _=>relic.Id.Entry
        }
    };

    internal static RelicFacts For(Player player)=>new(player==null?Array.Empty<string>():
        player.Relics.Where(r=>r!=null&&!r.IsMelted).Select(Id).ToArray());

    internal static bool Has(Player player,string id)
    {
        if(player==null)return false;
        foreach(var r in player.Relics)if(r!=null&&!r.IsMelted&&Id(r)==id)return true;
        return false;
    }

    internal static int CardPlaysLeft(Player player)
    {
        if(player!=null)
            foreach(var relic in player.Relics)
                if(relic is VelvetChoker {IsMelted:false} choker)
                    return Math.Max(0,choker.DynamicVars.Cards.IntValue-choker.DisplayAmount);
        return int.MaxValue;
    }

    static readonly Guid Supported=new("c054577a-95b0-4390-882b-8647463d4f68");
    internal static string RelicKey(RelicModel r){
        var type=r.GetType();
        return type.Assembly==typeof(RelicModel).Assembly ||
            type.Module.ModuleVersionId==Supported && type.Namespace=="BetterExperience" ? Id(r):"";
    }
    static Lazy<Func<CardModel,IEnumerable<EnchantmentModel>>> Extras=new(Bind);
    internal static void RecheckExtras()=>Extras=new(Bind);
    internal static bool HasExtraInterface(Assembly assembly)
    {
        if(assembly.IsDynamic || assembly.GetName().Name!="BetterExperience" ||
           assembly.ManifestModule.ModuleVersionId!=Supported)return false;
        var method=assembly.GetType("BetterExperience.MultiEnchantmentPatches")?
            .GetMethod("GetExtraEnchantments",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,
                null,new[]{typeof(CardModel)},null);
        return method?.MetadataToken==0x060004E7 && method.ReturnType==typeof(IEnumerable<EnchantmentModel>);
    }
    static readonly FieldInfo MomentumDamage=typeof(Momentum).GetField("_extraDamage",
        BindingFlags.Instance|BindingFlags.NonPublic);

    // BetterExperience 2.1.0: method 0x060004E7 only reads the card's entry
    // via ConditionalWeakTable.TryGetValue. Never call an attachment/preview hook.
    static Func<CardModel,IEnumerable<EnchantmentModel>> Bind()
    {
        var matches=AppDomain.CurrentDomain.GetAssemblies().Where(a=>
            !a.IsDynamic&&a.GetName().Name=="BetterExperience").Take(2).ToArray();
        if(matches.Length==0)return _=>Array.Empty<EnchantmentModel>();
        if(matches.Length!=1)return null;
        var assembly=matches[0];
        if(assembly.ManifestModule.ModuleVersionId!=Supported)return null;
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        // Read the already applied flags, not pending UI edits or a disk file.
        // Never call Initialize or wake up a disabled enchantment patch.
        var config=assembly.GetType("BetterExperience.BetterExperienceModConfig");
        var feature=assembly.GetType("BetterExperience.BetterExperienceFeature");
        if(config?.GetProperty("IsInitialized",flags)?.GetValue(null) is not true || feature==null)return null;
        var applied=config.GetProperty("Applied",flags)?.GetValue(null);
        var active=applied?.GetType().GetMethod("IsFeatureEnabled",
            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new[]{feature},null);
        if(active?.Invoke(applied,new[]{Enum.Parse(feature,"MultiEnchantment")}) is not bool enabled)return null;
        if(!enabled)return _=>Array.Empty<EnchantmentModel>();
        var method=assembly.GetType("BetterExperience.MultiEnchantmentPatches")?
            .GetMethod("GetExtraEnchantments",flags,null,new[]{typeof(CardModel)},null);
        if(method?.MetadataToken!=0x060004E7 || method.ReturnType!=typeof(IEnumerable<EnchantmentModel>))return null;
        return method.CreateDelegate<Func<CardModel,IEnumerable<EnchantmentModel>>>();
    }

    internal static IEnumerable<EnchantmentModel> ExtraEnchantments(CardModel c)=>Extras.Value?.Invoke(c);
    internal static string EnchantmentKey(CardModel card)=>Read(card,false).Key;
    internal static EnchantFacts Enchantments(CardModel card)=>Read(card,true);

    static EnchantFacts Read(CardModel card,bool quantify)
    {
        if(card==null)return EnchantFacts.Unavailable;
        try{
            var extras=ExtraEnchantments(card);
            return extras==null?EnchantFacts.Unavailable:Describe(card,extras,quantify);
        }
        catch(Exception){
            // Optional mod/API failure must not turn unknown into an
            // unenchanted card or block ordinary advisor operation.
            return EnchantFacts.Unavailable;
        }
    }

    internal static EnchantFacts Describe(CardModel card,IEnumerable<EnchantmentModel> extras,bool quantify)
    {
        StringBuilder key=null;
        int count=0,damage=0,block=0;
        bool unknown=false;
        bool Add(EnchantmentModel e)
        {
            if(e==null || count>=3 || string.IsNullOrEmpty(e.Id.Entry))return false;
            count++;
            key??=new StringBuilder(48);
            string id=e.Id.Entry;
            key.Append(id.Length).Append(':').Append(id).Append('/').Append(e.Amount)
                .Append('/').Append((int)e.Status);
            if(e is Momentum moving){
                if(MomentumDamage?.GetValue(moving) is not int extra)return false;
                key.Append('/').Append(extra);
            }
            if(e.GetType().FullName=="BetterExperience.Ash"){
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                if(e.GetType().GetField("_wasPlayedThisCombat",flags)?.GetValue(e) is not bool used ||
                   e.GetType().GetField("_returnToHandAfterExhaust",flags)?.GetValue(e) is not bool returns)return false;
                key.Append(used?"/1":"/0").Append(returns?"/1":"/0");
            }
            key.Append(';');
            if(!quantify)return true;
            if(e.Amount is <0 or >100000 || e.Status!=EnchantmentStatus.Normal){
                unknown=true;return true;
            }
            if(e.GetType()==typeof(Sharp) || e.GetType()==typeof(Vigorous)){
                if(card.DynamicVars.TryGetValue("Damage",out var hit) && hit is DamageVar d &&
                   d.Props.IsPoweredAttack())damage+=e.Amount;
                else unknown=true;
            }
            else if(e.GetType()==typeof(Nimble) && card.DynamicVars.TryGetValue("Block",out var guard) && guard is BlockVar)
                block+=e.Amount;
            else unknown=true;
            return true;
        }
        var primary=card.Enchantment;
        if(primary!=null && !Add(primary))return EnchantFacts.Unavailable;
        EnchantmentModel prior=null;
        foreach(var extra in extras){
            // Duplicate handles are ambiguous for automation. Do not count
            // one bonus twice; distinct instances may still share an ID.
            if(primary==null || ReferenceEquals(primary,extra) || ReferenceEquals(prior,extra) || !Add(extra))
                return EnchantFacts.Unavailable;
            prior=extra;
        }
        return new(key?.ToString()??"",count,damage,block,unknown);
    }
}
