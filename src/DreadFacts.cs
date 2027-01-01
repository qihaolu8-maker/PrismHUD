namespace PrismHUD;

// Observations only. No run objects or save data are retained by the HUD.
internal sealed record DreadEnemy(string Name,int Explosive,int Slippery);
internal sealed record DreadFacts(string Dominion,int Act,bool Boss,bool Uncertain,
    int Hunger,int Wither,int Beckon,int? Sloth,DreadEnemy[] Enemies);
