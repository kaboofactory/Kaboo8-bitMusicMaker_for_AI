using Kaboo.Core;
using System.Text.Json.Nodes;
using static Kaboo.Core.Fields;

sealed class VoiceBank : IDisposable
{
    readonly Chip chip;
    readonly Project project;
    readonly JsonObject config;
    int enabled, mixer=63;
    readonly float[][] samples=new float[6][];
    readonly int[] positions=new int[6];
    readonly float[] block=new float[2048];
    public VoiceBank(Project p,JsonObject node)
    {
        project=p; config=node;
        chip=new Chip(node.S("type")=="fc"?0:1);
    }
    public void Dispose()=>chip.Dispose();
    void W(int address,int value)=>chip.Write(address,value);
    public void Mix(float[] mix,int frames)
    {
        chip.Render(block,frames);
        for(int i=0;i<frames*2;i++) mix[i]+=block[i]*0.5f;
        for(int k=0;k<6;k++)
        {
            var wave=samples[k];
            if(wave==null) continue;
            for(int i=0;i<frames && positions[k]<wave.Length;i++)
            {
                float value=wave[positions[k]++]*0.35f;
                mix[2*i]+=value;
                mix[2*i+1]+=value;
            }
        }
    }
    public void Switch(string channel,JsonObject ins,JsonObject ev,bool on,double? modulation=null)
    {
        var param=ins["params"]!;
        int P(string key)=>(int)param.L(key);
        string kind=ins.S("kind");
        int n=char.IsDigit(channel[^1])?channel[^1]-'1':0;
        double hz=ev["pitch"]==null?0:440*Math.Pow(2,(ev.L("pitch")-69+(modulation??0)/100)/12d);
        int Period(double clock,int div,int limit,int offset=1,int min=0)
        {
            int period=(int)Math.Round(clock/(hz*div))-offset;
            Require(period>=min && period<=limit,"timer out of range: "+ev.S("id"));
            return period;
        }
        void Enable(int bit)
        {
            enabled=on?enabled|(1<<bit):enabled&~(1<<bit);
            W(0x4015,enabled);
        }
        switch(kind)
        {
            case "pulse":
            case "triangle":
            case "noise":
                int slot=kind=="noise"?3:kind=="triangle"?2:n;
                int addr=0x4000+slot*4;
                if(modulation==null)Enable(slot);
                if(!on) break;
                if(slot==3)
                {
                    W(addr,0x30|P("volume"));
                    W(addr+2,((bool)param["shortMode"]!?128:0)|P("periodIndex"));
                    W(addr+3,0);
                    break;
                }
                int t=Period(1789773,slot==2?32:16,2047,1,slot==2?2:8);
                if(modulation!=null)
                {
                    W(addr+2,t&255);
                    if((lastTimer>>8)!=(t>>8)) W(addr+3,t>>8);
                    lastTimer=t;
                    break;
                }
                lastTimer=t;
                W(addr,slot==2?255:(P("dutyIndex")<<6)|0x30|P("volume"));
                if(slot!=2) W(addr+1,8);
                W(addr+2,t&255);
                W(addr+3,t>>8);
                break;
            case "dpcm":
                if(on)
                {
                    var bytes=File.ReadAllBytes(project.Assets[param.S("assetId")]);
                    chip.Load(bytes);
                    W(0x4010,P("rateIndex")); W(0x4011,64); W(0x4012,0); W(0x4013,(bytes.Length-1)/16);
                }
                Enable(4);
                break;
            case "vrcPulse":
            case "saw":
                bool saw=kind=="saw";
                int reg=saw?0xb000:0x9000+n*4096;
                if(!on){W(reg+2,0);break;}
                int timer=Period(1789773,saw?14:16,4095);
                W(reg,saw?P("rate"):P("dutyIndex")*16+P("volume"));
                W(reg+1,timer&255);
                W(reg+2,128|(timer>>8));
                break;
            case "ssg":
                if(on)
                {
                    int period=Period(1996800,16,4095,0,1);
                    W(2*n,period&255); W(2*n+1,period>>8);
                }
                mixer=on?mixer&~(1<<n):mixer|(1<<n);
                W(7,mixer); W(8+n,on?P("volume"):0);
                break;
            case "fm":
                int key=n<3?n:n+1;
                if(!on){W(0x28,key);break;}
                int port=n%3+(n/3)*256;
                if(modulation==null){
                int op=0;
                foreach(var o in param.Rows("operators"))
                {
                    int a=port+(op++ switch {0=>0,1=>8,2=>4,_=>12});
                    int V(string k)=>(int)o.L(k);
                    W(a+0x30,V("dt")*16+V("mul")); W(a+0x40,V("tl"));
                    W(a+0x50,V("ks")*64+V("ar")); W(a+0x60,V("dr"));
                    W(a+0x70,V("sr")); W(a+0x80,V("sl")*16+V("rr"));
                }
                W(port+0xb0,P("feedback")*8+P("algorithm")); W(port+0xb4,192);
                }
                int octave=0;
                double raw=hz*144*2097152/7987200;
                while(raw>2047 && octave<7){octave++;raw/=2;}
                int f=(int)Math.Round(raw);
                Require(f is >0 and <=2047,"FM pitch outside range: "+ev.S("id"));
                W(port+0xa4,octave*8+(f>>8)); W(port+0xa0,f&255);
                if(modulation==null)W(0x28,240|key);
                break;
            case "adpcm":
                W(0x10b,0);
                W(0x100,1);
                if(!on) break;
                var data=File.ReadAllBytes(project.Assets[param.S("assetId")]);
                chip.Load(data);
                int end=data.Length/32-1;
                W(0x101,0xc2); W(0x102,0); W(0x103,0);
                W(0x104,end&255); W(0x105,end>>8);
                W(0x10c,255); W(0x10d,255);
                W(0x109,P("deltaN")&255); W(0x10a,P("deltaN")>>8);
                W(0x10b,255); W(0x100,0xa0);
                break;
            case "rhythm":
                if(on)
                {
                    samples[n]??=Kit.Read(project,config,n);
                    positions[n]=0;
                }
                else if(samples[n]!=null) positions[n]=samples[n].Length;
                break;
            default:throw new ArgumentException(kind);
        }
    }
    int lastTimer;
}
