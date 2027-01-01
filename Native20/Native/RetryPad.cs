using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD.Fusion;

internal sealed partial class StagePort
{
    readonly RetryPad retryPad;
    sealed class RetryPad:IDisposable
    {
        readonly StagePort host;
        readonly Control target=new(){
            Name="PrismRetryNow",Visible=false,FocusMode=Control.FocusModeEnum.None,
            MouseFilter=Control.MouseFilterEnum.Ignore,MouseDefaultCursorShape=Control.CursorShape.PointingHand,
            TooltipText="点击一次读取本房检查点，将失去本房操作。仅此前已接管且开场匹配时尝试续战。"
        };
        object offered,pressed;
        WeakReference<object> consumed;
        R placed;
        V down;
        bool hover,painted,disabled;

        internal RetryPad(StagePort host){
            this.host=host;
            target.GuiInput+=Input;target.MouseExited+=Cancel;
            target.VisibilityChanged+=Visibility;
            host.bridge.Layer.AddChild(target);
        }
        internal Skin.PadState State=>offered==null?Skin.PadState.Passive:
            pressed!=null?Skin.PadState.Pressed:hover?Skin.PadState.Hover:Skin.PadState.Ready;
        void Visibility(){
            if(painted && !target.IsVisibleInTree())Hide();
        }
        void Cancel(){
            pressed=null;hover=false;
            if(painted)host.world.QueueRedraw();
        }
        internal void Hide(){
            painted=false;offered=null;Cancel();
            if(!GodotObject.IsInstanceValid(target))return;
            target.MouseFilter=Control.MouseFilterEnum.Ignore;target.Hide();
        }
        bool Live()
        {
            var b=host.bridge;
            return !disabled && host.showRail && !host.shopLine && host.HasContext &&
                host.screen is NCombatRoom && !host.desk.Visible && Visible(host.world) &&
                host.frame is {EndRisk:true,Hit.Level:Danger.Lethal,Hit.UpdatingIntent:false,Hit.RespawnFading:false,
                    Rechecking:false,Loading:false} frame &&
                b.Forecast==frame.Hit && b.Solo && b.InCombat && b.Layer.Visible &&
                !b.NativeRequired && !b.AwaitingScreen && !b.Thinking && !b.ModelLoading && !b.PulseRefreshing &&
                !b.Policy.CheckingIntent &&
                !PilotGuard.InSettings && !PilotGuard.Moving && !PilotGuard.Confirmation.Waiting;
        }
        internal object Offer(){
            try{
                if(!Live())return null;
                var ticket=host.bridge.RetryOffer();
                if(ticket!=null && consumed!=null && consumed.TryGetTarget(out var old) &&
                   ReferenceEquals(ticket,old))return null;
                host.frame=host.frame with{RetryReady=ticket!=null,RetryHint=ticket==null?host.bridge.RetryReason??"":""};
                return ticket;
            }catch(Exception ex){Fault(ex);return null;}
        }
        R BoundsAt(float zoom){
            var local=Skin.RetrySlot(host.frame);
            return new(host.rail.Position+local.Position*zoom,local.Size*zoom);
        }
        bool Clear(R area,float zoom){
            // The button alone is not consent if another HUD covers the
            // accompanying checkpoint warning. Keep the whole line readable.
            var row=new R(host.rail.Position.X,area.Position.Y-7*zoom,host.rail.Size.X,Skin.RetryHeight*zoom);
            var end=host.bridge.EndBounds;
            if(!host.world.GetViewportRect().Encloses(row) || end.HasArea()&&end.Grow(24*zoom).Intersects(row))
                return false;
            foreach(var win in host.bridge.Windows)if(win.Intersects(row))return false;
            return !host.health.HasArea() || !new R(host.health.Position*host.scale,host.health.Size*host.scale).Intersects(row);
        }
        internal void Place(object ticket,float zoom){
            if(ticket==null){Hide();return;}
            var box=BoundsAt(zoom);
            if(!Clear(box,zoom)){
                Hide();host.frame=host.frame with{RetryReady=false,RetryHint="请先移动战术条，避开其他窗口"};
                return;
            }
            if(!ReferenceEquals(ticket,offered) || box!=placed || target.Position!=box.Position || target.Size!=box.Size){
                Hide();offered=ticket;placed=box;
                target.Position=box.Position;target.Size=box.Size;
            }
        }
        internal void Drawn(){
            if(painted || offered==null || !Live())return;
            painted=true;target.MouseFilter=Control.MouseFilterEnum.Stop;target.Show();
        }
        void Input(InputEvent input){
            try{
                if(!painted || offered==null || input is not InputEventMouse mouse)return;
                var b=host.bridge;
                float zoom=host.scale*b.Display.Zoom;
                if(!Live() || !target.IsVisibleInTree() || !b.FusionActive || !host.frame.RetryReady ||
                   host.world.GetViewportRect().Size!=host.world.Size || b.RailFootprint!=host.rail ||
                   BoundsAt(zoom)!=placed || !Clear(placed,zoom) ||
                   target.Position!=placed.Position || target.Size!=placed.Size){
                    Hide();return;
                }
                if(!new R(V.Zero,target.Size).HasPoint(mouse.Position) ||
                   pressed!=null && mouse.Position.DistanceSquaredTo(down)>9){Cancel();return;}
                if(input is not InputEventMouseButton click){
                    if(!hover){hover=true;host.world.QueueRedraw();}
                    return;
                }
                target.AcceptEvent();
                if(click.ButtonIndex!=MouseButton.Left || click.DoubleClick){Cancel();return;}
                if(!ReferenceEquals(offered,b.RetryOffer())){Hide();return;}
                if(click.Pressed){
                    if(pressed!=null){Cancel();return;}
                    pressed=offered;down=mouse.Position;host.world.QueueRedraw();return;
                }
                if(!ReferenceEquals(pressed,offered))return;
                var ticket=pressed;consumed=new(ticket);
                Hide();host.fullPad.Hide();host.battlePad.Hide();
                b.RestartNow(ticket);
            }catch(Exception ex){Fault(ex);}
        }
        void Fault(Exception ex){
            disabled=true;Hide();
            host.bridge.Stats.Issue("重启换线按钮不可用，请从中枢手动核对",ex);
        }
        public void Dispose(){
            Hide();
            if(!GodotObject.IsInstanceValid(target))return;
            target.GuiInput-=Input;target.MouseExited-=Cancel;
            target.VisibilityChanged-=Visibility;target.QueueFree();
        }
    }
}
