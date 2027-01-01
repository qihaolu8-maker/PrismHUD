using System;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    internal BuildRoadmap ReadRoadmap()
    {
        if(Profile==null || !Solo || PilotGuard.Moving || RunSession.State is not RunState {Players.Count:1} run ||
           !ReferenceEquals(deckOwner,run.Players[0]))return null;
        int row=-1,end=-1;
        string id=null,title=null;
        try{
            if(run.GameMode is GameMode.Standard or GameMode.Dread && run.Act?.GetType().Assembly==typeof(ActModel).Assembly &&
               run.Map is { } map && map.GetType().Assembly==typeof(ActMap).Assembly){
                row=run.CurrentMapPoint?.coord.row??-1;
                end=map.BossMapPoint?.coord.row??-1;
                bool second=map.SecondBossMapPoint!=null && ReferenceEquals(run.CurrentMapPoint,map.BossMapPoint) &&
                    !CombatManager.Instance.IsInProgress;
                if(second)end=map.SecondBossMapPoint.coord.row;
                var boss=VisibleBoss(run,second);
                if(boss!=null && boss.GetType().Assembly==typeof(EncounterModel).Assembly){
                    title=Clean(boss.Title.GetFormattedText());
                    id=boss.Id.Entry;
                }
            }
        }
        catch(Exception ex){Stats.Issue("首领图标暂不可核对",ex);}
        return Profile.Roadmap(Comparison,run.CurrentActIndex+1,row,end,id,title);
    }

    static EncounterModel VisibleBoss(RunState run,bool second)
    {
        if(run.CurrentRoom is CombatRoom {RoomType:RoomType.Boss} room){
            if(CombatManager.Instance.IsInProgress)return room.Encounter;
            if(!second)return null;
        }
        // Read the displayed NTopBarBossIcon sprite, not Act.BossEncounter or
        // the second encounter. Resolve it against the public model catalog.
        var bar=NRun.Instance?.GlobalUi?.TopBar?.BossIcon;
        if(!Live(bar) || bar.GetType().Assembly!=typeof(EncounterModel).Assembly)return null;
        var icon=bar.GetNodeOrNull<TextureRect>("Icon");
        if(!Live(icon) || icon.SelfModulate.A<=.05f || icon.Texture?.ResourcePath is not string path ||
           BuildRoadmap.IconKey(path) is not string entry)return null;
        var key=new ModelId(ModelDb.GetCategory(typeof(EncounterModel)),entry);
        if(ImageHelper.GetRoomIconPath(MapPointType.Boss,RoomType.Boss,key)!=path)return null;
        return ModelDb.GetByIdOrNull<EncounterModel>(key);
    }
}
