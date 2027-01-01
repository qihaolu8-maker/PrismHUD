using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;

namespace Godot {
    readonly record struct Vector2(float X,float Y);
    partial class CanvasItem { public Vector2 Position; }
    class Sprite2D:CanvasItem {}
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {
    enum NetGameType {Singleplayer,Fake,Host,Client}
}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public RunManager NetService=>this;
        public NetGameType Type;
        public bool IsGameLoading,IsChangingRooms,IsCleaningUp,HasRunEnded;
        public bool IsInProgress=true;
    }
}
namespace MegaCrit.Sts2.Core.Rooms {class MerchantRoom {}}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public partial class Run {
        public object CurrentRoom=new MerchantRoom();
        public int CurrentActIndex=1;
        public (int col,int row)? CurrentMapCoord=(3,4);
    }
    public partial class Player {
        public ulong NetId=7;
        public object Character=new();
        public List<PotionModel> PotionSlots=[null,null];
    }
}
namespace MegaCrit.Sts2.Core.Models {
    public partial class RelicModel { public Player Owner;public bool HasBeenRemovedFromState; }
    public partial class PotionModel { public Player Owner;public bool HasBeenRemovedFromState,IsQueued; }
}
namespace MegaCrit.Sts2.Core.Entities.Merchant {
    class MerchantCardEntry:MerchantEntry {}
    class MerchantPotionEntry:MerchantEntry {}
    class MerchantRelicEntry:MerchantEntry {}
    class MerchantCardRemovalEntry:MerchantEntry {}
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.Shops {
    class NMerchantCardRemoval:NMerchantSlot {
        internal Sprite2D _removalVisual;
        internal NMerchantCardRemoval(Player p,string price):base(p,null,price)=>_removalVisual=Add(new Sprite2D());
    }
    partial class NMerchantInventory {
        internal NMerchantCardRemoval _cardRemovalNode;
        internal NMerchantInventory Replacement;
        internal MerchantCardRemovalEntry CardRemovalEntry;
        internal List<MerchantRelicEntry> RelicEntries=[];
        internal List<MerchantPotionEntry> PotionEntries=[];
        internal readonly List<MerchantCardEntry> Cards=[];
        internal Action DuringRead;
        internal IReadOnlyList<MerchantCardEntry> CardEntries{
            get{var callback=DuringRead;DuringRead=null;callback?.Invoke();return Cards;}
        }
        internal T Stock<T>(T slot) where T:NMerchantSlot {
            MerchantEntry entry;
            switch(slot){
                case NMerchantCard:var card=new MerchantCardEntry();Cards.Add(card);entry=card;break;
                case NMerchantPotion:var item=new MerchantPotionEntry();PotionEntries.Add(item);entry=item;break;
                case NMerchantRelic:var gear=new MerchantRelicEntry();RelicEntries.Add(gear);entry=gear;break;
                case NMerchantCardRemoval service:
                    entry=CardRemovalEntry=new MerchantCardRemovalEntry();_cardRemovalNode=service;break;
                default:throw new InvalidOperationException();
            }
            entry.Player=Player;
            entry.Product=slot is NMerchantCardRemoval?entry:slot.Entry.Product;
            slot.Entry=entry;slot.Add(slot.Hitbox);
            return Add(slot);
        }
    }
}
