namespace PrismHUD;

// Keep scene identity only while the pane is open. Never store an offer,
// model, or price as an actionable command.
internal readonly record struct CompatibilityStamp(object Run,object Room,object Screen,object Player,
    object Hand,int Tab,int Gold,int HP,int Gear,int Cards,int HandCount,int Turn)
{
    internal bool Matches(CompatibilityStamp other)=>
        ReferenceEquals(Run,other.Run) && ReferenceEquals(Room,other.Room) &&
        ReferenceEquals(Screen,other.Screen) && ReferenceEquals(Player,other.Player) &&
        ReferenceEquals(Hand,other.Hand) && Tab==other.Tab && Gold==other.Gold &&
        HP==other.HP && Gear==other.Gear && Cards==other.Cards && HandCount==other.HandCount && Turn==other.Turn;
}

internal sealed class CompatibilityCache
{
    CompatibilityStamp? last;
    ulong sampled;
    internal bool Due(CompatibilityStamp stamp,ulong now,bool force)=>force || last is not { } old ||
        !old.Matches(stamp) || now<sampled || now-sampled>=(stamp.Tab==2?250UL:500UL);
    internal void Accept(CompatibilityStamp stamp,ulong now){last=stamp;sampled=now;}
    internal void Clear()=>last=null;
}
