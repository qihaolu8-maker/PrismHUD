namespace PrismHUD;

// Value-only view of one currently offered action. Only affected enemies
// with an explosion are relevant; no future moves or draw pile are read.
internal sealed record BlastTarget(uint Id,string Name,int Hp,int Block,int Slippery,int Explosive,
    bool Vulnerable=false,bool Uncertain=false,int Cap=0);
internal sealed record BlastInput(int Hp,int Block,int SelfDamage,int HpCost,bool All,
    bool Potion,bool Uncertain,int Damage,int Hits,BlastTarget[] Targets);
