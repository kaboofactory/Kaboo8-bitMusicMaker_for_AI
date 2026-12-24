"""Black-box diagnostic probes: independent channel gates and fixed calibration inputs."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json, sys, subprocess, hashlib, wave, math, array, copy, time
import shutil
exe=Path(sys.argv[1]).resolve()
listen=None
if len(sys.argv)>2:
    listen=Path(sys.argv[2]).resolve()
    listen.mkdir(parents=True,exist_ok=False)
base=json.loads(Path(__file__).with_name('silence.json').read_text())
def cli(*args, status=0):
    cmd=[exe,*map(str,args)]
    r=subprocess.run(cmd,capture_output=True,timeout=60)
    assert r.returncode==status,(cmd,r.returncode,r.stdout[:600],r.stderr[:400])
    return json.loads(r.stdout)
def save(p):
    file.write_text(json.dumps(p),encoding='utf8')
def export(p):
    save(p)
    return Path(cli('export',file)['outputs'][0])
def samples(folder):
    with wave.open(str(folder/'Song.wav'),'rb') as w:
        assert (w.getframerate(),w.getnchannels(),w.getsampwidth())==(48000,2,2)
        return array.array('h',w.readframes(w.getnframes()))[::2]
def setup():
    p=copy.deepcopy(base)
    p['lengthTicks']=p['tempoMap'][0]['endTick']=960
    return p
def probe(p,ch,cid=None,at=0,length=480):
    k=ch.rstrip('123456')
    op=dict(mul=1,tl=30,ar=31,dr=0,sr=0,sl=0,rr=15,dt=0,ks=0)
    params=dict(pulse=dict(dutyIndex=2,volume=6),triangle={},noise=dict(periodIndex=3,shortMode=False,volume=5),
        dpcm=dict(assetId='raw',rateIndex=5),saw=dict(rate=12),vrcPulse=dict(dutyIndex=3,volume=6),
        fm=dict(algorithm=7,feedback=0,operators=[op]*4),ssg=dict(volume=10),
        adpcm=dict(assetId='raw',deltaN=12000),rhythm={})[k]
    index=str(len(p['tracks']))
    if not cid: cid='fc1' if k in ('pulse','triangle','noise','dpcm','saw','vrcPulse') else 'op1'
    p['instruments'].append(dict(id=index,kind=k,params=params))
    ev=dict(id=index,startTick=at,durationTicks=length)
    if k in ('pulse','triangle','vrcPulse','saw','fm','ssg'):ev['pitch']=69
    p['tracks'].append(dict(id=index,chipId=cid,instrumentId=index,channel=ch,events=[ev]))
    if k in ('dpcm','adpcm'):
        data=bytes([0x17,0xe8]*512)+ (b'x' if k=='dpcm' else b'')
        asset=file.parent/'assets'/'raw.bin'
        asset.parent.mkdir(exist_ok=True)
        asset.write_bytes(data)
        p['assets']=[dict(id='raw',path='assets/raw.bin',sha256=hashlib.sha256(data).hexdigest())]
def diagnostics():
    for ch in 'pulse1 pulse2 triangle noise dpcm vrcPulse1 vrcPulse2 saw fm1 fm2 fm3 fm4 fm5 fm6 ssg1 ssg2 ssg3 adpcm rhythm1 rhythm2 rhythm3 rhythm4 rhythm5 rhythm6'.split():
        p=setup()
        probe(p,ch)
        folder=export(p)
        x=samples(folder)
        peak=max(map(abs,x))
        assert len(x)==24000 and peak>5,(ch,peak)
        freq=sum(a<=0<b for a,b in zip(x[2400:9599],x[2401:9600]))/0.15
        print(ch,peak,round(freq),max(map(abs,x[-2400:])),flush=True)
        assert max(map(abs,x[-2400:]))<10,ch
        if listen:
            shutil.copyfile(folder/'Song.mp3',listen/(ch+'.mp3'))
        if ch.startswith(('pulse','vrcPulse','triangle','fm','ssg')):
            assert abs(freq-440)<15,(ch,freq)
        if ch.startswith('rhythm'):
            assert cli('validate',folder/'project.json')['ok']
def workflow():
    p=copy.deepcopy(base)
    probe(p,'pulse1',at=79*1920,length=8*1920)
    folder=export(p)
    original=samples(folder)
    decoded=subprocess.check_output(['ffmpeg','-v','error','-i',str(folder/'Song.mp3'),'-ac','1','-f','s16le','-'])
    mp3=array.array('h',decoded)
    delay=next(i for i,x in enumerate(mp3) if abs(x)>100)-79*48000
    assert abs(delay)<2400 and abs(len(mp3)-len(original))<2400
    print('MP3 start and duration delta (frames)',delay,len(mp3)-len(original))
    cmd=['edit','gain',file,'--from','1:20','--to','1:25','--db','2','--base-revision','1']
    raw=file.read_bytes()
    cli(*cmd,'--dry-run')
    assert raw==file.read_bytes()
    cli(*cmd)
    cli(*cmd,status=3)
    changed=samples(Path(cli('export',file)['outputs'][0]))
    assert original[:80*48000]==changed[:80*48000] and original[85*48000:]==changed[85*48000:]
    def power(data): return sum(v*v for v in data[81*48000:84*48000])
    assert abs(10*math.log10(power(changed)/power(original))-2)<0.05
    out=cli('preview',file,'--from','1:19','--to','1:26','--compare','1')['outputs']
    for directory,src in zip(out,[changed,original],strict=True):
        assert samples(Path(directory))==src[79*48000:86*48000]
    if listen:
        for directory,label in zip(out,['after-plus2dB','before'],strict=True):
            shutil.copyfile(Path(directory)/'Song.mp3',listen/(label+'.mp3'))
    cli('restore',file,'--revision',1,'--base-revision',2)
    assert samples(Path(cli('export',file,'--formats','wav')['outputs'][0]))==original
    print('PASS gain / preview / restore')
def stress():
    p=setup()
    p['chips']=[]
    for i in range(4):
        for kind,ch in [('fc','pulse1'),('opna','ssg1')]:
            cid=kind+str(i)
            p['chips'].append(dict(id=cid,type=kind))
            probe(p,ch,cid)
    start=time.monotonic()
    save(p)
    import ctypes
    from ctypes import wintypes
    with subprocess.Popen([exe,'export',file,'--formats','wav'],stdout=subprocess.PIPE) as proc:
        peak_bytes=0
        counters=(ctypes.c_size_t*16)()
        while proc.poll() is None:
            if ctypes.windll.psapi.GetProcessMemoryInfo(wintypes.HANDLE(int(proc._handle)),ctypes.byref(counters),80):
                peak_bytes=max(peak_bytes,counters[1])
            time.sleep(.005)
        assert proc.returncode==0 and peak_bytes
        print('4+4 WAV elapsed, peak working set bytes',time.monotonic()-start,peak_bytes)
    start=time.monotonic()
    folder=export(p)
    print('4+4 render incl startup seconds',time.monotonic()-start)
    peak=max(map(abs,samples(folder)))
    assert peak>100
    for typ in ('fc','opna'):
        p['chips'].append(dict(id='extra',type=typ))
        save(p)
        cli('validate',file,status=2)
        p['chips'].pop()
    full=setup()
    full['chips']=[dict(id='fc'+str(i),type='fc') for i in range(4)]
    for chip in full['chips']:
        for channel in ('pulse1','pulse2','triangle','noise','dpcm','vrcPulse1','vrcPulse2','saw'):
            probe(full,channel,chip['id'])
    full['automation']=[dict(id='headroom',unit='ticks',start=0,end=960,db=-12)]
    save(full)
    assert 'clip at frame' in cli('export',file,status=4)['errors'][0]['message']
    # Allow the documented 10 ms gain ramp to finish before simultaneous full load.
    for track in full['tracks']:track['events'][0]['startTick']=48
    assert len(full['tracks'])==32 and max(map(abs,samples(export(full))))>0
    print('PASS 32 simultaneous FC slots')
    probe(p,'pulse1','fc0')
    save(p)
    cli('validate',file,status=2)
    p=setup()
    for n in range(6):probe(p,'rhythm'+str(n+1))
    folder=export(p)
    assert samples(folder)==samples(Path(cli('export',folder/'project.json')['outputs'][0]))
    (folder/'assets'/'vd-1.wav').unlink()
    cli('validate',folder/'project.json',status=4)
    p=setup()
    probe(p,'pulse1')
    param=p['instruments'][0]['params']
    param['volume']=16
    save(p)
    cli('validate',file,status=2)
    param['volume']=15
    p['tracks'][0]['channel']='noise'
    save(p)
    cli('validate',file,status=2)
    print('PASS limits / conflict / six drums / missing assets')
def faults():
    import shutil
    bare=file.parent/'bare'
    shutil.copytree(exe.parent,bare,ignore=shutil.ignore_patterns('libmp3lame*'))
    save(setup())
    raw=file.read_bytes()
    r=subprocess.run([bare/exe.name,'export',file],capture_output=True,timeout=20)
    assert r.returncode==4,(r.stdout,r.stderr)
    recovery=next((file.parent/'exports').glob('recovery-*'))
    assert len(samples(recovery))==24000 and raw==file.read_bytes()
    (file.parent/'previews').write_text('unwritable directory')
    cli('preview',file,'--from','0:00','--to','0:00.25',status=4)
    assert raw==file.read_bytes()
    print('PASS missing encoder WAV recovery and output failure')
def editing():
    p=copy.deepcopy(base)
    probe(p,'pulse1',length=960)
    probe(p,'pulse1',at=960)
    probe(p,'pulse2',length=1920)
    save(p)
    cli('edit','insert-beat',file,'--bar',1,'--before',2,'--base-revision',1)
    rows=[t['events'][0] for t in json.loads(file.read_text())['tracks']]
    assert [r['durationTicks'] for r in rows]==[960,480,2880] and rows[1]['startTick']==1920
    cli('edit','tempo',file,'--start-tick',0,'--end-tick',1920,'--target-bpm',80,'--step','--base-revision',2)
    assert json.loads(file.read_text())['tempoMap'][0]['startBpm']==80
    cli('diff',file,'--compare',1)
    cli('edit','gain',file,'--from-pos','1:1','--to-pos','1:2:100','--db','-2','--base-revision',3)
    assert json.loads(file.read_text())['automation'][0]['end']==1060
    cli('edit','insert-beat',file,'--bar',1,'--before',2,'--silence','--base-revision',4)
    signal=samples(Path(cli('export',file,'--formats','wav')['outputs'][0]))
    assert max(map(abs,signal[36000:72000]))==0 and max(map(abs,signal[72000:80000]))>0
    print('PASS insert boundary and tempo step')
def expression():
    created=file.parent/'new-song'/'project.json'
    initialized=cli('init',created,'--bars','8','--bpm','136','--engines','fc,opna')
    assert created.exists() and (created.parent/'assets').is_dir()
    assert initialized['data']['bars']==8 and cli('validate',created)['ok']
    cli('init',created,status=4)
    def change(cmd,*opts):
        rev=json.loads(file.read_text())['revision']
        args=['edit',cmd,file,*opts,'--base-revision',rev]
        cli(*args,'--dry-run')
        assert cli(*args)['revision']==rev+1
    def render():
        return Path(cli('export',file,'--formats','wav')['outputs'][0])
    def power(buf): return sum(x*x for x in buf)
    def freq(buf): return sum(a<=0<b for a,b in zip(buf,buf[1:]))*48000/len(buf)
    def stereo(path):
        with wave.open(str(path/'Song.wav'),'rb') as w:
            raw=array.array('h',w.readframes(w.getnframes()))
        return raw[::2],raw[1::2]
    presets=cli('presets')['data']
    assert len(presets)==len({p['id'] for p in presets})==28
    p=setup()
    p['instruments']=presets
    save(p)
    cli('validate',file)
    p=setup()
    probe(p,'pulse1',length=960)
    original=samples(export(p))
    args=['--track','0','--id','0']
    change('note',*args,'--velocity',64)
    quiet=samples(render())
    assert abs(math.sqrt(power(quiet)/power(original))-64/127)<.001
    change('track','--track','0','--db',-6,'--pan',-1)
    folder=render()
    assert abs(10*math.log10(power(samples(folder))/power(quiet))+6)<.01
    left,right=stereo(folder)
    assert power(left)>0 and power(right)==0
    change('track','--track','0','--pan',1)
    left,right=stereo(render())
    assert power(left)==0 and power(right)>0
    print('PASS pan: hard-left and hard-right output isolation')
    change('track','--track','0','--pan',0)
    change('gain','--track','0','--from','0:00.100','--to','0:00.200','--db',-6)
    x=samples(render())
    assert abs(10*math.log10(power(x[6000:8000])/power(samples(folder)[6000:8000]))+6)<.01
    change('fade','--direction','out','--track','0','--from','0:00.200','--to','0:00.400')
    fadeout=samples(render())
    assert not any(fadeout[19200:]) and power(fadeout[9600:12000])>power(fadeout[16800:19200])*2
    change('fade','--direction','in','--from','0:00.100','--to','0:00.200')
    fadein=samples(render())
    assert not any(fadein[:4800]) and power(fadein[4800:7200])<power(fadein[8400:10800])
    beforePreset=samples(render())
    change('track','--track','0','--preset','pulse-1')
    afterPreset=samples(render())
    assert beforePreset!=afterPreset
    change('note',*args,'--duration-ticks',480)
    assert json.loads(file.read_text())['tracks'][0]['events'][0]['durationTicks']==480
    change('note',*args,'--action','delete')
    assert json.loads(file.read_text())['tracks'][0]['events']==[]
    assert not any(samples(render()))
    change('note',*args,'--action','add','--pitch',69,'--start-tick',0,'--duration-ticks',960)
    assert any(samples(render()))
    print('PASS note edit set/add/delete, duration and preset waveform')
    for ch in ['pulse1','triangle','vrcPulse1','saw','ssg1','fm1']:
        p=setup()
        probe(p,ch,length=960)
        ev=p['tracks'][0]['events'][0]
        ev['bendCents']=1200
        x=samples(export(p))
        startFreq=freq(x[1200:4800]);endFreq=freq(x[-4800:])
        assert endFreq>1.5*startFreq,(ch,startFreq,endFreq)
        ev.update(bendCents=0,vibratoCents=150,vibratoHz=4)
        x=samples(export(p))
        blocks=[freq(x[i:i+2400]) for i in range(600,21600,2400)]
        assert max(blocks)-min(blocks)>20,(ch,blocks)
    print('PASS pitch bend and vibrato frequency modulation on six tonal channels')
    loop=Path(cli('loop',file,'--from','0:00.050','--to','0:00.300','--repeat',3)['outputs'][0])
    rendered=samples(loop)
    assert rendered==x[2400:14400]*3
    manifest=json.loads((loop/'loop.json').read_text())
    assert manifest['loopEndExclusive']==12000 and manifest['loopStartFrame']==0
    assert (loop/'play.html').exists() and (loop/'Song.mp3').stat().st_size>1000
    print('PASS loop: repeated PCM, frame markers, browser player and MP3')
    # CBR command-line override and project default must affect the real bitstream.
    cbr=Path(cli('export',file,'--formats','mp3','--mp3-bitrate',128)['outputs'][0])
    probe_result=json.loads(subprocess.check_output([
        'ffprobe','-v','error','-show_entries','stream=bit_rate','-of','json',str(cbr/'Song.mp3')]))
    assert abs(int(probe_result['streams'][0]['bit_rate'])-128000)<1500,probe_result
    assert json.loads((cbr/'manifest.json').read_text())['mp3BitrateKbps']==128
    for args in [('--mp3-bitrate','31'),('--mp3-bitrate','128','--mp3-vbr','2'),('--mp3-vbr','10')]:
        cli('export',file,'--formats','mp3',*args,status=2)
    for quality in (0,2,5,9):
        vbr=Path(cli('export',file,'--formats','mp3','--mp3-vbr',quality)['outputs'][0])
        m=json.loads((vbr/'manifest.json').read_text())
        assert m['mp3Mode']=='vbr' and m['mp3VbrQuality']==quality,(quality,m)
        assert (vbr/'Song.mp3').stat().st_size>1000
    project=json.loads(file.read_text())
    project['exportSettings']['mp3Kbps']=96
    save(project)
    default=Path(cli('export',file,'--formats','mp3')['outputs'][0])
    assert json.loads((default/'manifest.json').read_text())['mp3BitrateKbps']==96
    print('PASS MP3 CBR rates, VBR quality options, validation and project setting')
with TemporaryDirectory(prefix='音源 test ') as tmp:
    file=Path(tmp)/'expression'/'project.json'
    file.parent.mkdir()
    expression()
    file=Path(tmp)/'project.json'
    diagnostics()
    stress()
    file=Path(tmp)/'edit'/'project.json'
    file.parent.mkdir()
    editing()
    file=Path(tmp)/'faults'/'project.json'
    file.parent.mkdir()
    faults()
    file=Path(tmp)/'workflow'/'project.json'
    file.parent.mkdir()
    workflow()
