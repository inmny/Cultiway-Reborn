"""用实机回执对齐镜头，保留同一入口中受阻、被打断和不可用的情况。"""
from pathlib import Path
import json,sys
from collections import defaultdict
import reprise as p,appendix
def clips(out=p.out):
    # 分批录制时可标记统一取景的起点，旧批次的同名回执不得冒充重录成功。
    epoch=out/'camera-epoch'
    since=epoch.stat().st_mtime if epoch.is_file() else 0
    for folder in sorted((d.parent for d in out.glob('*/proof.json')),key=lambda d:(d/'proof.json').stat().st_mtime):
        if folder.name.split('-')[0] in ('pre','post','ranks','words','opening') and (folder/'proof.json').stat().st_mtime<since:
            continue
        for row in json.loads((folder/'proof.json').read_text()):
            yield folder,row

def alternate(folder):
    return not set(folder.name.split('-')).isdisjoint(('north','south','east','west','slope','far','wide','shatter','void','purged','blocked','break'))
def passed(row):
    return row.get('ended') and (row.get('accepted') or any('Released' in e['action'] for e in row.get('marks',[])))

def survey(kind):
    roster=p.archive() if kind=='pre' else p.catalog()
    queue={}
    for school,v in roster['volumes'].items():
        if school in p.shoot.schools:continue
        for i,form in enumerate(v['forms']):
            queue[form.get('id')or v['joins'][i]['key']]=school+' / '+form['title']
    for x,r in roster['originals'].items():
        if any(x in roster['volumes'][s]['lessons']for s in p.shoot.schools):continue
        queue[x]=x+' / '+r['title']
    n=len(queue)
    bad={}
    assert n==863+490,n
    seen={}
    for folder,row in clips():
        if not folder.name.startswith(kind+'-'):continue
        if not passed(row):
            bad[row.get('id')]=folder.name
            continue
        seen[row['id']]=folder
        queue.pop(row['id'],None)
    print(kind,n-len(queue),'/',n,len(queue),'未收齐')
    for x in list(queue)[:20]:print(queue[x],bad.get(x,''))
    return queue
if __name__=='__main__':survey(sys.argv[1] if len(sys.argv)>1 else 'pre')
