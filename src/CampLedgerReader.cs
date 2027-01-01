using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // The only source is this run's in-memory, local-player history.
    // Never query an option callback, an advisor prediction or a save file.
    internal CampLedger ReadCampLedger()
    {
        bool Ready()=>Solo && !PilotGuard.Moving && RunManager.Instance is
            {NetService.Type:NetGameType.Singleplayer,IsInProgress:true,IsCleaningUp:false,
             IsChangingRooms:false,HasRunEnded:false};
        try{
            if(!Ready() || RunSession.State is not {Players.Count:1} run ||
               RunSession.TrySoloPlayer(run) is not { } player || !ReferenceEquals(player,run.Players[0]) ||
               !ReferenceEquals(player.RunState,run))return null;
            var seat=player.NetId;
            var current=run.CurrentMapPointHistoryEntry;
            var room=run.CurrentRoom;
            int total=run.TotalFloor,act=0,floor=0;
            bool foundCurrent=false;
            var rows=new List<CampRow>();
            foreach(var chapter in run.MapPointHistory){
                act++;
                foreach(var entry in chapter){
                    floor++;
                    bool here=ReferenceEquals(entry,current);
                    if(here){
                        if(floor!=total)return null;
                        foundCurrent=true;
                    }
                    bool pending=here && room is RestSiteRoom;
                    // A question mark is a camp only after an actual camp
                    // room is known. Ignore stray receipts on other floors.
                    bool camp=entry.MapPointType is MapPointType.RestSite or MapPointType.Unknown &&
                        entry.Rooms.All(x=>x.RoomType==RoomType.RestSite) &&
                        (entry.MapPointType==MapPointType.RestSite || entry.Rooms.Count>0 || pending);
                    if(!camp){
                        if(pending)return null;
                        continue;
                    }
                    var own=entry.PlayerStats?.Where(x=>x.PlayerId==seat).Take(2).ToArray();
                    var row=own is {Length:1}?own[0]:null;
                    rows.Add(CampRow.Read(floor,act,pending,row?.RestSiteChoices,row?.HpHealed,
                        row?.UpgradedCards?.Count,row?.CardsRemoved?.Count));
                }
            }
            if(floor!=total || !foundCurrent && (current!=null || room is RestSiteRoom) ||
               !Ready() || !ReferenceEquals(RunSession.State,run) || run.Players.Count!=1 ||
               !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(RunSession.TrySoloPlayer(run),player) ||
               !ReferenceEquals(player.RunState,run) || player.NetId!=seat || run.TotalFloor!=total ||
               !ReferenceEquals(run.CurrentRoom,room) || !ReferenceEquals(run.CurrentMapPointHistoryEntry,current))
                return null;
            return CampLedger.Collect(rows);
        }catch(Exception e){Stats.Issue("营火复盘暂不可用",e);return null;}
    }
}
