#pragma warning disable CS0649
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace Godot {
    class Node {
        public List<Node> Children=[];
        public List<Node> FindChildren(string pattern,string type,bool recursive,bool owned)=>Children;
    }
    class Control:Node {
        public bool Hidden,Deleted;
        public bool IsQueuedForDeletion()=>Deleted;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    record RelicModel(string Key,bool IsMelted=false){
        public RelicModel Title=>this;
        public string GetFormattedText()=>"同名";
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    class Player {
        public List<RelicModel> Relics=[];
        public int Gold=72,MaxPotionCount=2;
        public object[] Potions=[new object()];
    }
}
namespace MegaCrit.Sts2.Core.Entities.Merchant {
    record MerchantRelicEntry(Player Player,RelicModel Model,int Cost,bool IsStocked=true);
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {interface IScreenContext {}}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class Slot(object entry):Control {public object Entry=entry;}
    class NMerchantInventory(Player owner):Node,IScreenContext {
        public bool IsOpen=true,IsBlitzShop;
        public Player Player=owner;
        public NMerchantInventory Inventory=>this;
        public List<Slot> Slots=[];
        public List<Slot> GetAllSlots()=>Slots;
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {class NTreasureRoom:Node,IScreenContext {}}
namespace MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic {class NChooseARelicSelection:Node,IScreenContext {}}
namespace MegaCrit.Sts2.Core.Nodes.Relics {
    class Icon(RelicModel model):Control {public RelicModel Model=model;}
    class NRelicBasicHolder(Icon icon):Control {public Icon Relic=icon;}
}
namespace MegaCrit.Sts2.Core.Nodes.TreasureRooms {
    class NTreasureRoomRelicHolder(Icon icon):Control {public Icon Relic=icon;}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens {class NRewardsScreen:Node,IScreenContext {public bool IsComplete;}}
namespace MegaCrit.Sts2.Core.Nodes.Rewards {class NRewardButton(object reward):Control {public object Reward=reward;}}
namespace MegaCrit.Sts2.Core.Rewards {record RelicReward(RelicModel Relic,bool SuccessfullySelected=false);}
namespace PrismHUD {
    static class ModFacts {internal static string RelicKey(RelicModel relic)=>relic.Key;}
    static class CueBindings {
        internal static bool Available(MerchantRelicEntry entry,NMerchantInventory store,RelicModel item)=>
            entry.IsStocked && ReferenceEquals(entry.Player,store.Player) && ReferenceEquals(entry.Model,item);
    }
    sealed partial class Bridge {
        internal DeckProfile Profile=new("A",3,0,[],[]);
        static string Clean(string text)=>text;
        static bool Live(Control node)=>node is {Hidden:false};
        internal RelicSheet Read(Player player,IScreenContext screen)=>ReadRelicSheet(player,screen);
    }
}
