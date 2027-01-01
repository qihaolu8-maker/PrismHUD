using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using Sts2Headless;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace PrismHUD.Fusion;

// B owns static data (rail, HP and hub) on the HUD refresh cadence. The
// existing non-blocking beacon continues to track cards/targets every frame.
internal sealed partial class StagePort:IDisposable
{
    readonly Bridge bridge;
    readonly Control world=new(){Name="PrismBattleReadout",MouseFilter=Control.MouseFilterEnum.Ignore,
        FocusMode=Control.FocusModeEnum.None,Visible=false};
    readonly Control desk=new(){Name="PrismCommandCenter",MouseFilter=Control.MouseFilterEnum.Stop,
        FocusMode=Control.FocusModeEnum.None,Visible=false};
    readonly Font regular,bold,digits;
    readonly GodotPort worldInk,deskInk;
    readonly Skin stage,center;
    readonly Action<int> command;
    readonly Action<Exception> failed;
    readonly Entry fallback;
    NTopBar bar;
    Entry entry;
    Situation frame;
    NCreature playerNode;
    Control hp;
    R health;
    R rail;
    bool useFallback,showRail;
    readonly ShopLane shopLane=new();
    bool shopLine;
    float scale=1,railY=81,railFloor;
    int? originalLayer;
    int held=-1,hover=-1;
    bool subpage,anchorFailed;
    IScreenContext screen;
    internal bool HasContext=>ReferenceEquals(screen,ActiveScreenContext.Instance?.GetCurrentScreen());

    public StagePort(Bridge feed,Control surface,Font ui,Font heavy,Font figures,Action<int> handler,Action<Exception> fault)
    {
        bridge=feed;regular=ui;bold=heavy;digits=figures;command=handler;failed=fault;
        worldInk=new GodotPort(world,ui,bold,digits,bold);
        deskInk=new GodotPort(desk,ui,bold,digits,bold);
        stage=new Skin(worldInk,Style.Prism);center=new Skin(deskInk,Style.Prism);
        world.Draw+=WorldDraw;desk.Draw+=CenterDraw;desk.GuiInput+=Click;
        bridge.Layer.AddChild(world);
        fullPad=new(this,0);
        battlePad=new(this,1);
        retryPad=new(this);
        bridge.Layer.AddChild(desk);
        bridge.Layer.MoveChild(desk,surface.GetIndex()); // Settings above the click shield.
        fallback=CreateEntry(bridge.Layer);
    }

    Entry CreateEntry(Node parent)=>new(parent,regular,bold,digits,bold,Style.Prism,Open,failed);
    void Open()
    {
        if(bridge.FusionActive && frame!=null && !desk.Visible && HasContext &&
            !bridge.NativeRequired && !PilotGuard.Confirmation.Waiting)command(-2);
    }

    static bool Visible(Control c)=>GodotObject.IsInstanceValid(c) && c.IsVisibleInTree() && c.Modulate.A>.05f;
    static R Bounds(Control c)=>c.GetGlobalTransformWithCanvas()*new R(V.Zero,c.Size);

    // Raise the advisor's modal only, not the stat window. Restore the layer
    // we actually changed, without overwriting a later change by someone else.
    void ModalLayer(bool open)
    {
        var layer=bridge.Layer;
        if(!GodotObject.IsInstanceValid(layer))return;
        if(open){
            if(!originalLayer.HasValue && layer.Layer==90){
                originalLayer=layer.Layer;
                layer.Layer=101;
            }
        }else if(originalLayer is int old){
            if(layer.Layer==101)layer.Layer=old;
            originalLayer=null;
        }
    }

    void PlaceEntry(V area)
    {
        var top=NRun.Instance?.GlobalUi?.TopBar;
        if(!ReferenceEquals(bar,top)){
            entry?.Dispose();entry=null;bar=top;
        }
        railY=81;
        useFallback=true;
        if(Visible(top))
        {
            float y=Visible(top.Hp)?Bounds(top.Hp).GetCenter().Y:area.Y*.037f;
            if(y<8||y>area.Y*.10f)y=area.Y*.037f;
            float baseline=Math.Clamp((y*2+6)/scale,78,103);
            float w=Skin.RailWidth(frame)*scale*bridge.Display.Zoom;
            float centerX=w/2+10+(area.X-w-20)*bridge.Display.Position.X;
            railFloor=Math.Max(railFloor,WinDock.RelicBottom(area,scale,baseline,centerX,w/2));
            railY=Math.Max(baseline,railFloor);
            if(Layout.Entry(area,y,WinDock.Slots(top)) is R space)
            {
                var pose=top.GetGlobalTransformWithCanvas();
                if(Math.Abs(pose.Determinant())>.001f)
                {
                    var local=pose.AffineInverse()*space;
                    entry??=CreateEntry(top);
                    entry.Place(frame,local);
                    useFallback=false;
                    if(!shopLine)fallback.Hide();
                    return;
                }
            }
        }
        entry?.Hide();
    }

    void ReadHealth(V area)
    {
        health=default;
        if(!frame.Battle||!frame.ForecastEnabled||!frame.Hit.PlayerTurn ||
           screen is not NCombatRoom room||anchorFailed){playerNode=null;hp=null;return;}
        try
        {
            var actor=RunSession.TryAdvicePlayer(RunSession.State)?.Creature;
            if(actor==null||!actor.IsAlive)return;
            if(!Visible(playerNode)||!ReferenceEquals(playerNode.Entity,actor)||!GodotObject.IsInstanceValid(hp)){
                playerNode=room.GetCreatureNode(actor);
                if(!Visible(playerNode)||!ReferenceEquals(playerNode.Entity,actor))return;
                var display=playerNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
                var node=display?.GetNodeOrNull<NHealthBar>("%HealthBar");
                hp=node?.HpBarContainer;
            }
            if(!Visible(hp))return;
            var r=Bounds(hp);
            if(!r.HasArea()||r.Size.X<36||r.Size.X>area.X*.45f||r.Size.Y>area.Y*.12f||
                !new R(V.Zero,area).Encloses(r))return;
            health=new R(r.Position/scale,r.Size/scale);
        }
        catch(Exception e){anchorFailed=true;bridge.Stats.Issue("血条锚点，改用数值条",e);}
    }

    public bool Present(IScreenContext scene,Situation data,bool modal,bool child)
    {
        V area=world.GetViewportRect().Size;
        if(area.X<480 || area.Y<270 || scene==null || data==null)return false;
        if(!ReferenceEquals(screen,scene)||subpage!=child||desk.Visible!=modal||desk.Size!=area)
            Cancel();
        if(!ReferenceEquals(screen,scene)||desk.Size!=area){
            railFloor=0;shopLane.Reset();fallback.Hide();
        }
        screen=scene;frame=data;subpage=child;
        shopLine=frame.Intent==Intent.Shop && scene is NMerchantInventory;
        stage.Palette(frame.Theme);center.Palette(frame.Theme);
        scale=Layout.Scale(area);world.Size=desk.Size=area;
        ModalLayer(modal);
        world.Visible=!modal;desk.Visible=modal;
        if(modal){
            bridge.RailFootprint=default;
            fullPad.Hide();battlePad.Hide();retryPad.Hide();
            fallback.Hide();entry?.Hide();
            desk.QueueRedraw();
        }else{
            PlaceEntry(area);ReadHealth(area);
            var style=bridge.Display;
            bool urgent=frame.Notice.Length!=0 || frame.Intent==Intent.End &&
                (!frame.Hit.Complete||frame.Hit.Level==Danger.Lethal);
            urgent|=frame.SelfHitPreview || frame.Guarded || frame.Hit.Level==Danger.Lethal;
            // Reading a card or a tooltip only quiets the nearby marker.
            // Keep the pinned recommendation and its layout reservation intact.
            showRail=urgent || !style.HintsOnly;
            world.Modulate=new Color(1,1,1,urgent?1:style.Opacity);
            if(shopLine){
                ShopLayout((NMerchantInventory)scene,area);
                world.QueueRedraw();
                return true;
            }
            // Bind at the HUD cadence, never from the per-frame painter.
            var retry=retryPad.Offer();
            float k=scale*style.Zoom;
            V size=new(Skin.RailWidth(frame)*k,Skin.RailHeight(frame)*k);
            rail=style.Place(area,railY*scale,size,bridge.Windows);
            bridge.RailFootprint=showRail?rail:default;
            retryPad.Place(retry,k);
            if(showRail && !style.HintsOnly && style.RailButtons){
                fullPad.Place(k);battlePad.Place(k);
            }else{fullPad.Hide();battlePad.Hide();}
            if(useFallback){
                float side=46*scale;
                V p=new(rail.End.X+8,rail.Position.Y);
                if(p.X+side>area.X-6)p.X=rail.Position.X-side-8;
                if(!showRail&&style.HintsOnly)p=new((area.X-side)/2,railY*scale);
                fallback.Place(frame,new R(p,V.One*side));
            }
            world.QueueRedraw();
        }
        return true;
    }

    void ShopLayout(NMerchantInventory shop,V area)
    {
        fullPad.Hide();battlePad.Hide();retryPad.Hide();
        var items=shopLane.Obstacles;items.Clear();
        foreach(var block in bridge.Windows)
            items.Add(new(block.Position.X,block.Position.Y,block.Size.X,block.Size.Y));
        bool unknown;
        try{unknown=Bridge.ShopObstacles(shop,items);}
        catch(Exception){unknown=true;} // A retiring control must not disable the rest of the HUD.
        shopLane.Arrange(area.X,area.Y,railY*scale,scale,bridge.Display.Zoom,bridge.Display.Position.X,
            !showRail,useFallback,unknown,fallback.Hovering,Time.GetTicksMsec());
        static R Rect(ShopBox box)=>new(box.X,box.Y,box.W,box.H);
        showRail=shopLane.Visible;
        rail=Rect(shopLane.Strip);
        var icon=Rect(shopLane.Badge);
        bridge.RailFootprint=showRail?rail:icon;
        if(icon.HasArea())fallback.Place(frame,icon);else fallback.Hide();
    }

    void WorldDraw()
    {
        if(frame==null)return;
        try
        {
            if(!HasContext){retryPad.Hide();return;}
            if(showRail){
                var k=scale*bridge.Display.Zoom;
                worldInk.Begin(rail.Position,k);
                stage.FullPad=fullPad.State;
                stage.BattlePad=battlePad.State;
                stage.RetryPad=retryPad.State;
                if(shopLine)stage.ShopRibbon(frame);
                else stage.Rail(frame,Skin.RailWidth(frame)/2,0,true);
                fullPad.Drawn();battlePad.Drawn();
                if(frame.RetryReady)retryPad.Drawn();
            }
            world.DrawSetTransform(V.Zero,0,V.One*scale);
            if(!frame.Battle || !frame.ForecastEnabled || !frame.Hit.PlayerTurn)return;
            stage.Lifeline(health,frame.Hit,true);
        }
        catch(Exception e){failed(e);}
        finally{world.DrawSetTransform(V.Zero);}
    }
    void CenterDraw()
    {
        if(frame==null)return;
        try{
            deskInk.Box(new R(V.Zero,desk.Size),"01060E72");
            if(subpage)return;
            deskInk.Begin(Layout.Origin(desk.Size),scale);
            center.CenterPage(frame,hover);
        }
        catch(Exception e){failed(e);}
        finally{desk.DrawSetTransform(V.Zero);}
    }

    internal void Cancel(){held=hover=-1;fullPad.Cancel();battlePad.Cancel();retryPad.Hide();}
    void Click(InputEvent e)
    {
        if(!desk.Visible||frame==null)return;
        desk.AcceptEvent();
        if(e is not InputEventMouse mouse)return;
        try{
            if(!HasContext||bridge.NativeRequired){Cancel();return;}
            int id=subpage?2:Skin.Hit(Layout.InDesk(desk.Size,mouse.Position),frame);
            if(hover!=id){hover=id;desk.QueueRedraw();}
            desk.MouseDefaultCursorShape=id>=0?Control.CursorShape.PointingHand:Control.CursorShape.Arrow;
            if(e is not InputEventMouseButton {ButtonIndex:MouseButton.Left} m)return;
            if(m.Pressed){held=m.DoubleClick?-1:id;return;}
            bool activate=held==id&&id>=0;held=-1;
            if(activate)command(id);
        }
        catch(Exception ex){failed(ex);}
    }

    internal void Hide()
    {
        shopLane.Reset();
        ModalLayer(false);
        fullPad.Hide();battlePad.Hide();
        bridge.RailFootprint=default;
        Cancel();frame=null;screen=null;
        playerNode=null;hp=null;
        entry?.Hide();fallback.Hide();
        if(GodotObject.IsInstanceValid(world))world.Hide();
        if(GodotObject.IsInstanceValid(desk))desk.Hide();
    }

    public void Dispose()
    {
        Hide();entry?.Dispose();fallback.Dispose();
        fullPad.Dispose();battlePad.Dispose();retryPad.Dispose();
        if(GodotObject.IsInstanceValid(world)){world.Draw-=WorldDraw;world.QueueFree();}
        if(GodotObject.IsInstanceValid(desk)){desk.GuiInput-=Click;desk.Draw-=CenterDraw;desk.QueueFree();}
        worldInk.Dispose();deskInk.Dispose();
    }
}
