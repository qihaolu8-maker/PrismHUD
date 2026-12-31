using System;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using Sts2Headless;

namespace PrismHUD;

internal sealed class SphereMark(bool big)
{
    internal readonly bool Big=big;
    internal readonly Rect2[] Neighbors=new Rect2[8];
    internal int Count;
    internal Rect2 Button;
    internal bool Switch;
    internal string Prompt=>Switch?(Big?"先选大幅":"先选小幅"):(Big?"大幅已选":"小幅已选");
}

// The clickable cells themselves are transparent until hovered. Their alpha
// is not a visibility test. Only read input geometry and revealed/hidden state;
// never touch the minigame's hover, choice, rewards or random state.
internal sealed class SphereFocus
{
    static readonly FieldInfo EntityField=typeof(NCrystalSphereScreen).GetField("_entity",
        BindingFlags.NonPublic|BindingFlags.Instance);
    readonly NCrystalSphereScreen screen;
    readonly CrystalSphereMinigame game;
    readonly NDivinationButton button;
    readonly NCrystalSphereCell[] slots=new NCrystalSphereCell[9];
    readonly SphereMark mark;
    readonly int x,y,remaining;
    internal bool Expired=>game.DivinationCount!=remaining || game.IsFinished;
    SphereFocus(NCrystalSphereScreen screen,CrystalSphereMinigame game,NDivinationButton button,Choice action)
    {
        this.screen=screen;this.game=game;this.button=button;
        x=(int)action.F0;y=(int)action.F1;remaining=game.DivinationCount;
        mark=new SphereMark(action.F2==1);
    }

    internal static SphereFocus Bind(NCrystalSphereScreen screen,Choice c)
    {
        if(EntityField?.GetValue(screen) is not CrystalSphereMinigame game || game.IsFinished ||
           c.F2 is not (0 or 1) || c.F0!=MathF.Truncate(c.F0) || c.F1!=MathF.Truncate(c.F1) ||
           c.F0<0 || c.F0>=game.GridSize.X || c.F1<0 || c.F1>=game.GridSize.Y)return null;
        var grid=screen.GetNodeOrNull<Control>("%Cells");
        var tool=screen.GetNodeOrNull<NDivinationButton>(c.F2==1?"%BigDivinationButton":"%SmallDivinationButton");
        if(grid==null || tool==null)return null;
        var focus=new SphereFocus(screen,game,tool,c);
        foreach(var node in grid.GetChildren())
        {
            if(node is not NCrystalSphereCell cell || cell.Entity==null || cell.IsQueuedForDeletion())continue;
            int dx=cell.Entity.X-focus.x,dy=cell.Entity.Y-focus.y;
            if(Math.Abs(dx)>1 || Math.Abs(dy)>1)continue;
            int index=(dy+1)*3+dx+1;
            if(focus.slots[index]!=null)return null;
            focus.slots[index]=cell;
        }
        return focus.slots[4]!=null?focus:null;
    }

    bool Ready(Control n)=>GodotObject.IsInstanceValid(n)&&n.IsVisibleInTree()&&!n.IsQueuedForDeletion()&&screen.IsAncestorOf(n);
    bool Hidden(int i)
    {
        var cell=slots[i];
        return Ready(cell) && cell.IsEnabled && cell.MouseFilter!=Control.MouseFilterEnum.Ignore &&
            cell.Entity is {IsHidden:true} e && e.X==x+i%3-1 && e.Y==y+i/3-1;
    }
    static Rect2 Bounds(Control n)=>n.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,n.Size);
    internal ActionCue? Read()
    {
        if(!GodotObject.IsInstanceValid(screen) || Expired || !Ready(button) || !Hidden(4))return null;
        var needed=mark.Big?CrystalSphereMinigame.CrystalSphereToolType.Big:CrystalSphereMinigame.CrystalSphereToolType.Small;
        mark.Switch=game.CrystalSphereTool!=needed;
        if(mark.Switch&&!button.IsEnabled)return null;
        mark.Button=Bounds(button);
        mark.Count=0;
        if(mark.Big)
            for(int i=0;i<slots.Length;i++)
                if(i!=4 && Hidden(i))mark.Neighbors[mark.Count++]=Bounds(slots[i]);
        static bool Over(Control n)=>new Rect2(Vector2.Zero,n.Size).HasPoint(n.GetLocalMousePosition());
        return new ActionCue(Bounds(slots[4]),mark.Prompt,"",CueTone.Sphere){
            Sphere=mark,ChoiceArt=button,Quiet=Over(button)||Over(slots[4])
        };
    }
}
