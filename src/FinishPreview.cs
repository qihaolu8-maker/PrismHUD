using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // This independent preview cannot grant a pilot permission or reuse its
    // live objects. The regular reader invalidates missing/stale menus.
    readonly FinishMemo previewFinish=new();
    internal FinishSearch ReadFinishPreview(ulong now){
        ReadComparison(now);
        if(Plans?.Options==null || observed.Screen is not NCombatRoom room ||
           RunSession.TrySoloPlayer(RunSession.State) is not { } p){
            previewFinish.Clear();return null;
        }
        return previewFinish.Compare(ReadFinish(p,room,reading,Plans.Hit),false);
    }
}
