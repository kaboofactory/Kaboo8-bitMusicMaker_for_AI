using System.Text.Json.Nodes;
using static Kaboo.Core.Fields;

namespace Kaboo.Core;

public sealed class Conflict(long revision):Exception("revision conflict")
{
    public long Revision=>revision;
}
public static class History
{
    public static string Version(long revision)=>$"v{revision:D3}";
    public static string Folder(Project p,long rev)=>Path.Combine(p.Root,"history",Version(rev));
    public static Project Previous(Project p,long rev)
    {
        Require(rev>0 && rev<p.Revision,"invalid historical revision");
        var old=Project.Read(Path.Combine(Folder(p,rev),"project.json"));
        Require(old.Revision==rev && old.Data.S("projectId")==p.Data.S("projectId"),"history mismatch");
        return old;
    }
    public static void CopyBundle(Project p,string folder)
    {
        Directory.CreateDirectory(folder);
        foreach(var a in p.Data.Rows("assets"))
        {
            string dest=Path.Combine(folder,a.S("path"));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(p.Assets[a.S("id")],dest);
        }
        File.WriteAllText(Path.Combine(folder,"project.json"),p.Data.ToJsonString());
        Project.Read(Path.Combine(folder,"project.json"));
    }
    public static object[] Diff(Project old,JsonObject next)
    {
        var changes=new List<object>();
        foreach(var (key,v) in next)
        {
            var before=old.Data[key];
            if(key=="revision" || JsonNode.DeepEquals(before,v)) continue;
            if(v is JsonArray arr && key is not ("tempoMap" or "meterMap"))
            {
                var a=before!.AsArray().ToDictionary(n=>n!.S("id"));
                var b=arr.ToDictionary(n=>n!.S("id"));
                foreach(var id in a.Keys.Union(b.Keys))
                {
                    var from=a.GetValueOrDefault(id);
                    var to=b.GetValueOrDefault(id);
                    if(!JsonNode.DeepEquals(from,to)) changes.Add(new {key,id,from,to});
                }
            }
            else changes.Add(new {key,from=before,to=v});
        }
        return changes.ToArray();
    }
    public static Project Save(string file,Project p,JsonObject candidate,Project source,bool dry)
    {
        candidate["revision"]=checked(p.Revision+1);
        var copies=new List<(string From,string To)>();
        foreach(var a in candidate.Rows("assets"))
        {
            var src=source.Assets[a.S("id")];
            var dest=Path.Combine(p.Root,a.S("path"));
            if(src==dest) continue;
            if(p.Assets.Values.Contains(dest,StringComparer.OrdinalIgnoreCase) && HashMatches(dest,a)) continue;
            a["path"]=$"assets/restored-{p.Revision+1}-{a.S("id")}-{a.S("sha256")}";
            dest=Path.Combine(p.Root,a.S("path"));
            if(!File.Exists(dest)) copies.Add((src,dest));
            else if(!HashMatches(dest,a)) throw new IOException("restore asset conflict");
        }
        if(dry) return p;
        using var guard=new FileStream(Path.Combine(p.Root,".kaboo.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var actual=Project.Read(file);
        if(!JsonNode.DeepEquals(actual.Data,p.Data)) throw new Conflict(actual.Revision);
        string history=Folder(p,p.Revision);
        if(Directory.Exists(history))
        {
            if(!JsonNode.DeepEquals(Project.Read(Path.Combine(history,"project.json")).Data,p.Data)) throw new Conflict(p.Revision);
        }
        else
        {
            string staging=history+"-"+Guid.NewGuid().ToString("N");
            CopyBundle(p,staging);
            Directory.Move(staging,history);
        }
        foreach(var copy in copies)
        {
            string dir=Directory.CreateDirectory(Path.GetDirectoryName(copy.To)!).FullName;
            Require(!File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint),"unsafe destination");
            File.Copy(copy.From,copy.To);
        }
        string json=candidate.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
        var updated=new Project(json,p.Root);
        string temp=file+"."+Guid.NewGuid().ToString("N");
        File.WriteAllText(temp,json);
        File.Replace(temp,file,null);
        return updated;
    }
    static bool HashMatches(string file,JsonNode a)=>Project.Hash(file).Equals(a.S("sha256"),StringComparison.OrdinalIgnoreCase);
}
