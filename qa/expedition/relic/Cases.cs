using System;
using System.Linq;

namespace PrismHUD;

public static class RelicCases
{
    public static int Run()
    {
        int n=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
        DeckCard Card(string key)=>new(key,key,DeckKind.Skill,1);
        DeckProfile Deck(params DeckCard[] cards)=>new("A",3,0,cards,[]);
        RelicInput Gear(string key)=>new(key,key);
        var deck=Deck(Card("BLADE_DANCE"),Card("BACKFLIP"),Card("DEFEND"));
        var offer=new RelicInput("KUNAI","same",101);
        var notes=deck.InspectRelics([],[offer,new("","same",15),new("UNLISTED","same",7)],80,1,2);
        Check(notes.Gold==80 && notes.Offers.Length==3 && notes.Offers[0].Item==offer,"distinct same-name products");
        Check(notes.Offers[0].Kind==Pairing.Link && notes.Offers[0].Detail.Contains("BLADE_DANCE"),"source link");
        Check(notes.Offers[1].Kind==Pairing.Unknown && notes.Offers[2].Kind==Pairing.Unknown,"unknown never promoted");
        Check(deck.Components==0 && notes.Owned.Length==0,"preview does not equip");
        Check(deck.InspectRelics([offer],[offer],0,0,0).Offers[0].Kind==Pairing.Context,"no stacking claims");
        foreach(var pair in new[]{("SACRED_BARK","SOZU"),("COFFEE_DRIPPER","FUSION_HAMMER"),("RUNIC_PYRAMID","SNECKO_EYE")}){
            var a=Gear(pair.Item1);var b=Gear(pair.Item2);
            foreach(var flip in new[]{true,false}){
                var sheet=deck.InspectRelics([flip?a:b],[flip?b:a],1,0,2);
                Check(sheet.Offers.Single().Kind==Pairing.Conflict,"offered pair");
                Check(sheet.Owned.Single().Kind!=Pairing.Conflict,"candidate not owned");
            }
            Check(deck.InspectRelics([a,b],[],1,0,2).Owned.All(r=>r.Kind==Pairing.Conflict),"both active");
        }
        Check(deck.InspectRelics([Gear("VELVET_CHOKER")],[offer],1,0,2).Offers[0].Kind==Pairing.Conflict,"play limit");
        Check(Deck(Card("BACKFLIP")).InspectRelics([],[offer],1,0,2).Offers[0].Kind==Pairing.Context,"absent source");
        Check(Deck(Card("BLADE_DANCE") with{Native=false}).InspectRelics([],[offer],1,0,2).Offers[0].Kind!=Pairing.Link,"unverified");
        foreach(var pair in new[]{("NOXIOUS_FUMES","SNECKO_SKULL"),("ACROBATICS","TINGSHA"),("ZAP","DATA_DISK"),("BASH","PAPER_PHROG")})
            Check(Deck(Card(pair.Item1)).InspectRelics([],[Gear(pair.Item2)],0,0,2).Offers[0].Kind==Pairing.Link,"known families");
        return n;
    }
}
