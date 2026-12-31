#pragma warning disable CS0649,CS0414
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace MegaCrit.Sts2.Core.Entities.Enchantments {public enum EnchantmentStatus {Normal,Disabled}}
namespace MegaCrit.Sts2.Core.Entities.Cards {
    public enum CardType {Attack,Curse}
    public class CardEnergyCost {
        int _base=1;
        public bool CostsX,HasLocalModifiers;
        public void SetBase(int value)=>_base=value;
        public int GetAmountToSpend()=>throw new Exception("cost hook");
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {public enum NetGameType {Singleplayer,Client}}
namespace MegaCrit.Sts2.Core.ValueProps {
    static class Props {public static bool IsPoweredAttack(this bool attack)=>attack;}
}
namespace MegaCrit.Sts2.Core.Localization {
    public class LocString(string table,string key){
        public string GetFormattedText()=>table+":"+key.Split('.')[0];
    }
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    public class DynamicVar {
        public decimal BaseValue;
        public decimal EnchantedValue=>throw new Exception("do not read enhanced amounts");
        public decimal PreviewValue=>throw new Exception("do not read previews");
    }
    public class DamageVar:DynamicVar {public bool Props=true;}
    public class BlockVar:DynamicVar {}
    public class HitCountVar:DynamicVar {}
    public class DynamicVarSet:Dictionary<string,DynamicVar> {
        public DynamicVarSet Cards=>this;
        public int IntValue=6;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    public record Id(string Entry);
    public class RelicModel {
        public Player Owner;
        public bool IsMelted,HasBeenRemovedFromState;
        public Id Id=new("ITEM");
    }
    public class EnchantmentModel {
        public CardModel Card;
        public int Amount;
        public Id Id=new("FX");
        public EnchantmentStatus Status;
    }
    public class CardModel {
        public Player Owner;
        public Id Id=new("A");
        public CardType Type;
        public int BaseReplayCount,ExtraReplayThisTurn,CurrentUpgradeLevel;
        public object Affliction,TemporaryStarCost;
        public EnchantmentModel Enchantment;
        public bool HasStarCostX;
        public int CanonicalStarCost=-1;
        int _baseStarCost;
        bool _starCostSet;
        public void Star(int n){_baseStarCost=n;_starCostSet=true;}
        public int BaseStarCost=>throw new Exception("no lazy star getter");
        CardEnergyCost _energyCost=new();
        public CardEnergyCost EnergyCost=>throw new Exception("no lazy cost getter");
        public CardEnergyCost Cost=>_energyCost;
        DynamicVarSet _dynamicVars=new();
        public DynamicVarSet DynamicVars=>_dynamicVars??throw new Exception("no lazy variable getter");
        public void Uninitialized(){_dynamicVars=null;_energyCost=null;}
        public bool Initialized=>_dynamicVars!=null||_energyCost!=null;
    }
    public class PotionModel {
        public Id Id=new("POTION");
        public Player Owner;
        public bool IsQueued,HasBeenRemovedFromState;
        DynamicVarSet _dynamicVars=new();
        public DynamicVarSet Vars=>_dynamicVars;
        public DynamicVarSet DynamicVars=>throw new Exception("no lazy potion getter");
    }
}
namespace MegaCrit.Sts2.Core.Models.Relics {
    public class VelvetChoker:RelicModel {public DynamicVarSet DynamicVars=new();public int DisplayAmount;}
    public class Sozu:RelicModel {}
}
namespace MegaCrit.Sts2.Core.Models.Enchantments {
    public class Sharp:EnchantmentModel {}
    public class Vigorous:EnchantmentModel {}
    public class Nimble:EnchantmentModel {}
    public class Momentum:EnchantmentModel {int _extraDamage=2;public int Extra=>_extraDamage;}
}
namespace MegaCrit.Sts2.Core.Runs {
    public enum GameMode {Standard,Other}
    public class RunManager {
        public static RunManager Instance=new();
        public RunManager NetService=>this;
        public NetGameType Type;
        public List<Player> Players=[];
        public object CurrentRoom;
        public GameMode GameMode;
        public List<object> Modifiers=[];
    }
}
namespace MegaCrit.Sts2.Core.Rooms {
    public class CombatRoom {
        public CombatRoom CombatState=>this;
        public RunManager RunState;
        public List<Player> Players=[];
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    public class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsOverOrEnding;
    }
    public class Actor {public CombatRoom CombatState;}
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public class Pile {public List<CardModel> Cards=[];}
    public class HandState {public Pile Hand=new();}
    public class Player {
        public RunManager RunState;
        public HandState PlayerCombatState=new();
        public Pile Deck=new();
        public Actor Creature=new();
        public List<RelicModel> Relics=[];
        public List<PotionModel> PotionSlots=[];
    }
}
namespace Sts2Headless {
    static class RunSession {
        public static RunManager State;
        public static Player TrySoloPlayer(RunManager run)=>run.Players[0];
    }
}
namespace PrismHUD {
    static class PilotGuard {internal static bool Moving;}
    internal sealed partial class Bridge {
        public bool Solo=true;
        public Bridge Stats=>this;
        public void Issue(string context,Exception e)=>throw new Exception(context,e);
        public static string Clean(string value)=>value;
    }
}
