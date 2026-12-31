#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace Godot {
    class Node {
        internal Node Parent;
        internal bool Deleted;
        internal Node GetParent()=>Parent;
        internal bool IsQueuedForDeletion()=>Deleted;
        internal bool IsAncestorOf(Node child){
            for(var n=child.Parent;n!=null;n=n.Parent)if(ReferenceEquals(n,this))return true;
            return false;
        }
        internal Dictionary<string,Node> Children=new();
        internal T GetNodeOrNull<T>(string name) where T:Node=>Children.GetValueOrDefault(name) as T;
    }
    class CanvasItem:Node {internal bool Hidden;}
    class Label:CanvasItem {internal string Text;}
    class RichTextLabel:Label {
        internal int VisibleCharacters=-1;
        internal int GetTotalCharacterCount()=>Text.Length;
        internal string GetParsedText()=>Text;
    }
}
namespace MegaCrit.Sts2.Core.Events {
    class EventOption {
        public bool WasChosen,IsLocked,IsProceed;
        public string TextKey;
        public object Relic;
        public int Calls;
        public bool WillKillPlayer(){Calls++;throw new Exception("must not invoke");}
        public void OnChosen(){Calls++;throw new Exception("must not invoke");}
    }
}
namespace MegaCrit.Sts2.Core.Models.Events {
    class Model {
        public Player Owner;
        public bool IsFinished;
        public List<EventOption> CurrentOptions=new();
    }
    class Trial:Model {}
    class Neow:Model {}
}
namespace MegaCrit.Sts2.Core.Nodes.Rooms {
    class NEventRoom:CanvasItem {
        public static NEventRoom Instance;
        public Layout Layout=new();
    }
    class Layout:CanvasItem {public List<Button> OptionButtons=new();}
    class Button:CanvasItem {
        public Model Event;
        public EventOption Option=new();
        public bool IsEnabled=true;
        public RichTextLabel Text=new();
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext {
    class ActiveScreenContext {
        public static ActiveScreenContext Instance=new();
        public object Screen;
        public object GetCurrentScreen()=>Screen;
    }
}
namespace MegaCrit.Sts2.Core.Runs {
    class RunManager {
        public static RunManager Instance=new();
        public RunManager EventSynchronizer=>this;
        public Model Active;
        public Model GetEventForPlayer(Player p)=>Active;
    }
}
namespace Sts2Headless {
    class Player {
        public List<Player> Players=new();
        public Player Creature=>this;
        public int CurrentHp=7,MaxHp=30,Gold=60;
        public bool NoHeal,NoPotions;
    }
    static class RunSession {
        public static Player State;
        public static Player TrySoloPlayer(Player p)=>p;
    }
}
namespace PrismHUD {
    static class PilotGuard {public static bool Moving;}
    static class ModFacts {public static Player For(Player who)=>who;}
    static class NeowGuard {public const string Key="EXTRA";}
    record Choice(EventOption A);
    record Safety(string Reason,Choice Fixed,EventOption[] Excluded,bool Manual=false);
    static class AdvisorCompat {
        public static Safety Events;
        public static bool NeowFiltered;
    }
    partial class Bridge {
        public bool Solo=true,InCombat;
        public Bridge Stats=>this;
        public void Issue(string message,Exception e)=>throw new Exception(message,e);
        static bool Live(CanvasItem node)=>node!=null&&!node.Hidden;
    }
}
