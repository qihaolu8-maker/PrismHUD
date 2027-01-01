using Godot;
using System;
using System.Collections.Generic;

namespace PrismHUD;

internal enum CueTone { Card, End, Check, Danger, Buy, Offer, Camp, Option, RulePick, Sphere, Relic, Potion, Discard }
internal readonly record struct FollowPins(Vector2? Second,Vector2? Third);
internal readonly record struct ActionCue(Rect2 Target,string Tag,string Label,CueTone Tone)
{
    internal FollowPins Pins {get;init;}
    // Keep the actual edge axes, not just the axis-aligned bounding box.
    // The hand fans out as the cursor passes over neighbouring cards.
    public Vector2 Across {get;init;}
    public Vector2 Down {get;init;}
    public EnemyPoint? Enemy {get;init;}
    public SphereMark Sphere {get;init;}
    public Texture2D RelicIcon {get;init;}
    public Control ChoiceArt {get;init;}
    public int HandSlot {get;init;}
    public int HandCount {get;init;}
    public bool PickingCard {get;init;}
    public FocusKind Mark {get;init;}
    public Rect2 ReadingArea {get;init;}
    public bool Quiet {get;init;}
    public bool Shopping=>Tone is CueTone.Buy or CueTone.Offer;
    public int? Price {get;init;}
    public bool Removal {get;init;}
    public bool IsPotion=>Tone is CueTone.Potion or CueTone.Discard;
    public bool IsRelic=>Tone is CueTone.RulePick or CueTone.Relic;
    public bool IsOption=>IsRelic || Tone is CueTone.Camp or CueTone.Option or CueTone.Sphere;
    public bool Chest=>Tone==CueTone.Option && ChoiceArt is MegaCrit.Sts2.Core.Nodes.TreasureRooms.NTreasureButton;
    public bool ChoiceLight=>IsOption || Shopping || PickingCard || IsPotion;
    public ActionCue At(Transform2D pose,Vector2 size)=>this with {
        Target=pose*new Rect2(Vector2.Zero,size),Across=pose.X*size.X,Down=pose.Y*size.Y
    };
    public Vector2 Horizontal=>Across==Vector2.Zero?new Vector2(Target.Size.X,0):Across;
    public Vector2 Vertical=>Down==Vector2.Zero?new Vector2(0,Target.Size.Y):Down;
    public Vector2 Lip(float side)=>Target.GetCenter()-Vertical*(side*.5f);
    // The displayed order can differ from the underlying pile. Two separate
    // copies with the same card title are not interchangeable.
    public static int FindSlot<T>(IReadOnlyList<T> holders,object card,Func<T,object> model)
    {
        int match=-1;
        for(int i=0;i<holders.Count;i++)
        {
            if(!ReferenceEquals(model(holders[i]),card))continue;
            if(match>=0)return -1;
            match=i;
        }
        return match;
    }
    public static ActionCue End(Rect2 button,Threat f)
    {
        if(!f.Complete)return new(button,"回合","先核对敌方意图",CueTone.Check);
        if(f.Level==Danger.Lethal)return new(button,"危险","预计致命 · 先别结束",CueTone.Danger);
        return new(button,"建议",f.Loss>0?$"结束回合 · 估损 {f.Loss}":"结束回合",CueTone.End);
    }
    public bool OnScreen(Vector2 area)
    {
        var center=Target.GetCenter();
        if(IsPotion)return Target.Size.X>12 && Target.Size.Y>12 && new Rect2(Vector2.Zero,area).HasPoint(center);
        if(IsOption)return Target.Size.X>=24 && Target.Size.Y>=18 && Target.Size.X<area.X*.96f &&
            Target.Size.Y<area.Y*.82f && new Rect2(Vector2.Zero,area).Encloses(Target);
        return Target.Size.X>=24 && Target.Size.Y>=18 && Target.Size.X<area.X*.55f &&
            center.X>=0 && center.X<area.X && Target.Position.Y>=-6 && Target.Position.Y<area.Y-25;
    }

    // Keep the pointer over the actual card/button. The text may slide inward
    // at the sides; a top-row card gets a label below it, not over its title.
    public Rect2 Badge(Vector2 area,float zoom)
    {
        float w=Math.Min(area.X-16,(Shopping?111+Math.Clamp(Label.Length,5,14)*17:
            86+Math.Clamp(Label.Length,5,12)*20)*zoom);
        float h=(Shopping?41:46)*zoom, gap=32*zoom;
        float y=Target.Position.Y-gap-h;
        bool below=y<area.Y*.075f && Target.End.Y+gap+h<area.Y-8;
        if(below)y=Target.End.Y+gap;
        float x=Math.Clamp(Lip(below?-1:1).X-w/2,8,Math.Max(8,area.X-w-8));
        return new Rect2(x,Math.Clamp(y,8,Math.Max(8,area.Y-h-8)),w,h);
    }

    public static Rect2 AvoidEnd(Rect2 label,Rect2 end,float z)
    {
        if(!end.HasArea() || !end.Grow(8*z).Intersects(label))return label;
        label.Position=new Vector2(label.Position.X,Math.Max(8,end.Position.Y-label.Size.Y-12*z));
        return label;
    }
}

internal sealed partial class View
{
    bool cardCue=true,turnCue=true,targetCue=true,shopCue=true,optionCue=true,potionCue=true;
    ulong switchedAt;
    readonly Control beacon=new(){Name="PrismActionHint",MouseFilter=Control.MouseFilterEnum.Ignore,
        TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        FocusMode=Control.FocusModeEnum.None,Visible=false};
    readonly StyleBoxFlat beaconBox=new();
    ActionCue? cue;

    internal void AnimateCue()
    {
        if(beacon.Visible)beacon.QueueRedraw();
    }

    void RefreshCue()
    {
        var previous=cue;
        bool available=!settingsOpen && b.BlastPreview?.Review!=true &&
            (!b.ModelLoading || b.Shop!=null || b.Guide!=null);
        cue=available && potionCue ? b.ReadPotion() : null;
        if(available && optionCue)cue??=b.ReadOption();
        if(available && b.Manual.Length==0)
            cue??=b.ReadCue(cardCue,turnCue,targetCue,shopCue);
        // E and the classic edge styles share a single silhouette. Switching
        // styles in the settings overlay must not re-read the same icon.
        if(!settingsOpen && cue is not {ChoiceLight:true})relicAura.Dispose();
        if(cue is ActionCue changed && (previous is not ActionCue old || changed.Tone!=old.Tone ||
            changed.Mark!=old.Mark || changed.Tag!=old.Tag || changed.Label!=old.Label))switchedAt=Time.GetTicksMsec();
        var area=Surface.GetViewportRect().Size;
        bool visible=area.X>80 && area.Y>80 && cue is ActionCue c && c.OnScreen(area);
        beacon.Visible=visible;
        if(!visible){StopActorLight();return;}
        if(beacon.Size!=area)beacon.Size=area;
        beacon.QueueRedraw();
    }

    void DrawCue()
    {
        if(cue is not ActionCue snapshot){StopActorLight();return;}
        bool tracked=false;
        try
        {
            var area=beacon.Size;
            if(b.Track(snapshot) is not ActionCue c || !c.OnScreen(area))return;
            cue=c;
            float z=Math.Clamp(BaseZoom(area),.75f,1.6f);
            ulong now=Time.GetTicksMsec();
            int group=c.IsPotion?2:c.Shopping?3:c.IsOption?4:0;
            bool combatMark=c.Tone is CueTone.Card or CueTone.End or CueTone.Danger or CueTone.Check;
            glow=GlowClock.Read(now,glowSpeed,b.Display.Level(group,glowLevel),c.Quiet,combatMark||glowStyle==GlowStyle.Focus);
            // Never fade a stale action out over a new one. Only the new glow
            // ramps up, while tracking, warnings and text remain immediate.
            if(glowStyle!=GlowStyle.Focus && glowSpeed!=0 && now>=switchedAt && now-switchedAt<110 && c.Tone is not (CueTone.Danger or CueTone.Check))
                glow=glow with{Gain=glow.Gain*(.65f+.35f*(now-switchedAt)/110f)};
            float pulse=glow.Pulse;
            tracked=LightActor(c,area,z,now);
            if(c.Tone==CueTone.Card && !c.PickingCard && c.HandSlot>0 && !c.Quiet && c.Pins.Second.HasValue)
                DrawSequence(c,area,z);
            if(c.Chest){
                // The hitbox cuts across the lid and excludes the roots.
                // It is an anchor for the mark only, never a drawing contour.
                ChestSign(c,area,z);
                return;
            }
            if(c.Shopping && b.FusionActive && glowStyle==GlowStyle.Focus){
                // Keep the sign centred on the verified slot even if the
                // only loaded component is a small energy gem at one side.
                ChoiceBloom(c,ShopMint);
                ShopBeacon(c,area,z);
                return;
            }
            if(glowStyle==GlowStyle.Focus){
                if(c.Tone==CueTone.Sphere)DrawSphere(c,area,z,pulse);
                else DrawFocus(c,area,z,now);
                return;
            }
            if(c.IsPotion){DrawBottle(c,area,z);return;}
            if(c.IsRelic){DrawRelic(c,area,z);return;}
            if(c.Tone==CueTone.Sphere){DrawSphere(c,area,z,pulse);return;}
            if(c.IsOption){DrawOption(c,area,z);return;}
            var rect=c.Target;
            var label=c.Badge(area,z);
            bool card=c.Tone==CueTone.Card;
            bool compactCard=b.FusionActive && card;
            if(compactCard)
            {
                // The B rail already names the action. Keep only the index
                // next to the moving card and keep the true rotated frame.
                float w=105*z;
                label=new Rect2(label.GetCenter().X-w/2,label.GetCenter().Y-18*z,w,36*z);
            }
            if(card)label=ActionCue.AvoidEnd(label,b.EndBounds,z);
            bool dimLabel=c.Quiet || !FreeOfRail(label.Grow(3*z),area) ||
                card && b.EndBounds.HasArea() && b.EndBounds.Intersects(label);
            Color color=c.Tone switch {
                CueTone.Card=>Mint,CueTone.Danger=>new("FF7369"),
                CueTone.Buy or CueTone.Offer=>HaloGold,
                CueTone.Check=>new("FFA75A"),_=>new("FFDB55")
            };
            Color shadow=new("031020F2");
            void Beam(Vector2 a,Vector2 b,float w)
            {
                beacon.DrawLine(a,b,shadow,(w+4)*z,true);
                beacon.DrawLine(a,b,color,w*z,true);
            }
            void Tile(Rect2 r,Color fill,Color stroke,int edge,int radius)
            {
                beaconBox.BgColor=fill;beaconBox.BorderColor=stroke;
                beaconBox.SetBorderWidthAll(edge);beaconBox.SetCornerRadiusAll(radius);
                beacon.DrawStyleBox(beaconBox,r);
            }
            bool critical=c.Tone is CueTone.Danger or CueTone.Check;
            bool minimal=glowStyle==GlowStyle.Marker&&!critical;
            if(minimal && !c.Quiet)Pointer(rect,area,z,color,false);
            else if(glowStyle==GlowStyle.Orbit && c.Shopping && rect.Size.Y<rect.Size.X*1.25f)
                Orbit(rect,color,z);
            else Flow(rect.GetCenter(),c.Horizontal,c.Vertical,color,z,c.Shopping);
            if(c.Shopping && !c.Quiet && glowStyle==GlowStyle.Fusion)
                Pointer(rect,area,z,color,true);
            bool signOnly=b.FusionActive&&(c.Shopping || minimal&&card || b.Display.HintsOnly&&!critical);
            Rect2 targetTag=default;
            if(card && targetCue && c.Enemy is EnemyPoint enemy && enemy.Visible(area)){
                glow=GlowClock.Read(now,glowSpeed,b.Display.Level(1,glowLevel),c.Quiet,true);
                targetTag=DrawAim(enemy,label,z,dimLabel||signOnly,pulse);
                if(b.FusionActive || !FreeOfRail(targetTag,area))targetTag=default;
            }
            if(dimLabel||signOnly)return;
            if(targetTag.HasArea())Tile(targetTag,shadow,GoldAim,2,7);
            var tint=color;tint.A=.07f+.09f*pulse;
            Tile(label.Grow(6*z),tint,tint,0,12);
            Tile(label,compactCard?color:shadow,color,2,compactCard?6:9);
            var tag=new Rect2(label.Position+Vector2.One*(5*z),new Vector2((c.Shopping?84:65)*z,label.Size.Y-10*z));
            if(!compactCard)Tile(tag,color,color,0,5);
            float direction=label.GetCenter().Y>rect.GetCenter().Y?-1:1;
            var tip=c.Lip(direction)-new Vector2(0,direction*(7+3*pulse)*z);
            if(!minimal && !(c.Shopping&&glowStyle==GlowStyle.Fusion) &&
                (!card||!b.EndBounds.HasArea()||!b.EndBounds.Grow(26*z).HasPoint(tip)))
            {
                for(int i=0;i<2;i++){
                    var p=tip-new Vector2(0,direction*i*10*z);
                    Beam(p-new Vector2(13,direction*8)*z,p,4);
                    Beam(p,p+new Vector2(13,-direction*8)*z,4);
                }
            }

            Vector2 physical=beacon.GetWindow().Size;
            float stretch=Math.Max(.1f,Math.Min(physical.X/area.X,physical.Y/area.Y));
            void Caption(string text,Rect2 r,int size,Color ink)
            {
                float width=MathF.Floor(r.Size.X*stretch);
                int px=Math.Max(1,(int)MathF.Round(size*z*stretch));
                while(px>14*z*stretch && heavy.GetStringSize(text,HorizontalAlignment.Left,-1,px).X>width)px--;
                if(heavy.GetStringSize(text,HorizontalAlignment.Left,-1,px).X>width)
                {
                    while(text.Length>1 && heavy.GetStringSize(text+"…",HorizontalAlignment.Left,-1,px).X>width)
                        text=text[..^1];
                    text+="…";
                }
                var xy=new Vector2(r.Position.X*stretch,r.GetCenter().Y*stretch+
                    (heavy.GetAscent(px)-heavy.GetDescent(px))/2);
                beacon.DrawString(heavy,xy,text,HorizontalAlignment.Center,width,px,ink);
            }
            beacon.DrawSetTransform(Vector2.Zero,0,Vector2.One/stretch);
            if(compactCard)Caption(c.Tag=="选中"?"已选中":c.Tag.StartsWith("手牌 ",StringComparison.Ordinal)?
                "首选 · "+c.Tag[3..]:"推荐",label,17,new("03171D"));
            else
            {
                Caption(c.Tag,tag,17,new("03171D"));
                Caption(c.Label,new Rect2(tag.End.X+3*z,label.Position.Y,label.End.X-tag.End.X-8*z,label.Size.Y),
                    c.Shopping?18:card?20:21,card||c.Shopping?White:color);
            }
            if(targetTag.HasArea() && c.Enemy is EnemyPoint marked)
                Caption(marked.Caption,targetTag.Grow(-5*z),16,GoldAim);
        }
        catch(Exception ex)
        {
            tracked=false;
            if(snapshot.IsPotion)potionCue=false;
            else if(snapshot.IsOption)optionCue=false;
            else cardCue=turnCue=false;
            b.Stats.Issue("绘制提示",ex);
        }
        finally{
            if(!tracked)StopActorLight();
            beacon.DrawSetTransform(Vector2.Zero);
        }
    }
}
