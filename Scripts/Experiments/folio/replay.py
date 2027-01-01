"""完整斗法原速回放。原始画面全部保留，生命和招名只显示在上下留白内。"""
import csv,json,subprocess,sys
from pathlib import Path
from films import folder,root,out,read,overview,titles
from arms import index
dest=folder/'fights'
dest.mkdir(exist_ok=True)
def atlas():
    labels={'combat.flight':'御空'}
    for f in (root/'Locales/skills.csv',root/'Locales/ui.csv',root/'Locales/basic_spells/skill_v4.csv'):
        for row in csv.reader(f.open(encoding='utf-8-sig')):
            if len(row)>1 and row[0].startswith('Cultiway.'):labels[row[0]]=row[1]
    cat=index(folder)
    labels.update({code:rec['title'] for code,rec in cat['originals'].items()})
    for book in cat['volumes'].values():
        for ref in book.get('forms',[]):
            if ref.get('id'):labels[ref['id']]=ref['title']
        for ref in book.get('joins',[]):labels[ref['key']]=ref['link']
    return labels

def clock(seconds):
    n=round(seconds*100)
    return f"0:{n//6000:02d}:{n//100%60:02d}.{n%100:02d}"

def ink(value):return value[4:6]+value[2:4]+value[:2]

class Signs:
    def __init__(self):
        self.s=['''[Script Info]
Title: 诸天万法
ScriptType: v4.00+
PlayResX: 1280
PlayResY: 900
ScaledBorderAndShadow: yes
WrapStyle: 2

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Body,Noto Sans CJK SC,25,&H00F4F1E7,&H008CD8AA,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,0,0,7,0,0,0,1
Style: Head,Noto Serif CJK SC,43,&H00F4F1E7,&H008CD8AA,&H00000000,&H00000000,-1,0,0,0,100,100,1,0,1,0,0,7,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text''']
    def line(self,layer,start,end,style,content):
        if end>start:self.s.append(f"Dialogue: {layer},{clock(start)},{clock(end)},{style},,0,0,0,,{content}")
    def text(self,x,y,start,end,content,size,color,align=7,style='Body'):
        visible=str(content).replace('{','（').replace('}','）').replace('\\','／')
        self.line(3,start,end,style,r'{\an%d\pos(%d,%d)\fs%d\1c&H%s&}'%(align,x,y,size,ink(color))+visible)
    def bar(self,x,y,start,end,w,h,color,layer=1):
        if w<=0:return
        self.line(layer,start,end,'Body',r'{\an7\pos(%d,%d)\1c&H%s&\p1}m 0 0 l %d 0 %d %d 0 %d{\p0}'%(x,y,ink(color),w,w,h,h))

def compile_take(tag,names,*,disengaged=False,truce=False):
    src=folder/tag
    d=read(src/'duel.json')
    fps=d['fps']
    count=len(d['sample'])
    assert count==d['frameNo'] and count>2,tag
    assert not (disengaged and truce)
    if truce:
        assert not d['fallen'] and 12<d['elapsed']<105 and d['actions']
        assert max(e['t']for e in d['actions']+d['weapon'])<d['elapsed']-12
    elif disengaged:
        # 只有在实际行动后双方脱离十二秒，采集器才会提前结束。超时和死亡不能冒充退走。
        assert not d['fallen'] and 12<d['elapsed']<105 and d['actions']
        assert max(e['t']for e in d['actions'])<d['elapsed']-8
    else:assert d['fallen'],tag
    assert (src/f"{count-1:05d}.jpg").exists() and (src/'00000.jpg').exists()
    end=count/fps
    assert abs(end-d['elapsed'])<.18 and d['sample'][0]['t']<.15
    fighters=d['learned']
    a,b=[overview()[h['school']][1]for h in fighters]
    level=titles(d['stage'])[d['tier']]
    last=d['sample'][-1]
    if truce:
        assert last['left']>0 and last['right']>0 and (last['ax']-last['bx'])**2+(last['ay']-last['by'])**2<=144
        level+=' · 停手'
    elif disengaged:
        assert last['left']>0 and last['right']>0 and (last['ax']-last['bx'])**2+(last['ay']-last['by'])**2>144
        level+=' · 脱战'
    else:assert last['left']<=0 or last['right']<=0
    names={**names,**d['titleByKey']}
    result={}
    for event in d['actions']+d['weapon']:
        key=event.get('Definition') or event['AbilityId']
        if not key:continue
        title=names.get(key)
        if not title or title.startswith(('Cultiway.','v4.')):continue
        t=event['t']
        if t>=end:continue
        side=int(event['actor']==d['right'])
        # 原术与其飞行实例同拍时只题一次，跨拍重放仍保留原始记录。
        stamp=round(t*10)
        priority=2 if key.startswith('v4.') else 0 if key=='combat.flight' else 1
        if (side,stamp) in result and result[side,stamp][0]>=priority:continue
        result[side,stamp]=(priority,dict(t=round(t,3),side=side,name=title,key=key))
    lines=[r[1]for r in sorted(result.values(),key=lambda pair:pair[1]['t'])]
    signs=Signs()
    signs.text(640,15,0,end,'诸 天 万 法',20,'a6c1ba',8)
    signs.text(640,42,0,end,level,30,'ffdfaa',8,'Head')
    signs.text(640,849,0,end,'自 主 斗 法',21,'b7c9bf',8)
    for side,(name,col,identity) in enumerate(((a,'83dcca','left'),(b,'f1a17c','right'))):
        align=9 if side else 7
        xx=1247 if side else 33
        signs.text(xx,13,0,end,name,39,'fff1d4',align,'Head')
        signs.text(792 if side else 488,24,0,end,'乙   右起' if side else '左起   甲',22,col,7 if side else 9)
        signs.bar(792 if side else 32,78,0,end,456,8,'344747')
        base=d['sample'][0][identity]
        points=[]
        for n,s in enumerate(d['sample']):
            hp=s[identity]
            if not points or points[-1][1]!=hp:points.append((n/fps,hp))
        for j,(t,hp) in enumerate(points):
            until=points[j+1][0]if j+1<len(points)else end
            length=round(456*max(0,min(hp/base,1)))
            signs.bar(1248-length if side else 32,78,t,until,length,8,col,2)
            signs.text(906 if side else 374,20,t,until,str(hp),34,'efeadb',7 if side else 9)
        spells=[s for s in lines if s['side']==side]
        spans=[]
        for mark in spells:
            start=mark['t']
            if spans and start-spans[-1]['t']<.18:
                if mark['key'].startswith('v4.'):spans[-1]=mark
            else:spans.append(mark)
        for i,evt in enumerate(spans):
            finish=min(end,evt['t']+1.64,spans[i+1]['t']if i+1<len(spans)else end)
            signs.text(xx,837,evt['t'],finish,evt['name'],36,col,align)
    title=a+' · '+b
    ident=tag.replace('.','_')
    note=dest/(ident+'.ass');note.write_text('\n'.join(signs.s)+'\n',encoding='utf-8-sig')
    movie=dest/(ident+'.mp4')
    args=['ffmpeg','-hide_banner','-loglevel','error','-y','-threads','2','-filter_threads','3','-framerate',str(fps),
          '-start_number','0','-i',str(src/'%05d.jpg'),'-frames:v',str(count),
          '-vf',f'scale=1280:720:flags=lanczos,setsar=1,pad=1280:900:0:104:color=0x102124,ass={note.name}',
          '-preset','veryfast','-crf','16','-threads','4','-pix_fmt','yuv420p','-c:v','libx264','-movflags','+faststart',str(movie)]
    subprocess.run(args,cwd=dest,check=True)
    frames=int(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=nb_frames','-of','csv=p=0',str(movie)]))
    assert frames==count
    record=dest/(ident+'.json')
    record.write_text(json.dumps(dict(**d,facts=read(src/'events.json')),ensure_ascii=False,separators=(',',':')))
    return dict(left=a,right=b,title=title,level=level,first=[h['school']for h in fighters],events=lines,
        video=movie.name,proof=record.name,frames=frames,duration=end,health=[fighters[0]['health'],fighters[1]['health']],seed=d['seed'])

def render(tags):
    lookup=atlas()
    for t in tags:
        record=compile_take(t,lookup)
        print(record['title'],record['duration'],len(record['events']),flush=True)
        (dest/(t+'.cut')).write_text(json.dumps(record,ensure_ascii=False))

if __name__=='__main__':render(sys.argv[1:])
