using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
    internal enum NetGameType {Singleplayer,Multiplayer}
    internal class Connection {internal NetGameType Type=NetGameType.Singleplayer;}
}
namespace MegaCrit.Sts2.Core.Runs
{
    internal class RunManager
    {
        internal static RunManager Instance=new();
        internal bool HasRunEnded=true,IsGameOver=true,IsAbandoned,IsCleaningUp;
        internal long WinTime;
        internal Connection NetService=new();
    }
    internal class Player
    {
        internal RunState RunState;
        internal Player Creature=>this;
        internal bool IsDead=true;
        internal int CurrentHp,MaxHp=74,Gold=62,NetId=9;
        internal object[] Potions=[new object(),null];
    }
    internal class Row
    {
        internal int PlayerId=9,MaxHp=74,CurrentHp,CurrentGold=62,DamageTaken=33,HpHealed,GoldSpent;
        internal List<object> CardsGained=[],CardsRemoved=[],UpgradedCards=[],PotionUsed=[];
    }
    internal class Entry
    {
        internal List<Row> PlayerStats=[new Row()];
        internal int TurnsTaken=4;
        internal Entry[] Rooms=>[this];
    }
    internal class RunState
    {
        internal List<Player> Players=[];
        internal int TotalFloor=1;
        internal List<List<Entry>> MapPointHistory=[[new Entry()]];
        internal Entry CurrentMapPointHistoryEntry;
        internal RunState(){
            Players.Add(new Player{RunState=this});
            CurrentMapPointHistoryEntry=MapPointHistory[0][0];
        }
    }
}
namespace Sts2Headless
{
    internal static class RunSession {internal static RunState State;}
}
namespace PrismHUD
{
    internal sealed partial class Bridge
    {
        internal object historyOwner;
        internal ReviewBook Book=new();
        static string RoomTitle(Entry entry)=>"精英";
        Bridge Stats=>this;
        void Issue(string area,Exception ex)=>throw new Exception(area,ex);
    }
}
