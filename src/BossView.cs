using System;
using System.Linq;
using Godot;

namespace PrismHUD;

// Deliberately not a Row: there is no model probability or clickable action.
internal sealed record BossLine(string Name,Texture2D Icon,bool Outside,RelicRating Rating,
    MegaCrit.Sts2.Core.Models.RelicModel Model=null);
internal sealed class BossGuide
{
    public readonly BossLine[] Items;
    public readonly int Lead;
    public BossGuide(BossLine[] items)
    {
        Items=items;
        Lead=RelicRating.Lead(items.Select(x=>x.Rating).ToArray());
    }
    public string Title=>Lead<0?"请权衡":Items[Lead].Name;
    public string Hint(int i)
    {
        var line=Items[i];
        return line.Name+(line.Outside?" · 模型词表外":"")+"\n"+line.Rating.Summary+"\n"+
            line.Rating.Detail+"\n本地规则分，不是模型概率。请在宝箱上手选。";
    }
}

internal sealed partial class View
{
    const int RelicSpacing=74;
    Rect2 RelicAt(int i)=>new(14,FirstY+RelicSpacing*i,W-28,RelicSpacing-6);
    static float GuideHeight(BossGuide guide)=>FirstY+guide.Items.Length*RelicSpacing+41;

    void BossHero(BossGuide guide)
    {
        Text(guide.Lead<0?"Boss 遗物对比":"Boss 遗物首选",31,Head+34,W-192,16,Muted,heavy);
        Text(guide.Title,21,Head+78,W-160,25,Mint,heavy);
        Text("仅建议 · 由你选择",22,Head+111,W-172,14,Amber);
    }
    void DrawGuide(BossGuide guide)
    {
        Text("宝箱候选",19,208,W-172,16,White,heavy);
        Text("规则分 / 100",W-160,208,140,15,Muted,sans,HorizontalAlignment.Right);
        for(int i=0;i<guide.Items.Length;i++)
        {
            var line=guide.Items[i];
            var rect=RelicAt(i);
            float y=rect.Position.Y;
            bool lead=i==guide.Lead;
            var ink=lead?Mint:White;
            Box(rect,new(Hover(rect)?"163D50":lead?"0D383B":"0E202F"),lead?Mint:Edge);
            var icon=new Rect2(23,y+13,42,42);
            Box(icon,new("0A1D2A"),lead?Aqua:Edge);
            if(GodotObject.IsInstanceValid(line.Icon))
                Surface.DrawTextureRect(line.Icon,icon.Grow(-2),false);
            else Text($"{i+1:00}",23,y+34,42,18,ink,numbers,HorizontalAlignment.Center);
            Text(line.Name,75,y+20,W-(line.Outside?223:155),18,ink,heavy);
            if(line.Outside)
            {
                Box(new Rect2(W-142,y+8,62,24),new("332D25"),new("7B6242"),4);
                Text("词表外",W-140,y+20,58,13,Amber,sans,HorizontalAlignment.Center);
            }
            var points=line.Rating.Score;
            Text(points?.ToString()??"—",W-73,y+20,45,22,ink,numbers,HorizontalAlignment.Right);
            Text(line.Rating.Summary,75,y+43,W-102,14,lead?White:Muted);
            Rect(75,y+58,W-104,2,Edge);
            if(points is int n && n>0)Rect(75,y+58,(W-104)*n/100f,2,lead?Mint:Aqua);
        }
        string footer=guide.Lead<0?"没有明确首选 · 请核对效果":"悬停查看理由 · 接管已暂停";
        Text(footer,16,Surface.Size.Y-22,W-32,14,Amber,sans,HorizontalAlignment.Center);
    }
}
