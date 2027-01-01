"""同一行四个脚点。术升阶时，外沿变远也会让内沿以里的行人躲过去。"""
import json,sys
import appendix,side_by_side,reel,findings
p=appendix.p
def shots():
    book=reel.collect();code='v4.flame_ring'
    for i,title in enumerate(reel.level_names('fire')):
        yield title,book['post'][code]if i==2 else book['ranks'][code,i],False
    for w in p.variants(p.catalog()['originals'][code]):
        yield reel.word(w),book['words'][code,2,','.join(w)],False
    yield '金丹 · 隔铁墙',side_by_side.read('cinders-iron'),True
def report(write):
    pieces=[];rows=[];feet=None
    for i,(label,(d,t),blocked)in enumerate(shots()):
        assert t['releasedControl']and len(t['recipientIds'])==4
        width=t['fireWidth'];a=2.65*width;b=3.65*width
        where=t['lastFeet']
        def tally(kind):
            return [sum(e['target']==j and e['action'].startswith('V4 '+kind+' ·') for e in t['marks']) for j in t['recipientIds']]
        actual=tally('Damage');walls=tally('Obstacle');predicted=[int(a<=z<=b)for z in where]
        print(label,d.name,round(a,3),round(b,3),where,predicted,actual,walls)
        if not write:continue
        if feet is None:feet=where
        assert len(where)==4 and all(abs(a-b)<.016 and abs(b-c)<.016 for a,b,c in zip(where,feet,t['firstFeet']))
        assert actual==([0]*4 if blocked else predicted)
        assert walls==(predicted if blocked else [0]*4)
        assert sum(predicted)>0
        note=('隔墙 · 'if blocked else '')+'各人实伤次数 '+' / '.join(map(str,actual))
        rows.append([label,round(a,3),round(b,3),*map(lambda z:round(z,3),where),*actual,sum(walls),t['loss'],d.name])
        if i in (2,7):pieces.append((d,t,'中途立墙'if blocked else'一路平地',note))
    if write:
        findings.export('焰环内外沿','条件 内沿格 外沿格 甲距 乙距 丙距 丁距 甲受伤次数 乙受伤次数 丙受伤次数 丁受伤次数 隔墙数 总实伤 试场',rows)
        side_by_side.comparison('fire_toes','焰环 · 脚下差一线','金丹 · 同一行四人','obstacles',pieces)
if __name__=='__main__':
    if 'take'in sys.argv:
        p.record.script=lambda x:appendix.testbed('post-tile-29-iron');p.run(['cinders-iron'])
    else:report('render'in sys.argv)
