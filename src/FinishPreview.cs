using MegaCrit.Sts2.Core.Nodes.Rooms;
using Sts2Headless;

namespace PrismHUD;

internal sealed partial class Bridge
{
    // This independent preview cannot grant a pilot permission or reuse its
    // live objects. The regular reader invalidates missing/stale menus.
    readonly FinishMemo previewFinish=new();
    internal FinishSearch ReadFinishPreview(ulong now)=>ReadPreview(now,out _);

    FinishSearch ReadPreview(ulong now,out FinishInput input){
        input=null;
        ReadComparison(now);
        if(Plans?.Options==null || observed.Screen is not NCombatRoom room ||
           RunSession.TrySoloPlayer(RunSession.State) is not { } p){
            previewFinish.Clear();return null;
        }
        input=ReadFinish(p,room,reading,Plans.Hit);
        return previewFinish.Compare(input,false);
    }

    internal DreadBoard ReadDreadBoard(ulong now){
        if(ReadPreview(now,out var input) is not { } result || !input.Hit.InDread)return null;
        return new(input.Hit,input.Dominion,DreadPlan.Build(input,result,Plans.Lead));
    }
}
