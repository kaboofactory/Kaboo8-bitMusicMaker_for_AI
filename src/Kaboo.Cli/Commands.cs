using Kaboo.Core;
using static Kaboo.Core.Fields;
using System.Text.Json.Nodes;

static class Commands
{
    public static object Run(string[] args,ref long? revision)
    {
        int i=0;
        string Next()=>i<args.Length?args[i++]:throw new ArgumentException("missing argument");
        string command=Next();
        if(command=="init")
        {
            string destination=Path.GetFullPath(Next());
            long bpm=120,bars=32;
            string engines="fc,opna";
            while(i<args.Length)
            {
                string key=Next();
                Require(i<args.Length,"missing "+key);
                string value=Next();
                switch(key)
                {
                    case "--bpm":bpm=long.Parse(value);break;
                    case "--bars":bars=long.Parse(value);break;
                    case "--engines":engines=value;break;
                    default:throw new ArgumentException("unknown option "+key);
                }
            }
            Require(bpm is >=1 and <=999 && bars is >=1 and <=2048,"bpm or bars outside range");
            Require(engines is "fc" or "opna" or "fc,opna","engines must be fc, opna, or fc,opna");
            var chips=new JsonArray();
            if(engines.Contains("fc"))chips.Add(new JsonObject{{"id","fc1"},{"type","fc"}});
            if(engines.Contains("opna"))chips.Add(new JsonObject{{"id","op1"},{"type","opna"}});
            string id=System.Text.RegularExpressions.Regex.Replace(Path.GetFileName(Path.GetDirectoryName(destination)!),"[^A-Za-z0-9_-]","-");
            if(id.Length is <1 or >64)id="new-song";
            var project=new JsonObject{
                ["schemaVersion"]=1,["projectId"]=id,["revision"]=1,
                ["lengthTicks"]=bars*3840,
                ["chips"]=chips,
                ["tempoMap"]=new JsonArray(new JsonObject{{"startTick",0},{"endTick",bars*3840},{"startBpm",bpm},{"endBpm",bpm}}),
                ["meterMap"]=new JsonArray(new JsonObject{{"tick",0},{"numerator",4},{"denominator",4}}),
                ["tracks"]=new JsonArray(),["instruments"]=new JsonArray(),["assets"]=new JsonArray(),
                ["markers"]=new JsonArray(),["sections"]=new JsonArray(),["automation"]=new JsonArray(),
                ["exportSettings"]=new JsonObject{{"sampleRate",48000},{"mp3Kbps",192},{"tailMs",0}}
            };
            var checkedProject=new Project(project.ToJsonString(),Path.GetDirectoryName(destination)!);
            if(File.Exists(destination))throw new IOException("project already exists");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(destination)!,"assets"));
            File.WriteAllText(destination,checkedProject.Data.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            revision=1;
            return new {ok=true,revision,data=new{path=destination,projectId=id,bars,bpm,engines},warnings=Array.Empty<string>(),errors=Array.Empty<string>(),outputs=new[]{destination}};
        }
        if(command=="presets")
        {
            Require(args.Length==1 || args.Length==2 && args[1]=="--json","usage: presets");
            return new {ok=true,revision=(int?)null,data=Presets.List(),warnings=Array.Empty<string>(),errors=Array.Empty<string>(),outputs=Array.Empty<string>()};
        }
        if(command=="edit") command+=" "+Next();
        string file=Path.GetFullPath(Next());
        var options=new Dictionary<string,string>();
        while(i<args.Length)
        {
            string k=Next();
            Require(k.StartsWith("--") && options.TryAdd(k,k is "--json" or "--dry-run" or "--step" or "--silence"?"true":Next()),"invalid or duplicate "+k);
        }
        options.Remove("--json");
        string Get(string k)=>options.Remove("--"+k,out var v)?v:throw new ArgumentException("missing --"+k);
        double Real(string k)
        {
            Require(double.TryParse(Get(k),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var value)
                && double.IsFinite(value),"expected finite number for --"+k);
            return value;
        }
        long Number(string k)=>long.Parse(Get(k));
        double Seconds(string k)=>Timeline.ParseTime(Get(k));
        void Done()=>Require(options.Count==0,"unknown options "+string.Join(",",options.Keys));
        var p=Project.Read(file);
        revision=p.Revision;
        Kit.Validate(p);
        object data;
        var warnings=new List<string>();
        var outputs=new List<string>();
        switch(command)
        {
            case "loop":
                double loopFrom=Seconds("from"),loopTo=Seconds("to");
                long repeat=Number("repeat");
                Require(repeat is >=1 and <=100,"repeat 1..100");
                var loopMp3=Mp3Options();
                Done();
                outputs.Add(Export.Run(p,"wav,mp3,summary",loopFrom,loopTo,false,repeat:(int)repeat,cbrKbps:loopMp3.Rate,vbrQuality:loopMp3.Quality));
                data=new {loopFrom,loopTo,repeat};
                break;
            case "export":
                string formats=options.Remove("--formats",out var chosen)?chosen:"wav,mp3,summary";
                var exportMp3=Mp3Options();
                Done();
                outputs.Add(Export.Run(p,formats,0,p.Time.Duration,false,cbrKbps:exportMp3.Rate,vbrQuality:exportMp3.Quality));
                data=new {duration=p.Time.Duration,formats,mp3Mode=exportMp3.Quality is null?"cbr":"vbr",mp3BitrateKbps=exportMp3.Rate,mp3VbrQuality=exportMp3.Quality};
                break;
            case "preview":
                double from=Seconds("from"),to=Seconds("to");
                var previewMp3=Mp3Options();
                var old=options.ContainsKey("--compare")?History.Previous(p,Number("compare")):null;
                Done();
                old?.Time.CheckRange(from,to);
                outputs.Add(Export.Run(p,"wav,mp3",from,to,true,cbrKbps:previewMp3.Rate,vbrQuality:previewMp3.Quality));
                if(old!=null)outputs.Add(Export.Run(old,"wav,mp3",from,to,true,p.Root,cbrKbps:previewMp3.Rate,vbrQuality:previewMp3.Quality));
                data=new {from,to,compare=old?.Revision};
                break;
            case "validate":
                data=new {valid=true};
                break;
            case "inspect":
                bool range=options.ContainsKey("--from") || options.ContainsKey("--to");
                double start=range?Seconds("from"):0,end=range?Seconds("to"):p.Time.Duration;
                p.Time.CheckRange(start,end);
                data=new {start,end,duration=p.Time.Duration,markers=p.Data.Rows("markers").Where(m=>p.Time.Seconds(m.L("tick"))>=start && p.Time.Seconds(m.L("tick"))<end),
                    sections=p.Data.Rows("sections").Where(s=>p.Time.Seconds(s.L("startTick"))<end && p.Time.Seconds(s.L("endTick"))>start),
                    automation=p.Data["automation"],instruments=p.Data["instruments"],
                    tracks=p.Data.Rows("tracks").Select(t=>new {id=t.S("id"),channel=t.S("channel"),chipId=t["chipId"],instrumentId=t["instrumentId"],gainDb=t["gainDb"],pan=t["pan"],events=t.Rows("events").Where(e=>p.Time.Seconds(e.L("startTick"))<end && p.Time.Seconds(e.L("startTick")+e.L("durationTicks"))>start)})};
                break;
            case "diff":
                data=History.Diff(History.Previous(p,Number("compare")),p.Data);
                break;
            case "restore":
            case "edit track":
            case "edit note":
            case "edit fade":
            case "edit gain":
            case "edit insert-beat":
            case "edit tempo":
                if(Number("base-revision")!=revision) throw new Conflict(p.Revision);
                bool dry=options.Remove("--dry-run");
                var source=command=="restore"?History.Previous(p,Number("revision")):p;
                var next=source.Data.DeepClone().AsObject();
                if(command is "edit track" or "edit note")
                {
                    var trackId=Get("track");
                    var track=next.Rows("tracks").SingleOrDefault(t=>t.S("id")==trackId)??throw new ArgumentException("unknown track "+trackId);
                    if(command=="edit track")
                    {
                        Require(options.Count>0,"missing track changes");
                        if(options.ContainsKey("--db"))track["gainDb"]=Real("db");
                        if(options.ContainsKey("--pan"))track["pan"]=Real("pan");
                        if(options.ContainsKey("--instrument"))track["instrumentId"]=Get("instrument");
                        else if(options.ContainsKey("--preset"))Presets.Apply(next,track,Get("preset"));
                    }
                    else
                    {
                        string eventId=Get("id"),action=options.Remove("--action",out var op)?op:"set";
                        var row=track.Rows("events").SingleOrDefault(e=>e.S("id")==eventId);
                        if(action=="add")
                        {
                            Require(row==null,"existing event");
                            row=new JsonObject{{"id",eventId}};
                            track["events"]!.AsArray().Add(row);
                        }
                        if(row==null)throw new ArgumentException("unknown event "+eventId);
                        if(action=="delete")track["events"]!.AsArray().Remove(row);
                        else
                        {
                            Require(action is "set" or "add" && options.Count>0,"missing or invalid note changes");
                            foreach(var (flag,key) in new[]{("pitch","pitch"),("velocity","velocity"),("start-tick","startTick"),("duration-ticks","durationTicks")})
                                if(options.ContainsKey("--"+flag))row[key]=Number(flag);
                            foreach(var (flag,key) in new[]{("bend-cents","bendCents"),("vibrato-hz","vibratoHz"),("vibrato-cents","vibratoCents")})
                                if(options.ContainsKey("--"+flag))row[key]=Real(flag);
                        }
                    }
                }
                if(command is "edit gain" or "edit fade")
                {
                    double db=command=="edit gain"?Real("db"):0;
                    if(options.ContainsKey("--from-pos"))
                    {
                        long begin=p.Time.MusicalPosition(Get("from-pos")),finish=p.Time.MusicalPosition(Get("to-pos"));
                        Edit.Gain(p,next,p.Time.Seconds(begin),p.Time.Seconds(finish),db);
                        var row=next["automation"]!.AsArray().Last()!;
                        row["unit"]="ticks";row["start"]=begin;row["end"]=finish;
                    }
                    else Edit.Gain(p,next,Seconds("from"),Seconds("to"),db);
                    var effect=next["automation"]!.AsArray().Last()!;
                    if(command=="edit fade")effect["fade"]=Get("direction");
                    if(options.ContainsKey("--track"))effect["trackId"]=Get("track");
                }
                if(command=="edit insert-beat") Edit.Insert(p,next,Number("bar"),Get("before"),options.Remove("--silence"));
                if(command=="edit tempo")
                {
                    long a=Number("start-tick"),b=Number("end-tick");
                    double target=Real("target-bpm");
                    if(p.Time.Tempos.Any(t=>t.Start==b && t.Bpm!=target))warnings.Add("tempo discontinuity at "+b);
                    Edit.Tempo(p,next,a,b,target,options.Remove("--step"));
                }
                Done();
                var checkedProject=new Project(next.ToJsonString(),source.Root);
                var updated=History.Save(file,p,next,source,dry);
                revision=updated.Revision;
                data=new {dryRun=dry,changes=History.Diff(p,next),duration=checkedProject.Time.Duration,
                    fixedSeconds=next.Rows("automation").Where(r=>r.S("unit")=="seconds")};
                if(!dry) outputs.Add(file);
                break;
            default:throw new ArgumentException("unknown command "+command);
        }
        Done();
        return new {ok=true,revision,data,warnings,errors=Array.Empty<string>(),outputs};

        (int? Rate,int? Quality) Mp3Options()
        {
            int? rate=options.Remove("--mp3-bitrate",out var r)?int.Parse(r):null;
            int? quality=options.Remove("--mp3-vbr",out var q)?int.Parse(q):null;
            Require(!(rate.HasValue && quality.HasValue),"choose either --mp3-bitrate or --mp3-vbr");
            if(rate.HasValue) Require(new[]{32,40,48,56,64,80,96,112,128,160,192,224,256,320}.Contains(rate.Value),"unsupported MP3 CBR bitrate");
            if(quality.HasValue) Require(quality.Value is >=0 and <=9,"MP3 VBR quality must be 0..9");
            return (rate??(quality is null?(int)p.Data["exportSettings"]!.L("mp3Kbps"):null),quality);
        }
    }
}
