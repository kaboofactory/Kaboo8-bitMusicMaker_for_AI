using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Kaboo.Core;

public static class Fields
{
    public static long L(this JsonNode node,string key)=>(long)node[key]!;
    public static double D(this JsonNode node,string key)=>(double)node[key]!;
    public static string S(this JsonNode node,string key)=>(string)node[key]!;
    public static IEnumerable<JsonObject> Rows(this JsonNode node,string key)=>node[key]!.AsArray().Cast<JsonObject>();
    public static void Require(bool valid,string message)
    {
        if(!valid) throw new ArgumentException(message);
    }
}

public sealed class Timeline
{
    public record Segment(long Start,long End,double Bpm,double Slope,double Offset)
    {
        public double Time(double x)=>Offset+(Slope==0 ? x/Bpm : double.LogP1(Slope*x/Bpm)/Slope)/16;
        public double Position(double t)=>Start+Bpm*(Slope==0 ? (t-Offset)*16 : double.ExpM1((t-Offset)*16*Slope)/Slope);
    }
    public record Meter(long Tick,long Bar,long Beats,long Size);
    public readonly List<Segment> Tempos=new();
    public readonly List<Meter> Meters=new();
    public long Length {get;}
    public double Duration {get;}
    public Timeline(JsonObject p)
    {
        Length=p.L("lengthTicks");
        long last=0;
        double time=0;
        foreach(var r in p.Rows("tempoMap"))
        {
            long end=r.L("endTick");
            Fields.Require(r.L("startTick")==last && end>last,"tempoMap: gap or overlap");
            double b=r.D("startBpm");
            var segment=new Segment(last,end,b,(r.D("endBpm")-b)/(end-last),time);
            Tempos.Add(segment);
            time=segment.Time(end-last);
            last=end;
        }
        Fields.Require(last==Length,"tempoMap: length mismatch");
        Duration=time+p["exportSettings"]!.L("tailMs")/1000d;
        Fields.Require(Duration<=(long.MaxValue/48000)-1,"duration overflow");
        Meter? previous=null;
        foreach(var r in p.Rows("meterMap"))
        {
            long tick=r.L("tick"),bar=1;
            Fields.Require(tick<Length,"meterMap outside project");
            if(previous==null) Fields.Require(tick==0,"meterMap must start at zero");
            else
            {
                long size=previous.Beats*previous.Size,delta=tick-previous.Tick;
                Fields.Require(delta>0 && delta%size==0,"meterMap must start on bar boundary");
                bar=previous.Bar+delta/size;
            }
            previous=new Meter(tick,bar,r.L("numerator"),3840/r.L("denominator"));
            Meters.Add(previous);
        }
    }
    public double Seconds(long tick)
    {
        Fields.Require(tick>=0 && tick<=Length,"tick outside project");
        int lo=0,hi=Tempos.Count;
        while(lo+1<hi){int m=(lo+hi)/2;if(Tempos[m].Start<=tick)lo=m;else hi=m;}
        var s=Tempos[lo];
        return s.Time(tick-s.Start);
    }
    public long Tick(double seconds)
    {
        Fields.Require(seconds>=0 && seconds<=Seconds(Length),"seconds outside score");
        int lo=0,hi=Tempos.Count;
        while(lo+1<hi){int m=(lo+hi)/2;if(Tempos[m].Offset<=seconds)lo=m;else hi=m;}
        return Round(Tempos[lo].Position(seconds));
    }
    public static long Round(double n)=>checked((long)Math.Round(n,MidpointRounding.AwayFromZero));
    public static long Frame(double seconds)=>Round(seconds*48000);
    public long MusicalPosition(string position)
    {
        var fields=position.Split(':');
        Fields.Require(fields.Length is 2 or 3 && fields.All(s=>s.Length>0 && s.All(char.IsAsciiDigit)),"expected bar:beat[:tick]");
        long bar=long.Parse(fields[0]),beat=long.Parse(fields[1]),tick=fields.Length==3?long.Parse(fields[2]):0;
        Fields.Require(bar>=1,"invalid bar");
        var meter=Meters.Last(m=>m.Bar<=bar);
        Fields.Require(beat>=1 && beat<=meter.Beats && tick<meter.Size,"invalid beat/tick");
        long result=checked(meter.Tick+((bar-meter.Bar)*meter.Beats+beat-1)*meter.Size+tick);
        Fields.Require(result<=Length,"outside score");
        return result;
    }
    public static double ParseTime(string text)
    {
        Fields.Require(Regex.IsMatch(text,@"\A[0-9]+:[0-5][0-9](\.[0-9]{1,3})?\z"),"expected m:ss.fff");
        var a=text.Split(':');
        return 60*double.Parse(a[0],CultureInfo.InvariantCulture)+double.Parse(a[1],CultureInfo.InvariantCulture);
    }
    public void CheckRange(double start,double end)
        =>Fields.Require(start>=0 && end<=Duration && start<end && Frame(start)<Frame(end),"invalid time range");
}
