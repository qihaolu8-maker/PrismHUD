using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace PrismHUD;

public static class StyleCases
{
    // An observable input detects accidental independent searches, including
    // a second pass when the UI opens a different target or style.
    sealed class Observed(HandStep[] moves):IReadOnlyList<HandStep>
    {
        readonly HashSet<int> read=new();
        public int Count=>moves.Length;
        public int Reads=>read.Count;
        public HandStep this[int i]=>read.Add(i)?moves[i]:throw new Exception("offer read twice");
        public IEnumerator<HandStep> GetEnumerator()=>throw new Exception("unexpected menu scan");
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    public static int Run()
    {
        int tests=0;
        void Check(bool ok,string label){
            if(!ok)throw new Exception(label);
            tests++;
        }
        var hit=new Threat(20,60,0,2,14,1,1,0,true){Turn=7};
        HandStep Strike(int i,int damage,int cost=1,int target=7)=>new(i,"同名攻击",cost,0,damage,0,
            target,"同名敌人",200,Verified:true,ChoiceIndex:i+10);
        HandStep Guard(int i,int block,int cost=1)=>new(i,"防御",cost,0,0,block,-1,"",0,
            Verified:true,ChoiceIndex:i+10);
        var jab=Strike(0,1,0);
        var shield=Guard(1,12,2);
        var heavy=Strike(2,16,2);
        var heal=new HandStep(0,"回复",0,0,0,0,-1,"",0,Potion:true,Heal:8,Verified:true,ChoiceIndex:91);
        HandStep[] basic=[shield,heavy,heal,jab];
        var observed=new Observed(basic);
        var view=BranchSearch.Compare(hit,0,observed,6);
        var old=BranchSearch.Build(hit,0,basic,6);
        Check(observed.Reads==basic.Length && view.Checks==old.Checks && view.Seen==old.Seen &&
            view.Depth==old.Depth && !view.Truncated,"same work budget as one original search");
        Check(view.Openings.Select(s=>s.ChoiceIndex).SequenceEqual([10,11,12,91]),"openings are real choice indices");
        var lines=view.Lines(10);
        Check(lines.Select(t=>t.Style).SequenceEqual(["稳血","抢攻","留药"]),"fixed style order");
        Check(lines[0].Line is {Remaining:26,Damage:1,Potions:1,Block:12},"health objective");
        Check(lines[1].Line is {Remaining:14,Damage:17,Potions:1,Block:0},"attack objective");
        Check(lines[2].Line is {Remaining:18,Damage:1,Potions:0,Block:12},"reserve objective");
        Check(lines.All(x=>x.Verified&&x.Survives&&x.EquivalentTo<0&&x.Line.Steps[0]==jab),"shared opening, three continuations");
        Check(view.Lines(0).Length==0 && view.Lines(-1).Length==0,"expired choice is not a slot or global ranking");
        Check(view.Lines(91).All(t=>t.Line.Steps[0].Potion&&t.Line.Potions==1),"explicit potion opening preserved");
        lines[0].Line.Steps[0]=default;lines[1]=null;
        var roots=view.Openings;roots[0]=default;
        Check(view.Openings[0]==jab && view.Lines(10).All(t=>t.Line.Steps[0]==jab),"caller edits never alter search");
        var saved=view.Lines();
        Array.Fill(basic,default);
        Check(view.Lines().Select(x=>x.Line.Route).SequenceEqual(saved.Select(x=>x.Line.Route)) &&
            observed.Reads==4,"comparison owns the original values");

        var same=BranchSearch.Compare(hit,0,[shield,shield],6);
        var tied=same.Lines();
        Check(same.Count==1 && tied.Select(r=>r.EquivalentTo).SequenceEqual([-1,0,0]),"equivalent styles share one physical route");
        tied[0].Line.Steps[0]=default;
        Check(tied[2].Line.Steps[0]==shield,"equivalent routes do not alias");
        var two=hit with{EnemyCount=2};
        var other=jab with{ChoiceIndex=417,Target=8,Endurance=1};
        var focus=BranchSearch.Compare(two,0,[other,jab,heavy],6);
        Check(focus.Count==3 && focus.Openings.Count(s=>s.Slot==0)==2,"different targets retained");
        foreach(var pick in new[]{other,jab}){
            Check(focus.Lines(pick.ChoiceIndex).All(x=>x.Line.Steps[0]==pick &&
                x.Line.Steps.Count(step=>step.Slot==0)==1),"exact first target; do not reuse the card");
        }
        Check(BranchSearch.Compare(two,0,[jab,other with{Cost=1}],6).Count==0,"price ambiguity rejected");
        Check(BranchSearch.Compare(hit,0,[jab,heavy with{ChoiceIndex=10}],6).Count==0,"duplicate action index rejected");
        var finish=heavy with{Endurance=2};
        var lethal=hit with{HP=8,Incoming=15};
        var safe=BranchSearch.Compare(lethal,0,[finish,shield],6);
        Check(safe.Lines().All(x=>x.Survives&&x.Line.Steps[0]==shield),"survival beats theoretical kill");
        Check(safe.Lines(12).All(x=>!x.Survives && x.Line is {Reached:1,Damage:2,Loss:15}),
            "no removal of expected attack and no overkill bonus");
        var save=BranchSearch.Compare(lethal,0,[jab,heal],6);
        Check(save.Lines().All(x=>x.Survives&&x.Line.Potions==1),"reserve spends to survive");
        var unsafeOnly=BranchSearch.Compare(lethal,0,[heavy,jab],6);
        Check(unsafeOnly.Status.Contains("致命") && unsafeOnly.Lines().All(x=>!x.Survives &&
            x.Status.Contains("致命")),"no surviving option never looks safe");
        var extra=BranchSearch.Compare(hit with{Details=new(14,0,0,0,0,true)},0,[shield,heal],6);
        Check(extra.Lines().All(x=>!x.Verified&&!x.Survives),"preserve unmodelled lethal risk");
        var modifier=BranchSearch.Compare(hit with{Details=new(19,0,0,0,0,false)},0,[shield],6);
        Check(modifier.Lines().All(x=>!x.Verified&&x.Line.Loss==19),"unresolved extra damage retained");
        var setup=jab with{AppliesVulnerable=true};
        var boost=BranchSearch.Compare(hit,0,[heavy,setup],6);
        Check(boost.Lines(10)[1] is {Verified:false,Line.Damage:25} &&
            boost.Lines(12)[1].Line.Damage==17,"order-sensitive vulnerability remains an estimate");
        var pay=Strike(3,20) with{HpCost=20};
        var payment=BranchSearch.Compare(hit with{Incoming=4},0,[pay,heal],6);
        Check(payment.Count==1 && payment.Lines(13).Length==0 && payment.Lines(91)[1].Line.Steps.Length==2 &&
            !payment.Lines(91)[1].Verified,"healing first may enable HP payment, not an initial choice");
        var none=BranchSearch.Compare(hit,0,[jab,shield],0);
        Check(none.Count==0 && none.Lines().Length==0 && none.Status.Contains("没有"),"zero usable cards");
        Check(BranchSearch.Compare(hit,0,[jab,heal],0).Openings.SequenceEqual([heal]),"zero card cap still permits potion");
        foreach(var bad in new[]{hit with{Unreadable=1},hit with{PlayerTurn=false},hit with{UpdatingIntent=true},
            hit with{RespawnFading=true},hit with{PracticeTurns=1},hit with{HP=0}}){
            var invalid=BranchSearch.Compare(bad,0,[jab],6);
            Check(invalid.Count==0&&invalid.Seen==0&&invalid.Lines(10).Length==0,"unresolved forecast rejected");
        }
        var many=Enumerable.Range(0,49).Select(i=>Strike(i,1,0)).ToArray();
        var overflow=BranchSearch.Compare(hit,0,many,6);
        Check(overflow.Count==0&&overflow.Truncated&&overflow.Checks==0,"row limit");
        var deep=BranchSearch.Compare(hit,0,many[..7],7,77);
        Check(deep.Truncated&&deep.Depth==6&&deep.Lines().All(r=>r.Line.Steps.Length==6),"depth limit");
        var bounded=BranchSearch.Compare(hit,0,many[..48],6);
        var baseline=BranchSearch.Build(hit,0,many[..48],6);
        Check(bounded.Count==48&&bounded.Truncated&&bounded.Lines(57).Length==3&&
            bounded.Checks==baseline.Checks&&bounded.Seen==baseline.Seen&&
            bounded.Checks<=BranchSearch.MaxChecks&&bounded.Seen<=BranchSearch.MaxSeen,"budget includes late roots");
        Check(baseline.Recommend([10,11])==null,"legacy truncated ranking remains display-only");
        var promote=BranchSearch.Build(hit,0,[shield,heavy],6);
        Check(promote.Recommend([11,12])==11,"unchanged automatic health-first ranking");
        var cmp=BranchSearch.Compare(hit,0,[shield,heavy],6);
        Check(cmp.Lines()[1].Line.Steps.Single()==heavy && promote.Recommend([11,12])==11,"preview cannot change real recommendation");

        // Independent oracle for additive effects: enumerate subsets (no
        // DFS, dominance cache or game simulation). All damage fits one
        // target, no HP payment, no order-sensitive bonus or missing effect.
        HandStep[] hand=[jab,shield,heavy,heal,Guard(4,5),Strike(5,7) with{Stars=1}];
        foreach(int hp in new[]{8,20,35})
        foreach(int incoming in new[]{0,12,35})
        foreach(int energy in new[]{2,4})
        foreach(int limit in new[]{1,3,5}){
            var state=hit with{HP=hp,Incoming=incoming,Energy=energy};
            var options=BranchSearch.Compare(state,1,hand,limit);
            Check(!options.Truncated&&options.Count==hand.Length,"small instance complete");
            var possible=Enumerable.Range(1,(1<<hand.Length)-1)
                .Select(mask=>hand.Where((s,i)=>(mask&(1<<i))!=0).ToArray())
                .Where(steps=>steps.Count(s=>!s.Potion)<=limit&&steps.Sum(s=>s.Cost)<=energy)
                .Select(steps=>new {
                    Moves=steps,HP=Math.Max(0,hp+steps.Sum(s=>s.Heal)-Math.Max(0,incoming-steps.Sum(s=>s.Block))),
                    Damage=steps.Sum(s=>s.Damage),Bottles=steps.Count(s=>s.Potion)
                }).ToArray();
            foreach(int root in hand.Select(s=>s.ChoiceIndex).Prepend(-1)){
                var group=options.Lines(root<0?null:root);
                var feasible=possible.Where(o=>root<0||o.Moves.Any(s=>s.ChoiceIndex==root)).ToArray();
                bool alive=feasible.Any(o=>o.HP>0);
                var valid=feasible.Where(o=>(o.HP>0)==alive).ToArray();
                Check(group.Length==3&&group.All(x=>x.Survives==alive && x.Verified &&
                    (root<0||x.Line.Steps[0].ChoiceIndex==root)),"same root and survival tier");
                Check(group[0].Line.Remaining==valid.Max(o=>o.HP),"health maximum by subset");
                Check(group[1].Line.Damage==valid.Max(o=>o.Damage),"attack maximum by subset");
                Check(group[2].Line.Potions==valid.Min(o=>o.Bottles),"reserve minimum by subset");
            }
        }
        return tests;
    }
}
