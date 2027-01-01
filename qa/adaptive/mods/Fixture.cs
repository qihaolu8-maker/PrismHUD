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
namespace MegaCrit.Sts2.Core.Entities.Cards {public enum CardType {Attack,Skill,Curse,Status}}
namespace MegaCrit.Sts2.Core.Multiplayer.Game {public enum NetGameType {Singleplayer,Multi}}
namespace MegaCrit.Sts2.Core.ValueProps {
    static class Props {public static bool IsPoweredAttack(this bool attack)=>attack;}
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars {
    public class DamageVar {public bool Props=true;}
    public class BlockVar {}
    public class Vars:Dictionary<string,object> {
        public Vars Cards=>this;
        public int IntValue=6;
    }
}
namespace MegaCrit.Sts2.Core.Models {
    public record Id(string Entry);
    public class RelicModel {public bool IsMelted;public Id Id=new("GENERIC");}
    public class EnchantmentModel {public int Amount;public Id Id=new("FX");public EnchantmentStatus Status;}
    public class CardModel {
        public Player Owner;
        public string Title="同名牌";
        public CardType Type;
        public object Affliction;
        public int BaseReplayCount,ExtraReplayThisTurn;
        public EnchantmentModel Enchantment;
        public Vars DynamicVars=new();
    }
    public class PotionModel {public Player Owner;public bool IsQueued,HasBeenRemovedFromState;}
}
namespace MegaCrit.Sts2.Core.Models.Relics {
    public class VelvetChoker:RelicModel {public Vars DynamicVars=new();public int DisplayAmount;}
    public class Sozu:RelicModel {}
}
namespace MegaCrit.Sts2.Core.Models.Potions {public class BloodPotion:PotionModel {} public class RegenPotion:PotionModel {}}
namespace MegaCrit.Sts2.Core.Models.Enchantments {
    public class Sharp:EnchantmentModel {}
    public class Vigorous:EnchantmentModel {}
    public class Nimble:EnchantmentModel {}
    public class Momentum:EnchantmentModel {int _extraDamage=2;public int Extra=>_extraDamage;}
}
namespace MegaCrit.Sts2.Core.Runs {
    public enum GameMode {Standard,Custom,Dread}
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
        public object Encounter=new CombatManager();
        public CombatRoom CombatState=>this;
        public RunManager RunState;
        public List<Player> Players=[];
        public CombatSide CurrentSide;
        public List<Actor> Allies=[],Enemies=[];
    }
}
namespace MegaCrit.Sts2.Core.Combat {
    public enum PlayerTurnPhase {Play,Other}
    public enum CombatSide {Player,Enemy}
    public class CombatManager {
        public static CombatManager Instance=new();
        public bool IsInProgress=true,IsOverOrEnding,IsEnemyTurnStarted,PlayerActionsDisabled;
    }
    public class Actor {
        public List<object> Powers=[];
        public object Monster=new CombatManager();
        public CombatRoom CombatState;
        public bool IsAlive=true;
    }
}
namespace MegaCrit.Sts2.Core.Entities.Players {
    public class Pile {public List<CardModel> Cards=[];}
    public class HandState {
        public Pile Hand=new();
        public int TurnNumber=1;
        public PlayerTurnPhase Phase;
        public HandState OrbQueue=>this;
        public List<object> Orbs=[];
    }
    public class Player {
        public RunManager RunState;
        public HandState PlayerCombatState=new();
        public object Character=new CombatManager();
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
    static class PilotGuard {public static bool Moving{get;set;}}
    internal sealed partial class Bridge {
        public bool Solo=true;
        public Bridge Stats=>this;
        public int Issues;
        public void Issue(string label,Exception ex)=>Issues++;
        public static string Clean(string value)=>value;
    }
}
