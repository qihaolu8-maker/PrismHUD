using System;
using Godot;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

public static class EventCases
{
    static int count;
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        count++;
    }
    sealed class Scene {
        internal Bridge Hud=new();
        internal NEventRoom Room=new();
        internal Player Player=new();
        internal Model Current;
        internal Scene(Model model){
            AdvisorCompat.Events=null;
            AdvisorCompat.NeowFiltered=false;
            Current=RunManager.Instance.Active=model;
            model.Owner=RunSession.State=Player;
            Player.Players.Add(Player);
            NEventRoom.Instance=Room;
            Room.Layout.Parent=Room;
            ActiveScreenContext.Instance.Screen=Room;
        }
        internal Button Add(string text){
            var b=new Button{Parent=Room.Layout,Event=Current};
            b.Text.Text=text;b.Text.Parent=b;
            b.Children["%Text"]=b.Text;
            Room.Layout.OptionButtons.Add(b);
            Current.CurrentOptions.Add(b.Option);
            return b;
        }
        internal EventLedger Read()=>Hud.ReadEventLedger();
    }

    public static int Run(){
        count=0;
        var balance=new EventBalance(7,30,60,false,false);
        var line=balance.Read("交易\n失去5点生命，获得25金币。",false);
        Check(line.Title=="交易" && line.Description=="失去5点生命，获得25金币。" &&
            line.Summary=="生命 7 → 2 · 金币 60 → 85" && !line.Danger && !line.Unknown,"shown HP and coins");
        Check(balance.Read("Lose 7 HP.",false) is {Danger:true,Unknown:false},"exactly lethal");
        Check(balance.Read("受伤\n受到12点伤害。",false) is {Danger:true,Unknown:true} hit &&
            !hit.Summary.Contains("→"),"damage not direct loss");
        Check(balance.Read("支付80金币。",false).Summary.Contains("不足"),"short of gold");
        Check(balance.Read("Pay 5 Gold and heal 30 HP.",false).Summary=="生命 7 → 30 · 金币 60 → 55","capped heal");
        Check((balance with {NoHeal=true}).Read("恢复10点生命值",false).Summary=="无法回血","healing blocked");
        foreach(var text in new[]{"失去10点最大生命值。","失去50%的生命。","如果你有钥匙，失去7点生命。",
            "Gain 10 Gold per relic.","Lose 7 HP or gain 9 Gold.","失去3-6点生命。","失去9999999999999金币。",
            "有机会获得100金币。","到此为止。","支付{Price}金币。","Gain 1,000 Gold."}){
            var unknown=balance.Read(text,false);
            Check(unknown.Unknown && !unknown.Danger && !unknown.Summary.Contains("→"),"not literal: "+text);
        }
        var s=new Scene(new Trial());
        s.Room.Layout.Children["%Title"]=new Label{Parent=s.Room.Layout,Text="审判"};
        var accept=s.Add("接受\n担当今天的判决者");
        var reject=s.Add("拒绝\n拒绝是不被允许的。");
        Check(s.Read().Rows[1] is {Danger:false,Unknown:true},"not guessed from translated verb");
        AdvisorCompat.Events=new("拒绝会进入放弃本局的分支",new(accept.Option),new[]{reject.Option});
        var shown=s.Read();
        Check(shown.Title=="审判" && shown.Rows.Length==2 && shown.Rows[1].Danger &&
            shown.Rows[1].Summary.Contains("分支"),"existing trial proof by instance");
        AdvisorCompat.Events=new("",null,new[]{reject.Option});
        Check(s.Read().Rows[1].Summary=="游戏已判定致命","existing game-declared risk");
        AdvisorCompat.Events=new("",null,new[]{reject.Option},true);
        Check(!s.Read().Rows[1].Danger,"unverified guard not a fatal proof");
        Check(accept.Option.Calls==0 && reject.Option.Calls==0 && s.Current.CurrentOptions.Count==2,
            "no effects or mutation");
        var n=new Scene(new Neow());
        n.Add("万花筒\n获得3次来自其他角色的卡牌奖励。");
        n.Add("精准剪刀\n从你的牌组中移除1张牌。");
        n.Add("涅奥的牺牲\n获得1瓶龙涎香，并将1张愧疚加入你的牌组。");
        var skip=n.Add("跳过");
        skip.Option.TextKey=NeowGuard.Key;
        AdvisorCompat.NeowFiltered=true;
        var rows=n.Read().Rows;
        Check(rows.Length==4 && rows[0].Summary=="卡牌奖励 ×3" && rows[1].Summary=="移除 1 张牌","visible rewards");
        Check(rows[2].Summary=="药水 ×1 · 加入愧疚 ×1","visible trade");
        Check(rows[3].Summary.Contains("已排除"),"extra skip still shown");
        n.Player.NoPotions=true;
        Check(n.Read().Rows[2].Summary.Contains("无法获得"),"blocked potion");
        skip.Option.TextKey="OTHER";
        Check(n.Read().Rows[3].Unknown,"same text different option");
        var e=new Scene(new Model());
        var visible=e.Add("同名\n花费20金币");
        var locked=e.Add("同名\n花费40金币");
        locked.Option.IsLocked=true;
        e.Add("已选").Option.WasChosen=true;
        e.Add("隐藏").Hidden=true;
        e.Add("离开中").Deleted=true;
        e.Add("未完全显示").Text.VisibleCharacters=2;
        e.Add("旧事件").Event=new Model();
        e.Add("已撤销");
        e.Current.CurrentOptions.RemoveAt(e.Current.CurrentOptions.Count-1);
        rows=e.Read().Rows;
        Check(rows.Length==2 && !rows[0].Locked && rows[1].Locked && rows[1].Summary=="金币 60 → 20","visible, locked, duplicated titles");
        e.Player.Gold=33;
        Check(e.Read().Rows[0].Summary=="金币 33 → 13","fresh balance");
        visible.IsEnabled=false;
        Check(e.Read().Rows[0].Locked,"button disabled");
        e.Room.Layout.Hidden=true;
        Check(e.Read()==null,"hidden layout");
        e.Room.Layout.Hidden=false;e.Current.Owner=new Player();
        Check(e.Read()==null,"wrong player");
        e.Current.Owner=e.Player;e.Current.IsFinished=true;
        Check(e.Read()==null,"finished");
        e.Current.IsFinished=false;ActiveScreenContext.Instance.Screen=new object();
        Check(e.Read()==null,"screen switched");
        return count;
    }
}
