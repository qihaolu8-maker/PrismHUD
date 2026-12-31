using System;

namespace PrismHUD;

// A read owns its original objects, not just the screen type or floor number.
// Never carry a pending action through a view, actor or turn change.
internal readonly record struct ReadPoint(object Screen,object Room,object Player,int Turn,bool Moving)
{
    internal bool Same(ReadPoint other)=>!Moving&&!other.Moving&&Screen!=null&&Player!=null&&
        ReferenceEquals(Screen,other.Screen)&&ReferenceEquals(Room,other.Room)&&
        ReferenceEquals(Player,other.Player)&&Turn==other.Turn;
}

internal sealed class PilotWatch
{
    object latest,issued;
    ReadPoint point;
    ulong issuedFrame;
    ulong retryUntil;
    int errors;
    internal bool Waiting {get;private set;}
    internal bool Recovering=>errors>0;
    // Inspect an existing option list without consuming its submission ticket.
    internal object Peek(ReadPoint now)=>!Waiting && point.Same(now)?latest:null;
    internal void Invalidate(){latest=null;point=default;Waiting=true;}
    internal void Reset(){
        latest=issued=null;point=default;Waiting=false;issuedFrame=0;errors=0;retryUntil=0;
    }
    internal bool Observe(ReadPoint before,ReadPoint after,object result)
    {
        if(result==null || !before.Same(after)){Invalidate();return false;}
        latest=result;point=after;
        errors=0;retryUntil=0;Waiting=false;
        return true;
    }
    internal bool Current(object decision,ReadPoint now,ulong frame)
    {
        if(decision!=null && ReferenceEquals(latest,decision) && point.Same(now) &&
           !ReferenceEquals(issued,decision) && (issued==null||issuedFrame!=frame))return true;
        Invalidate();
        return false;
    }
    internal void Issued(object decision,ulong frame)
    {
        issued=decision;issuedFrame=frame;latest=null;
    }
    // Only a disposed UI object from a departing screen can be discarded.
    // A new read must come from the normal advisor loop, never a replay here.
    internal bool Retry(Exception error,ReadPoint before,ReadPoint after,ulong now)
    {
        if(error is not ObjectDisposedException || before.Screen==null || before.Moving ||
            (!after.Moving&&ReferenceEquals(before.Screen,after.Screen)))return false;
        Invalidate();
        if(errors==0)retryUntil=now+1250;
        if(errors>=2 || now>=retryUntil)return false;
        errors++;return true;
    }
    internal bool Expired(ulong now)=>Recovering && now>=retryUntil;
}
