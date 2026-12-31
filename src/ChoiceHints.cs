using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using Sts2Headless;

namespace PrismHUD;

// A highlight is a read-only projection of ONE decision. Never look up a button
// by translated text, row number, texture, or the position of a prior choice.
internal sealed partial class Bridge
{
    Node optionOwner;
    Choice optionAction;
    BossGuide optionGuide;
    Control optionNode,optionArt;
    SphereFocus sphereFocus;
    ulong nextOptionScan;
    bool optionFailed;

    static bool ChoiceScene(IScreenContext scene)=>scene is NRestSiteRoom or NEventRoom or
        NRewardsScreen or NChooseARelicSelection or NTreasureRoom or NMapScreen or
        NChooseABundleSelectionScreen or NCardRewardSelectionScreen or
        NChooseACardSelectionScreen or NCardGridSelectionScreen or NCrystalSphereScreen;

    // The extra reward buttons only retain localized titles. The game binds
    // each button to its index in _extraOptions, not to its display string.
    const BindingFlags ChoiceFields=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly FieldInfo Extras=typeof(NCardRewardSelectionScreen).GetField("_extraOptions",ChoiceFields);
    static readonly FieldInfo ExtraRow=typeof(NCardRewardSelectionScreen).GetField("_rewardAlternativesContainer",ChoiceFields);
    static NCardRewardAlternativeButton Alternative(NCardRewardSelectionScreen screen,string key)
    {
        if(string.IsNullOrEmpty(key) || Extras?.GetValue(screen) is not IReadOnlyList<CardRewardAlternative> options ||
           ExtraRow?.GetValue(screen) is not Control row || !Live(row))return null;
        int index=-1;
        for(int i=0;i<options.Count;i++)
        {
            string id=options[i].OptionId;
            if(string.IsNullOrEmpty(id) || (key!=id && key!="ALT:"+id.ToUpperInvariant()))continue;
            if(index>=0)return null;
            index=i;
        }
        if(index<0)return null;
        var buttons=row.GetChildren().OfType<NCardRewardAlternativeButton>().ToArray();
        return buttons.Length==options.Count?buttons[index]:null;
    }

    // Rechecked on every draw, including between two UI refreshes. All
    // identity-bearing options need an exact runtime object, even on a tie.
    bool MatchesOption(Control node)
    {
        if(!Live(node)||node.IsQueuedForDeletion()||!optionOwner.IsAncestorOf(node))return false;
        var hit=node is NCardBundle bundle?bundle.Hitbox:node as NClickableControl;
        if(!Live(hit)||!hit.IsEnabled||hit.IsQueuedForDeletion())return false;
        if(optionGuide!=null)
            return optionOwner is NTreasureRoom && node is NTreasureRoomRelicHolder h &&
                ReferenceEquals(h.Relic?.Model,optionGuide.Items[optionGuide.Lead].Model);
        var model=optionAction.A;
        return (optionOwner,optionAction.Kind,node) switch
        {
            (NRestSiteRoom,ActionKind.RestOption,NRestSiteButton r)=>
                r.Option is {IsEnabled:true} && ReferenceEquals(r.Option,model),
            (NEventRoom,ActionKind.EventOption,NEventOptionButton e)=>
                e.Option is {IsLocked:false,WasChosen:false} && ReferenceEquals(e.Option,model),
            (NRewardsScreen {IsComplete:false},ActionKind.TakeReward,NRewardButton r)=>
                model!=null && ReferenceEquals(r.Reward,model),
            (NChooseABundleSelectionScreen,ActionKind.PickBundle,NCardBundle group)=>
                model!=null && ReferenceEquals(group.Bundle,model),
            (NTreasureRoom,ActionKind.PickRelic,NTreasureRoomRelicHolder t)=>
                model!=null && ReferenceEquals(t.Relic?.Model,model),
            (NChooseARelicSelection,ActionKind.PickRelic,NRelicBasicHolder h)=>
                model!=null && ReferenceEquals(h.Relic?.Model,model),
            (NMapScreen {IsOpen:true,IsTravelEnabled:true,IsTraveling:false} map,ActionKind.MapMove,NMapPoint point)=>
                model!=null && ReferenceEquals(point.Point,model) && point.State==MapPointState.Travelable && map.IsNodeOnScreen(point),
            (NCardGridSelectionScreen,ActionKind.ConfirmSelection,NConfirmButton) or
            (NCardGridSelectionScreen,ActionKind.Leave,NBackButton)=>ReferenceEquals(node,model),
            (NCardRewardSelectionScreen,ActionKind.CardRewardAlt,NCardRewardAlternativeButton)=>true,
            (NChooseACardSelectionScreen,ActionKind.ConfirmSelection,NChoiceSelectionSkipButton) or
            (NChooseABundleSelectionScreen,ActionKind.Leave,NChoiceSelectionSkipButton) or
            (NChooseARelicSelection,ActionKind.SkipRelic,NChoiceSelectionSkipButton) or
            (NTreasureRoom,ActionKind.OpenChest,NTreasureButton) or
            (NTreasureRoom,ActionKind.SkipRelic,NProceedButton) or
            (NRestSiteRoom or NRewardsScreen {IsComplete:false} or NCrystalSphereScreen,ActionKind.Leave,NProceedButton)=>model==null,
            _=>false
        };
    }

    Control LocateOption()
    {
        if(optionAction?.Kind==ActionKind.CardRewardAlt && optionOwner is NCardRewardSelectionScreen screen)
        {
            var alt=Alternative(screen,optionAction.Key);
            return MatchesOption(alt)?alt:null;
        }
        Control only=null;
        foreach(var node in optionOwner.FindChildren("*","",true,false))
        {
            if(node is not (NClickableControl or NCardBundle) || !MatchesOption((Control)node))continue;
            if(only!=null)return null;
            only=(Control)node;
        }
        return only;
    }

    // The click target and rendered relic have different origins. In a chest
    // the latter is also scaled independently by the reveal and hover tweens.
    internal static Control RelicArt(Control holder)
    {
        var relic=holder switch{
            NTreasureRoomRelicHolder chest=>chest.Relic,
            NRelicBasicHolder choice=>choice.Relic,
            _=>null
        };
        if(!Live(relic) || relic.IsQueuedForDeletion() || !holder.IsAncestorOf(relic))return null;
        var icon=relic.Icon;
        return Live(icon) && !icon.IsQueuedForDeletion() && icon.Texture!=null &&
               relic.IsAncestorOf(icon) && icon.Size.X>0 && icon.Size.Y>0 ? icon : null;
    }

    static Control OptionArt(Control node)
    {
        if(node is NTreasureRoomRelicHolder or NRelicBasicHolder)return RelicArt(node);
        if(node is NCardBundle bundle)return bundle.Hitbox;
        // Follow the animated art, not the larger static area around the label.
        if(node is NRestSiteButton rest && rest.GetNodeOrNull<Control>("%Icon") is Control icon &&
           Live(icon) && icon.Size.X>=24 && icon.Size.Y>=18)return icon;
        return node;
    }

    bool CanShowOption()=>Solo && !optionFailed && !PilotGuard.Confirmation.Waiting &&
        NGame.Instance?.Transition?.InTransition!=true && (Manual.Length==0 || Guide!=null);

    // The advisor can publish a new Choice wrapper for the same button on
    // successive ticks. Reuse the node, never a similarly named model.
    bool SamePick(Choice next)=>ReferenceEquals(next,optionAction) || (next!=null && optionAction!=null &&
        next.Kind==optionAction.Kind && ReferenceEquals(next.A,optionAction.A) && next.Key==optionAction.Key &&
        (next.Kind!=ActionKind.MinigameCell ||
           (next.F0==optionAction.F0 && next.F1==optionAction.F1 && next.F2==optionAction.F2)));

    static bool Blocked(Choice c)=>EventSafety.Forbidden(c) || AdvisorCompat.Events?.Blocks(c)==true ||
        AdvisorCompat.NeowFiltered && NeowGuard.Skip(c) ||
        (c?.Kind is ActionKind.EventOption or ActionKind.RestOption) &&
        BloomGuard.Reject(RunSession.TryAdvicePlayer(RunSession.State),c);

    internal void ClearOption()
    {
        optionOwner=null;optionAction=null;optionGuide=null;optionNode=optionArt=null;
        sphereFocus=null;nextOptionScan=0;
    }

    internal ActionCue? ReadOption()
    {
        var scene=ActiveScreenContext.Instance?.GetCurrentScreen();
        if(!ChoiceScene(scene) || scene is not Node root || !CanShowOption())return null;
        try
        {
            var guide=Guide;
            if(guide!=null && (scene is not NTreasureRoom || guide.Lead<0 || guide.Items[guide.Lead].Model==null))return null;
            if(guide==null && !AnalysisEnabled)return null;
            var choice=guide==null?CurrentAdvice():null;
            if(guide==null && choice?.Kind is not (ActionKind.RestOption or ActionKind.EventOption or ActionKind.TakeReward or
               ActionKind.PickBundle or ActionKind.PickRelic or ActionKind.MapMove or ActionKind.ConfirmSelection or
               ActionKind.Leave or ActionKind.CardRewardAlt or ActionKind.SkipRelic or ActionKind.OpenChest or ActionKind.MinigameCell))return null;

            if(Blocked(choice))return null;
            if(!ReferenceEquals(root,optionOwner))
            {
                // An old "proceed" must never attach to a new room.
                if(guide!=null?ReferenceEquals(guide,optionGuide):ReferenceEquals(choice,optionAction))return null;
                ClearOption();
                optionOwner=root;
            }
            // A manual dig can spend a turn without exposing the AI's suggested
            // cell. Do not bind that old suggestion again on the changed board.
            if(sphereFocus?.Expired==true && ReferenceEquals(choice,optionAction))return null;
            if(!SamePick(choice) || !ReferenceEquals(guide,optionGuide)){
                optionNode=optionArt=null;sphereFocus=null;nextOptionScan=0;
            }
            optionAction=choice;optionGuide=guide;
            var now=Time.GetTicksMsec();
            if(choice?.Kind==ActionKind.MinigameCell)
            {
                if(root is not NCrystalSphereScreen sphere)return null;
                if(sphereFocus?.Read() is ActionCue valid)return valid;
                if(now<nextOptionScan)return null;
                nextOptionScan=now+160;
                sphereFocus=SphereFocus.Bind(sphere,choice);
                return sphereFocus?.Read();
            }
            if(!MatchesOption(optionNode) ||
               (choice?.Kind==ActionKind.CardRewardAlt && !ReferenceEquals(optionNode,Alternative((NCardRewardSelectionScreen)root,choice.Key))))
            {
                if(now<nextOptionScan)return null;
                nextOptionScan=now+160;
                optionNode=LocateOption();
                if(optionNode==null)return null;
            }
            optionArt=OptionArt(optionNode);
            if(!Live(optionArt))return null;
            var tone=guide!=null?CueTone.RulePick:optionNode switch{
                NTreasureRoomRelicHolder or NRelicBasicHolder=>CueTone.Relic,
                NRestSiteButton=>CueTone.Camp,_=>CueTone.Option
            };
            return new ActionCue(Bounds(optionArt),guide==null?"推荐":"规则首选",guide?.Title??choice.Label,tone){
                Mark=FocusArt.For(choice?.A),
                ChoiceArt=optionArt is TextureRect ? optionArt : optionNode,
                RelicIcon=(tone is CueTone.RulePick or CueTone.Relic) ? (optionArt as TextureRect)?.Texture : null
            };
        }
        catch(Exception e){optionFailed=true;Stats.Issue("场景高光",e);return null;}
    }

    ActionCue? TrackOption(ActionCue hint)
    {
        try
        {
            if(!CanShowOption() || !ReferenceEquals(ActiveScreenContext.Instance?.GetCurrentScreen(),optionOwner) ||
               !ReferenceEquals(Guide,optionGuide) || (Guide==null&&!SamePick(CurrentAdvice())))return null;
            if(hint.Tone==CueTone.Sphere)return sphereFocus?.Read();
            if(!MatchesOption(optionNode) || Blocked(optionAction))return null;
            if(optionNode is NTreasureRoomRelicHolder or NRelicBasicHolder)optionArt=RelicArt(optionNode);
            if(!Live(optionArt) || optionArt.IsQueuedForDeletion())return null;
            var hit=optionNode is NCardBundle g?g.Hitbox:optionNode;
            bool reading=TipsOpen() || new Rect2(Vector2.Zero,hit.Size).HasPoint(hit.GetLocalMousePosition());
            return hint with{Target=Bounds(optionArt),Quiet=reading,
                ChoiceArt=optionArt is TextureRect ? optionArt : optionNode,
                RelicIcon=hint.IsRelic?(optionArt as TextureRect)?.Texture:null};
        }
        catch(Exception e){optionFailed=true;Stats.Issue("跟踪选择高光",e);return null;}
    }
}
