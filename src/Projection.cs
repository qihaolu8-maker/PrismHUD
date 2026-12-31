using System;
using System.Runtime.InteropServices;

namespace PrismHUD;

// Public SpireNet 2.2 schema.py and proto.py. Only accept a complete single-seat
// combat observation that agrees with the visible UI. Never read draw-order data.
internal readonly record struct Projection(int Loss,int MinLoss,int BlockReach,int DamageReach,int KillCount,bool Lethal)
{
    const int Header=16, Global=64, Tables=16, Dir=5;
    static readonly int[] Strides={32,25,8,16,10,10,9,7,5,3,6,2,14,6,6,7};
    static bool Trailer(ReadOnlySpan<int> words,ref int offset,int id,int columns,int cap,out ReadOnlySpan<int> data)
    {
        data=default;
        if(offset>words.Length-Dir || words[offset]!=id || words[offset+2]!=columns ||
           words[offset+3]!=(long)(offset+Dir)*4)return false;
        int count=words[offset+1];
        if(count<0||count>cap||count*columns>words.Length-offset-Dir)return false;
        data=words.Slice(offset+Dir,count*columns);
        offset+=Dir+data.Length;
        return true;
    }

    public static Projection? Read(byte[] frame,Threat threat,int floor,int round)
    {
        if(!threat.Complete || !BitConverter.IsLittleEndian || frame==null || frame.Length<640 ||
           frame.Length%4!=0)return null;
        var w=MemoryMarshal.Cast<byte,int>(frame.AsSpan());
        if(w[0]!=0x424f5053 || w[1]!=1 || w[2]!=1 || w[3]!=-2099757099 || w[4]!=-1799481386 ||
           w[7]!=frame.Length || w[8]<19 || w[9]!=Global || w[11]!=0 || w[12]<1 ||
           w[Header]!=2 || w[Header+2]!=1 || w[Header+5]!=0 || w[Header+11]!=floor ||
           w[Header+20]!=round)return null;
        int end=Header+Global+Dir*Tables;
        for(int i=0;i<Tables;i++)
        {
            int d=Header+Global+Dir*i;
            int rows=w[d+1],cols=w[d+2];
            if(w[d]!=i || cols!=Strides[i] || w[d+3]!=end*4 ||
               rows<0 || rows>(w.Length-end)/cols)return null;
            end+=rows*cols;
        }
        int seat=Header+Global+Dir*Tables;
        if(end>=w.Length || w[Header+Global+1]!=1 || w[seat+5]!=threat.HP ||
           w[seat+6]!=threat.MaxHP||w[seat+7]!=threat.Block||w[seat+10]!=threat.Energy)return null;
        if(w[end]==16 && !Trailer(w,ref end,16,17,256,out _))return null;
        if(!Trailer(w,ref end,17,11,1,out var turn) || turn.Length!=11 || turn[0]!=0 ||
           turn[1]!=threat.HP || turn[2]!=threat.Block || turn[3]!=threat.Incoming ||
           (turn[10]&4)!=0 || turn[7]<0 || turn[8]<0 || turn[9]<0 || turn[9]>turn[7])return null;
        if(!Trailer(w,ref end,18,5,32,out var foes)||foes.Length!=5*threat.EnemyCount)return null;
        int peak=0,kills=0;
        for(int j=0;j<foes.Length;j+=5)
        {
            int flags=foes[j+4];
            if(foes[j+2]<0 || (flags & (4|16))!=0)return null;
            // Per-foe maxima are NOT additive. KILL is a hint, not a proven
            // all-enemy route; guarded / capped forecasts are not promoted.
            peak=Math.Max(peak,foes[j+2]);
            if((flags & (1|2|8))==1)kills++;
        }
        return new Projection(turn[7],turn[9],turn[8],peak,kills,(turn[10]&1)!=0);
    }

    public string Line => KillCount>0?$"可击杀目标 ×{KillCount} · 单体可达 {DamageReach}":
        $"单体可达 {DamageReach}   ·   格挡可达 {BlockReach}   ·   最低估损 {MinLoss}";
}
