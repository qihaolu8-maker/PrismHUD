using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PrismHUD;

// A read-only transcription. No callbacks, option IDs, game objects or
// recommendation scores enter the arithmetic below.
internal sealed record EventLedger(string Title,int HP,int Gold,EventLine[] Rows);
internal sealed record EventLine(string Title,string Description,string Summary,bool Locked,bool Danger,bool Unknown);

internal readonly record struct EventBalance(int HP,int MaxHP,int Gold,bool NoHeal,bool NoPotions)
{
    const RegexOptions Flags=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    static readonly Regex Conditional=new(@"[％%?？{}]|如果|若|每|可能|概率|几率|随机|至多|至少|或|直到|下次|回合|\b(if|each|per|unless|chance|instead|or|random|when|every|after|before)\b",Flags);
    static readonly Regex Parts=new(@"[，,；;。.!！\n]+|\s+and\s+|并且?|以及",Flags);
    static readonly Regex Change=new(@"^(失去|损失|扣除|支付|花费|获得|得到|恢复|回复|lose|pay|spend|gain|obtain|heal)\s*([0-9]{1,7})\s*(?:点\s*|枚\s*)?(生命值?|金币|HP|gold)$",Flags);
    static readonly Regex Damage=new(@"^(?:受到|承受|take)\s*([0-9]{1,7})\s*(?:点)?(?:伤害|damage)$",Flags);
    static readonly Regex Remove=new(@"^从你(?:的)?牌组中移除\s*([0-9]{1,2})\s*张牌$",Flags);
    static readonly Regex Reward=new(@"^获得\s*([0-9]{1,2})\s*次(?:来自其他角色的)?卡牌奖励$",Flags);
    static readonly Regex Bottle=new(@"^获得\s*([0-9]{1,2})\s*瓶(?:药水|龙涎香)$",Flags);
    static readonly Regex AddCard=new(@"^将\s*([0-9]{1,2})\s*张([\u4e00-\u9fff]{1,12})加入你(?:的)?牌组$",Flags);

    // Use the already rendered description, never the flavor text of the
    // event. Only complete literal clauses count. Chance, ranges, modifiers
    // and ambiguous units stay in the original text rather than becoming HP.
    internal EventLine Read(string text,bool locked,string warning=null,bool extraSkip=false)
    {
        text=text.Replace("\r","").Trim();
        int split=text.IndexOf('\n');
        string title=split<0?text:text[..split].Trim();
        string description=split<0?"":text[(split+1)..].Trim();
        if(!string.IsNullOrEmpty(warning))return new(title,description,warning,locked,true,false);
        if(extraSkip)return new(title,description,"额外跳过 · 已排除推荐",locked,false,false);
        string body=description.Length==0?title:description;
        EventLine Unknown()=>new(title,description,"后果未核实",locked,false,true);
        if(body.Length is 0 or >512 || Conditional.IsMatch(body))return Unknown();

        var notes=new List<string>();
        long hp=HP,gold=Gold;
        bool changeHp=false,changeGold=false,danger=false,partial=false;
        foreach(var raw in Parts.Split(body)){
            string part=raw.Trim();
            if(part.Length==0)continue;
            if(Change.Match(part) is {Success:true} amount){
                string verb=amount.Groups[1].Value.ToLowerInvariant();
                int n=int.Parse(amount.Groups[2].Value,System.Globalization.CultureInfo.InvariantCulture);
                bool pay=verb is "失去" or "损失" or "扣除" or "支付" or "花费" or "lose" or "pay" or "spend";
                bool heal=verb is "恢复" or "回复" or "heal";
                if(amount.Groups[3].Value.ToLowerInvariant() is "金币" or "gold"){
                    if(heal){partial=true;continue;}
                    if(pay && gold<n){notes.Add($"金币不足 · 需 {n}");partial=true;continue;}
                    changeGold=true;gold+=pay?-n:n;
                }else if(pay){
                    changeHp=true;
                    hp=Math.Max(0,hp-n);
                    danger|=hp==0;
                }else if(heal){
                    if(NoHeal)notes.Add("无法回血");
                    else{changeHp=true;hp=Math.Min(MaxHP,hp+n);}
                }else partial=true; // "gain HP" can mean max HP on modded events.
                continue;
            }
            if(Damage.Match(part) is {Success:true} hit){
                int damage=int.Parse(hit.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture);
                notes.Add($"标示伤害 {damage}");
                danger|=damage>=hp;
                partial=true; // damage is not necessarily direct HP loss.
            }else if(Remove.Match(part) is {Success:true} remove)notes.Add($"移除 {remove.Groups[1].Value} 张牌");
            else if(Reward.Match(part) is {Success:true} reward)notes.Add($"卡牌奖励 ×{reward.Groups[1].Value}");
            else if(Bottle.Match(part) is {Success:true} bottle)notes.Add(NoPotions?"无法获得新药水":$"药水 ×{bottle.Groups[1].Value}");
            else if(AddCard.Match(part) is {Success:true} add)notes.Add($"加入{add.Groups[2].Value} ×{add.Groups[1].Value}");
            else partial=true;
        }
        if(changeGold)notes.Insert(0,$"金币 {Gold} → {gold}");
        if(changeHp)notes.Insert(0,$"生命 {HP} → {hp}");
        if(danger)notes.Insert(0,"可能致命");
        if(notes.Count==0)return Unknown();
        if(partial)notes.Add("结算未核实");
        return new(title,description,string.Join(" · ",notes),locked,danger,partial);
    }
}
