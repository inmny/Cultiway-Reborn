"""用上一遍的实际画幅选近镜或远镜，法术编号只用于这次试演的清单。"""
from pathlib import Path
import json,sys
a=Path('Scripts/Experiments/atlas')
b=Path('artifacts/atlas')
key=sys.argv[1] if len(sys.argv)>1 else 'fixed'
data=json.loads((b/key/'stats.json').read_text())
hits={r['i'] for r in data if r['clip']}
small=set() if key=='resized' else {r['i']for r in data if r['area']<120}-hits
s=(a/'header.inc').read_text()+(a/'record.inc').read_text()
s=s.replace('__LO__','0').replace('__HI__',str(len(json.loads((b/'manifest.json').read_text())))).replace('"atlas"','"far"')
s=s.replace('int i=-1;', 'int i=-1;var include=new HashSet<int>{'+','.join(map(str,sorted(hits|small)))+'};var close=new HashSet<int>{'+','.join(map(str,sorted(small)))+'};')
s=s.replace('if(i<lo||i>=hi)','if(i<lo||i>=hi||!include.Contains(i))')
s=s.replace('fixedView??=(Rect)Read(session,"View");','''var v=(Rect)Read(session,"View");
    var span=v.size*(close.Contains(i) ? .25f : 2.4f);
    fixedView??=new Rect(v.center-span*.5f,span);''')
print(s)
