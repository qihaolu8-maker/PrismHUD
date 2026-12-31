#pragma warning disable CS0649,CS0414
using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using Sts2Headless;

namespace Sts2Headless {
    enum DecisionKind {Map,Shop,CardReward}
    enum ActionKind {MapMove,Buy,Leave,PickCardReward,CardRewardAlt,PlayCard}
    record Choice(ActionKind Kind,object A,string Label,int F0=0,object B=null);
    record Decision(DecisionKind Kind,List<Choice> Choices);
    static class RunSession {
        public static Player State=new();
        public static Player TryAdvicePlayer(Player p)=>p;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        public Player RunState=>this;
        public int Gold=107,MaxPotionCount=1,HP=30;
        public List<PotionModel> Potions=new();
        public bool HasOpenPotionSlots=>Potions.Count<MaxPotionCount;
        public bool NoHeal,NoPotions,DenyPickup;
        public string[] ActiveIds=Array.Empty<string>();
        public Player Deck=>this;
        public List<CardModel> Cards=new();
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    enum CardType {Attack,Curse}
    enum TargetType {AnyEnemy}
}
namespace MegaCrit.Sts2.Core.Models {
    class Item(string name) { public string Entry=name; public Item Id=>this; }
    class RelicModel(string name):Item(name);
    class PotionModel():Item("POTION");
    class CardModel(string name,int points):Item(name) {
        public int Points=points;
        public bool Reliable=true,IsRemovable=true,IsBasicStrikeOrDefend;
        public Entities.Cards.CardType Type;
        public Entities.Cards.TargetType TargetType;
        public CardModel Card=>this;
    }
    namespace Potions { class BloodPotion:PotionModel; class RegenPotion:PotionModel; }
}
namespace MegaCrit.Sts2.Core.Entities.Merchant {
    class MerchantInventory {
        public Player Player=RunSession.State;
        public bool IsBlitzShop;
        public int BlitzChoicesRemaining;
    }
    class MerchantEntry {
        public Player Player=RunSession.State;
        public bool IsStocked=true;
        public int Cost;
    }
    class MerchantCardEntry(CardModel c):MerchantEntry { public CardModel CreationResult=c; }
    class MerchantRelicEntry(RelicModel r):MerchantEntry { public RelicModel Model=r; }
    class MerchantPotionEntry(PotionModel p):MerchantEntry { public PotionModel Model=p; }
    class MerchantCardRemovalEntry:MerchantEntry;
    class BlitzMerchantEntry:MerchantEntry;
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class NMerchantInventory(params NMerchantSlot[] slots) {
        public bool IsOpen=true;
        public MerchantInventory Inventory=new();
        public NMerchantSlot[] GetAllSlots()=>slots;
    }
    class NMerchantSlot(MerchantEntry entry) {
        public MerchantEntry Entry=entry;
        public NMerchantSlot Hitbox=>this;
        public bool IsEnabled=true;
        public bool IsVisibleInTree()=>true;
    }
}
// CueBindings also declares combat helpers; no combat or rendering is initialized.
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    class Creature { public bool IsAlive,IsEnemy; public object CombatState; public uint? CombatId; }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat { class NCreature { public Entities.Creatures.Creature Entity; } }
namespace MegaCrit.Sts2.Core.Nodes.Rooms { class NCombatRoom { public Combat.NCreature GetCreatureNode(object o)=>null; } }
namespace MegaCrit.Sts2.Core.Nodes.Screens.CardSelection {
    class NCardRewardSelectionScreen { public List<CardModel> Cards=new(); }
}
namespace MegaCrit.Sts2.Core.Map { record MapPoint(int col) { public MapPoint coord=>this; } }
namespace PrismHUD {
    static class PilotGuard {
        public static bool Moving,Failed;
        public static PilotWatch Watch=new();
        public static object Screen;
        public static ReadPoint Sample(Player p)=>new(Screen,p,p,1,Moving);
    }
    static class AdvisorCompat { public static bool BloomPaused; }
    static class ModFacts {
        public static Player For(Player p)=>p;
        public static string Id(RelicModel r)=>r.Id.Entry;
    }
    static class ItemRules {
        public static bool NoPotions(Player p)=>p.NoPotions;
        public static string Conflict(Player p,Choice c,DecisionKind kind)=>p.DenyPickup?"禁药":null;
    }
    enum Preset {Auto,Learn}
    class Policy { public int Campaign=2,Reserve; public Preset Mode; }
    record DeckCard(CardModel Card);
    sealed partial class Bridge {
        Policy Policy=new();
        bool CampaignReady=true,Solo=true,UnsafeSave,SaveProblem,Thinking,AwaitingScreen;
        object Shop,scoresSeen;
        string Manual="";
        CampaignNote Journey;
        Bridge Stats=>this;
        int RouteStyle=1,Model;
        double[] Scores;
        Choice shown;
        object controller=>this;
        object Value(object o,string name)=>name switch {
            "lastScores"=>Scores,"lastBestIndex"=>Model,"lastKey"=>this,"Run"=>RunSession.State,_=>null};
        Choice CurrentAdvice()=>shown;
        static bool Live(object o)=>o!=null;
        static string Clean(string s)=>s;
        static bool RewardContains(NCardRewardSelectionScreen screen,CardModel c)=>screen.Cards.Contains(c);
        static DeckCard Describe(CardModel c)=>new(c);
        Bridge Scan(Player p)=>this;
        (int Points,string Reason,bool Reliable) Gain(DeckCard c)=>(c.Card.Points,c.Card.Entry,c.Card.Reliable);
        int CandidatePair(DeckCard a,DeckCard b)=>0;
        Bridge Remove=>this;
        string Name=>"打击";
        RoutePick RecommendRoute(Player p,Decision d,int model)=>new RouteStudy(p.HP,80,p.Gold,true,model,
            new Stop[]{new(1,0,StopKind.Elite),new(1,4,StopKind.Camp)}).Recommend(RouteStyle);
    }
}
