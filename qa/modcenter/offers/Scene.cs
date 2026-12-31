#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Rewards;
using PrismHUD;

namespace Godot {
    static class GodotObject {public static bool IsInstanceValid(object o)=>o!=null;}
    class Node {
        public Node Parent;
        public bool Exiting;
        public List<Node> Children=[];
        public Node GetParent()=>Parent;
        public bool IsQueuedForDeletion()=>Exiting;
        public T Add<T>(T node) where T:Node {Children.Add(node);node.Parent=this;return node;}
        public IEnumerable<Node> FindChildren(string name,string type,bool recursive,bool owned)=>Children;
    }
    class CanvasItem:Node {
        public bool Visible=true;
        public (float A,float X) SelfModulate=(1,0);
    }
    class Control:CanvasItem {public bool IsEnabled=true;}
    class Label:Control {public string Text;}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public class Run {public List<Player> Players=[];}
    public class Player {
        public Run RunState;
        public List<RelicModel> Relics=[];
        public List<PotionModel> Potions=[];
        public int Gold=80,MaxPotionCount=2;
        public bool HasOpenPotionSlots=true;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    public enum CardType {Skill,Attack,Power}
    public class CardEnergyCost {
        internal int _base=1;
        public bool HasLocalModifiers,CostsX;
    }
}
namespace MegaCrit.Sts2.Core.Localization {
    class LocString(string table,string key) {public string GetFormattedText()=>table=="cards"?"同名牌":key;}
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    public class DynamicVarSet:Dictionary<string,Amount> {}
    public class Amount {public decimal BaseValue=12;}
}
namespace Sts2Headless {
    static class RunSession {
        public static Run State;
        public static Player TrySoloPlayer(Run r)=>r.Players[0];
    }
}
namespace MegaCrit.Sts2.Core.Models {
    public class Model(string id=""){
        public string Entry=id;
        public Model Id=>this;
        public string GetFormattedText()=>Entry;
    }
    public class CardModel:Model {
        public string Title=>throw new Exception("live virtual title");
        public Model Enchantment;
        internal CardEnergyCost _energyCost=new();
        internal DynamicVarSet _dynamicVars=new();
        public CardEnergyCost EnergyCost=>throw new Exception("lazy energy");
        public DynamicVarSet DynamicVars=>throw new Exception("lazy variables");
        public bool HasStarCostX,GainsBlock;
        public int CurrentUpgradeLevel;
        public CardType Type;
        public object TemporaryStarCost;
        public int BaseReplayCount,ExtraReplayThisTurn;
        public object Affliction;
    }
    public class RelicModel:Model {public bool IsMelted;public Model Title=>this;}
    public class PotionModel:Model {
        public Model Title=>this;
        internal DynamicVarSet _dynamicVars=new(){["Damage"]=new(),["Block"]=new()};
        public DynamicVarSet DynamicVars=>throw new Exception("lazy potion vars");
    }
}
namespace MegaCrit.Sts2.Core.Models.Potions {
    class BlockPotion:PotionModel {}
    class BloodPotion:PotionModel {}
    class RegenPotion:PotionModel {}
    class FirePotion:PotionModel {}
    class FoulPotion:PotionModel {}
    class ExplosiveAmpoule:PotionModel {}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {
    interface IScreenContext {}
    class ActiveScreenContext {
        public static ActiveScreenContext Instance=new();
        public IScreenContext Current;
        public IScreenContext GetCurrentScreen()=>Current;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Cards {class NCard(CardModel model):Control {public CardModel Model=model;}}
namespace MegaCrit.Sts2.Core.Nodes.Cards.Holders {
    class NCardHolder:Control {
        public NCardHolder(CardModel c){CardModel=c;CardNode=Add(new NCard(c));}
        public CardModel CardModel;public Control Hitbox=new();public NCard CardNode;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Relics {
    class NRelic(RelicModel model):Control {public RelicModel Model=model;}
    class NRelicBasicHolder:Control {public NRelic Relic;}
}
namespace MegaCrit.Sts2.Core.Nodes.Potions {class NPotion(PotionModel model):Control {public PotionModel Model=model;}}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {class NTreasureRoom:Control,IScreenContext {}}
namespace MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic {
    class NTreasureRoomRelicHolder:Control {public NRelic Relic;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.CardSelection {
    class NCardRewardSelectionScreen:Control,IScreenContext {public List<CardModel> Offered=[];}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens {
    class NRewardsScreen:Control,IScreenContext {public bool IsComplete;}
    class NChooseARelicSelection:Control,IScreenContext {}
}
namespace MegaCrit.Sts2.Core.Rewards {
    class Reward {public Player Player;public bool SuccessfullySelected;}
    class RelicReward:Reward {public RelicModel Relic;}
    class PotionReward:Reward {public PotionModel Potion;}
}
namespace MegaCrit.Sts2.Core.Nodes.Rewards {class NRewardButton:Control {public Reward Reward;}}
namespace MegaCrit.Sts2.Core.Entities.Merchant {
    class MerchantEntry {
        public Player Player;
        public object Product;
        public bool IsStocked=true;
        public int Cost=>throw new Exception("pricing hook invoked");
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class NMerchantSlot:Control {
        internal readonly Label _costLabel;
        public Control Hitbox=new();public MerchantEntry Entry=new();
        public NMerchantSlot(Player p,object item,string price){
            Entry.Player=p;Entry.Product=item;_costLabel=Add(new Label{Text=price});
        }
    }
    class NMerchantCard:NMerchantSlot {
        internal NCard _cardNode;
        public NMerchantCard(Player p,CardModel m,string price):base(p,m,price)=>_cardNode=Add(new NCard(m));
    }
    class NMerchantRelic:NMerchantSlot {
        internal NRelic _relicNode;
        public NMerchantRelic(Player p,RelicModel m,string price):base(p,m,price)=>_relicNode=Add(new NRelic(m));
    }
    class NMerchantPotion:NMerchantSlot {
        internal NPotion _potionNode;
        public NMerchantPotion(Player p,PotionModel m,string price):base(p,m,price)=>_potionNode=Add(new NPotion(m));
    }
    class NMerchantInventory(Player p):Control,IScreenContext {
        public bool IsOpen=true,IsBlitzShop;
        public Player Player=p;
        public NMerchantInventory Inventory=>this;
        public IEnumerable<NMerchantSlot> GetAllSlots()=>Children.OfType<NMerchantSlot>();
    }
}
namespace PrismHUD {
    static class PilotGuard {internal static bool Moving;}
    static class AdvisorCompat {
        public static readonly HashSet<(string,string)> Words=[];
        public static bool Loaded=true;
        public static Action During;
        internal static bool? InVocabulary(string category,string entry){
            During?.Invoke();
            return Loaded?Words.Contains((category,entry)):null;
        }
    }
    static class ModFacts {
        internal static string RelicKey(RelicModel r)=>r.GetType().Assembly==typeof(RelicModel).Assembly?r.Entry:"";
        internal static (bool Complete,bool Unknown,int Count) Enchantments(CardModel c)=>
            (c.Enchantment?.Entry!="MISSING",c.Enchantment?.Entry=="DYNAMIC",c.Enchantment==null?0:1);
    }
    static class CueBindings {public static object Product(MerchantEntry m)=>m.Product;}
    internal sealed partial class Bridge {
        public Player deckOwner;
        public IScreenContext deckScene;
        public DeckProfile Profile;
        public bool Solo=true;
        public Bridge Stats=>this;
        public void Issue(string label,Exception ex)=>throw new Exception(label,ex);
        static string Clean(string text)=>text;
        static bool Live(CanvasItem c)=>c?.Visible==true;
        static bool RewardContains(NCardRewardSelectionScreen s,CardModel c)=>s.Offered.Count(x=>ReferenceEquals(c,x))==1;
    }
}
