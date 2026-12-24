using Kaboo.Core;
using NAudio.Wave;
using System.Text.Json.Nodes;
using static Kaboo.Core.Timeline;

static class Render
{
    record Change(long At,bool On,string Track,string Channel,Bus Bank,JsonObject Instrument,JsonObject Event,long Length);
    record Gain(long Start,long End,double Db,string? Track,string? Fade)
    {
        public double Value(long at)
        {
            if(Fade!=null)
            {
                double progress=Math.Clamp((at-Start)/(double)(End-Start),0,1);
                return 20*Math.Log10(Fade=="in"?progress:1-progress);
            }
            if(at<Start || at>=End)return 0;
            if(double.IsNegativeInfinity(Db))return Db;
            long fade=Math.Min(480,(End-Start-1)/2);
            return fade==0?Db:Db*Math.Min(1,Math.Min(at-Start,End-1-at)/(double)fade);
        }
    }
    sealed class Bus(VoiceBank chip,double db,double pan,Gain[] effects):IDisposable
    {
        readonly float[] scratch=new float[2048];
        Change? active;
        double velocity=1,bend,depth,rate;
        public void Dispose()=>chip.Dispose();
        public void Apply(Change c)
        {
            chip.Switch(c.Channel,c.Instrument,c.Event,c.On);
            if(!c.On){if(active?.Event==c.Event)active=null;return;}
            var e=c.Event;
            velocity=(e["velocity"]?.GetValue<int>()??127)/127d;
            bend=e["bendCents"]?.GetValue<double>()??0;
            depth=e["vibratoCents"]?.GetValue<double>()??0;
            rate=e["vibratoHz"]?.GetValue<double>()??5;
            active=depth!=0 || bend!=0?c:null;
        }
        public long Next(long at)
        {
            if(active is not {} c)return long.MaxValue;
            long elapsed=at-c.At;
            if(elapsed>0 && elapsed%96==0)
            {
                double cents=bend*elapsed/c.Length+depth*Math.Sin(Math.Tau*rate*elapsed/48000);
                chip.Switch(c.Channel,c.Instrument,c.Event,true,cents);
            }
            return at+96-elapsed%96;
        }
        public void Mix(float[] mix,long at,int count)
        {
            if(db==0 && pan==0 && velocity==1 && effects.Length==0){chip.Mix(mix,count);return;}
            Array.Clear(scratch);
            chip.Mix(scratch,count);
            for(int i=0;i<count;i++)
            {
                double total=db;
                foreach(var effect in effects)total+=effect.Value(at+i);
                double level=velocity*Math.Pow(10,total/20);
                mix[2*i]+=(float)(scratch[2*i]*level*(1-Math.Max(0,pan)));
                mix[2*i+1]+=(float)(scratch[2*i+1]*level*(1+Math.Min(0,pan)));
            }
        }
    }
    public static void Wave(Project p,string path,long start,long end)
    {
        if(end-start>1073741800)throw new ArgumentException("WAV exceeds RIFF limit");
        var banks=new SortedDictionary<string,Bus>(StringComparer.Ordinal);
        try
        {
            var changes=new List<Change>();
            var automation=p.Data.Rows("automation").Select(g=>{
                long At(string key)=>Frame(g.S("unit")=="seconds"?g.D(key):p.Time.Seconds(g.L(key)));
                return new Gain(At("start"),At("end"),g["mute"]?.GetValue<bool>()==true?double.NegativeInfinity:g.D("db"),
                    (string?)g["trackId"],(string?)g["fade"]);
            }).ToArray();
            var gains=automation.Where(g=>g.Track==null).ToArray();
            var instruments=p.Data.Rows("instruments").ToDictionary(x=>x.S("id"));
            foreach(var t in p.Data.Rows("tracks"))
            {
                var id=t.S("chipId");
                var fx=automation.Where(g=>g.Track==t.S("id")).ToArray();
                double db=t["gainDb"]?.GetValue<double>()??0,pan=t["pan"]?.GetValue<double>()??0;
                bool separate=db!=0 || pan!=0 || fx.Length>0 || t.Rows("events").Any(e=>(e["velocity"]?.GetValue<int>()??127)!=127 || (e["bendCents"]?.GetValue<double>()??0)!=0 || (e["vibratoCents"]?.GetValue<double>()??0)!=0);
                string key=separate?id+"/"+t.S("id"):id;
                if(!banks.TryGetValue(key,out var bank))
                    banks[key]=bank=new Bus(new VoiceBank(p,p.Data.Rows("chips").Single(c=>c.S("id")==id)),db,pan,fx);
                foreach(var ev in t.Rows("events"))
                {
                    long tick=ev.L("startTick");
                    long length=Frame(p.Time.Seconds(tick+ev.L("durationTicks")))-Frame(p.Time.Seconds(tick));
                    void Add(long at,bool on)=>changes.Add(new(Frame(p.Time.Seconds(at)),on,t.S("id"),t.S("channel"),bank,instruments[t.S("instrumentId")],ev,length));
                    Add(tick,true); Add(tick+ev.L("durationTicks"),false);
                }
            }
            var queue=changes.OrderBy(c=>c.At).ThenBy(c=>c.On).ThenBy(c=>c.Track,StringComparer.Ordinal).ToArray();
            using var wav=new WaveFileWriter(path,new WaveFormat(48000,16,2));
            float[] mix=new float[2048];
            byte[] bytes=new byte[4096];
            int cursor=0;
            for(long at=0;at<end;)
            {
                while(cursor<queue.Length && queue[cursor].At==at)
                {
                    var c=queue[cursor++];
                    c.Bank.Apply(c);
                }
                long stop=cursor==queue.Length?end:Math.Min(queue[cursor].At,end);
                foreach(var bank in banks.Values)stop=Math.Min(stop,bank.Next(at));
                int count=(int)Math.Min(1024,stop-at);
                Array.Clear(mix);
                foreach(var bank in banks.Values)bank.Mix(mix,at,count);
                int offset=0;
                for(int i=0;i<count;i++)
                {
                    if(at+i<start)continue;
                    double db=0;
                    foreach(var gain in gains) db+=gain.Value(at+i);
                    double scale=db==0?1:Math.Pow(10,db/20);
                    for(int ch=0;ch<2;ch++)
                    {
                        double sample=mix[2*i+ch]*scale;
                        if(!double.IsFinite(sample) || Math.Abs(sample)>1)
                            throw new IOException($"clip at frame {at+i}, {20*Math.Log10(Math.Abs(sample)):F3} dB");
                        short value=(short)Math.Round(sample*32767);
                        bytes[offset++]=(byte)value;
                        bytes[offset++]=(byte)(value>>8);
                    }
                }
                if(offset>0)wav.Write(bytes,0,offset);
                at+=count;
            }
        }
        finally {foreach(var bank in banks.Values)bank.Dispose();}
    }
}
