using System;
namespace PrismHUD;
public static class CacheCases
{
    sealed record Token(int Id);
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);n++;}
        var a=new Token(7);var b=new Token(7);
        var p=new CompatibilityStamp(a,a,a,a,a,2,100,30,12,21,5,3);
        var c=new CompatibilityCache();
        Check(c.Due(p,0,false),"first read");c.Accept(p,100);
        Check(!c.Due(p,349,false)&&c.Due(p,350,false),"quote window");
        Check(c.Due(p,104,true)&&c.Due(p,92,false),"force or clock reset");
        foreach(var q in new[]{p with{Run=b},p with{Room=b},p with{Player=b},p with{Hand=b},p with{Screen=b},
            p with{Tab=1},p with{HP=5},p with{Gold=81},p with{Cards=22},p with{Gear=10},p with{HandCount=2},p with{Turn=4}})
            Check(c.Due(q,105,false)&&!q.Matches(p),"invalidate changed scope");
        p=p with{Tab=1};c.Accept(p,200);
        Check(!c.Due(p,699,false)&&c.Due(p,700,false),"static lens cadence");
        c.Clear();Check(c.Due(p,205,false),"close pane");
        return n;
    }
}
