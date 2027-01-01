#!/bin/bash
set -eu
a=Scripts/Experiments/atlas
d=artifacts/atlas/$1
mkdir -p "$d"
shift
while [ $# -ge 2 ];do
 p="$d/$1"
 cat "$a"/{header,record}.inc | sed "s/__LO__/$1/g;s/__HI__/$2/g" >"$p.script"
 python3 .agents/skills/develop/scripts/dev.py run "$p.script" --timeout 240 >"$p.log"
 python3 - "$p" <<'PY'
import json,sys,shutil
p=sys.argv[1]
r=json.load(open(p+'.log'))['result']
print(p,r['DurationMs'],str(r['Result'])[:420])
shutil.copytree(r['Result']['folder'],p,dirs_exist_ok=True)
PY
 shift 2
done
