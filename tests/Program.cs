using Kaboo.Core;
using System.Text.Json.Nodes;
using System.Text.Json;
using static Kaboo.Core.Fields;

var json=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"silence.json"));
var root=Directory.CreateDirectory(Path.Combine("output","tests","core-"+Guid.NewGuid().ToString("N"))).FullName;
var file=Path.Combine(root,"project.json");
File.WriteAllText(file,json);
var p=Project.Read(file);
void Reject(Action f)
{
    try{f();}catch(Exception ex) when(ex is ArgumentException or JsonException){return;}
    throw new Exception("invalid input accepted");
}
JsonObject Copy()=>p.Data.DeepClone().AsObject();
void Bad(Action<JsonObject> mutate)
{
    var row=Copy();
    mutate(row);
    Reject(()=>new Project(row.ToJsonString(),root));
}
Bad(x=>x["schemaVersion"]=2);
Bad(x=>x["typo"]=0);
Bad(x=>x["revision"]="1");
Bad(x=>x["chips"]![1]!["id"]="fc1");
Bad(x=>x["assets"]!.AsArray().Add(new JsonObject{{"id","a"},{"path","assets/../x"},{"sha256",new string('a',64)}}));
Reject(()=>Schema.Parse("{\"id\":1,\"id\":2}"));
Require(Timeline.ParseTime("1:20")==80 && Timeline.ParseTime("01:20.000")==80,"parse");
Reject(()=>Timeline.ParseTime("1:60"));
Reject(()=>p.Time.CheckRange(85,80));
Reject(()=>p.Time.CheckRange(80,95));
var next=Copy();
Edit.Gain(p,next,80,85,2);
History.Save(file,p,next,p,true);
Require(File.ReadAllText(file)==json && !Directory.Exists(Path.Combine(root,"history")),"dry run");
var saved=History.Save(file,p,next,p,false);
Require(saved.Revision==2,"save");
try { History.Save(file,p,Copy(),p,false); throw new Exception("stale accepted"); } catch(Conflict){}
var old=History.Previous(saved,1);
var restored=History.Save(file,saved,old.Data.DeepClone().AsObject(),old,false);
Require(restored.Revision==3 && History.Diff(p,restored.Data).Length==0,"restore");
next=Copy();
Edit.Insert(p,next,8,"end");
var inserted=new Project(next.ToJsonString(),root);
Require(inserted.Time.Length==p.Time.Length+960 && inserted.Time.Meters[1].Beats==5 && inserted.Time.Meters[2].Bar==9,"insert");
next=Copy();
Edit.Tempo(p,next,200,150000,60,false);
var changed=new Project(next.ToJsonString(),root);
Require(changed.Time.Duration>90 && changed.Time.Tempos[2].Bpm==60 && changed.Time.Tempos[1].Slope<0,"tempo");
foreach(var time in new[]{p.Time,changed.Time,inserted.Time})
    for(long tick=0;tick<=time.Length;tick++)
        Require(Math.Abs(time.Tick(time.Seconds(tick))-tick)<=1,"time conversion");
Console.WriteLine("PASS T01 T03 T04 T10 T15 + history dry-run, conflict, restore");
var contract=JsonNode.Parse(typeof(Schema).Assembly.GetManifestResourceStream("schema")!)!;
var variants=contract["properties"]!["instruments"]!["items"]!["oneOf"]!.AsArray();
JsonNode Boundary(JsonNode rule,string limit)
{
    switch(rule["type"]?.ToString())
    {
        case "object":
            var obj=new JsonObject();
            foreach(var (key,child) in rule["properties"]!.AsObject()) obj[key]=Boundary(child,limit);
            return obj;
        case "array":
            var array=new JsonArray();
            for(int i=0;i<(int)rule["minItems"]!;i++) array.Add(Boundary(rule["items"]!,limit));
            return array;
        case "integer":return rule[limit]!.DeepClone();
        case "boolean":return JsonValue.Create(limit=="maximum");
        case "string":return JsonValue.Create("sample");
        default:return rule["const"]!.DeepClone();
    }
}
int bounds=0;
foreach(var variant in variants)
foreach(string limit in new[]{"minimum","maximum"})
{
    var data=Copy();
    var item=Boundary(variant!,limit);
    data["instruments"]!.AsArray().Add(item);
    Schema.Parse(data.ToJsonString());
    void CheckLimits(JsonNode rule,JsonNode actual)
    {
        if(rule["type"]?.ToString()=="array"){CheckLimits(rule["items"]!,actual[0]!);return;}
        if(rule["properties"]==null)return;
        foreach(var (key,child) in rule["properties"]!.AsObject())
        {
            if(child!["type"]?.ToString()=="integer")
            {
                var value=actual[key]!;
                actual[key]=(long)value+(limit=="maximum"?1:-1);
                Reject(()=>Schema.Parse(data.ToJsonString()));
                actual[key]=value;
                bounds++;
            }
            else CheckLimits(child,actual[key]!);
        }
    }
    CheckLimits(variant!,item);
}
Require(bounds>0,"boundary tests not run");
Console.WriteLine($"PASS T12 {variants.Count} instrument types, {bounds} numeric boundaries");
