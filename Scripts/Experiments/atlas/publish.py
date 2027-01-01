"""生成可搜索的法术图册与逐门检查结果。"""
from pathlib import Path
import json, re, subprocess
a=Path('Scripts/Experiments/atlas')
b=Path('artifacts/atlas')
dest=b/'film'
def read(f):return json.loads(f.read_text())
def result(k):return read(b/(k+'.log'))['result']['Result']
files=['angles','variety','field','atlas','history']
ch={k:read(dest/(k+'.json')) for k in files}
for k,chapters in ch.items():
 duration=float(subprocess.check_output(['ffprobe','-v','error','-of','csv=p=0','-show_entries','format=duration',str(dest/(k+'.mp4'))]))
 assert abs(duration-chapters[-1]['end'])<.05 and chapters[0]['start']==0
 assert all(q['end']>q['start']for q in chapters)
notes=read(a/'observations.json')
old=set(re.findall(r'\(id: "(v4\.[^"]+)"',Path('Scripts/SpellDemos/verify_skill_v4_catalog.script').read_text()))
manifest=read(b/'manifest.json')
assert set(v['id']for v in manifest)==set(notes) and old<=set(notes)
assert set(v['id']for v in manifest if v['scene'])==set(q['id']for q in ch['atlas'])
assert set(v['id']for v in manifest if not v['scene'])==set(q['id']for q in ch['field'])
assert len(ch['field'])==len(result('f0')['observations'])==len(result('f1')['observations'])
aff=read(b/'affix/trials.json')
assert not aff['errors'] and all(q['finished'] and q['released'] for q in aff['rows'])
details={}
for i,v in enumerate(manifest):
 k=v['id']
 shots={f:j for f in files for j,q in enumerate(ch[f]) if q.get('id')==k}
 stats=ch['atlas'][shots['atlas']]['stats'] if v['scene'] else []
 for q in stats:assert q['visible'] and q['released'] and q['finished']
 details[k]=dict(**v,old=k in old,shots=shots,note=notes[k],stats=stats,
   aff=[r['kind'] for r in aff['rows'] if r['id']==k])
assert all(q['clip']==0 for d in details.values() for q in d['stats'])
proof={k:result(k)for k in ['thread','custody','world','rush','reserve']}
proof['rush'].pop('dir',None)
proof['fields']=result('f1')['observations']
proof['pass']=read(b/'pass/proof.json')
proof['affixes']=aff['rows']
proof['entries']=details
proof['shoots']={k:read(b/k/'proof.json')for k in 'o0 o0b o0c o1 o2 n0 n1 n2 g0 g1 g2 z0 z1 z2 lash lash1 lash2 mix mix2'.split()}
(dest/'audit.json').write_text(json.dumps(proof,ensure_ascii=False,indent=2))
html=(a/'index.template').read_text().replace('__CHAPTERS__',json.dumps(ch,ensure_ascii=False)).replace('__BOOK__',json.dumps(details,ensure_ascii=False))
(dest/'index.html').write_text(html)
print('法术',len(details),'旧清单',len(old),'合法词条',len(aff['rows']),'片段',[(k,len(v),round(v[-1]['end'],1))for k,v in ch.items()])
