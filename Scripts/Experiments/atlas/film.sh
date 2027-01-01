set -eu
p=artifacts/atlas/$1
python3 .agents/skills/develop/scripts/dev.py run "$p.script" --timeout 240 >"$p.log" || { tail -c 420 "$p.log";exit 1; }
python3 - "$p" <<'PY'
import sys,json,shutil
p=sys.argv[1]
r=json.load(open(p+'.log'))['result']['Result']
print(str(r)[:430])
if 'dir' in r:shutil.copytree(r['dir'],p,dirs_exist_ok=True)
if 'error' in r:exit(1)
PY
