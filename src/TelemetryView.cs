using System;
using Godot;

namespace PrismHUD;

internal sealed partial class View
{
    const int StatHeight=111;
    float ConsentDetail=>PilotGuard.Confirmation.Pending?.Brief is not { } note?0:note.Original.Length==0?25:49;
    float ConsentHeight=>97+ConsentDetail;
    float ControlsHeight=>b.Full?103:b.Combat?63:0;
    float StatOffset=>tactical?StatHeight:0;
    float AskOffset=>PilotGuard.Confirmation.Waiting?ConsentHeight:0;
    float AskY=>Head+Hero+StatOffset;
    string SupplyFooter=>PilotGuard.Confirmation.Pending?.Brief?.Why==b.SupplyNote?"":b.SupplyNote;
    string Banner=>PilotGuard.Notice.Length>0?PilotGuard.Notice:
        b.Policy.Mode==Preset.Learn && b.Stats.LearnNote.Length>0?b.Stats.LearnNote:
        b.Paused.Length==0 && Time.GetTicksMsec()<speedNoticeUntil?speedNotice:
        b.Paused.Length==0 && PilotGuard.KeepingPotions?"本回合留药 · 下回合恢复原策略":b.Paused;
    bool OfferHold=>PilotGuard.Confirmation.Pending?.CanReserve==true;
    float ConsentWidth=>OfferHold?(W-48)/3:(W-42)/2;
    Rect2 Yes=>new(16,AskY+ConsentDetail+48,ConsentWidth,39);
    Rect2 Keep=>new(24+ConsentWidth,Yes.Position.Y,ConsentWidth,39);
    Rect2 No=>new(W-16-ConsentWidth,Yes.Position.Y,ConsentWidth,39);
    Color Tone(Danger level)=>level switch {
        Danger.Covered=>Mint,Danger.Exposed=>Amber,Danger.Heavy=>new("FFAB66"),
        Danger.Lethal=>Red,Danger.Unknown=>Amber,_=>Muted
    };
    static string ForecastTip(Threat f)
    {
        if(!f.PlayerTurn)return "等待玩家行动。";
        string seen=(string.IsNullOrEmpty(f.Sources)?"":f.Sources+"\n")+
            (f.DreadNote.Length==0?"":f.DreadNote+"\n");
        if(!f.Complete)return seen+"有隐藏意图、未知攻击或非单人目标，暂不预测损血。";
        string summary=$"来袭 {f.Incoming}  ·  已有格挡 {f.Block}  ·  当前估损 {f.Loss}\n";
        return seen+summary+(f.Details is Projection info?
            $"按 SpireNet 当前手牌估算：单体可达 {info.DamageReach}，格挡可达 {info.BlockReach}。\n最低估损 {info.MinLoss}。各项上限与可击杀目标未必能同时达成。":
            "仅计算可见直接攻击，未计额外减伤、被动、毒与后续随机效果。");
    }
    void DrawTelemetry()
    {
        float y=Head+Hero;
        var f=b.Forecast;
        var accent=Tone(f.Level);
        Rect(2,y+2,W-4,StatHeight-3,new("071620DC"));
        Rect(15,y+14,3,14,accent);
        Text(f.Caption,25,y+21,82,15,accent,heavy);
        string hp=f.HP<=0?"—":$"{f.HP} → {f.Remaining?.ToString()??"?"}";
        var cost=b.CostPreview;
        var blast=b.BlastPreview;
        Text(blast?.Short??cost?.Compact??(b.CandleCost?"估损未计自伤":(b.SelfHitPreview?"未用药 ":"生命 ")+hp),103,y+21,W-206,15,
            blast?.Review==true || cost?.Risk==true?Red:b.CandleCost || cost!=null || blast!=null?Amber:White,heavy,HorizontalAlignment.Center);
        Text(f.PlayerTurn?$"能量 {f.Energy}":"—",W-96,y+21,78,15,Sky,heavy,HorizontalAlignment.Right);
        float width=(W-36)/3;
        void Metric(int index,string name,string value,Color color)
        {
            float x=18+width*index;
            if(index>0)Rect(x,y+41,1,25,Edge);
            Text(name,x+6,y+54,41,14,Muted);
            Text(value,x+46,y+54,width-52,20,color,numbers,HorizontalAlignment.Right);
        }
        Metric(0,"来袭",f.Damage,White);
        Metric(1,"格挡",f.HP>0?f.Block.ToString():"—",Sky);
        Metric(2,cost!=null||blast!=null?"敌袭":"估损",f.LossText,accent);
        Rect(18,y+75,W-36,4,Edge);
        if(f.MaxHP>0)
        {
            float old=Math.Clamp((float)f.HP/f.MaxHP,0,1);
            float remain=Math.Clamp((float)(f.Remaining??f.HP)/f.MaxHP,0,1);
            Rect(18,y+75,(W-36)*old,4,f.Complete?new("D3645E"):Muted);
            Rect(18,y+75,(W-36)*remain,4,f.Complete?Mint:Muted);
        }
        string note=b.SelfHitPreview?"上方为用药前战况，估损未计药水自伤":f.Details?.Line ?? (f.Complete?"按可见意图估算 · 未计额外效果":
            f.PlayerTurn?"存在未知意图，暂不推算损血":"结算中 · 等待玩家回合");
        Text(blast?.Summary??cost?.Line??note,18,y+94,W-36,14,blast?.Review==true||cost?.Risk==true?Red:cost!=null||blast!=null?Amber:
            f.Details?.KillCount>0?new Color("D7B7FF"):Muted,sans,HorizontalAlignment.Center);
    }
    void DrawConsent()
    {
        var prompt=PilotGuard.Confirmation;
        shownAction=prompt.Pending;
        Text(prompt.Description,17,AskY+24,W-34,16,Amber,heavy);
        if(shownAction?.Brief is { } note){
            if(note.Original.Length>0)Text("原模型 · "+note.Original,17,AskY+48,W-34,14,Muted);
            Text(note.Why,17,AskY+24+ConsentDetail,W-34,14,Sky);
        }
        Box(Yes,new(Hover(Yes)?"20635D":"16413F"),Mint);
        if(OfferHold){
            Box(Keep,new(Hover(Keep)?"23435C":"122C3D"),prompt.Armed?Edge:Sky);
            Text("本回合留药",Keep.Position.X,Keep.GetCenter().Y,Keep.Size.X,16,prompt.Armed?Muted:Sky,heavy,HorizontalAlignment.Center);
        }
        Box(No,new(Hover(No)?"482A31":"272331"),Red);
        Text(prompt.Armed?"正在核验…":"仅同意本次",Yes.Position.X,Yes.GetCenter().Y,Yes.Size.X,16,Mint,heavy,HorizontalAlignment.Center);
        Text("我来操作",No.Position.X,No.GetCenter().Y,No.Size.X,16,Red,heavy,HorizontalAlignment.Center);
    }
    void DrawStrip()
    {
        string prefix=b.Full?"全程 · ":b.Combat?"战斗 · ":"";
        Text(prefix+b.Rows[0].Text,51,27,W-202,17,White,heavy);
        Text(b.Shop!=null?"手动":Percent(b.Rows[0].Probability),W-148,27,62,17,Mint,
            b.Shop!=null?heavy:numbers,HorizontalAlignment.Right);
        if(!tactical)return;
        var f=b.Forecast;
        Rect(14,51,W-28,1,Edge);
        Text(f.Caption,18,67,80,14,Tone(f.Level),heavy);
        Text($"来袭 {f.Damage}    格挡 {f.Block}    估损 {f.LossText}",94,67,W-111,14,White,sans,HorizontalAlignment.Right);
    }
}
