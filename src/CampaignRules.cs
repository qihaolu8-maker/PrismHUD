using System;

namespace PrismHUD;

// Scores are the original softmax, gains are local evidence. Do not add one
// to the other or assign a made-up win probability to a route or a basket.
internal static class CampaignRules
{
    internal static bool Valid(double[] scores,int model)
    {
        if(scores==null || (uint)model>=scores.Length || scores.Length<2)return false;
        double sum=0;
        foreach(double x in scores){
            if(!double.IsFinite(x) || x<0 || x>1 || x>scores[model])return false;
            sum+=x;
        }
        return Math.Abs(sum-1)<.001;
    }
    internal static bool Card(double[] scores,int model,int alternative,int prior,int gain)=>
        model!=alternative && gain>=2 && gain-prior>=3 && scores[alternative]>=.08 &&
        scores[model]-scores[alternative]<=.10000001;

    internal static bool Route(double[] scores,int model,int alternative,int margin,bool urgent)=>
        model!=alternative && margin>0 &&
        (urgent || margin>=30 && scores[model]-scores[alternative]<=.15000001);

    internal static bool Purchase(double[] scores,int model,int alternative,int cost,int spendable)=>
        model!=alternative && (cost>spendable || scores[model]-scores[alternative]<=.15000001);
}
