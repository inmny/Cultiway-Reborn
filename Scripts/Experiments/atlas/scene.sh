set -eu
a=Scripts/Experiments/atlas
python3 "$a"/angles.py "$2" "${3:-0}" "${4:-14}" >"artifacts/atlas/$1.script"
bash "$a"/film.sh "$1"
