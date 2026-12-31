using System;
using System.Collections.Generic;
using Godot;
using R=Godot.Rect2;
using V=Godot.Vector2;

namespace PrismHUD.Fusion;

internal readonly record struct MeterButton(int Id,R Bounds,string Text,bool Disabled,bool Hover);
internal readonly record struct MeterRow(R Bounds,string Name,string Value,float Fraction,Texture2D Icon,bool Hover);
internal sealed record MeterFrame(V Size,MeterButton[] Header,MeterButton[] Segment,List<MeterRow> Rows)
{
    internal static bool Valid(MeterButton[] buttons,R limits,int max)
    {
        if(buttons.Length<3||buttons.Length>max||string.IsNullOrWhiteSpace(buttons[1].Text))return false;
        for(int i=0;i<buttons.Length;i++){
            var b=buttons[i];
            if(b.Id>=max||(i<3 && b.Id!=i)||!limits.Encloses(b.Bounds)||b.Bounds.Size.Y<13||
               b.Bounds.Size.X<(i==1?78:9) || (i>0 && b.Bounds.Position.X<buttons[i-1].Bounds.End.X-1))return false;
        }
        return true;
    }
}

internal sealed class MeterSkin(Ink d,Control canvas)
{
    const string Mint="5DFADE",Snow="EDF9FF",Soft="A1BED0",Muted="688C9D";
    static readonly Color White=Colors.White;

    internal void Draw(MeterFrame s)
    {
        float w=s.Size.X,h=s.Size.Y;
        d.Box(new R(V.Zero,s.Size),"071522","245364",7);
        d.Box(new R(1,1,w-2,h-2),"081925","102F40",6);
        d.L(10,1,Math.Min(w*.27f,95),1,Mint,2);
        d.L(w-42,h-1,w-10,h-1,"358884",1.4f);
        float y=s.Segment[1].Bounds.GetCenter().Y;
        float headerBottom=s.Header[1].Bounds.End.Y;
        d.Box(new R(3,Math.Max(3,headerBottom),w-6,Math.Max(1,s.Rows[0].Bounds.Position.Y-headerBottom-1)),"0B2030");
        float mid=s.Segment[1].Bounds.GetCenter().X;
        float gap=Math.Clamp(s.Segment[1].Text.Length*7.3f+15,45,Math.Max(w*.16f,45));
        if(mid-gap>43){
            d.L(41,y,mid-gap,y,"254356");d.L(mid+gap,y,w-41,y,"254356");
        }
        foreach(var b in s.Header)Button(b,true);
        foreach(var b in s.Segment)Button(b,false);
        for(int i=0;i<s.Rows.Count;i++)
            Row(s.Rows[i],i==s.Rows.Count-1?Math.Clamp(h-s.Rows[i].Bounds.End.Y-4,0,4):0);
    }

    void Button(MeterButton b,bool primary)
    {
        R r=b.Bounds;var c=r.GetCenter();
        float w=r.Size.X,h=r.Size.Y;
        string ink=b.Disabled?"496470":b.Hover?Snow:primary?Mint:Soft;
        if(b.Hover&&!b.Disabled)d.Box(r.Grow(-1),"184052","2D6876",4);
        switch(b.Id){
            case 0: case 2:
                float z=Math.Min(Math.Min(w,h)*.22f,primary?5:3.6f);
                float side=b.Id==0?-1:1;
                d.Path(ink,primary?2:1.55f,c+new V(-side*.45f,-1)*z,c+V.Right*side*.55f*z,c+new V(-side*.45f,1)*z);
                break;
            case 1:
                int px=primary?Math.Clamp((int)(h*.64f),14,20):Math.Clamp((int)(h*.62f),12,16);
                bool glyph=primary&&w>166 && b.Text.Length*px<Math.Min(w-56,156);
                if(glyph){
                    float x=c.X-b.Text.Length*px*.5f-17;
                    for(int i=0;i<3;i++)d.Box(new R(x+i*4,c.Y+5-(5+i*4),2.6f,5+i*4),i==0?"258B8A":Mint);
                }
                d.T(b.Text,r.Position.X+(glyph?9:2),c.Y,w-(glyph?12:4),px,b.Disabled?Muted:primary?Snow:ink,
                    primary?Typeface.Bold:Typeface.UI);
                break;
            case 3:
                float k=Math.Min(Math.Min(w,h)*.3f,5.5f);
                d.Box(new R(c-V.One*k,V.One*(k*2)),"102F40",ink,1.5f,1.2f);
                d.L(c.X-k+1,c.Y-k+3,c.X+k-1,c.Y-k+3,ink);
                break;
            case 4:
                d.L(c.X-4,c.Y-4,c.X+4,c.Y+4,ink,1.6f);
                d.L(c.X-4,c.Y+4,c.X+4,c.Y-4,ink,1.6f);
                break;
        }
    }

    // Only split the familiar "104/t  (625, 100.0%)" presentation. Keep the
    // original strings for other categories, formats, and localizations.
    internal static (string Rate,string Total,string Share)? Damage(string text)
    {
        // The live Skada label has right padding; leave its original text intact.
        text=text?.Trim();
        if(string.IsNullOrEmpty(text)||!text.EndsWith("%)",StringComparison.Ordinal))return null;
        int open=text.IndexOf('('),comma=text.LastIndexOf(", ",StringComparison.Ordinal);
        if(open<1 || comma<=open+1 || comma+3>=text.Length)return null;
        string rate=text[..open].TrimEnd();
        if(!rate.EndsWith("/t",StringComparison.OrdinalIgnoreCase))return null;
        return (rate,text[(open+1)..comma].Trim(),text[(comma+2)..^1]);
    }

    void Row(MeterRow row,float extra)
    {
        R r=row.Bounds.GrowIndividual(0,0,0,extra);
        float x=r.Position.X,w=r.Size.X,h=r.Size.Y,cy=r.GetCenter().Y-1;
        int px=Math.Clamp((int)(h*.61f),12,17);
        d.Box(r,row.Hover?"174656":"0D2B39","16394A",3);
        float start=x+6;
        if(GodotObject.IsInstanceValid(row.Icon)){
            float side=Math.Min(24,h-5);
            canvas.DrawTextureRect(row.Icon,new R(start-3,cy-side/2,side,side),false,White);
            start+=side+2;
        }
        float end=r.End.X-5;
        if(Damage(row.Value) is { } a && w>=260 && a.Rate.Length<=8 && a.Total.Length<=7 && a.Share.Length<=7)
        {
            float width=Math.Clamp(w*.62f,174,218);
            float left=end-width;
            d.T(row.Name,start,cy,left-start-5,px,Snow,Typeface.Bold,-1);
            float numericY=cy+1.5f;
            d.T(a.Rate,left,numericY,width*.3f,px+2,Mint,Typeface.Figure,1);
            d.L(left+width*.34f,cy-5,left+width*.34f,cy+5,"396070");
            float numberLeft=left+width*.375f;
            if(a.Total.Length<=4 && width>=182){
                d.T("累计",numberLeft,cy,28,12,Soft,Typeface.UI,-1);
                numberLeft+=27;
            }
            d.T(a.Total,numberLeft,numericY,left+width*.705f-numberLeft,px+1,Snow,Typeface.Figure,1);
            d.T(a.Share,left+width*.73f,numericY,width*.27f,px,Soft,Typeface.Figure,1);
        }else{
            float split=x+w*.43f;
            d.T(row.Name,start,cy,split-start-4,px,Snow,Typeface.Bold,-1);
            d.T(row.Value,split,cy,end-split,px,Mint,Typeface.UI,1);
        }
        d.Box(new R(x+2,r.End.Y-2,w-4,2),"1C4856");
        if(row.Fraction>0)d.Box(new R(x+2,r.End.Y-2,(w-4)*row.Fraction,2),Mint);
    }
}
