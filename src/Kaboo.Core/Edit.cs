using System.Text.Json.Nodes;
using static Kaboo.Core.Fields;

namespace Kaboo.Core;

public static class Edit
{
    public static void Gain(Project p,JsonObject next,double start,double end,double db)
    {
        p.Time.CheckRange(start,end);
        Require(db is >=-60 and <=12,"db outside range");
        next["automation"]!.AsArray().Add(new JsonObject {
            ["id"]="gain-"+Guid.NewGuid().ToString("N"),["unit"]="seconds",
            ["start"]=start,["end"]=end,["db"]=db});
    }
    static JsonObject Span(long start,long end,double b,double to)=>new(){
        ["startTick"]=start,["endTick"]=end,["startBpm"]=b,["endBpm"]=to};
    public static void Tempo(Project p,JsonObject next,long start,long end,double target,bool step)
    {
        Require(start>=0 && end>start && end<=p.Time.Length && target is >=1 and <=999,"invalid tempo range");
        JsonArray map=new();
        foreach(var s in p.Time.Tempos)
        {
            double At(long tick)=>s.Bpm+(tick-s.Start)*s.Slope;
            if(s.End<=start || s.Start>=end) map.Add(Span(s.Start,s.End,s.Bpm,At(s.End)));
            else
            {
                if(s.Start<start) map.Add(Span(s.Start,start,s.Bpm,At(start)));
                if(s.Start<=start) map.Add(Span(start,end,step?target:At(start),target));
                if(s.End>end) map.Add(Span(end,s.End,target,target));
            }
        }
        next["tempoMap"]=map;
    }
    public static void Insert(Project p,JsonObject next,long bar,string before,bool silence=false)
    {
        Require(bar>0,"invalid bar");
        var m=p.Time.Meters.Last(x=>x.Bar<=bar);
        long first=checked(m.Tick+(bar-m.Bar)*m.Beats*m.Size);
        long beat=before=="end"?m.Beats+1:long.Parse(before);
        Require(beat>=1 && beat<=m.Beats+1 && m.Beats<64 && first<p.Time.Length,"invalid beat or bar");
        long d=m.Size,at=first+(beat-1)*d,after=first+m.Beats*d;
        Require(at<=p.Time.Length,"beat outside project");
        next["lengthTicks"]=p.Time.Length+d;
        foreach(var t in next.Rows("tracks"))
        foreach(var e in t.Rows("events").ToArray())
        {
            long a=e.L("startTick"),len=e.L("durationTicks");
            if(a>=at)e["startTick"]=a+d;
            else if(a+len>at)
            {
                if(!silence)e["durationTicks"]=len+d;
                else
                {
                    e["durationTicks"]=at-a;
                    var resumed=e.DeepClone();
                    resumed["id"]="resume-"+Guid.NewGuid().ToString("N");
                    resumed["startTick"]=at+d;
                    resumed["durationTicks"]=a+len-at;
                    t["events"]!.AsArray().Add(resumed);
                }
            }
        }
        foreach(var mark in next.Rows("markers")) if(mark.L("tick")>=at)mark["tick"]=mark.L("tick")+d;
        void Shift(JsonObject row,string a,string b)
        {
            if(row.L(a)>=at) row[a]=row.L(a)+d;
            if(row.L(b)>at) row[b]=row.L(b)+d;
        }
        foreach(var row in next.Rows("sections")) Shift(row,"startTick","endTick");
        foreach(var row in next.Rows("automation")) if(row.S("unit")=="ticks") Shift(row,"start","end");
        if(silence)
            next["automation"]!.AsArray().Add(new JsonObject{
                ["id"]="mute-"+Guid.NewGuid().ToString("N"),["unit"]="ticks",
                ["start"]=at,["end"]=at+d,["db"]=-60,["mute"]=true});
        var meters=new SortedDictionary<long,(long Beats,long Size)>();
        foreach(var x in p.Time.Meters) meters[x.Tick>first?x.Tick+d:x.Tick]=(x.Beats,x.Size);
        meters[first]=(m.Beats+1,d);
        if(after<p.Time.Length) meters.TryAdd(after+d,(m.Beats,d));
        JsonArray changes=new();
        foreach(var (tick,meter) in meters) changes.Add(new JsonObject{
            ["tick"]=tick,["numerator"]=meter.Beats,["denominator"]=3840/meter.Size});
        next["meterMap"]=changes;
        JsonArray map=new();
        foreach(var s in p.Time.Tempos)
        {
            double At(long tick)=>s.Bpm+s.Slope*(tick-s.Start);
            if(s.Start<at) map.Add(Span(s.Start,Math.Min(s.End,at),s.Bpm,At(Math.Min(s.End,at))));
            if((s.Start<at || at==0 && s.Start==0) && s.End>=at) map.Add(Span(at,at+d,At(at),At(at)));
            if(s.End>at) map.Add(Span(Math.Max(s.Start,at)+d,s.End+d,At(Math.Max(at,s.Start)),At(s.End)));
        }
        next["tempoMap"]=map;
    }
}
