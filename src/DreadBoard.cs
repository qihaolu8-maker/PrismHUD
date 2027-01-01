using Godot;
using R=Godot.Rect2;

namespace PrismHUD;

internal sealed record DreadBoard(Threat Hit,string Dominion,DreadPlan Plan);

internal sealed partial class View
{
    void DrawDreadBoard(){
        bool enabled=b.Policy.BlastPriority;
        Chip(550,new R(16,679,142,35),enabled?"防爆优先 · 开":"防爆优先 · 关",enabled,
            "默认关闭。仅限瀑布巨兽领地：同一张牌、同费、两目标都能当场击杀，且换目标不多耗盾、不多损血时，允许越过分差优先击杀来袭更高的敌人。\n"+
            "仍需多步择优、战斗自动与危险暂停，不会改出另一张牌或替你确认。",enabled?Mint:Sky);
        Text(W<510?"同牌同费 · 均可杀":"仅同牌同费、两目标均可击杀且不多损血",170,687,W-187,14,White);
        Text(enabled?"可越过分差换目标":"仅近分才调整",170,707,W-187,14,enabled?Amber:Muted);
        if(!b.Solo || !b.InCombat || PilotGuard.Moving || dread==null || dread.Uncertain ||
           dread.Boss || board==null || string.IsNullOrEmpty(board.Dominion) ||
           board.Dominion!=dread.Dominion || !board.Hit.Complete || board.Hit.Turn!=b.Forecast.Turn ||
           !b.Forecast.InDread || b.Forecast.UnclearDread || b.Forecast.UpdatingIntent ||
           board.Hit.HP!=b.Forecast.HP || board.Hit.Block!=b.Forecast.Block ||
           board.Hit.Incoming!=b.Forecast.Incoming || board.Hit.Energy!=b.Forecast.Energy ||
           board.Hit.EndLoss!=dread.Beckon || (long)dread.Wither+dread.Hunger!=board.Hit.EndDamage ||
           board.Hit.DreadLimit!=dread.Sloth){
            FieldEmpty(dread?.Boss==true?"首领战不沿用领地":"等待可核实的恐惧战况",
                "仅支持部分单人普通遭遇，未核实不新增改荐");
            return;
        }
        var hit=board.Hit;
        var plan=board.Plan;
        var ink=plan.Pick!=null?Mint:Amber;
        bool slim=W<480;
        Text(DreadRules.Find(board.Dominion)?.Name??"未知领地",18,224,slim?113:166,18,Sky,heavy);
        Text(plan.Status,slim?131:184,224,W-(slim?149:202),16,ink,heavy,HorizontalAlignment.Right);
        string limit=hit.DreadLimit is int cap?$" · 余 {cap} 次":"";
        Text($"来袭 {hit.Incoming} · 格挡 {hit.Block} · 末伤 {hit.EndDamage} · 失血 {hit.EndLoss}"+limit,18,253,W-36,14,White);
        void Route(int slot,string label,FinishLine row,Color tone){
            float y=274+slot*154;
            var box=new R(16,y,W-32,145);
            Box(box,new("0C2131"),row==null?Edge:tone,7);
            Text(label,28,y+22,118,16,tone,heavy);
            if(row==null){
                Text(slot==0?"没有可匹配的模型出牌":"没有可核实的对照路线",25,y+80,W-50,16,Muted,sans,HorizontalAlignment.Center);
                return;
            }
            var line=row.Line;
            Text($"生命 {hit.HP} → {line.Remaining}",147,y+22,W-176,17,line.Remaining>0?White:Red,heavy,HorizontalAlignment.Right);
            string path=FinishRoute(line);
            Text(path,28,y+54,W-56,slim?15:17,White,heavy);
            Rect(28,y+74,W-56,1,Edge);
            string effects=hit.MaxBlast>0?$"爆炸耗盾 {line.BlastSpent} · 爆炸扣血 {line.BlastLoss}":
                hit.Slippery?$"破滑溜 {line.Slipped} 层 · 输出 {line.Damage}":$"加挡 {line.Block} · 输出 {line.Damage}";
            Text(effects,28,y+95,W-56,15,line.BlastLoss>0?Amber:Sky);
            Text($"{line.Steps.Length} 步 · {line.Cost} 费 · 总估损 {line.Loss}",28,y+123,W-56,15,Muted);
            areas[448+slot]=box;hints[448+slot]=label+" · "+path+"\n"+effects+" · 总估损已包含爆炸扣血";
        }
        Route(0,"模型首步",plan.Model,Sky);
        Route(1,plan.Pick!=null?"领地优选":"试算对照",plan.Best,ink);
        Text(plan.Reason,18,601,W-36,15,ink,heavy);
        areas[446]=new R(16,582,W-32,38);hints[446]=plan.Reason;
        Text("总估损已含爆炸扣血，不扣除预计击杀的来袭",16,631,W-32,14,Muted,sans,HorizontalAlignment.Center);
        Text(slim?"另需自动出牌、危险暂停与多步择优":"接管另需战斗自动、危险暂停与多步择优；后续重新判断",
            16,654,W-32,14,Sky,sans,HorizontalAlignment.Center);
    }
}
