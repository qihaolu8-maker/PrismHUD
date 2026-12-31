using Godot;
using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.TreasureRooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;

namespace PrismHUD;

internal sealed partial class View
{
    readonly List<Region> occluders=new();
    readonly Queue<Node> search=new();
    IScreenContext lastContext;
    bool avoidFold, expandedHere, pinnedHere, lastForced, lastShop, cardGrid;
    Vector2? gridPosition;
    bool gridDock=>cardGrid && mode==LayoutMode.Smart;
    ulong nextScan;
    Vector2 dock;
    LayoutMode mode;
    bool snap=true,autoStrip,fade,passThrough,showForecast=true;
    float fontFactor=1;
    bool tactical=>inBattle && !cardGrid && showForecast && b.Shop==null && b.Manual.Length==0;
    bool forced=>PilotGuard.Confirmation.Waiting||PilotGuard.Notice.Length>0||
                 b.Manual.Length>0||b.Stats.LearnNote.Length>0 && b.Policy.Mode==Preset.Learn;
    bool strip=>page==Page.Home && !forced && (gridDock ? !expandedHere :
        compact || !expandedHere && (mode==LayoutMode.Strip || avoidFold || (autoStrip && (b.Full||b.Combat))));
    float stripHeight=>tactical?86:55;

    void Obstacle(Control node,float importance,float padding=10)
    {
        if(!GodotObject.IsInstanceValid(node)||!node.IsVisibleInTree()||node.Modulate.A<=.05f)return;
        Rect2 r=node.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,node.Size);
        if(r.Size.X<4||r.Size.Y<4)return;
        var size=Surface.GetViewportRect().Size;
        if(r.Size.X*r.Size.Y>size.X*size.Y*.65f)return;
        r=r.Grow(padding);
        occluders.Add(new Region(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y,importance));
    }

    void Locate(IScreenContext screen,Vector2 v)
    {
        occluders.Clear();
        occluders.Add(new Region(0,0,v.X,v.Y*.095f,4));
        foreach(var panel in meters.Panels)Obstacle(panel,5,12);
        if(screen is NCombatRoom room)
        {
            foreach(var actor in room.CreatureNodes)
            {
                if(!GodotObject.IsInstanceValid(actor)||!actor.IsVisibleInTree())continue;
                bool enemy=actor.Entity?.IsEnemy==true;
                Obstacle(actor.Hitbox,enemy?3.5f:.5f);
                if(enemy)Obstacle(actor.IntentContainer,4,22);
            }
            Obstacle(room.Ui?.EndTurnButton,4);
            Obstacle(room.Ui?.EnergyCounterContainer,1.25f);
            Obstacle(room.ProceedButton,4);
            occluders.Add(new Region(.15f*v.X,.725f*v.Y,.68f*v.X,.275f*v.Y,4));
            return;
        }
        if(screen is NMerchantInventory inv)
        {
            foreach(var slot in inv.GetAllSlots())Obstacle(slot.Hitbox??(Control)slot,3);
            occluders.Add(new Region(0,.64f*v.Y,.09f*v.X,.16f*v.Y,3));
            return;
        }
        if(screen is not Node root||!GodotObject.IsInstanceValid(root))return;
        if(screen is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen)
            occluders.Add(new Region(.79f*v.X,.64f*v.Y,.21f*v.X,.19f*v.Y,4));
        search.Clear();
        search.Enqueue(root);
        int budget=420;
        while(search.Count>0 && budget-->0)
        {
            var n=search.Dequeue();
            if(n is CanvasItem ci && !ci.IsVisibleInTree())continue;
            if(n is NCardHolder card){Obstacle(card.Hitbox??(Control)card,3);continue;}
            if(n is NMapPoint point)
            {
                if(point.State==MapPointState.Travelable)Obstacle(point,4,30);
                continue;
            }
            if(n is NTreasureRoomRelicHolder or NRelicBasicHolder)
            {
                var holder=(Control)n;
                Obstacle(holder,3);
                Obstacle(Bridge.RelicArt(holder),3,14);
                continue;
            }
            if(n is NEventOptionButton or NRestSiteButton or NRewardButton or NTreasureButton or
                NProceedButton or NBackButton)
            {
                Obstacle((Control)n,3);
                continue;
            }
            if(n is Label or RichTextLabel or TextureRect)continue;
            int count=Math.Min(n.GetChildCount(),Math.Max(0,budget-search.Count));
            for(int i=0;i<count;i++)search.Enqueue(n.GetChild(i));
        }
        search.Clear();
    }

    void FreshDock()
    {
        gridPosition=null;
        pinnedHere=expandedHere=avoidFold=false;
        railWidth=0;
        nextScan=0;
    }

    void Dock(ulong now)
    {
        var screen=ActiveScreenContext.Instance?.GetCurrentScreen();
        cardGrid=screen is NCardGridSelectionScreen or NCardPileScreen or NDeckViewScreen;
        bool changed=!ReferenceEquals(lastContext,screen);
        if(changed){lastContext=screen; FreshDock();}
        bool attention=forced,shop=b.Shop!=null;
        if(attention!=lastForced||shop!=lastShop)
        {
            lastForced=attention;lastShop=shop;
            nextScan=0;
        }
        // Scrolling changes every card's bounds. Never score moving grid cells
        // as obstacles: the same header must remain under the pointer.
        if(cardGrid||mode!=LayoutMode.Smart||pinnedHere||page!=Page.Home||!attention&&(compact||expandedHere))return;
        if(moving||sliding||resizing||down>=0||now<nextScan)return;
        if(!changed&&Surface.Visible&&Surface.GetRect().Size.X>0 &&
           new Rect2(Vector2.Zero,Surface.Size).HasPoint(Surface.GetLocalMousePosition()) && nextScan!=0)return;
        nextScan=now+350;
        try
        {
            var v=Surface.GetViewportRect().Size;
            if(v.X<=0||v.Y<=0)return;
            Locate(screen,v);
            avoidFold=false;
            railWidth=shop && !strip ? Avoidance.ShopLane(v.X,BaseZoom(v)*sizeFactor,preferredWidth) : 0;
            var chosen=Choose(Height());
            if(chosen.penalty>.74f && !strip && !shop && !attention)
            {
                var small=Choose(stripHeight);
                if(small.penalty+.30f<chosen.penalty){avoidFold=true;chosen=small;}
            }
            dock=new Vector2(chosen.x,chosen.y);
            (float x,float y,float penalty) Choose(float h)
            {
                float scale=Math.Min(BaseZoom(v)*sizeFactor,Math.Min(v.X/W,v.Y/h));
                return Avoidance.Best(v.X,v.Y,W*scale,h*scale,Anchor.X*(v.X-W*scale),Anchor.Y*v.Y,occluders,b.Guide!=null);
            }
        }
        catch(Exception e)
        {
            pinnedHere=true;avoidFold=false;
            b.Stats.Issue("避让转固定",e);
        }
    }

    Vector2 Desire()
    {
        if(gridDock && page==Page.Home)
            return gridPosition??new Vector2(Available().X*.5f,Surface.GetViewportRect().Size.Y*.075f);
        return mode==LayoutMode.Smart && nextScan!=0 && !pinnedHere &&
            (forced || !compact && !expandedHere) && page==Page.Home ? dock : Axis()*Anchor;
    }

    Vector2 Snap(Vector2 p)
    {
        var end=Available();
        if(snap)
        {
            float Align(float x,float max)=>Math.Abs(x)<20?0:Math.Abs(max-x)<20?max:x;
            p=new Vector2(Align(p.X,end.X),Align(p.Y,end.Y));
        }
        return p.Clamp(Vector2.Zero,end).Round().Min(end);
    }

    void PointerMode()
    {
        bool overBody=false;
        if(!moving && !resizing && !sliding && down<0)
        {
            var p=Surface.GetLocalMousePosition();
            if(new Rect2(Vector2.Zero,Surface.Size).HasPoint(p))
            {
                mouse=p;
                var edge=EdgeAt(p);
                int hit=Hit(p);
                overBody=page==Page.Home && !forced && !strip && p.Y>Head && edge==Vector2.Zero && hit<0;
                // Combat estimates and shop scores can change under a stationary cursor.
                if(overBody && passThrough)Surface.TooltipText="";
                else UpdateTip(hit,edge);
            }
            else if(mouse.X>=0){mouse=new(-1,-1);Surface.TooltipText="";}
        }
        var filter=overBody&&passThrough?Control.MouseFilterEnum.Ignore:Control.MouseFilterEnum.Stop;
        if(Surface.MouseFilter!=filter)Surface.MouseFilter=filter;
        float opacity=PanelUrgent && b.Native.Modulate.A>0?1f:Math.Min(1,b.Native.Modulate.A*1.25f);
        Surface.Modulate=new Color(1,1,1,opacity*(overBody && fade && !PanelUrgent ? .28f : 1f));
    }
}
