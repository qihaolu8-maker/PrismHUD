using System;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    object operationsPlayer,operationsScene,operationsRoom;
    DeckProfile operationsDeck;
    DeckOffers operationsCards;
    ulong operationsDue;
    bool operationsPending;
    int operationsGold,operationsHP;
    // This panel owns no commands. Reading the shop must not invoke the
    // planner, change reserves, re-roll a reward or advance a conversation.
    internal void ReadOperations(ulong now,bool open)
    {
        var run=open && Solo && !PilotGuard.Moving?RunSession.State:null;
        var scene=run==null?null:ActiveScreenContext.Instance?.GetCurrentScreen();
        var player=scene==null?null:RunSession.TryAdvicePlayer(run);
        if(player==null || !ReferenceEquals(player.RunState,run)){
            operationsPlayer=operationsRoom=operationsScene=null;
            operationsDeck=null;operationsCards=null;
            Operations=null;operationsDue=0;
            return;
        }
        bool pending=Thinking || AwaitingScreen;
        if(now<operationsDue && ReferenceEquals(operationsPlayer,player) &&
           ReferenceEquals(operationsScene,scene) && ReferenceEquals(operationsRoom,run.CurrentRoom) &&
           pending==operationsPending && ReferenceEquals(operationsDeck,Profile) &&
           ReferenceEquals(operationsCards,Comparison) &&
           player.Gold==operationsGold && player.Creature.CurrentHp==operationsHP)return;

        operationsDue=now+350;
        operationsPending=pending;operationsDeck=Profile;operationsCards=Comparison;
        operationsPlayer=player;operationsRoom=run.CurrentRoom;operationsScene=scene;
        operationsGold=player.Gold;operationsHP=player.Creature.CurrentHp;
        Operations=null;
        T Part<T>(string name,Func<T> read) where T:class{
            try{return read();}
            catch(Exception ex){Stats.Issue(name,ex);return null;}
        }
        var report=new OperationsReport(Part("构筑规划",ReadRoadmap),Part("路线预算",ReadExpedition),
            Part("遗物联动",()=>ReadRelicSheet(player,scene)),Part("事件代价",ReadEventLedger));
        if(!PilotGuard.Moving && ReferenceEquals(scene,ActiveScreenContext.Instance?.GetCurrentScreen()) &&
           ReferenceEquals(run,RunSession.State) && ReferenceEquals(operationsRoom,run.CurrentRoom) &&
           player.Gold==operationsGold && player.Creature.CurrentHp==operationsHP)Operations=report;
    }
}
