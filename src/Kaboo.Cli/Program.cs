using System.Text.Json;
using NAudio.Lame;
using NAudio.Wave;
using Kaboo.Core;
using System.Globalization;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
Console.OutputEncoding=System.Text.Encoding.UTF8;
long? revision=null;
try
{
    if(args.Length>0 && args[0]!="doctor"){
        var result=Commands.Run(args,ref revision);
        Console.WriteLine(JsonSerializer.Serialize(result));
        return 0;
    }
    if(args.Length==0 || args.Length>2 || args[0]!="doctor" || args.Skip(1).Any(a=>a!="--json"))
        throw new ArgumentException("Kaboo8-bitMusicMaker for AI — Usage: KabooMusic.exe doctor [--json]");
    var pcm = new float[2048];
    foreach(int type in new[]{0,1})
    {
        using var a = new Chip(type);
        using var b = new Chip(type);
        using var reference = new Chip(type);
        a.Write(type==0 ? 0x4015 : 7, 1);
        a.Render(pcm,1024);
        b.Render(pcm,1024);
        var baseline=new float[2048];
        reference.Render(baseline,1024);
        if(!pcm.SequenceEqual(baseline)||pcm.Any(x=>!float.IsFinite(x))) throw new IOException("音源状態の不一致");
    }
    using var stream=new MemoryStream();
    using(var encoder=new LameMP3FileWriter(stream,new WaveFormat(48000,16,2),192))
        encoder.Write(new byte[192000],0,192000);
    byte[] encoded=stream.ToArray();
    int bytes=encoded.Length;
    using var mp3 = new MemoryStream(encoded);
    using var reader = new NLayer.MpegFile(mp3);
    var buffer = new float[8192];
    long decoded=0;
    int read;
    while((read=reader.ReadSamples(buffer,0,buffer.Length))>0) decoded+=read;
    double duration=decoded/(double)(reader.SampleRate*reader.Channels);
    if(Math.Abs(duration-1)>0.05) throw new IOException($"MP3 duration {duration}");
    if(bytes<20000) throw new IOException("MP3出力失敗");
    Console.WriteLine(JsonSerializer.Serialize(new {ok=true,revision=(int?)null,
        data=new {os=Environment.OSVersion.ToString(),abi=Chip.abi(),mp3Bytes=bytes,duration},
        warnings=Array.Empty<string>(),errors=Array.Empty<string>(),outputs=Array.Empty<string>()}));
    return 0;
}
catch(Exception e)
{
    int status=e is Conflict ? 3:e is ArgumentException or JsonException or FormatException or OverflowException ? 2:4;
    if(e is Conflict conflict)revision=conflict.Revision;
    Console.WriteLine(JsonSerializer.Serialize(new {ok=false,revision,data=(object?)null,
        warnings=Array.Empty<string>(),errors=new[]{new {code=e.GetType().Name,message=e.Message}},outputs=Array.Empty<string>()}));
    return status;
}
