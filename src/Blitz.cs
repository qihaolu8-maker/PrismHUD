using System;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;


namespace PrismHUD;

internal sealed record Good(BlitzMerchantEntry Source, int Status, string Name, string Detail, string Badge,
    Grade Score, Texture2D Icon, string Place);

internal sealed record ShopSheet(int Left, ShopFacts Facts, Good[] Goods, int[] Order)
{
    static string Clean(string s)=>Regex.Replace(s,@"\[/?[a-zA-Z_][^\]]*\]","").Trim();

    // Derive physical locations from this screen, not the order of model actions.
    // During a layout animation or a modded arrangement keep only the slot IDs.
    static string[] Places(NBlitzMerchantSlot[] slots)
    {
        var names=new string[slots.Length];
        if(slots.Length!=6)return names;
        var pts=slots.Select((s,i)=>(Index:i,Pos:s.GetGlobalRect().GetCenter())).OrderBy(p=>p.Pos.Y).ToArray();
        if(pts[3].Pos.Y-pts[2].Pos.Y<20)return names;
        for(int row=0;row<2;row++)
        {
            var line=pts.Skip(row*3).Take(3).OrderBy(p=>p.Pos.X).ToArray();
            if(line[1].Pos.X-line[0].Pos.X<20 || line[2].Pos.X-line[1].Pos.X<20)return new string[6];
            for(int col=0;col<3;col++)names[line[col].Index]=$"{"左中右"[col]}{"上下"[row]}";
        }
        return names;
    }

    internal static ShopSheet Read(NMerchantInventory screen,ShopSheet previous)
    {
        var inventory=screen.Inventory;
        var entries=inventory.BlitzEntries;
        var slots=screen.GetAllSlots().OfType<NBlitzMerchantSlot>().ToArray();
        if(entries.Count<1 || entries.Count>6 || slots.Length!=entries.Count)return null;
        // NMerchantInventory.Initialize fills child i with BlitzEntries[i]. Never
        // compress a claimed slot, merge duplicate titles, or guess by texture.
        for(int i=0;i<entries.Count;i++)
            if(!ReferenceEquals(slots[i].Entry,entries[i]) ||
                (entries[i].IsStocked && !slots[i].IsVisibleInTree()))return null;

        var p=inventory.Player;
        var cards=p.Deck.Cards;
        int left=inventory.BlitzChoicesRemaining;
        var mod=ModFacts.For(p);
        var facts=new ShopFacts(p.Creature.CurrentHp,p.Creature.MaxHp,p.MaxPotionCount-p.Potions.Count(),
            cards.Count(c=>c.IsUpgradable),cards.Count(c=>c.IsRemovable && c.IsBasicStrikeOrDefend),
            cards.Count(c=>c.IsRemovable && c.Type==CardType.Curse),cards.Count,cards.Count(c=>c.IsRemovable),
            cards.Count(c=>c.IsTransformable),cards.Count(c=>c.IsUpgradable && !c.IsBasicStrikeOrDefend),
            cards.Count(c=>c.Type==CardType.Attack),cards.Count(c=>!c.EnergyCost.CostsX && c.EnergyCost.Canonical>=2),
            cards.Count(c=>c.Enchantment!=null),mod.ActiveIds.Length,p.RunState.CurrentActIndex+1,p.MaxEnergy,left,
            p.Character.Id.Entry,mod.NoPotions,mod.NoHeal);
        var places=Places(slots);
        if(previous!=null && left==previous.Left && previous.Facts==facts && previous.Goods.Length==entries.Count &&
            previous.Goods.Select((item,i)=>ReferenceEquals(item.Source,entries[i]) &&
                item.Status==(int)entries[i].Status && item.Place==places[i]).All(s=>s))return previous;

        var plan=facts.Plan(entries.Select(e=>new BlitzOffer(e.MerchantEntryType.ToString(),
            e.IsStocked && e.Status==BlitzMerchantEntry.BlitzEntryStatus.Available,
            e.IsCursed,e.GetType()==typeof(BlitzMerchantPotionsEntry))).ToArray());
        var goods=new Good[entries.Count];
        for(int i=0;i<entries.Count;i++)
        {
            var entry=entries[i];
            string name=Clean(entry.Title.GetFormattedText());
            string desc=Clean(entry.Description.GetFormattedText());
            if(string.IsNullOrEmpty(name))return null;
            var grade=plan.Grades[i];
            string badge=!entry.IsStocked ? entry.Status==BlitzMerchantEntry.BlitzEntryStatus.Used?"已选":"不可选"
                : entry.IsCursed?"诅咒":entry.IsRare?"稀有":"可选";
            goods[i]=new Good(entry,(int)entry.Status,name,desc,badge,grade,entry.Icon,places[i]);
        }
        GD.Print($"[PrismHUD] Blitz · verified {goods.Length} slots · {left} remaining · manual");
        return new ShopSheet(left,facts,goods,plan.Order);
    }
}
