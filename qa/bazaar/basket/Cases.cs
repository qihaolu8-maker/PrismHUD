using System;
using System.Linq;
namespace PrismHUD;

public static class BasketCases
{
    public static int Run(){
        int n=0;
        void Check(bool test,string why){if(!test)throw new Exception(why);n++;}
        var card=new BasketRow(8,MarketKind.Card,"B","防御",42);
        var twin=card with{Slot=15};
        var potion=new BasketRow(0,MarketKind.Potion,"P","药水",32);
        var second=potion with{Slot=1};
        var sozu=new BasketRow(6,MarketKind.Relic,"SOZU","添水",150);
        var discount=new BasketRow(2,MarketKind.Relic,"MEMBERSHIP_CARD","会员卡",100);
        var removal=new BasketRow(10,MarketKind.Removal,"REMOVE","删牌服务",75);
        var again=removal with{Slot=11};
        var locked=potion with{Slot=3,Block="当前禁疗"};
        var unknown=card with{Slot=4,Price=null};
        var missing=card with{Slot=5,Price=-1};
        var stock=new BasketStock(100,1,false,[card,twin,potion,second,sozu,discount,removal,again,locked,unknown,missing]);
        var calc=new QuoteBasket();
        Check(!calc.Toggle(card) && calc.Stock==null,"closed");
        Check(calc.Bind(stock) && ReferenceEquals(calc.Stock,stock),"open");
        Check(calc.Toggle(card) && !calc.Toggle(card with{}),"same name or value not identity");
        Check(calc.Toggle(twin)&&calc.Total==84 && calc.Balance==16,"two real copies");
        calc.SetReserve(50);
        Check(calc.AfterReserve==-34 && calc.Balance==16,"reserve is not a second charge");
        Check(!calc.Bind(stock) && calc.Picks.Count==2,"same quote refresh");
        Check(calc.Toggle(potion)&&calc.Total==116 && !calc.Toggle(removal),"show shortfall at capacity");
        Check(!calc.Toggle(locked)&&calc.Blocked(locked).Contains("禁疗"),"show primary reason");
        Check(calc.Toggle(card)&&!calc.Selected(card)&&calc.Selected(twin),"remove exact row when full");
        Check(!calc.Toggle(second) && !calc.Toggle(sozu),"slot used or bottle selected");
        Check(calc.Toggle(potion)&&calc.Toggle(sozu)&&!calc.Toggle(potion),"reverse order sozu");
        calc.Clear();
        Check(calc.Toggle(removal)&&!calc.Toggle(again),"one removal");
        Check(calc.Toggle(discount)&&calc.Reprice&&calc.Total==175,"no imaginary discount");
        Check(!calc.Toggle(unknown)&&!calc.Toggle(missing),"unknown quote is not zero");
        var later=stock with{Gold=99};
        Check(calc.Bind(later) && calc.Picks.Count==0 && !calc.Reprice,"wallet resets trial");
        Check(calc.Bind(stock with{NoPotions=true}) && !calc.Toggle(potion),"sozu already owned");
        Check(calc.Bind(stock with{FreeSlots=0}) && !calc.Toggle(second),"full belt");
        Check(calc.Bind(stock with{Rows=[card,card with{Price=44}]}) && calc.Stock==null,"ambiguous slot");
        foreach(var invalid in new[]{stock with{Gold=-1},stock with{Rows=[]},stock with{Rows=[null]},
            stock with{Rows=[card with{Kind=(MarketKind)88}]},stock with{FreeSlots=-1}}){
            calc.Bind(invalid);Check(calc.Stock==null && !calc.Toggle(card),"malformed quote");
        }
        foreach(int gold in new[]{0,1,50,178,int.MaxValue})
        foreach(int price in new[]{0,1,40,75,int.MaxValue})
        foreach(int reserve in new[]{0,50,100}){
            var rows=Enumerable.Range(0,4).Select(i=>card with{Slot=i,Price=price}).ToArray();
            calc.Bind(new(gold,2,false,rows));calc.SetReserve(reserve);
            for(int i=0;i<3;i++){
                long cost=(i+1L)*price;
                Check(calc.Toggle(rows[i])&&calc.Total==cost && calc.Balance==gold-cost &&
                    calc.AfterReserve==gold-cost-reserve,"exact shortfall");
            }
            Check(!calc.Toggle(rows[3]),"never exceed cap");
            calc.Bind(null);Check(calc.Picks.Count==0 && !calc.Toggle(rows[0]),"leave shop");
        }
        return n;
    }
}
