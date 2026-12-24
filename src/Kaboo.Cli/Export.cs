using Kaboo.Core;
using NAudio.Wave;
using NAudio.Lame;
using System.Text.Json;
using static Kaboo.Core.Timeline;

static class Export
{
    public static string Run(Project p,string formats,double start,double end,bool preview,string? outputRoot=null,int repeat=0,int? cbrKbps=null,int? vbrQuality=null)
    {
        p.Time.CheckRange(start,end);
        var requested=formats.Split(',');
        Fields.Require(requested.Distinct().Count()==requested.Length && requested.All(x=>x is "wav" or "mp3" or "summary"),"invalid formats");
        string parent=Path.Combine(outputRoot??p.Root,preview?"previews":"exports");
        Directory.CreateDirectory(parent);
        if(File.GetAttributes(parent).HasFlag(FileAttributes.ReparsePoint))throw new IOException("output link rejected");
        long first=Frame(start),last=Frame(end);
        long frames=checked((last-first)*Math.Max(1,repeat));
        Fields.Require(frames<=1073741800 || requested.All(x=>x=="summary"),"WAV exceeds RIFF limit");
        string stage=Directory.CreateDirectory(Path.Combine(parent,".pending-"+Guid.NewGuid().ToString("N"))).FullName;
        string FileAt(string name)=>Path.Combine(stage,name);
        string wav=FileAt("Song.wav");
        if(requested.Any(x=>x!="summary"))Render.Wave(p,wav,first,last);
        if(repeat>0)
        {
            string unit=FileAt("Loop.wav");
            File.Move(wav,unit);
            using(var input=new WaveFileReader(unit))
            using(var output=new WaveFileWriter(wav,input.WaveFormat))
            {
                for(int i=0;i<repeat;i++){input.Position=0;input.CopyTo(output);}
            }
            File.WriteAllText(FileAt("loop.json"),JsonSerializer.Serialize(new{
                sourceStartFrame=first,sourceEndExclusive=last,loopStartFrame=0,loopEndExclusive=last-first,repeat,sampleRate=48000
            }));
            File.WriteAllText(FileAt("play.html"),"""
                <!doctype html><html lang="ja"><meta charset="utf-8"><title>Kaboo8-bitMusicMaker for AI | ループ試聴</title>
                <h1>ループ試聴</h1><audio src="Loop.wav" controls loop></audio>
                <p>再生中は選択範囲を繰り返します。停止するには一時停止を押してください。</p></html>
                """);
        }
        if(requested.Contains("mp3"))
        {
            try
            {
                using var input=new WaveFileReader(wav);
                using var encoded=File.Create(FileAt("Song.mp3"));
                using var output=cbrKbps is {} rate
                    ? new LameMP3FileWriter(encoded,input.WaveFormat,rate)
                    : new LameMP3FileWriter(encoded,input.WaveFormat,(LAMEPreset)Enum.Parse(typeof(LAMEPreset),"V"+vbrQuality!.Value));
                input.CopyTo(output);
            }
            catch(Exception e)
            {
                string recovery=Path.Combine(parent,"recovery-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(recovery);
                File.Move(wav,Path.Combine(recovery,"Song.wav"));
                throw new IOException($"MP3 failure: {e.Message}, WAV: {Path.Combine(recovery,"Song.wav")}");
            }
            if(!requested.Contains("wav")) File.Delete(wav);
        }
        if(requested.Contains("summary"))
        {
            using var text=new StreamWriter(FileAt("summary.txt"));
            text.WriteLine($"{p.Data.S("projectId")} v{p.Revision}  {p.Time.Duration:F3}s  [{start:F3}, {end:F3})");
            foreach(var s in p.Data.Rows("sections"))text.WriteLine($"{s.S("name")} {p.Time.Seconds(s.L("startTick")):F3}–{p.Time.Seconds(s.L("endTick")):F3}s");
            foreach(var t in p.Data.Rows("tracks"))text.WriteLine($"{t.S("id")} {t.S("chipId")}/{t.S("channel")}");
            foreach(var a in p.Data.Rows("automation"))text.WriteLine(a.ToJsonString());
            if(p.Revision>1 && Directory.Exists(History.Folder(p,p.Revision-1)))
                text.WriteLine(JsonSerializer.Serialize(History.Diff(History.Previous(p,p.Revision-1),p.Data)));
        }
        History.CopyBundle(p,stage);
        Kit.Freeze(stage);
        var bundled=Project.Read(FileAt("project.json"));
        var files=Directory.EnumerateFiles(stage).Select(f=>new {name=Path.GetFileName(f),sha256=Project.Hash(f),ok=true}).ToArray();
        File.WriteAllText(FileAt("manifest.json"),JsonSerializer.Serialize(new{
            version=typeof(Export).Assembly.GetName().Version?.ToString(),revision=p.Revision,
            inputSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(p.Data.ToJsonString()))),
            chips=bundled.Data["chips"],assets=bundled.Data["assets"],settings=p.Data["exportSettings"],
            start,end,frames,repeat,mp3Mode=vbrQuality is null?"cbr":"vbr",mp3BitrateKbps=cbrKbps,mp3VbrQuality=vbrQuality,files
        },new JsonSerializerOptions{WriteIndented=true}));
        string name=History.Version(p.Revision)+(preview?$"-{start:F3}-{end:F3}":repeat>0?$"-loop-{repeat}":"");
        string target=Path.Combine(parent,name);
        for(int i=1;Directory.Exists(target);i++) target=Path.Combine(parent,name+"-"+i);
        Directory.Move(stage,target);
        return target;
    }
}
