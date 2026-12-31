namespace PrismHUD;

// The HUD and the action gate run on different clocks. A burst of actions
// may fit inside the old 130 ms display interval. These stamps invalidate
// the display cache only; they are never authority to play or end a turn.
internal readonly record struct ForecastStamp(object Room,object Combat,object Player,
    int Turn,int Round,bool Acting,int HP,int MaxHP,int Block,int Energy,int Stars,int Cards,
    uint? NextAction,bool Waiting)
{
    internal bool Matches(ForecastStamp other)=>
        ReferenceEquals(Room,other.Room) && ReferenceEquals(Combat,other.Combat) &&
        ReferenceEquals(Player,other.Player) && Turn==other.Turn && Round==other.Round &&
        Acting==other.Acting && HP==other.HP && MaxHP==other.MaxHP && Block==other.Block &&
        Energy==other.Energy && Stars==other.Stars && Cards==other.Cards &&
        NextAction==other.NextAction && Waiting==other.Waiting;
}

internal sealed class ForecastCadence
{
    ForecastStamp? sampled;
    ulong last;
    internal bool Due(ForecastStamp point,ulong now,bool settling)=>
        sampled is not { } old || !old.Matches(point) || now<last ||
        now-last>=130 || settling && now!=last;
    internal void Accept(ForecastStamp point,ulong now){sampled=point;last=now;}
    internal void Clear()=>sampled=null;
}
