#!/bin/bash
# 独立副本中先将整个目录写到文件，绕开调试器返回列表的条数上限。
set -eu
a=Scripts/Experiments/atlas
b=artifacts/atlas
mkdir -p "$b"
cat "$a"/{header,list}.inc >"$b/manifest.script"
bash "$a/film.sh" manifest
python3 - <<'PY'
from pathlib import Path
import json
b=Path('artifacts/atlas')
r=json.loads((b/'manifest.log').read_text())['result']['Result']
entries=json.loads(Path(r['path']).read_text())
assert len(entries)==r['count']==len({x['id']for x in entries})
(b/'manifest.json').write_text(json.dumps(entries,ensure_ascii=False,indent=2))
PY
n=$(python3 -c 'import json; print(len(json.load(open("artifacts/atlas/manifest.json"))))')
bash "$a/run.sh" fixed 0 "$n"
python3 "$a/plates.py" fixed
cat "$a"/{header,affix}.inc >"$b/affix.script"
python3 "$a/fields.py" >"$b/f1.script"
python3 "$a/trials.py"
