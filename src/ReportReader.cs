using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // The HUD may already be hidden after death. Observe only the game's
    // finalised in-memory history, never a pending loss, save or replay.
    readonly WeakReference<RunState> observedEnd=new(null);
    int endReadsLeft;
    internal RunReport LastLoss {get;private set;}

    internal void ObserveDefeat()
    {
        try{
            if(RunManager.Instance is not {HasRunEnded:true,IsAbandoned:false,IsCleaningUp:false,
                   WinTime:0,NetService.Type:NetGameType.Singleplayer} manager ||
               RunSession.State is not {Players.Count:1} run)return;
            // Normally OnEnded finalises the rows synchronously. Give a mod
            // delaying the final numbers two more throttled HUD ticks, not
            // unlimited background re-reads or a permanent first-tick miss.
            if(!observedEnd.TryGetTarget(out var previous) || !ReferenceEquals(previous,run)){
                if(!manager.IsGameOver)return;
                observedEnd.SetTarget(run);endReadsLeft=3;
            }
            if(endReadsLeft==0)return;
            endReadsLeft--;
            var p=run.Players[0];
            if(!manager.IsGameOver || !ReferenceEquals(p.RunState,run) || p.Creature is not {IsDead:true,CurrentHp:0} ||
               run.CurrentMapPointHistoryEntry is not {PlayerStats.Count:1} end ||
               !ReferenceEquals(run.MapPointHistory.LastOrDefault()?.LastOrDefault(),end))return;
            var tail=end.PlayerStats[0];
            if(tail.CurrentHp!=0 || tail.MaxHp!=p.Creature.MaxHp || tail.CurrentGold!=p.Gold ||
               tail.PlayerId!=p.NetId)return;
            var rows=new List<FloorLine>();
            int act=0;
            foreach(var chapter in run.MapPointHistory){
                act++;
                foreach(var entry in chapter){
                    if(entry.PlayerStats.Count!=1 || entry.PlayerStats[0].PlayerId!=p.NetId)return;
                    var row=entry.PlayerStats[0];
                    rows.Add(new(rows.Count+1,act,RoomTitle(entry),row.CurrentHp,row.MaxHp,row.CurrentGold,
                        row.DamageTaken,row.HpHealed,row.GoldSpent,row.CardsGained.Count,row.CardsRemoved.Count,
                        row.UpgradedCards.Count,row.PotionUsed.Count,entry.Rooms.Sum(r=>r.TurnsTaken)));
                }
            }
            if(rows.Count==0 || rows.Count!=run.TotalFloor)return;
            // The review callback may already have been reset, or the user
            // never opened the review page. Do not mix another run's picks in.
            var picks=ReferenceEquals(historyOwner,run)?Book.Picks:Array.Empty<ReviewPick>();
            var loss=RunReport.Read(rows.ToArray(),picks,p.Potions.Count(item=>item!=null));
            if(loss!=null && ReferenceEquals(RunSession.State,run) && manager.HasRunEnded &&
               !manager.IsAbandoned && manager.IsGameOver){
                LastLoss=loss;
                endReadsLeft=0;
            }
        }catch(Exception e){Stats.Issue("失利记录暂不可用",e);}
    }
}
