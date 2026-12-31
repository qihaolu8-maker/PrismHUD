using System;
using System.IO;
using System.Linq;

namespace PrismRecovery;

public static class Tests
{
    public static int Run()
    {
        int count=0;
        void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;}
        var home=Directory.CreateTempSubdirectory("prism-undo-");
        string exe=Path.Combine(home.FullName,"SlayTheSpire2.exe");
        string mod=Path.Combine(home.FullName,"mods","PrismHUD");
        string other=Path.Combine(home.FullName,"mods","keep.txt");
        string stash=Path.Combine(home.FullName,"PrismHUD-backups");
        byte[][] current= [[1,2],[3,4],[5,6]], previous=[[0,1],[8,9],[5,6]];
        var from=Restore.Digest(current);var to=Restore.Digest(previous);
        string Go(Func<bool> busy)=>Restore.Apply(exe,from,to,previous,busy);
        void Matches(string path,byte[][] desired){
            Check(Directory.GetFiles(path).Length==3,"three files");
            for(int i=0;i<3;i++)
                Check(File.ReadAllBytes(Path.Combine(path,Restore.Names[i])).SequenceEqual(desired[i]),"byte equality");
            Check(File.ReadAllText(other)=="untouched","unrelated files");
        }
        void Refuse(Action act){
            try{act();}catch(Exception e) when(e is IOException or InvalidDataException or InvalidOperationException){count++;return;}
            throw new Exception("accepted invalid restore");
        }
        try{
            Directory.CreateDirectory(mod);
            File.WriteAllText(other,"untouched");File.WriteAllText(exe,"fixture");
            for(int i=0;i<3;i++)File.WriteAllBytes(Path.Combine(mod,Restore.Names[i]),current[i]);
            Refuse(()=>Go(()=>true));
            Refuse(()=>Restore.Apply(other,from,to,previous,()=>false));
            Refuse(()=>Restore.Apply(exe,from,to,current,()=>false));
            Refuse(()=>Restore.Apply(exe,"unrecognised",to,previous,()=>false));
            string extra=Path.Combine(mod,"custom.ini");
            File.WriteAllText(extra,"existing");
            Refuse(()=>Go(()=>false));Check(File.ReadAllText(extra)=="existing","extra file");
            File.Delete(extra);
            Check(!Directory.Exists(stash),"refuse before staging");
            Matches(mod,current);
            int calls=0;
            Refuse(()=>Go(()=>++calls==2));Matches(mod,current);
            calls=0;
            Refuse(()=>Go(()=>++calls==3));Matches(mod,current);
            var backup=Go(()=>false);
            Check(backup.StartsWith(stash+Path.DirectorySeparatorChar,StringComparison.Ordinal),"backup location");
            Matches(mod,previous);Matches(backup,current);
            int initial=Directory.GetDirectories(stash).Length;
            Check(Go(()=>false)==null && Directory.GetDirectories(stash).Length==initial,"idempotent");
            Matches(mod,previous);Matches(backup,current);
            return count;
        }finally{
            // The directory is exclusively created by this test. Refuse a
            // redirected directory; leave unexpected content for inspection.
            home.Refresh();
            if(home.Parent.FullName==Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())) &&
               home.Name.StartsWith("prism-undo-",StringComparison.Ordinal) && home.LinkTarget==null)
                home.Delete(true);
        }
    }
}
