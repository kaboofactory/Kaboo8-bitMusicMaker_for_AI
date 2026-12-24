using System.Text.Json.Nodes;
using Kaboo.Core;

static class Presets
{
    public static JsonArray List()
    {
        var result=new JsonArray();
        void Add(string id,string kind,object values)=>result.Add(new JsonObject{
            ["id"]=id,["kind"]=kind,["params"]=System.Text.Json.JsonSerializer.SerializeToNode(values)});
        for(int i=0;i<4;i++) Add("pulse-"+i,"pulse",new{dutyIndex=i,volume=9});
        for(int i=0;i<8;i++) Add("vrc-"+i,"vrcPulse",new{dutyIndex=i,volume=8});
        Add("triangle","triangle",new{});
        Add("noise-short","noise",new{shortMode=true,periodIndex=5,volume=6});
        Add("noise-long","noise",new{shortMode=false,periodIndex=10,volume=8});
        Add("kit","rhythm",new{});
        foreach(int rate in new[]{8,20,36})Add("saw-"+rate,"saw",new{rate});
        foreach(int volume in new[]{8,11,14}) Add("ssg-"+volume,"ssg",new{volume});
        void Fm(string id,int algorithm,int feedback,int attack,int decay,int sustain,int release,int[] ratios,int[] levels)
        {
            var operators=Enumerable.Range(0,4).Select(i=>new{
                mul=ratios[i],tl=levels[i],ar=attack,dr=decay,sr=sustain,sl=5,rr=release,dt=0,ks=1});
            Add(id,"fm",new{algorithm,feedback,operators});
        }
        Fm("fm-bell",4,2,31,13,9,6,[5,1,7,2],[28,22,35,27]);
        Fm("fm-bass",0,5,31,14,2,10,[1,2,1,1],[39,33,27,12]);
        Fm("fm-keys",4,3,30,11,5,7,[2,1,3,1],[35,20,40,25]);
        Fm("fm-pad",7,1,13,6,1,5,[1,2,3,4],[25,33,42,50]);
        Fm("fm-brass",5,4,21,8,2,9,[1,1,2,1],[30,24,34,26]);
        Fm("fm-lead",1,4,30,9,1,9,[1,3,2,1],[35,37,27,14]);
        return result;
    }
    public static void Apply(JsonObject project,JsonObject track,string id)
    {
        var preset=List().SingleOrDefault(i=>i!.S("id")==id)??throw new ArgumentException("unknown preset "+id);
        var clone=preset.DeepClone();
        var key="preset-"+id;
        clone["id"]=key;
        if(project.Rows("instruments").Any(i=>i.S("id")==key && !JsonNode.DeepEquals(i,clone)))
            clone["id"]=key+="-"+Guid.NewGuid().ToString("N");
        if(!project.Rows("instruments").Any(i=>i.S("id")==key))project["instruments"]!.AsArray().Add(clone);
        track["instrumentId"]=key;
    }
}
