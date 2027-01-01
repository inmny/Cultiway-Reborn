"""把每卷的录像与实机记录列在同一页。曲线和功效均来自正式资料与拍摄时的结果。"""
import csv,json,sys
from films import out,read,folder,overview,changes,titles
from pathlib import Path
here=Path(__file__).resolve().parent
names={3:'仙道',31:'仙道',4:'魔道上',5:'魔道下',6:'琴棋书画与人间悟道',7:'丹医器符阵傀',8:'山泽与饮食',9:'天机与营生',10:'妖修',11:'魔法',12:'骑士'}
modes={'basis':'同门原术','tier':'五境同观','upper':'高阶五境','mix':'同境异法','forms':'旁支合参'}
results={'Damage':'伤敌','Healed':'回血','ResourceDrained':'支取','StatusApplied':'状态生效','StatusCleared':'驱散','Pulled':'牵引','Arrived':'抵达','ResourceRestored':'回补','接续受理':'接续','TileChanged':'地块改变','Repaired':'修复或落笔','Intercepted':'拦截','Grown':'生长','Ignited':'点燃','Split':'分化','Reflected':'反射','Braked':'制动','Blocked':'受阻'}
def collect(keys):
    from arms import index,melee
    from plan import compare
    src=index(folder)
    planned={r['school']:r for r in compare(src)}
    catalog={}
    assets={}
    for k,(stage,label) in overview().items():
        if stage not in keys:continue
        shelf={}
        aliases={key:name for name,_,key in planned[k]['requests']}
        v=src['volumes'][k]
        for mode,heading in modes.items():
            p=out/(k+'-'+mode+'.json')
            if not p.exists():continue
            row=read(p)
            vid=row['video']
            assets[vid]=str(out/vid)
            assets[p.name]=str(p)
            entries=[]
            if mode in ('tier','upper') or (mode=='basis' and len(row['clips'])==8):entries.append(None)
            for j,clip in enumerate(row['clips']):
                events=[]
                if clip.get('accepted'):
                    if clip.get('guard',0)>0:events.append('挡实')
                    if clip.get('loss',0)>0:events.append('伤敌')
                    if clip.get('furthest',0)>.36:events.append('移步')
                    if clip.get('contacts',0)>0:events.append('触及')
                    if clip.get('ended'):events.append('归还')
                for e in clip['marks']:
                    code=e['action'].replace('V4 ','').split(' · ')[0]
                    if code in results and results[code] not in events:events.append(results[code])
                title=clip['title']
                if mode in ('tier','upper'):title=titles(stage)[clip['tier']]+' · '+title
                if mode=='mix':title=clip.get('caption',clip['title'])
                notes=src['originals'][clip['basis']]
                entries.append(dict(ask=aliases.get(clip['basis'],''),name=title,origin=notes['title'],id=clip['basis'],events=events,desc=notes['note'] if mode=='basis' and not notes['note'].lower().startswith('cultiway') else '',
                                    sec=round((clip['frameNo']-clip['start'])/20,2)))
            shelf[mode]=dict(title='入门五境' if mode=='tier' and stage in (11,12) else heading,video=vid,proof=p.name,items=entries,cols=row.get("cols",2 if len(entries)==2 else 3))
        if shelf:
            catalog[k]=dict(original=planned[k]['who'],weapon=k in melee,stage=3 if stage==31 else stage,section=names[stage],name=label,great=row['great'],shelf=shelf)
    study=folder/'growth.csv'
    if study.exists() and len(keys)>5:
        grouped={(book['stage'],book['name']):key for key,book in catalog.items()}
        with study.open(encoding='utf-8-sig') as stream:
            rows=csv.reader(stream)
            next(rows)
            for number,name,grade,initial,*counts,spells in rows:
                key=grouped.get((int(number),name))
                if not key:continue
                chapter=catalog[key]
                titlesByCell=[cell['origin'] if cell else ''for cell in chapter['shelf']['basis']['items']]
                cells=[titlesByCell.index(label) for label in spells.split('、')]
                assert len(cells)==int(counts[-1]) and int(initial)==0
                chapter.setdefault('history',[]).append(dict(tier=grade,months=[initial,*counts],cells=cells))
        for key,book in catalog.items():
            if book.get('history'):
                book['history'].sort(key=lambda sample:titles(book['stage']).index(sample['tier']))
        assets['growth.csv']=str(study)
    return catalog,assets

def build(title,keys):
    catalog,assets=collect(keys)
    pack=folder/('library' if len(keys)>5 else 'reel-'+str(min(keys)))
    pack.mkdir(exist_ok=True)
    if len(keys)>5:
        from packs import assemble
        assemble(pack,assets,catalog)
    info=json.dumps(catalog,ensure_ascii=False,separators=(',',':')).replace('</','<\\/')
    html=(here/'folio.template').read_text().replace('__STORY__',info).replace('__TITLE__',title)
    if len(keys)>5:
        from continuous import link
        assets["index.csv"]=str(folder/"index.csv")
        continuous=link(assets,'tiers.mp4','各境同观')+link(assets,'affixes.mp4','同境六变')
        html=html.replace('<nav class="chapters"', '<div class="meta" id="lead"><span>规划 429 项  ·  收录 677 项原术和战技  ·  308 部同机位录像</span>'+continuous+'<a download="诸天万法对照.csv" href="index.csv">下载规划与招名对照 ↗</a></div><nav class="chapters"')
    pack.mkdir(exist_ok=True)
    (pack/'index.html').write_text(html)
    data={'file_path':str(pack/'index.html'),'files':assets,'label':title,'icon':'🎞️'}
    (pack/'upload.json').write_text(json.dumps(data,ensure_ascii=False))
    print(sum(Path(f).stat().st_size for f in assets.values())//(1024*1024),'MiB',len(catalog),'门',sum(len(v['shelf']) for v in catalog.values()),'部')
if __name__=='__main__':build(sys.argv[1],set(int(arg) for arg in sys.argv[2:]))
