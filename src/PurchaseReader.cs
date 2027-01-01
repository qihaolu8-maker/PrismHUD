using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Resolve the visible name from the existing model/localization tables.
    // Do not call a mod's title getter, construct an item or replay a shop.
    static string PurchaseName(ModelId id,string table)
    {
        try{
            var model=ModelDb.GetByIdOrNull<AbstractModel>(id);
            if(model==null || model.GetType().Assembly!=typeof(AbstractModel).Assembly ||
               (table,model) is not (("relics",RelicModel) or ("potions",PotionModel) or ("cards",CardModel)))
                return null;
            var title=LocString.GetIfExists(table,id.Entry+".title");
            return title==null?null:Clean(title.GetFormattedText()).Trim();
        }catch(Exception){return null;} // still display the receipt ID
    }

    static PurchaseRow PurchaseFloor(int floor,int act,bool pending,PlayerMapPointHistoryEntry row)
    {
        if(row==null)return new(floor,act,pending,null,null,null,null,null,null,[]){Complete=false};
        var items=new List<PurchaseItem>();
        bool complete=true;
        void Group(string kind,string table,List<ModelId> records){
            if(records==null){complete=false;return;}
            foreach(var id in records){
                if(!PurchaseItem.Usable(id?.Entry)){complete=false;continue;}
                items.Add(PurchaseItem.Read(kind,id.Entry,PurchaseName(id,table)));
            }
        }
        // Store only explicit purchase lists. CardsGained counts other
        // effects too (including some of these receipts); it is not a fourth list.
        Group("遗物","relics",row.BoughtRelics);
        Group("药水","potions",row.BoughtPotions);
        Group("无色牌","cards",row.BoughtColorless);
        int? Value(int? n){
            if(n>=0)return n;
            complete=false;return null;
        }
        int? balance=pending?null:Value(row.CurrentGold);
        return new(floor,act,pending,Value(row.GoldSpent),Value(row.GoldGained),Value(row.GoldLost),
            row.GoldStolen,Value(row.CardsGained?.Count),Value(row.CardsRemoved?.Count),items.ToArray())
            {Complete=complete,Balance=balance};
    }

    internal PurchaseLedger ReadPurchases()
    {
        bool Ready()=>Solo && !PilotGuard.Moving && RunManager.Instance is
            {NetService.Type:NetGameType.Singleplayer,IsInProgress:true,IsChangingRooms:false,
             IsCleaningUp:false,HasRunEnded:false};
        try{
            if(!Ready() || RunSession.State is not {Players.Count:1} run ||
               RunSession.TrySoloPlayer(run) is not { } player || !ReferenceEquals(run.Players[0],player) ||
               !ReferenceEquals(player.RunState,run))return null;
            var room=run.CurrentRoom;
            var current=run.CurrentMapPointHistoryEntry;
            var seat=player.NetId;
            int total=run.TotalFloor,act=0,floor=0;
            bool foundCurrent=false;
            var rows=new List<PurchaseRow>();
            foreach(var chapter in run.MapPointHistory){
                act++;
                foreach(var entry in chapter){
                    floor++;
                    bool here=ReferenceEquals(entry,current);
                    if(here){
                        if(floor!=total)return null;
                        foundCurrent=true;
                    }
                    bool activeShop=here && room is MerchantRoom;
                    bool shop=entry.MapPointType is MapPointType.Shop or MapPointType.Unknown &&
                        entry.Rooms.All(r=>r.RoomType==RoomType.Shop) &&
                        (entry.MapPointType==MapPointType.Shop || entry.Rooms.Count>0 || activeShop);
                    if(!shop)continue;
                    var own=entry.PlayerStats?.Where(r=>r.PlayerId==seat).Take(2).ToArray();
                    var row=own is {Length:1}?own[0]:null;
                    // CurrentGold is stamped on entry to the *next* map point.
                    // Opening the map or closing the inventory is not settlement.
                    rows.Add(PurchaseFloor(floor,act,here || floor==total,row));
                    if(row!=null && row.PlayerId!=seat)return null;
                }
            }
            if(floor!=total || !foundCurrent && (current!=null || room is MerchantRoom) ||
               !Ready() || !ReferenceEquals(run,RunSession.State) || run.Players.Count!=1 ||
               !ReferenceEquals(run.Players[0],player) || !ReferenceEquals(player,RunSession.TrySoloPlayer(run)) ||
               !ReferenceEquals(player.RunState,run) || player.NetId!=seat || run.TotalFloor!=total ||
               !ReferenceEquals(run.CurrentRoom,room) || !ReferenceEquals(run.CurrentMapPointHistoryEntry,current))
                return null;
            return PurchaseLedger.Collect(rows);
        }catch(Exception e){Stats.Issue("消费复盘暂不可用",e);return null;}
    }
}
