using System;

namespace PrismHUD;

public static class MeterCases
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string message){
            if(!ok)throw new Exception(message);count++;
        }
        var reset=MeterLayout.Default;
        var track=MeterTrack.Create(1600,900,1,1,true);
        Check(!reset.Placed && reset.Snap && reset.Zoom==1,"automatic by default");
        Check(track.Desired(reset,false)==new SlotBox(22,161,258,176),"old automatic lane");
        Check(track.Desired(reset,true).X==1320,"right preference");
        Check(reset.ScaleBy(-100).Zoom==.7f && reset.ScaleBy(100).Zoom==1.5f,"bounded zoom");
        Check(reset.ScaleBy(-1).ScaleBy(1)==reset,"no wheel rounding drift");
        var snapped=reset.Move(track,39,431);
        Check(snapped is {Placed:true,X:0,Y:1},"near both edges");
        var loose=(reset with{Snap=false}).Move(track,39,431);
        Check(track.Desired(loose,false) is {X:39,Y:431},"unsnapped point");
        Check(loose.Move(track,float.PositiveInfinity,200)==loose &&
            loose.Move(track,0,float.NaN)==loose,"nonfinite drag");
        Check(loose.Move(track,-5000,2000) is {X:0,Y:1},"release outside editor");
        Check(track.InColumn(track.Desired(snapped,false),490,[])==null,"relic floor blocks lane");
        var center=reset.Move(track,671,310);
        var wish=track.Desired(center,false);
        Check(track.InColumn(wish,350.4f,[])==(wish with{Y=351}),"avoid relic rows at requested x");
        Check(track.InColumn(wish,161,[])==wish,"no drift");
        var compact=MeterTrack.Create(1600,900,1,1,false);
        var at=compact.Desired(reset.Move(compact,500,330),false);
        SlotBox other=new(540,388,160,90);
        Check(compact.InColumn(at,161,[other])==(at with{Y=280}),"closest clear vertical slot");
        Check(compact.InColumn(at,161,[other,new(510,260,180,95)])==(at with{Y=484}),"stacked blockers");
        Check(compact.InColumn(at,161,[new(520,0,150,850)])==null,"defer to side lanes");
        Check(compact.InColumn(at,161,[other with{X=at.X+at.W}])==at,"edge contact");
        Check(compact.InColumn(at,161,[])==at,"temporary obstacle not saved");

        foreach(var (w,h) in new[]{(480,270),(960,540),(1600,900),(2560,1080),(1080,1920),(3840,2160)}){
            float z=Math.Min(w/1600f,h/900f);
            foreach(float zoom in new[]{.7f,1,1.5f}){
                var t=MeterTrack.Create(w,h,z,zoom,true);
                if(!t.Fits)t=MeterTrack.Create(w,h,z,zoom,false);
                Check(t.Fits,"compact fits");
                var slot=t.Desired(center,false);
                Check(Math.Abs(slot.X+slot.W*.5f-w*.5f)<=1,"normalized horizontal anchor");
                Check(slot.Y>=161*z && slot.Y+slot.H<=h*.70f,"safe vertical span");
                var corner=t.Desired(snapped,false);
                Check(corner.X==t.Left && corner.Y==t.Bottom,"stick through resize");
            }
        }
        return count;
    }
}
