"""六脉已有的 65 门原式保留上轮原片。另对同门的 24 层进阶和 12 条旁支使用本次演武的同一河湾。"""
import sys
import reprise as p
import audit,framing
old=p.shoot.schools
def enable():
    for k in old:
        p.book[k]=next(i for i,x in p.books.items() if k in x.split())
    framing.chapters.update(dict(sword=(8.83,1.93),body=(7.63,1.84),strings=(12.91,.63),
        stones=(9.93,1.87),crimson=(8.91,1.38),maw=(9.47,1.55)))
def entries(kind,keys=()):
    for k in (keys or old):
        n=len(p.reference()['volumes'][k]['lessons'])
        yield '-'.join([kind,k,*map(str,range(n,n+6))])
def missing(kind,keys=()):
    enable()
    table=p.archive() if kind=='pre'else p.catalog()
    seen,bad=audit.load()
    for k in keys or old:
        spec=table['volumes'][k]
        for j,f in enumerate(spec['forms'],len(spec['lessons'])):
            t=max(2,f['level']) if f['extra'] else f['level']
            row=seen.get((kind,k,j,t,''))
            if not row or row[1]['id']!=f['id']:yield '-'.join((kind,k,str(j)))
def perform():
    enable()
    todo,kind,*keys=sys.argv[1:]
    queue=list(entries(kind,keys) if todo=='take' else missing(kind,keys))
    print('六脉进阶及旁支',kind, len(queue),'组',*queue[:6])
    if todo in ('take','fix'):p.run(queue)
if __name__=='__main__':perform()
