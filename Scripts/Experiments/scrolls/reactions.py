"""用目录中声明的实际结果核对回声，不把挪动、牵回和拦截混为一谈。"""
from pathlib import Path
import sys,re
import reprise as p
def gaps(source,catalog):
    for f in sorted(source.glob('SchoolGestures.*.cs')):
        for spec in re.findall(r'\bart\("([^"]+)",(.*?)\);',f.read_text(),re.S):
            name,params=spec
            if 'K.' not in params:continue
            row=catalog.get('v4.'+name)
            if row is None:yield f,name,'?',None,None;continue
            terms=set(re.findall(r'K\.(\w+)',params))
            actions=set(t for x in row.get('receipts',[])for t in x['give'].split(', '))
            actions.update(row.get('observed','').split(', '))
            if row.get('barrier',0)or any(r['on']=='Intercepted'for r in row.get('receipts',[])):actions.add('Intercepted')
            if terms.isdisjoint(actions):yield f,name,terms,actions,row.get('body')
if __name__=='__main__':
    for f,n,terms,actions,b in gaps(Path(sys.argv[1]),p.catalog()['originals']):
        print(f.name.split('.')[1],n,','.join(terms),' -> ',','.join(sorted(actions-{'TileBatch','Damage','Blocked'})),b)
