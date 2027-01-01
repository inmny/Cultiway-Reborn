"""同一份地形与人员在两个版本各自学成。计时不录屏，录像不计时，逐笔复核单列。"""
import sys,json,statistics
from pathlib import Path
import side_by_side as viewer
import film as footage
from findings import export,delivery,p

rooms={'solo-1':'单人御剑','metal-24':'二十四人同门齐发','choir-24':'八道齐出 · 二十四人','choir-64':'八道齐出 · 六十四人'}

def read(tag):
    path=p.out/('pressure-'+tag)/'pressure.json'
    r=json.loads(path.read_text());m=r['tested']
    assert not (m['mismatch']or m['orphan']or m['pending']or m['remains']) and m['buffers']<=128 and m['strokes']>0,tag
    assert m['total']==len(r['results']) and all(q['ended'] and q['fired']>0 for q in r['results'])
    assert not m['lanes']or m['compared']>0
    return path.parent,m,r['results'],r['measures']

def film(version,group):
    d,m,events,data=read(version+'-'+group+'-0-0-common-film')
    assert footage.available(d,0,m['frameNo']),d
    recorded=json.loads((d/'footage.json').read_text())['frames']if footage.streamed(d)else len(list(d.glob('*.jpg')))
    assert recorded==m['frameNo'],d
    caption=f"出手 {m['totalReleased']} 次  ·  合计实伤 {m['loss']}"
    k=group.replace('-','_')
    row=dict(id=k,title=rooms[group],start=0,frameNo=m['frameNo'],tier=4,camera=12.72,rise=1.22,
      elapsed=m['end'],net=m['fees'],marks=[],ended=True,receipt='pressure.json')
    print(version,group,'工作量',m['totalReleased'],'命中',m['hits'],'总伤',m['loss'],'笔画峰值',m['peakBrush'])
    return (d,row,caption,m,events)

def movies(old,new):
    for group,title in rooms.items():
        if group=='solo-1':continue
        d,l,cap,b,base=film(old,group)
        f,r,note,a,after=film(new,group)
        assert b['board']==a['board']and b['total']==a['total']and b['mix']==a['mix']
        assert [t['code']for t in base]==[t['code']for t in after]
        viewer.comparison('pressure_'+group.replace('-','_'),title,'化神 · 同一场地与所学','obstacles',
            [(d,l,'重制前',cap),(f,r,'本轮实录',note)])

def summary(entries):
    def pct(data,p):
        return round(data[round((len(data)-1)*p)],3)
    a=sorted(r['total'] for r in entries)
    b=sorted(r['ink'] for r in entries)
    return [len(a),*(pct(data,p)for data in (a,b)for p in (.5,.95,1.))]

def record(label,key,m,frames):
    n=m['lanes']
    return [label,rooms[key],m['total'],m['enrolled'],n or '游戏调度',len(m['threads'])if n else '',
       m['totalReleased'],m['hits'],round(m['fees'],2),m['loss'],round(m['tail'],3),
       *summary(frames),m['peakBrush'],m['compared'],m['bytes'],m['buffers'],m['orphan'],m['pending'],m['remains'],m.get('overlap') or '',sum(v.get('collections',0)for v in frames)]

labels='批次 场次 发起人数 汇总人口 并发上限 实际参与线程数 出手次数 伤害回执 起手总耗 总损血 最后活动时刻秒 有效计时帧 战场中位毫秒 战场95分位毫秒 战场最慢毫秒 其中画笔中位毫秒 画笔95分位毫秒 画笔最慢毫秒 单拍笔画峰值 逐笔复核样本 退场存档字节 留用画笔缓冲 残留施放 未交画稿 残留法域 同时采样峰值 有效时段内存回收次数'
def parity(prefix,sizes=()):
    entries=[];who=[]
    for n in (sizes or ['24']):
        series=None
        for limit,cohort in [(0,0),(1,0),(4,0),(8,0),(0,100000000)]:
            key=f'choir-{n}'
            d,m,events,frames=read(f'{prefix}-{key}-{limit}-{cohort}')
            if not series:series=(m['board'],events)
            assert (m['board'],events)==series,d
            assert m['enrolled']==cohort
            if limit and 'overlap'in m:
                assert 0<m['overlap']<=limit and len(m['pool'])==len(m['threads'])
                if limit>1:
                    assert m['overlap']>1 and any('Simulation Worker' in name for name in m['pool'].values()),d
                for ident,name in m['pool'].items():
                    who.append([rooms[key],limit,m['overlap'],ident,name or '主线程',m['compared']])
            row=record('分段逐笔复核' if limit else '游戏调度',key,m,frames)
            entries.append(row)
            print(key,limit,cohort,'发招、伤害回执、初耗、总损血',*row[6:10],'同时采样',m.get('overlap')or '无额外取样')
    export('同场并行与汇总人口',labels,entries)
    if who:export('画笔分工记录','场次 同时参与上限 同拍重叠峰值 线程编号 线程名称 本轮复核样本',who)
def profile(old,new,total,intermediate=None):
    versions=[(old,'重制前'),(new,'本轮')]
    if intermediate:versions.insert(1,(intermediate,'画稿重制后 · 复用优化前'))
    entries=[];rollup=[];samples=[];all_data=[]
    for key in rooms:
        first=None
        for name,label in versions:
            series=[]
            for j in range(total):
                d,m,result,frames=read(f'{name}{j}-{key}-0-0-common')
                assert not m['frameNo']and not m['lanes']and not m['enrolled']
                inputs=(m['board'],[r['code']for r in result],m['total'],m['fees'],m['totalReleased'])
                if first is None:first=inputs;reference=result
                # 有优化前的对照时逐人核对，不把改了命中或消耗的工作量列为同次提速。
                if intermediate:assert result==reference,(key,label,j,'实际施放与结算不同')
                if first!=inputs:print('两版工作量有差异',key,d,first[2:],inputs[2:])
                assert first[:3]==inputs[:3]
                code=label+' '+str(j+1)
                item=record(code,key,m,frames)
                entries.append(item)
                series.append(item)
                all_data.append(dict(run=code,group=key,board=m['board'],result=result))
                for frame in frames:
                    samples.append([code,rooms[key],*[frame[t]for t in ('step','t','active','total','ink','samples','marks','skipped')],frame.get('collections','')])
            middle=[statistics.median(s[i]for s in series)for i in range(6,19)]
            rollup.append([label,rooms[key],*middle])
            print(label,rooms[key],*middle)
    export('密集同场实测',labels,entries)
    export('各轮中位数','批次 场次 '+' '.join(labels.split()[6:19]),rollup)
    export('每帧时间','批次 场次 逻辑帧 所在世界秒 活跃施放 战场毫秒 其中画笔毫秒 画稿数 笔画数 减去的纹饰 本拍内存回收次数',samples)
    (delivery/'成组施放结果.json').write_text(json.dumps(all_data,ensure_ascii=False,indent=1))

if __name__=='__main__':
    action,*args=sys.argv[1:]
    if action=='render':movies(*args)
    elif action=='parity':parity(args[0],args[1:])
    elif action=='profile':profile(*args[:2],int(args[2]),*args[3:])
    else:raise ValueError(action)
