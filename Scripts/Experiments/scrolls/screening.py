"""从实际交付的目录核对文件、每段帧数、清晰版与便携版以及跨卷跳转。"""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from fractions import Fraction
import argparse,json,subprocess

def catalog(dir):
    page=(dir/'index.html').read_text()
    return json.loads(page.split('\nconst db=',1)[1].split(';\n',1)[0])

def index(data,preview=False):
    records={v['key']:v for v in data['entries']}
    assert len(records)==len(data['entries'])
    other={v['key']:v for v in data.get('refs',[])}
    known=set(records)|set(other)
    assert len(known)==len(records)+len(other)
    if not preview:
        for v in other.values():
            assert data['library'][v['collection']]['url'],v['collection']
    movies={}
    refs=0
    lookup={**other,**records}
    for key,r in lookup.items():
        if not r.get('demonstration'):continue
        match,ms,side=r['demonstration']
        if preview and match not in lookup:continue
        entry=lookup[match]
        assert not entry.get('prior') and entry['group']=='斗法'and side in (0,1)
        if match in records:
            assert not entry.get('places') and 0<=ms<entry['clips']['duel']['frames']*50
            assert any(t==ms and owner==side and name in entry['team'][side]['used']
                       for t,owner,name in entry['story']),(key,match,ms)
        else:
            assert 0<=ms<entry['duration']*50
        refs+=1
    for key,r in records.items():
        tests=[r.get('parent'),*[s.get('page')for s in r.get('steps',[])],*r.get('related',[]),
               *r.get('duels',{}),*r.get('seen',{})]
        for link in tests:
            if not link:continue
            if not preview:assert link in known,(key,link)
            refs+=1
        for time,name in r.get('landmarks',[]):
            assert name and 0<=time<r['clips']['duel']['frames']*50
        for mode,v in r['clips'].items():
            assert v['mode']==mode and v['frames']>0
            for cap in v.get('parts',[]):
                k=cap['entry'];form=cap['mode']
                if not preview:
                    if k in records:assert form in records[k]['clips'],k
                    else:assert k in other and form in other[k]['movies'],k
                assert 0<=cap['at']<cap['stop']<=v['frames']*50
                refs+=1
            for subject in v['actors']:
                assert subject['stop']<=v['frames'],(v['file'],subject)
                for t,label in subject['events']:
                    assert t>=0 and t<=v['frames']*50+1,(v['file'],t,label,v['frames'])
            for k,at in r.get('duels',{}).items():
                if k in records:
                    assert records[k]['seen'][key]==at and 0<=at<records[k]['clips']['duel']['frames']*50+1
            movies[key,mode]=v
    print('目录',len(records),'跨卷',len(other),'影片',len(movies),'关联',refs)
    return movies

def check(path,v,proxy,decode):
    trace=['ffprobe','-v','error','-count_packets','-select_streams','v:0','-show_entries',
        'stream=codec_name,width,height,avg_frame_rate,nb_frames,nb_read_packets','-of','json',str(path)]
    record=json.loads(subprocess.check_output(trace))
    stream,=record['streams']
    if int(stream['nb_frames'])!=v['frames']or int(stream['nb_read_packets'])!=v['frames']:raise ValueError(str(stream))
    if stream['codec_name']!='h264'or Fraction(stream['avg_frame_rate'])!=20:raise ValueError(str(stream))
    w,h=stream['width'],stream['height']
    x,y=v['size']
    if not proxy and [w,h]!=[x,y] or proxy and abs(y*w/x-h)>1.1:raise ValueError(str((w,h,x,y)))
    if decode:subprocess.run(['ffmpeg','-nostdin','-v','error','-xerror','-threads','1','-i',str(path),'-an','-f','null','-'],check=True)
    return [w,h,path.stat().st_size]
def verify(a,refs):
    import findings
    def take(q):
        k,m=q;v=refs[q];f=v['file']
        try:
            report=check(a.folder/f,v,False,a.decode)
            small=check(a.portable/f,v,True,a.decode)if a.portable else ['','','']
            return [k,m,f,v['frames'],v['frames']/20,*report,*small]
        except Exception as e:
            print('未通过',f,str(e))
    expected={v['file']for v in refs.values()}
    assert len(expected)==len(refs)
    if not a.preview:
        extra={str(f.relative_to(a.folder))for f in a.folder.rglob('*.mp4')}-expected
        if extra:raise ValueError(('目录之外',len(extra),sorted(extra)[:10]))
    with ThreadPoolExecutor(max_workers=a.workers)as pool:
        rows=list(pool.map(take,refs))
    assert all(rows),rows.count(None)
    print('帧',sum(r[3]for r in rows),'原片字节',sum(r[7]for r in rows),'便携字节',sum(r[-1]or 0 for r in rows))
    if not a.preview:
        findings.export('影片与分辨率','索引 入口 文件 帧数 片长秒 原片宽 原片高 原片字节 便携宽 便携高 便携字节',rows)


def gathered(a,full):
    seen={}
    pages={}
    xrefs=[]
    for path in a.books:
        local=catalog(path)
        names=index(local,a.preview)
        content=json.loads((path/'inventory.json').read_text())
        assert set(content)=={r['file']for r in names.values()}
        size=sum(Path(location).stat().st_size for location in content.values())
        assert len(content)<=255 and size+(path/'index.html').stat().st_size<2**30
        section=local['current']
        pages[section]=set(r['key']for r in local['entries'])
        xrefs+=local.get('refs',[])
        for k,v in names.items():
            assert k not in seen and v['frames']==full[k]['frames']
            seen[k]=section
            with Path(content[v['file']]).open('rb') as reader:
                reader.seek(v.get('offset',0))
                n=v.get('bytes',-1)
                other=a.portable/full[k]['file']
                if n!=-1:assert n==other.stat().st_size
                with other.open('rb')as origin:
                    while n:
                        amount=2**18 if n<0 else min(2**18,n)
                        piece=origin.read(amount)
                        assert reader.read(amount)==piece,(other,v['file'])
                        if not piece:break
                        n-=len(piece)
                    assert not origin.read(1)
        print(section,'片段和原文件一致',len(names),round(size/2**20,2),'MiB')
    if not a.preview:
        assert seen.keys()==full.keys()
        for item in xrefs:
            assert item['key']in pages[item['collection']]
            for mode in item['movies']:assert seen[item['key'],mode]==item['collection']

def main():
    import reel
    cli=argparse.ArgumentParser()
    cli.add_argument('--folder',type=Path,default=reel.delivery)
    cli.add_argument('--portable',type=Path)
    cli.add_argument('--decode',action='store_true')
    cli.add_argument('--preview',action='store_true')
    cli.add_argument('--workers',type=int,default=4)
    cli.add_argument('--books',type=Path,nargs='+')
    a=cli.parse_args()
    refs=index(catalog(a.folder),a.preview)
    if not a.books:verify(a,refs)
    else:
        assert a.portable
        gathered(a,refs)
if __name__=='__main__':main()
