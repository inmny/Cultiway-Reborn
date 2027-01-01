set -eu
d=artifacts/atlas
a=Scripts/Experiments/atlas
python3 "$a/wide.py" >"$d/resized.script"
bash "$a/film.sh" resized
python3 - <<'PY'
import json,shutil
from pathlib import Path
b=Path('artifacts/atlas')
r=json.loads((b/'resized.log').read_text())['result']['Result']
assert not r['failed']
shutil.copytree(r['folder'],b/'resized/0',dirs_exist_ok=True)
PY
python3 "$a/plates.py" resized
python3 "$a/edge.py"
python3 "$a/plates.py" resized
for k in thread affix f1 world reserve custody rush; do bash "$a/film.sh" "$k";done
for i in 0 1 2;do
 python3 "$a/follow.py" "$i" 0 2 >"$d/z$i.script"
 bash "$a/film.sh" "z$i"
done
