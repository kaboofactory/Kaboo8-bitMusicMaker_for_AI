using System.Text.Json.Nodes;
using System.Security.Cryptography;
using static Kaboo.Core.Fields;

namespace Kaboo.Core;

public sealed class Project
{
    public readonly JsonObject Data;
    public readonly Timeline Time;
    public readonly string Root;
    public readonly Dictionary<string,string> Assets = new();
    public long Revision=>Data.L("revision");
    public static Project Read(string file)=>new(File.ReadAllText(file),Path.GetDirectoryName(Path.GetFullPath(file))!);
    public static string Hash(string file)
    {
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    public Project(string json,string root)
    {
        Root=Path.GetFullPath(root);
        Data=Schema.Parse(json);
        Time=new Timeline(Data);
        Dictionary<string,JsonObject> Index(string key)
        {
            var result=new Dictionary<string,JsonObject>();
            foreach(var row in Data.Rows(key)) Require(result.TryAdd(row.S("id"),row),key+": duplicate id "+row.S("id"));
            return result;
        }
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var (id,a) in Index("assets"))
        {
            var parts=a.S("path").Split('/');
            Require(parts.Length>=2 && parts[0]=="assets" && paths.Add(a.S("path")),"invalid or duplicate asset path");
            foreach(string part in parts)
                Require(part.Length>0 && !part.EndsWith('.') && !part.EndsWith(' ') && part.IndexOfAny(Path.GetInvalidFileNameChars())<0,"unsafe asset path");
            string path=Root;
            foreach(string part in parts)
            {
                path=Path.Combine(path,part);
                Require(!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint),"asset link rejected");
            }
            if(!Hash(path).Equals(a.S("sha256"),StringComparison.OrdinalIgnoreCase)) throw new IOException("asset hash mismatch: "+id);
            Assets.Add(id,path);
        }
        var chips=Index("chips");
        Require(chips.Values.GroupBy(c=>c.S("type")).All(g=>g.Count()<=4),"maximum four chips of each type");
        foreach(var chip in chips.Values)
            if(chip["rhythmAssetId"]!=null)
                Require(chip.S("type")=="opna" && Assets.ContainsKey(chip.S("rhythmAssetId")),"invalid rhythm kit "+chip.S("id"));
        var instruments=Index("instruments");
        foreach(var ins in instruments.Values)
        {
            var parameters=ins["params"]!;
            if(parameters["assetId"]==null) continue;
            Require(Assets.TryGetValue(parameters.S("assetId"),out string? file),"missing sample "+ins.S("id"));
            long size=new FileInfo(file!).Length;
            Require(ins.S("kind")=="dpcm" ? size<=4081 && size%16==1 : size is >0 and <=2097152 && size%32==0,"invalid sample length");
        }
        var ids=new HashSet<string>();
        var slots=new Dictionary<(string,string),List<(long Start,long End,string Id)>>();
        var tracks=Index("tracks");
        foreach(var (track,t) in tracks)
        {
            string cid=t.S("chipId"),ch=t.S("channel");
            Require(chips.TryGetValue(cid,out var chip),"unknown chip: "+track);
            Require(instruments.TryGetValue(t.S("instrumentId"),out var ins),"unknown instrument: "+track);
            var kind=ins!.S("kind");
            int count=kind switch{"pulse" or "vrcPulse"=>2,"ssg"=>3,"fm" or "rhythm"=>6,_=>0};
            bool fc=kind is "pulse" or "vrcPulse" or "triangle" or "noise" or "saw" or "dpcm";
            Require((chip!.S("type")=="fc")==fc && (count==0?ch==kind:Enumerable.Range(1,count).Any(i=>ch==kind+i)),"channel mismatch: "+track);
            if(!slots.TryGetValue((cid,ch),out var list)) slots[(cid,ch)]=list=new();
            foreach(var e in t.Rows("events"))
            {
                string id=e.S("id");
                Require(ids.Add(id),"duplicate event "+id);
                long start=e.L("startTick"),end=start+e.L("durationTicks");
                Require(end<=Time.Length,"event outside project: "+id);
                Require((e["pitch"]!=null)==(kind is "pulse" or "triangle" or "vrcPulse" or "saw" or "fm" or "ssg"),"pitch mismatch: "+id);
                bool modulation=e["bendCents"]!=null || e["vibratoCents"]!=null || e["vibratoHz"]!=null;
                Require(!modulation || e["pitch"]!=null,"modulation requires pitch: "+id);
                if(e["pitch"]!=null)
                {
                    double bend=e["bendCents"]?.GetValue<double>()??0, depth=e["vibratoCents"]?.GetValue<double>()??0;
                    foreach(double cents in new[]{Math.Min(0,bend)-depth,Math.Max(0,bend)+depth})
                    {
                    double hz=440*Math.Pow(2,(e.L("pitch")-69+cents/100)/12d);
                    double Timer(int divider)=>Math.Round(1789773/(divider*hz))-1;
                    bool valid=kind switch{
                        "pulse"=>Timer(16) is >=8 and <=2047,
                        "triangle"=>Timer(32) is >=2 and <=2047,
                        "vrcPulse"=>Timer(16) is >=0 and <=4095,
                        "saw"=>Timer(14) is >=0 and <=4095,
                        "ssg"=>Math.Round(1996800/(16*hz)) is >=1 and <=4095,
                        "fm"=>Math.Round(hz*144*2097152/(7987200d*128))<=2047,
                        _=>false
                    };
                    Require(valid,$"pitch outside range: {track}/{id} at tick {start}");
                    }
                }
                Require(Timeline.Frame(Time.Seconds(start))<Timeline.Frame(Time.Seconds(end)),"event shorter than one frame: "+id);
                list.Add((start,end,track+"/"+id));
            }
        }
        foreach(var (slot,list) in slots)
        {
            list.Sort();
            for(int i=1;i<list.Count;i++)
                Require(list[i-1].End<=list[i].Start,$"{slot} overlap at tick {list[i].Start}: {list[i-1].Id}, {list[i].Id}");
        }
        foreach(var m in Index("markers").Values) Require(m.L("tick")<=Time.Length,"marker outside score");
        foreach(var s in Index("sections").Values) Require(s.L("startTick")<s.L("endTick") && s.L("endTick")<=Time.Length,"invalid section");
        foreach(var a in Index("automation").Values)
        {
            Require(a["trackId"]==null || tracks.ContainsKey(a.S("trackId")),"invalid automation track");
            Require(a["fade"]==null || (a.D("db")==0 && a["mute"]==null),"fade requires db=0 and no mute");
            bool ticks=a.S("unit")=="ticks";
            double At(string key)=>ticks?Time.Seconds(a.L(key)):a.D(key);
            Time.CheckRange(At("start"),At("end"));
        }
    }
}
