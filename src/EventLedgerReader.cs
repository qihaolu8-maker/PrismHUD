using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // A visible child can still belong to the ancient's transparent dialogue
    // container or an old layout waiting for disposal.
    static bool LedgerVisible(CanvasItem item,NEventRoom room)
    {
        if(!Live(item) || !room.IsAncestorOf(item))return false;
        for(Node n=item;n!=null;n=n.GetParent()){
            if(n.IsQueuedForDeletion() || n is CanvasItem canvas && !Live(canvas))return false;
            if(ReferenceEquals(n,room))return true;
        }
        return false;
    }

    internal EventLedger ReadEventLedger()
    {
        try{
            if(!Solo || InCombat || PilotGuard.Moving ||
               ActiveScreenContext.Instance?.GetCurrentScreen() is not NEventRoom room ||
               !ReferenceEquals(room,NEventRoom.Instance) || !Live(room) || room.Layout is not { } layout ||
               !LedgerVisible(layout,room) || RunSession.State is not {Players.Count:1} run ||
               RunSession.TrySoloPlayer(run) is not { } player || !ReferenceEquals(run.Players[0],player) ||
               RunManager.Instance?.EventSynchronizer?.GetEventForPlayer(player) is not {IsFinished:false} active ||
               !ReferenceEquals(active.Owner,player))return null;
            var facts=ModFacts.For(player);
            var balance=new EventBalance(player.Creature.CurrentHp,player.Creature.MaxHp,player.Gold,
                facts.NoHeal,facts.NoPotions);
            var seen=new List<EventOption>();
            var rows=new List<EventLine>();
            foreach(var button in layout.OptionButtons){
                if(!LedgerVisible(button,room) || !ReferenceEquals(button.Event,active) ||
                   button.Option is not {WasChosen:false} option ||
                   !active.CurrentOptions.Any(o=>ReferenceEquals(o,option)))continue;
                // NEventOptionButton._Ready already resolved the dynamic values
                // into %Text. No localization, death predicate or option callback.
                var label=button.GetNodeOrNull<RichTextLabel>("%Text");
                if(!LedgerVisible(label,room) || label.VisibleCharacters>=0 &&
                   label.VisibleCharacters<label.GetTotalCharacterCount())continue;
                var text=label.GetParsedText();
                if(string.IsNullOrWhiteSpace(text))continue;
                if(seen.Any(o=>ReferenceEquals(o,option)))return null;
                seen.Add(option);
                string warning=null;
                if(AdvisorCompat.Events is {Manual:false} risk &&
                   risk.Excluded.Any(o=>ReferenceEquals(o,option))){
                    if(risk.Fixed==null)warning="游戏已判定致命";
                    else if(active is Trial && active.CurrentOptions.Any(o=>ReferenceEquals(o,risk.Fixed.A)))
                        warning=risk.Reason;
                }
                bool skip=active is Neow && AdvisorCompat.NeowFiltered &&
                    option is {TextKey:NeowGuard.Key,Relic:null,IsProceed:false};
                rows.Add(balance.Read(text,option.IsLocked || !button.IsEnabled,warning,skip));
            }
            if(rows.Count==0)return null;
            var heading=layout.GetNodeOrNull<Label>("%Title");
            string title=LedgerVisible(heading,room)?heading.Text?.Trim():null;
            return new(string.IsNullOrWhiteSpace(title)?"当前事件":title,balance.HP,balance.Gold,rows.ToArray());
        }catch(Exception e){Stats.Issue("事件后果预览",e);return null;}
    }
}
