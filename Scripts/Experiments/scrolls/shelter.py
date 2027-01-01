"""灵屏、急障、冰屏和水帘。在第一击之后存档，余下两支来剑靠自己的实际轨迹决定结果。"""
import json,sys
import fracture,side_by_side,findings
p=fracture.p
cases='water_veil ice_screen wind_curtain spirit_screen'.split()
def script(tag):
    _,basis=tag.split('-')
    raw=fracture.script('fracture-bramble_grove')
    return raw[:raw.index('var waller=Adept')].replace('v4.bramble_grove','v4.'+basis)+(p.here/'shelter.inc').read_text()
def report(keys,deliver):
    rows=[];video=[]
    for key in keys or cases:
        tag='split-'+key
        head=json.loads((p.out/tag/'bar.json').read_text())
        print(key,head['ready'],head['full'],head['left'],round(head['savedAt'],4))
        if not head['ready']:
            if deliver:raise ValueError('没有半途挡面 '+key)
            continue
        pair=[]
        for i in (0,1):
            d,r=side_by_side.read(tag,i)
            pair.append(r)
            blocks=sum(e['block']for e in r['outcomes'])
            paid=sum(e['hurt']for e in r['outcomes'])
            row=[r['title'],r['reload'],r['coverNo'],round(r['savedAt'],4),r['full'],r['left'],r['hold'],
                r['age'],r['again'],r['previousHealth'],r['health'],r['force'],r['cost'],blocks,paid,r['loss'],round(r['stopped'],4)]
            rows.append(row)
            print(row)
            r['extraEvents']=[[r['savedAt'],'读回挡面' if i else '同一存点']]
            caption=r['title']+(' · 读回'if i else' · 现场')
            video.append((d,r,caption,f"余力 {r['hold']:.1f} · 续挡 {blocks} 次"))
        if deliver:
            a,b=pair
            assert a['sides']==b['sides'] and all(v['opposed'] for v in a['sides'])
            assert a['loss']==b['loss'] and abs(a['stopped']-b['stopped'])<.063
            for r in pair:
                assert r['ended'] and 0<r['left']<r['full'] and r['left']==r['hold']and r['age']==r['again']
                assert abs(r['force']-r['cost'])<.01 and r['previousHealth']==r['health']
            for a1,b1 in zip(a['outcomes'],b['outcomes']):
                for field in ('Id','hurt','block'):assert a1[field]==b1[field],(a1,b1)
                assert b1['release']==0
    if deliver and not keys:
        findings.export('半途挡力','挡面 读回 出手号 保存秒 初始 挡后余力 读回余力 已持续秒 读回已持续秒 存前气血 读回气血 存前灵力 读回灵力 后续被挡次数 后续两击实伤 总损血 收势秒',rows)
        side_by_side.comparison('covered','第三剑能否穿过去','金丹 · 第一剑挡实后保存','obstacles',video)
if __name__=='__main__':
    mode,*names=sys.argv[1:]
    if mode=='take':
        p.record.script=script
        p.run('split-'+k for k in names or cases)
    elif mode in ('report','render'):report(names,mode=='render')
