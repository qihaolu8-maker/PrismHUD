using System.Globalization;

namespace PrismHUD;

internal readonly record struct SpeedStatus(bool Ready,string Caption,string Hint,string Shortcut);
internal readonly record struct RestartStatus(bool Ready,bool Armed,bool Busy,string Hint,string Shortcut);
internal readonly record struct DamageSummary(bool Ready,long Dealt,long Taken,long Blocked,int Turns)
{
    internal long PlayerDealt {get;init;}
    internal long PetDealt {get;init;}
    internal long Overkill {get;init;}
    internal long PeakHit {get;init;}
    internal long TurnDealt {get;init;}
    internal bool TurnReady {get;init;}
    internal string ThisTurn=>Ready && TurnReady?Amount(TurnDealt):"—";
    internal float DirectShare=>Ready && Dealt>0?(float)PlayerDealt/Dealt:0;
    internal string Mean=>Ready && Turns>0?((double)Dealt/Turns).ToString("0.#",CultureInfo.InvariantCulture):"—";
    internal string Amount(long n)=>Ready?n.ToString(CultureInfo.InvariantCulture):"—";
}

internal enum CounterMode { Automatic, Always, Off }
