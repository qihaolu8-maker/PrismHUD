using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using SpireHost.Driver.Combat;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // Native RecommendationVisuals.previous is the current Choice, including
    // forced single moves. Never infer an action from translated text or artwork.
    Choice lastChoice;
    IScreenContext choiceScreen;
    NCardHolder found;
    ulong searchAgain;
    bool cueFailed,shopFailed,aimFailed;
    Control anchor;
    NCardHolder anchoredCard;
    bool AnalysisEnabled=>(bool)Value(settings,"EnableAnalysis");

    // On each paint sample the already verified node after it has animated.
    // No inference, scene search or per-frame reconstruction of the hand.
    internal ActionCue? Track(ActionCue hint)
    {
        if(PilotGuard.Moving)return null;
        if(hint.IsPotion)return TrackPotion(hint);
        if(hint.IsOption)return TrackOption(hint);
        if(!Live(anchor) || !ReferenceEquals(choiceScreen,ActiveScreenContext.Instance?.GetCurrentScreen()))return null;
        if(anchoredCard!=null && (!Live(anchoredCard) ||
            !ReferenceEquals(anchoredCard.CardModel,lastChoice.A)))return null;
        if(anchor is NEndTurnButton button && !button.IsEnabled)return null;
        if(productSlot!=null && !StillOffered())return null;
        if(productSlot==null){
            var now=CurrentAdvice();
            if(now==null || lastChoice==null || now.Kind!=lastChoice.Kind ||
               !ReferenceEquals(now.A,lastChoice.A)||!ReferenceEquals(now.B,lastChoice.B))return null;
        }
        bool reading=ReadingDetails();
        return hint.At(anchor.GetGlobalTransformWithCanvas(),anchor.Size) with {
            Enemy=enemyNode!=null?FollowEnemy():null, Quiet=reading,
            Pins=hint.HandSlot>0 && !reading?FollowSequence():default,
            ReadingArea=reading && choiceScreen is NCombatRoom room && room.Ui?.Hand?.FocusedHolder is NCardHolder focus &&
                !ReferenceEquals(focus,anchoredCard) && Live(focus.CardNode?.Body)?Bounds(focus.CardNode.Body):default
        };
    }

    internal ActionCue? ReadCue(bool cards,bool endTurn,bool aim,bool shopping)
    {
        anchor=null;anchoredCard=null;
        enemyNode=null;productSlot=null;productEntry=null;product=null;
        if(cueFailed || !Solo || Manual.Length!=0 || (!cards&&!endTurn&&!shopping))return null;
        try
        {
            var screen=ActiveScreenContext.Instance?.GetCurrentScreen();
            if(screen is not Node root || NGame.Instance?.Transition?.InTransition==true ||
                !AnalysisEnabled)return null;
            if(screen is NMerchantInventory merchant)
            {
                lastChoice=null;
                if(!shopping||shopFailed)return null;
                try{return ShopCue(merchant);}
                catch(Exception ex){shopFailed=true;Stats.Issue("商店货位",ex);return null;}
            }
            if(Shop!=null)return null;
            var choice=CurrentAdvice();
            if(!ReferenceEquals(choice,lastChoice))
            {
                lastChoice=choice;
                choiceScreen=screen;
                found=null;
                searchAgain=0;
            }
            if(choice==null || !ReferenceEquals(screen,choiceScreen))return null;
            bool finish=choice.Kind==ActionKind.EndTurn;
            if(finish ? !endTurn : !cards || choice.Kind is not
                (ActionKind.PlayCard or ActionKind.PickCardReward or ActionKind.SelectCard))return null;
            if(choice.B is Creature target && !target.IsAlive)return null;
            var card=choice.A as CardModel;
            if(!finish && card==null)return null;
            bool play=choice.Kind==ActionKind.PlayCard;
            int handNumber=0,handCount=0;
            MegaCrit.Sts2.Core.Entities.Players.Player sequencePlayer=null;
            NCardHolder holder=null;
            if(screen is NCombatRoom room)
            {
                var hand=room.Ui?.Hand;
                if(!Live(hand) || hand.InCardPlay && !play)return null;
                if(play||finish)
                {
                    var player=RunSession.TryAdvicePlayer(RunSession.State);
                    var cm=CombatManager.Instance;
                    if(hand.IsInCardSelection || player?.PlayerCombatState?.Phase!=PlayerTurnPhase.Play ||
                       CombatReadiness.Engine(cm,RunManager.Instance,out _)!=0 ||
                       CombatReadiness.Seat(cm,RunManager.Instance,player,true)!=0)return null;
                    if(finish)
                    {
                        var button=room.Ui.EndTurnButton;
                        if(!Live(button)||!button.IsEnabled)return null;
                        anchor=button;
                        return ActionCue.End(Bounds(button),Forecast);
                    }
                    if(!player.PlayerCombatState.Hand.Cards.Any(c=>ReferenceEquals(c,card)))return null;
                    if(!hand.InCardPlay)sequencePlayer=player;
                    if(aim && !aimFailed && choice.B is Creature)
                    {
                        try{BindEnemy(room,player.Creature,choice);}
                        catch(Exception ex){aimFailed=true;Stats.Issue("攻击目标",ex);}
                    }
                }
                else if(choice.Kind!=ActionKind.SelectCard || !hand.IsInCardSelection)return null;
                if(hand.InCardPlay)
                {
                    // A dragged card is temporarily removed from ActiveHolders.
                    // Only follow the original, still recommended card.
                    holder=hand.GetChildren().OfType<NCardPlay>()
                        .FirstOrDefault(p=>!p.IsQueuedForDeletion()&&ReferenceEquals(p.Holder?.CardModel,card))?.Holder;
                }
                else
                {
                    var active=hand.ActiveHolders;
                    handCount=active.Count;
                    int index=ActionCue.FindSlot(active,card,h=>Live(h)?h.CardModel:null);
                    if(index<0 || hand.IsAwaitingPlay(active[index]))return null;
                    holder=active[index];
                    handNumber=index+1;
                }
            }
            else if(choice.Kind==ActionKind.PickCardReward && screen is NCardRewardSelectionScreen ||
                    choice.Kind==ActionKind.SelectCard && screen is NCardGridSelectionScreen or NChooseACardSelectionScreen)
            {
                if(!Live(found)||!ReferenceEquals(found.CardModel,card))
                {
                    var now=Time.GetTicksMsec();
                    if(now<searchAgain)return null;
                    searchAgain=now+250;
                    var candidates=root.FindChildren("*","",true,false).OfType<NCardHolder>().Where(Live).ToArray();
                    int index=ActionCue.FindSlot(candidates,card,h=>h.CardModel);
                    found=index<0?null:candidates[index];
                }
                holder=found;
            }
            if(!Live(holder)||!ReferenceEquals(holder.CardModel,card)||!Live(holder.CardNode))return null;
            var body=holder.CardNode.Body;
            var bounds=Live(body)?Bounds(body):default;
            if(bounds.Size.X<32||bounds.Size.Y<48)
            {
                if(!Live(holder.Hitbox))return null;
                body=holder.Hitbox;
                bounds=Bounds(body);
            }
            anchor=body;
            anchoredCard=holder;
            if(sequencePlayer!=null && handNumber>0 && screen is NCombatRoom battle)
                ReadSequence(battle,sequencePlayer,choice);
            return new ActionCue(bounds,!play?"选择":handNumber>0?$"手牌 {handNumber}":"选中",Clean(card.Title),CueTone.Card){
                PickingCard=!play && screen is not NCombatRoom,
                ChoiceArt=!play && screen is not NCombatRoom ? holder.CardNode : null,
                HandSlot=play?handNumber:0,HandCount=handCount,Mark=FocusArt.For(card)
            };
        }
        catch(Exception ex)
        {
            // A cosmetic compatibility error may not stop AI, settings or HUD.
            cueFailed=true;
            Stats.Issue("动作标记",ex);
            return null;
        }
    }
    static bool Live(CanvasItem node)=>GodotObject.IsInstanceValid(node)&&node.IsVisibleInTree()&&node.Modulate.A>.05f;
    static Rect2 Bounds(Control node)=>node.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,node.Size);
}
