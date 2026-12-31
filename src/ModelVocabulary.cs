using System;
using System.Collections.Generic;
using System.Text.Json;

namespace PrismHUD;

// Presence of an ID says nothing about its effect. Missing, incomplete or
// malformed categories must not label every item as out of vocabulary.
internal sealed class ModelVocabulary
{
    readonly Dictionary<string,HashSet<string>> index=new(StringComparer.Ordinal);
    internal ModelVocabulary(JsonElement root)
    {
        if(root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("categories",out var tables) ||
           tables.ValueKind!=JsonValueKind.Object)return;
        foreach(var category in new[]{"card","potion","relic","enchantment"}){
            if(!tables.TryGetProperty(category,out var table) || table.ValueKind!=JsonValueKind.Object ||
               !table.TryGetProperty("entries",out var entries) || entries.ValueKind!=JsonValueKind.Array ||
               entries.GetArrayLength() is <3 or >65536)continue;
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var e in entries.EnumerateArray()){
                if(e.ValueKind!=JsonValueKind.String || string.IsNullOrWhiteSpace(e.GetString()) || !keys.Add(e.GetString())){
                    keys.Clear();break;
                }
            }
            if(keys.Remove("<PAD>") && keys.Remove("<UNK>") && keys.Count>0)index.Add(category,keys);
        }
    }

    internal bool? Contains(string category,string id)=>
        category!=null && index.TryGetValue(category,out var keys) &&
        !string.IsNullOrWhiteSpace(id) && id is not ("<PAD>" or "<UNK>")?keys.Contains(id):null;
}
