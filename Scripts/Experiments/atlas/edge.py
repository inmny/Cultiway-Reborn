"""对两轮仍碰到边界的法术继续扩大拍摄窗口。"""
from pathlib import Path
import subprocess,sys,json,shutil
b=Path('artifacts/atlas')
a=Path('Scripts/Experiments/atlas')
def load(k):return json.loads(k.read_text())
if not any(r['clip'] for r in load(b/'resized/stats.json')):sys.exit(0)
s=subprocess.check_output([sys.executable,str(a/'wide.py'),'resized'],text=True).replace('2.4f','4.2f').replace('"far"','"edge"')
(b/'edge.script').write_text(s)
subprocess.run(['bash',str(a/'film.sh'),'edge'],check=True)
folder=Path(load(b/'edge.log')['result']['Result']['folder'])
target=b/'resized/0'
for f in folder.glob('*.raw'):shutil.copy2(f,target)
rows=load(target/'rows.json')
index={(q['id'],q['mult']):q for q in load(folder/'rows.json')}
(target/'rows.json').write_text(json.dumps([index.get((q['id'],q['mult']),q) for q in rows]))
