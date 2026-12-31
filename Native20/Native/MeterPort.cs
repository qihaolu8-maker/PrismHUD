using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD.Fusion;

// Optional visual adapter. Use only the already loaded, inspected Skada build.
// Do not initialize its collector, synthesize clicks, or change its settings.
internal sealed class MeterPort(Bridge bridge,Font regular,Font bold,Font digits):IDisposable
{
    static readonly Guid Supported=new("b99bb4d7-0da8-41bd-9423-8415bf115224");
    readonly Dictionary<Panel,MeterFace> faces=new();
    readonly HashSet<Panel> active=new();
    FieldInfo windows,panel,toggle;
    PropertyInfo compact,uiEnabled;
    Key lastToggle;
    bool inspected,failed;
    ulong next,retry;
    internal string ToggleKey {get;private set;}="";
    internal bool Available=>windows!=null && panel!=null && compact!=null && !failed;

    void Discover()
    {
        var mod=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>
            a.GetName().Name=="DamageMeter" && a.ManifestModule.ModuleVersionId==Supported);
        if(mod==null)return;
        inspected=true;
        windows=mod.GetType("DamageMeter.Scripts.DamageMeterUI")?.GetField("treeProfilers",BindingFlags.NonPublic|BindingFlags.Static);
        panel=mod.GetType("DamageMeter.Networking.LogicalClient")?.GetField("joinedClient",BindingFlags.NonPublic|BindingFlags.Instance);
        compact=mod.GetType("DamageMeter.Scripts.DamageMeterSettings")?.GetProperty("CompactMode",BindingFlags.Public|BindingFlags.Static);
        uiEnabled=mod.GetType("DamageMeter.Scripts.DamageMeterSettings")?.GetProperty("UiEnabled",BindingFlags.Public|BindingFlags.Static);
        toggle=mod.GetType("DamageMeter.Scripts.InputHandler")?.GetField("ToggleKey",BindingFlags.NonPublic|BindingFlags.Static);
    }

    internal IEnumerable<Panel> Panels=>active;

    public void Sync(bool enabled,bool reserve)
    {
        if((!enabled && !reserve) || failed){Dispose();return;}
        ulong now=Time.GetTicksMsec();
        if(now<next)return;
        next=now+90;
        try
        {
            if(!inspected && now>=retry){retry=now+3000;Discover();}
            if(windows==null || panel==null || compact==null)return;
            if(toggle?.GetValue(null) is Key binding && binding!=lastToggle){
                lastToggle=binding;
                ToggleKey=binding is Key.None or Key.Unknown?"":OS.GetKeycodeString(binding);
            }
            if(uiEnabled?.GetValue(null) is false){Dispose();return;}
            bool paint=enabled && compact.GetValue(null) is true;
            if((!paint && !reserve) || windows.GetValue(null) is not IList list){Dispose();return;}
            active.Clear();
            foreach(var window in list)
            {
                if(window==null || panel.GetValue(window) is not Panel p || !GodotObject.IsInstanceValid(p) ||
                   !p.IsInsideTree() || p.IsQueuedForDeletion())continue;
                active.Add(p);
                if(!paint)continue;
                if(!faces.TryGetValue(p,out var face)){
                    face=new MeterFace(p,regular,bold,digits,Fault);
                    faces.Add(p,face);
                }
                face.Update();
            }
            if(!paint || faces.Count!=active.Count || faces.Keys.Any(p=>!active.Contains(p)))
                foreach(var key in faces.Keys.Where(p=>!paint || !active.Contains(p)).ToArray()){
                    faces[key].Dispose();faces.Remove(key);
                }
        }
        catch(Exception e){Fault(e);Dispose();}
    }
    void Fault(Exception e)
    {
        if(!failed)bridge.Stats.Issue("统计窗外观，已恢复原样",e);
        failed=true;
    }
    public void Dispose()
    {
        foreach(var face in faces.Values)face.Dispose();
        faces.Clear();active.Clear();
    }
}

// This node only paints over a recognized compact layout. Native buttons,
// scroll/drag behavior, tooltips, visibility and hit rectangles stay in charge.
internal sealed class MeterFace:IDisposable
{
    readonly Panel source;
    readonly Control face=new(){Name="PrismSkadaFace",MouseFilter=Control.MouseFilterEnum.Ignore,
        FocusMode=Control.FocusModeEnum.None,ClipContents=true,Visible=false};
    readonly GodotPort ink;
    readonly MeterSkin skin;
    readonly Action<Exception> fault;

    internal MeterFace(Panel source,Font regular,Font bold,Font digits,Action<Exception> fault)
    {
        this.source=source;this.fault=fault;
        ink=new GodotPort(face,regular,bold,digits,bold);
        skin=new MeterSkin(ink,face);
        face.Draw+=Draw;
        source.AddChild(face);
    }

    static bool Shown(Control c)=>GodotObject.IsInstanceValid(c)&&!c.IsQueuedForDeletion()&&c.IsVisibleInTree();
    internal void Update()
    {
        if(!GodotObject.IsInstanceValid(face))return;
        if(!Shown(source)){face.Hide();return;}
        face.Size=source.Size;
        face.Show();face.QueueRedraw();
    }

    void Draw()
    {
        try{
            var snapshot=Read();
            if(snapshot!=null)skin.Draw(snapshot);
        }catch(Exception e){face.Hide();fault(e);}
    }

    // Work in panel-local coordinates, including when the player scales it.
    internal MeterFrame Read()
    {
        if(!Shown(source)||source.Size.X<246||source.Size.Y<55||source.Size!=face.Size)return null;
        var pose=source.GetGlobalTransformWithCanvas();
        if(Math.Abs(pose.Determinant())<.0001f)return null;
        var inverse=pose.AffineInverse();
        R Bounds(Control c)=>(inverse*c.GetGlobalTransformWithCanvas())*new R(V.Zero,c.Size);
        var limits=new R(V.Zero,source.Size).Grow(1);
        var stack=source.GetChildren().OfType<VBoxContainer>().FirstOrDefault(Shown);
        if(stack==null)return null;
        var parts=stack.GetChildren().OfType<Control>().Where(Shown).ToArray();
        var headers=parts.OfType<HBoxContainer>().ToArray();
        var scroll=parts.OfType<ScrollContainer>().FirstOrDefault();
        if(headers.Length!=2 || scroll==null || parts.OfType<VBoxContainer>().Any(v=>v.GetChildren().OfType<Button>().Any(Shown)))return null;
        var list=scroll.GetChildren().OfType<VBoxContainer>().FirstOrDefault(Shown);
        if(list==null)return null;
        var hovered=face.GetViewport().GuiGetHoveredControl();
        MeterButton[] Buttons(Control row)=>row.GetChildren().OfType<Button>()
            .Select((b,i)=>new {b,i}).Where(p=>Shown(p.b))
            .Select(p=>new MeterButton(p.i,Bounds(p.b),p.b.Text,p.b.Disabled,ReferenceEquals(p.b,hovered)||p.b.HasFocus())).ToArray();
        var first=Buttons(headers[0]);var second=Buttons(headers[1]);
        if(!MeterFrame.Valid(first,limits,5)||!MeterFrame.Valid(second,limits,3))return null;
        var rows=new List<MeterRow>();
        var clip=Bounds(scroll).Grow(1);
        foreach(var item in list.GetChildren().OfType<Control>().Where(Shown))
        {
            if(item is not Panel plate)return null;
            var r=Bounds(plate);
            if(!clip.Encloses(r)||!limits.Encloses(r)||r.Size.Y<15||r.Size.X<225)return null;
            var children=plate.GetChildren().OfType<Control>().Where(Shown).ToArray();
            var words=children.OfType<Label>().ToArray();
            var fill=children.OfType<ColorRect>().FirstOrDefault();
            if(words.Length!=2 || fill==null || !float.IsFinite(fill.AnchorRight))return null;
            var icon=children.OfType<TextureRect>().FirstOrDefault()?.Texture;
            rows.Add(new MeterRow(r,words[0].Text,words[1].Text,Math.Clamp(fill.AnchorRight,0,1),
                icon,ReferenceEquals(plate,hovered)));
        }
        // For long detail lists, leave the real scrollbar and clipped rows alone.
        if(rows.Count==0 || rows.Count>6 || rows[0].Bounds.Position.Y<second[1].Bounds.GetCenter().Y ||
            source.Size.Y-rows[^1].Bounds.End.Y>24)return null;
        return new MeterFrame(source.Size,first,second,rows);
    }

    public void Dispose()
    {
        if(GodotObject.IsInstanceValid(face)){
            face.Draw-=Draw;face.Hide();face.QueueFree();
        }
        ink.Dispose();
    }
}
