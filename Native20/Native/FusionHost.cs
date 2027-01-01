using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using PrismHUD.Fusion;

namespace PrismHUD;

internal sealed partial class View
{
    StagePort stage;
    readonly MeterPort meters;
    bool fusionFailed;
    Exception pendingFault;
    bool InDesk=>page==Page.Hub;
    IScreenContext CurrentScene=>ActiveScreenContext.Instance?.GetCurrentScreen();

    void DeferFailure(Exception e)=>pendingFault??=e;
    void DisableFusion(Exception e)
    {
        fusionFailed=true;pendingFault=null;
        SuspendFusion();
        PilotGuard.Halt("原生布局异常，已暂停并切回经典布局");
        b.Stats.Issue("原生布局",e);
    }

    void SuspendFusion()
    {
        StopActorLight();
        if(b.FusionActive&&settingsOpen){
            page=Page.Home;PilotGuard.InSettings=false;
            CancelDrag();areas.Clear();hints.Clear();
        }
        b.FusionActive=false;
        stage?.Hide();
    }
    internal void Release()
    {
        SuspendFusion();
        focusArt.Dispose();
        counter.Dispose();
        restart.Cancel();
        relicAura.Dispose();
        meters.Dispose();
        stage?.Dispose();stage=null;
        if(GodotObject.IsInstanceValid(Surface)){
            var window=Surface.GetWindow();
            if(GodotObject.IsInstanceValid(window))window.FocusExited-=CancelDrag;
            Surface.Hide();
        }
        if(GodotObject.IsInstanceValid(beacon))beacon.Hide();
    }

    // Only one HUD owns the mouse and action cues at a time. Exceptional
    // screens always go through the tested manual/consent paths first.
    bool TryPresentFusion(ulong now)
    {
        try
        {
            if(pendingFault!=null){DisableFusion(pendingFault);return false;}
            if(!nativeLayout||fusionFailed||!b.Solo||b.Manual.Length!=0||
               PilotGuard.Confirmation.Waiting||!AdvisorCompat.Ready||PilotGuard.Failed)
            {
                if(b.FusionActive)SuspendFusion();
                return false;
            }
            var scene=CurrentScene;
            if(scene==null && stage!=null)
            {
                SuspendFusion();counter.Hide();Surface.Visible=false;beacon.Visible=false;return true;
            }
            if(scene==null||(!b.FusionActive&&settingsOpen)){
                if(b.FusionActive)SuspendFusion();
                return false;
            }
            if(stage==null){
                stage=new StagePort(b,Surface,sans,heavy,numbers,HandleDesk,DeferFailure);
            }
            if(settingsOpen&&!stage.HasContext)ShowPage(Page.Home);
            cardGrid=scene is NCardGridSelectionScreen or NCardPileScreen or NDeckViewScreen;
            bool small=mode==LayoutMode.Strip || autoStrip&&b.Driving;
            if(!settingsOpen)
            {
                Surface.Visible=false;
                RefreshCue();
            }
            else
            {
                beacon.Visible=false;
                PilotGuard.InSettings=true;
            }
            // Keep the action list visible during recalculation even when a
            // marker is unavailable (map, potion, waiting, or disabled cues).
            ActionCue? live=cue is ActionCue sample?b.Track(sample):null;
            var frame=b.FusionSnapshot(scene,live,cardGrid,showForecast,small,Banner);
            RefreshCounter(now,null);
            if(!stage.Present(scene,frame,settingsOpen,settingsOpen&&!InDesk)){
                SuspendFusion();return false;
            }
            b.FusionActive=true;
            if(!settingsOpen||InDesk){Surface.Visible=false;return true;}
            // Reuse the fully interactive settings/radar/monitor pages. The
            // existing layout preferences only apply in classic mode.
            Layout();
            Surface.MouseFilter=Control.MouseFilterEnum.Stop;
            Surface.Modulate=Colors.White;
            Surface.Visible=true;
            Surface.QueueRedraw();
            return true;
        }
        catch(Exception e){DisableFusion(e);return false;}
    }

    internal bool EscapeFusion()
    {
        if(!b.FusionActive||!settingsOpen)return false;
        HandleDesk(2);return true;
    }
    void HandleDesk(int id)
    {
        if(!b.FusionActive||stage==null||!stage.HasContext||b.NativeRequired||!b.Layer.Visible||
           b.Manual.Length>0||PilotGuard.Confirmation.Waiting||pendingFault!=null)return;
        if(id==-2&&!settingsOpen){
            ShowPage(Page.Hub);
            if(b.Driving){ShowPage(Page.Home);return;}
        }
        else if(id==2&&settingsOpen)ShowPage(page==Page.Mods?modReturn:InDesk?Page.Home:page==Page.Appearance?Page.Display:
            page==Page.Versions?Page.Monitor:Page.Hub);
        else if(!InDesk)return;
        else if(id==9)EnterField();
        else if(id==10)ShowPage(Page.Suite);
        else if(id==11)ShowPage(Page.Expedition);
        else if(id==12)OpenCompass();
        else if(id is >=3 and <=6)ShowPage((Page)(id-2));
        else if(id is 7 or 8){
            b.Speed.Value=Math.Clamp(b.Speed.Value+(id==7?1:-1),0,29);
            b.Speed.EmitSignal(Slider.SignalName.DragEnded,true);
        }
        else if(id is 0 or 1 && b.CanStartFromDesk(id)){
            ShowPage(Page.Home);
            if(stage.HasContext&&!b.NativeRequired&&b.CanUse(id))b.Toggle(id);
        }
        // Close the input shield immediately on release; don't leave a
        // blank modal for an extra advisor refresh.
        var now=Time.GetTicksMsec();
        b.UpdateField(now,page==Page.Study);
        UpdatePlanning(now);
        TryPresentFusion(now);
    }

    void ChangeLayout(bool native)
    {
        if(native==nativeLayout && !fusionFailed)return;
        nativeLayout=native;fusionFailed=false;
        SuspendFusion();
        ShowPage(Page.Home);
        FreshDock();Save();
    }
    void CancelModalInput()=>stage?.Cancel();
}
