using Kaboo.Core;
using NAudio.Wave;
using System.Text.Json;
using System.Text.Json.Nodes;

static class Kit
{
    static string Standard(int n)=>Path.Combine(AppContext.BaseDirectory,"drums",$"{n+1}.wav");
    static string PathFor(Project p,JsonObject chip,int n)
    {
        if(chip["rhythmAssetId"]==null)return Standard(n);
        var ids=JsonSerializer.Deserialize<string[]>(File.ReadAllText(p.Assets[chip.S("rhythmAssetId")]));
        if(ids==null || ids.Length!=6 || ids[n]==null || !p.Assets.TryGetValue(ids[n],out var path))
            throw new IOException($"missing rhythm asset {chip.S("id")}/{n+1}");
        return path;
    }
    public static float[] Read(Project p,JsonObject chip,int n)
    {
        using var wav=new WaveFileReader(PathFor(p,chip,n));
        var f=wav.WaveFormat;
        if(f.Encoding!=WaveFormatEncoding.Pcm || f.Channels!=1 || f.SampleRate!=48000 || f.BitsPerSample!=16 || wav.Length is <2 or >2880000)
            throw new IOException("expected mono PCM16 48kHz rhythm sample up to 30s");
        var bytes=new byte[wav.Length];
        wav.ReadExactly(bytes);
        var output=new float[bytes.Length/2];
        for(int i=0;i<output.Length;i++)output[i]=BitConverter.ToInt16(bytes,2*i)/32768f;
        return output;
    }
    public static void Validate(Project p)
    {
        foreach(var chip in p.Data.Rows("chips").Where(c=>c["rhythmAssetId"]!=null ||
            p.Data.Rows("tracks").Any(t=>t.S("chipId")==c.S("id") && t.S("channel").StartsWith("rhythm"))))
            for(int i=0;i<6;i++)Read(p,chip,i);
    }
    public static void Freeze(string folder)
    {
        string path=Path.Combine(folder,"project.json");
        var p=Project.Read(path);
        var chips=p.Data.Rows("chips").Where(c=>c.S("type")=="opna" && c["rhythmAssetId"]==null).ToArray();
        if(chips.Length==0)return;
        var assets=p.Data["assets"]!.AsArray();
        string Add(string id,string ext,Action<string> write)
        {
            while(assets.Any(a=>a!.S("id")==id) || File.Exists(Path.Combine(folder,"assets",id+ext))) id="kit-"+Guid.NewGuid().ToString("N");
            string rel="assets/"+id+ext;
            string dest=Path.Combine(folder,rel);
            write(dest);
            assets.Add(new JsonObject{{"id",id},{"path",rel},{"sha256",Project.Hash(dest)}});
            return id;
        }
        Directory.CreateDirectory(Path.Combine(folder,"assets"));
        var ids=Enumerable.Range(0,6).Select(i=>Add("vd-"+(i+1),".wav",dest=>File.Copy(Standard(i),dest))).ToArray();
        string kit=Add("vd-kit",".json",dest=>File.WriteAllText(dest,JsonSerializer.Serialize(ids)));
        foreach(var chip in chips) chip["rhythmAssetId"]=kit;
        File.WriteAllText(path,p.Data.ToJsonString());
        Validate(Project.Read(path));
    }
}
