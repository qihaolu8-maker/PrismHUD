using System;
using System.Collections.Generic;

namespace PrismHUD;

public static class PaletteCases
{
    static double Luma(string code){
        double Channel(int i){
            double x=Convert.ToInt32(code.Substring(i,2),16)/255d;
            return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
        }
        return .2126*Channel(0)+.7152*Channel(2)+.0722*Channel(4);
    }
    public static int Run()
    {
        int count=0;
        void Check(bool condition,string label){
            if(!condition)throw new InvalidOperationException(label);
            count++;
        }
        var p=new DisplayPrefs();
        Check(p.Theme==0 && p.Opacity==1 && p.PanelOpacity==1 && p.MeterOpacity==1,"defaults");
        var original=new[]{"60F8E4","82D5FF","D0ADFF","FFCF7A"};
        var keys=new HashSet<string>();
        Check(DisplayPrefs.Schemes.Length==8,"all buttons have a palette");
        for(int i=0;i<DisplayPrefs.Schemes.Length;i++){
            p.Theme=i;
            var sw=p.Colors;
            Check(keys.Add(sw.Key),"distinct key");
            if(i<4)Check(sw.Key==original[i],"legacy theme stable");
            Check((Luma(sw.Key)+.05)/(Luma(sw.Deep)+.05)>7,"accent vs backdrop "+sw.Name);
            Check((Luma(sw.Key)+.05)/(Luma(sw.Ink)+.05)>7,"selected text "+sw.Name);
            p.MeterOpacity=.8f;
            Check(p.MeterFill==sw.Deep+"CC","translucent meter");
            Check(p.PanelOpacity==1&&p.Opacity==1,"independent backgrounds");
            p.ResetOpacity();
            Check(p.MeterFill==sw.Deep+"FF","reset refreshes derived colour");
        }
        p.Theme=-1;Check(p.Theme==0,"negative theme fallback");
        p.Theme=int.MaxValue;Check(p.Theme==0,"excess theme fallback");
        p.PanelOpacity=p.MeterOpacity=p.Opacity=-.5f;
        Check(p.Opacity==.55f && p.PanelOpacity==.65f && p.MeterOpacity==.65f,"legibility floor");
        Check(p.PanelFill(.8f,true,false)==1,"urgent ignores user dimming");
        Check(p.PanelFill(0,true,false)==0,"hidden panel stays hidden");
        Check(p.PanelFill(.8f,false,true)==.8f,"settings always accessible");
        Check(p.PanelFill(1,false,false)==.65f,"background fade");
        p.Theme=5;p.Opacity=.6f;p.PanelOpacity=.7f;p.MeterOpacity=.85f;
        Check(p.MeterFill=="29162AD9","theme and opacity");
        p.Theme=7;Check(p.MeterFill=="020914D9","change only theme");
        p.ResetOpacity();
        Check(p.Opacity==1 && p.PanelOpacity==1 && p.MeterOpacity==1 && p.Theme==7,"reset keeps theme");
        foreach(var v in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,5f}){
            p.Opacity=p.PanelOpacity=p.MeterOpacity=v;
            Check(p.Opacity==1 && p.PanelOpacity==1 && p.MeterOpacity==1,"invalid alpha");
        }
        return count;
    }
}
