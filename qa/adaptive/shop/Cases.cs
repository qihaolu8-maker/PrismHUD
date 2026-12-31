using System;
namespace PrismHUD.Fusion;

public static class ShopChecks
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;}
        var lane=new ShopLane();
        foreach(float scale in new[]{.5f,.8f,1f,1.6f,2.4f})
        foreach(float zoom in new[]{.75f,1f,1.4f})
        foreach(float x in new[]{0f,.5f,1f}){
            lane.Reset();
            float w=1600*scale,h=900*scale,y=148*scale;
            void Layout(ulong now,bool hold=false,bool fallback=false,bool unknown=false,bool hide=false)=>
                lane.Arrange(w,h,y,scale,zoom,x,hide,fallback,unknown,hold,now);
            var cards=new ShopBox(w*.2f,225*scale,w*.6f,265*scale);
            lane.Obstacles.Add(cards);Layout(1000);
            var line=lane.Strip;
            Check(lane.Visible && line.Clear(w,h,scale*6,lane.Obstacles) && line.Y+line.H<cards.Y,"card titles clear");
            var tip=new ShopBox(line.X+line.W*.28f,line.Y+line.H-1,line.W*.6f,120*scale);
            lane.Obstacles.Add(tip);Layout(1050);
            Check(!lane.Visible && lane.Badge.Clear(w,h,scale*6,lane.Obstacles),"instant collapse");
            var badge=lane.Badge;
            lane.Obstacles.Clear();Layout(1070);Check(!lane.Visible,"steady while tooltip fades");
            Layout(1400,true);Check(!lane.Visible && lane.Badge==badge,"do not run away from cursor");
            Layout(1430);Check(lane.Visible && lane.Strip==line && lane.Badge.W==0,"restored");
            Layout(1500,false,true);Check(lane.Visible && lane.Badge.W>0,"inline entry unavailable");
            Layout(1800,unknown:true);Check(!lane.Visible && lane.Badge.W>0,"zero-size tip");
            Layout(2200,hide:true);Check(!lane.Visible && lane.Badge.W==0,"hints only");
            lane.Obstacles.Add(new ShopBox(0,0,w,h));Layout(2600);
            Check(!lane.Visible && lane.Badge.W==0,"never click through a covered screen");
        }
        lane.Reset();
        lane.Obstacles.Add(new(700,363,1300,410));
        lane.Obstacles.Add(new(805,390,470,178));
        lane.Arrange(2496,1524,249,1.6f,1,.5f,false,true,false,false,200);
        Check(lane.Visible && lane.Strip.Y+lane.Strip.H<363,"reference screenshot");
        return n;
    }
}
