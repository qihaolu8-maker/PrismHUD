#pragma warning disable CS0649
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using Sts2Headless;
using System.Collections.Generic;

namespace MegaCrit.Sts2.Core.Entities.Cards {
    enum TargetType {AllEnemies,TargetedNoCreature}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    partial class Player {
        internal List<PotionModel> PotionSlots=[];
        internal bool HasOpenPotionSlots=>PotionSlots.Count<2;
        internal object CombatState=new(),CurrentRoom;
        internal Player RunState=>this;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    class PotionModel {
        public Player Owner=RunSession.State;
        public bool IsQueued,HasBeenRemovedFromState;
        public bool PassesCustomUsabilityCheck=true;
        public TargetType TargetType=TargetType.AllEnemies;
    }
}
namespace MegaCrit.Sts2.Core.Models.Potions {
    class BloodPotion:PotionModel {}
    class RegenPotion:PotionModel {}
    class FoulPotion:PotionModel {
        public class Value(decimal v){public decimal BaseValue=v;}
        public (Value Damage,Value Gold) DynamicVars=(new(12),new(100));
    }
}
namespace MegaCrit.Sts2.Core.Entities.RestSite {
    class RestSiteOption {public bool IsEnabled=true;}
    class HealRestSiteOption:RestSiteOption {}
    class SmithRestSiteOption:RestSiteOption {}
}
namespace MegaCrit.Sts2.Core.Hooks {
    static class Hook {public static bool ShouldProcurePotion(object r,object state,PotionModel m,Player p)=>true;}
}
namespace MegaCrit.Sts2.Core.Models.Relics {class Relic {}}
namespace MegaCrit.Sts2.Core.Models.Events {class FakeMerchant {}}
namespace MegaCrit.Sts2.Core.Rooms {
    class MerchantRoom {}
    class EventRoom {public object CanonicalEvent;}
}
namespace MegaCrit.Sts2.Core.Rewards {
    class PotionReward {public bool SuccessfullySelected;public PotionModel Potion;}
}
namespace Sts2Headless {enum Zone {Offer}}
namespace PrismHUD {
    static class ModFacts {public static bool Has(Player p,string id)=>false;}
    static class BloomGuard {public static bool Active(Player p)=>false;}
    static class PotionFocus {
        internal static bool Valid(Player p,Choice c,out int slot){
            var item=(PotionModel)c.A;
            slot=p.PotionSlots.IndexOf(item);
            return slot>=0 && !item.IsQueued && !item.HasBeenRemovedFromState && item.Owner==p;
        }
    }
}
