using System;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD.Fusion;

internal sealed partial class StagePort
{
    readonly RailPad fullPad,battlePad;

    // A separate hit target for each shortcut. The rest of the rail, including
    // the advice and combat metrics, remains transparent to game input.
    sealed class RailPad:IDisposable
    {
        readonly StagePort stage;
        readonly int index;
        readonly Control button;
        RailTicket? offered,pressed;
        bool hover,painted,disabled;

        internal RailPad(StagePort stage,int index)
        {
            this.stage=stage;this.index=index;
            button=new Control{
                Name=index==0?"PrismRailFull":"PrismRailBattle",
                Visible=false,FocusMode=Control.FocusModeEnum.None,
                MouseFilter=Control.MouseFilterEnum.Ignore,
                MouseDefaultCursorShape=Control.CursorShape.PointingHand
            };
            button.GuiInput+=Input;
            button.MouseExited+=Cancel;
            stage.bridge.Layer.AddChild(button);
        }

        internal Skin.PadState State=>offered==null?Skin.PadState.Passive:
            pressed!=null?Skin.PadState.Pressed:hover?Skin.PadState.Hover:Skin.PadState.Ready;

        internal void Cancel(){pressed=null;hover=false;}
        internal void Hide()
        {
            Cancel();painted=false;offered=null;
            if(!GodotObject.IsInstanceValid(button))return;
            button.MouseFilter=Control.MouseFilterEnum.Ignore;
            button.Hide();
        }

        internal void Place(float zoom)
        {
            if(disabled)return;
            try{
                var frame=stage.frame;
                if(!stage.HasContext || stage.bridge.RailPermit(index) is not { } next){
                    Hide();return;
                }
                var slot=Skin.Shortcut(frame,index);
                var box=new R(stage.rail.Position+slot.Position*zoom,slot.Size*zoom);
                if(!stage.world.GetViewportRect().Encloses(box)){Hide();return;}
                if(offered is not { } previous || !previous.Same(next) ||
                   box.Position!=button.Position || box.Size!=button.Size){
                    Hide();
                    button.Position=box.Position;button.Size=box.Size;
                    button.TooltipText=(next.Stop?"停止":"开启")+(index==0?"全程接管":"战斗接管")+" · 不发送系统按键";
                    offered=next;
                }
            }catch(Exception ex){Fault(ex);}
        }

        // Only a region which has actually been drawn may receive a click.
        internal void Drawn()
        {
            if(offered==null || painted)return;
            painted=true;
            button.MouseFilter=Control.MouseFilterEnum.Stop;button.Show();
        }

        void Input(InputEvent input)
        {
            try{
                if(!painted || offered is not { } drawn || !button.IsVisibleInTree())return;
                if(input is not InputEventMouse mouse)return;
                bool inside=new R(V.Zero,button.Size).HasPoint(mouse.Position);
                if(!inside){Cancel();return;}
                hover=true;
                if(input is not InputEventMouseButton {ButtonIndex:MouseButton.Left} click)return;
                button.AcceptEvent();
                var b=stage.bridge;
                if(click.DoubleClick || !stage.HasContext || !b.FusionActive || !b.Display.RailButtons || b.Display.HintsOnly ||
                   stage.desk.Visible || !stage.world.Visible || !stage.showRail ||
                   stage.world.GetViewportRect().Size!=stage.world.Size ||
                   b.RailPermit(index) is not { } live || !drawn.Same(live)){
                    Cancel();return;
                }
                if(click.Pressed){pressed=live;return;}
                var start=pressed;
                pressed=null;
                if(start is not { } permit || !permit.Same(live))return;
                // Consume both regions before dispatch. Re-entry and the
                // second half of a double-click cannot toggle another mode.
                stage.fullPad.Hide();stage.battlePad.Hide();stage.retryPad.Hide();
                b.RailAct(permit);
            }catch(Exception ex){Fault(ex);}
        }

        void Fault(Exception ex)
        {
            disabled=true;Hide();
            stage.bridge.Stats.Issue("战术条点按不可用，请用原快捷键",ex);
        }

        public void Dispose(){
            Hide();
            if(!GodotObject.IsInstanceValid(button))return;
            button.GuiInput-=Input;button.MouseExited-=Cancel;button.QueueFree();
        }
    }
}
