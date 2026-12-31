using System;
using System.Text.Json;

namespace PrismHUD;
public static class VocabularyCases
{
    public static int Run(){
        int n=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);n++;}
        static ModelVocabulary Load(string data){
            using var json=JsonDocument.Parse(data);
            return new ModelVocabulary(json.RootElement);
        }
        const string data="""
            {"categories":{"card":{"entries":["<PAD>","<UNK>","FOO"]},
             "relic":{"entries":["<PAD>","<UNK>","BAR"]},
             "potion":{"entries":["<PAD>","<UNK>","SAME"]},
             "enchantment":{"entries":["<PAD>","<UNK>","SAME"]}}}
            """;
        var v=Load(data);
        Check(v.Contains("card","FOO")==true && v.Contains("relic","FOO")==false,"category isolation");
        Check(v.Contains("potion","SAME")==true&&v.Contains("enchantment","SAME")==true,"duplicate across categories");
        Check(v.Contains("card","foo")==false && v.Contains("card","MISSING")==false,"exact keys");
        Check(v.Contains("CARD","FOO")==null && v.Contains(null,null)==null,"absent index");
        foreach(string id in new string[]{null,""," ","<PAD>","<UNK>"})
            Check(v.Contains("card",id)==null,"no placeholder matches");
        foreach(string bad in new[]{"null","[]","{}","{\"categories\":{}}",
            data.Replace("\"FOO\"","null"),data.Replace("\"FOO\"","1"),data.Replace("FOO",""),
            data.Replace("<UNK>","XXX"),data.Replace("\"FOO\"","\"FOO\",\"FOO\"")})
            Check(Load(bad).Contains("card","FOO")==null,"do not infer a missing ID from broken data");
        Check(Load(data.Replace("\"FOO\"","null")).Contains("relic","BAR")==true,"isolated failure");
        return n;
    }
}
