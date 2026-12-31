using System.Globalization;

namespace PrismHUD;

internal readonly record struct SpeedStatus(bool Ready,string Caption,string Hint,string Shortcut);
internal readonly record struct RestartStatus(bool Ready,bool Armed,bool Busy,string Hint,string Shortcut);
internal readonly record struct DamageSummary(bool Ready,long Dealt,long Taken,long Blocked,int Turns)
{
    internal string Mean=>Ready && Turns>0?((double)Dealt/Turns).ToString("0.#",CultureInfo.InvariantCulture):"—";
    internal string Amount(long n)=>Ready?n.ToString(CultureInfo.InvariantCulture):"—";
}

internal enum CounterMode { Automatic, Always, Off }
