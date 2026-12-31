using System;
using System.Linq;

namespace PrismHUD;

public static class PlacementCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string scenario){
            if(!ok)throw new Exception(scenario);
            count++;
        }
        static SlotBox? Small(bool right,params SlotBox[] blocks)=>
            CounterPlacement.Find(800,450,180.6f,71.4f,15.4f,80.5f,80.5f,right,blocks);
        var top=new SlotBox(16,81,180.6f,71.4f);
        var far=top with{X=604};
        Check(Small(false)==top && Small(true)==far,"snap inward on both sides");
        Check(CounterPlacement.Find(1600,900,258,102,22,161,161,false,
            [new(-8,157,236,96)])==new SlotBox(1320,161,258,102),
            "partly off-screen Skada remains an obstacle after clipping and padding");
        var left=new SlotBox(-8,62,226,96);
        var right=new SlotBox(550,50,230,240);
        Check(Small(false,left)==far,"free opposite top before dropping");
        Check(Small(true,right)==top,"respect left fallback");
        var lower=top with{Y=164};
        Check(Small(false,left,right)==lower,"Skada left, classic panel right");
        Check(Small(true,left,right)==lower,"preferred right blocked to hand zone");
        var tall=new SlotBox(0,0,800,450);
        Check(Small(false,tall)==null,"do not cover a panel or hand when both lanes full");
        Check(Small(false,top with{Y=0,H=81},far)==top,"exact upper-edge contact");
        Check(Small(false,left with{W=0},left with{H=-1},right)==top,"ignore empty obstacles");
        Check(Small(false,new SlotBox(0,0,16,400),right)==top,"horizontal edge contact");
        var extra=new SlotBox(20,170,80,26.5f);
        Check(Small(false,left,right,extra)==(top with{Y=203}),"clear stacked blockers with fractional base");
        Check(Small(false,extra,right,left)==Small(false,left,right,extra),"blocker order independent");
        Check(Small(false,left,right,extra with{H=70})==null,"stack leaves less than a full counter");
        var other=left with{X=585};
        Check(Small(false,left,other)==lower && Small(true,left,other)==(far with{Y=164}),
            "stable side preference on equal-height fallbacks");
        Check(Small(false,left,other,extra)==(far with{Y=164}),"minimize encroachment when both lanes drop");
        Check(CounterPlacement.Find(800,450,180,70,15,80,210,false,[left])?.Y==210,
            "unobstructed right relic floor wins before left downward fallback");
        Check(CounterPlacement.Find(800,450,180,70,15,250,245,false,[])?.Y==245,
            "exact 70 percent boundary fits, do not clamp onto relics");
        Check(CounterPlacement.Find(800,450,180,70,15,246,250,true,[])==null,"no room below either relic floor");
        Check(CounterPlacement.Find(200,450,180,70,15,80,80,false,[])==null,"narrower than counter plus margins");
        Check(CounterPlacement.Find(800,450,0,70,15,80,80,false,[])==null,"empty counter");

        // Small windows and non-16:9 surfaces use independent rail/counter scales.
        foreach(var (width,height) in new[]{(480,270),(640,480),(800,450),(1280,720),(1600,900),(2560,1080),(3840,2160)}){
            float z=Math.Min(width/1600f,height/900f),s=Math.Clamp(z,.7f,1.6f);
            float w=258*s,h=102*s,m=22*s;
            SlotBox[] blocks=[new(-8,155*z,width*.30f,42*z),new(width*.74f,145*z,width*.27f,87*z)];
            foreach(bool prefer in new[]{false,true}){
                var at=CounterPlacement.Find(width,height,w,h,m,161*z,175*z,prefer,blocks);
                Check(at.HasValue,$"available slot at {width} × {height}");
                var r=at.Value;
                Check(r.X>=m && r.X+r.W<=width-m && r.Y>=m && r.Y+r.H<=height*.7f &&
                    r.W==w && r.H==h,"on-screen, unchanged size and above hand zone");
                Check(!blocks.Any(o=>o.X<r.X+r.W && r.X<o.X+o.W && o.Y<r.Y+r.H && r.Y<o.Y+o.H),
                    "no visible intersection");
            }
        }
        return count;
    }
}
