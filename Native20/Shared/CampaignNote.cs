using System;

namespace PrismHUD;

// No controller, card, inventory or gameplay object ever goes to the painter.
internal sealed record ShoppingRow(string Name,int Price,string Reason);
internal sealed record CampaignNote(string Topic,string Summary,string Model,string Reason,
    bool Changed,bool Ask,ShoppingRow[] Items=null,int Spent=0,int Balance=0,int Reserve=0)
{
    public bool Market=>Items!=null;
}
