#!/usr/bin/env python3
"""录制正式落雷术并覆盖对应的原版循环预览。"""

import argparse
import json
from html import escape
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import mkdtemp

from record_rice_field_arts import DEV, FIXTURE, PROJECT, SCRIPTS, collect
from video_gallery import render_gallery

OUTPUT = PROJECT / "artifacts/pixelfx/落雷"
CASES = {
    "basic": ("落雷", "落点甩出少量焦粒，路上留下可消退的真实灼痕。"),
    "charged": ("落雷·雷区", "主闪退去，银蓝电弧留在有效地块间，随实际放电一拍一拍亮起。"),
    "charged_ward": ("雷区·顶向防护", "主闪被完全拦下，地面没有残余电弧。"),
    "interrupt": ("截势", "确认受伤后中断实际蓄势。"),
    "water": ("渡雷", "接地后连通水面沿水纹反光，亮处随真实水路推进。"),
    "city": ("天鼓", "两波实际接地后留下成片焦痕，只有受损建筑会弹出瓦屑。"),
    "city_water": ("天鼓 · 渡雷", "干地留下焦痕。接到浅水的落点沿水面传导。"),
    "miss": ("走出范围", "雷留在原处，及时离开的敌人避开一击。"),
    "ward": ("顶向防护", "雷止于盾面，地面放电取消。"),
    "broken": ("破盾接地", "先耗掉盾面抗力，剩余雷力才抵达地面。"),
    "cancel": ("蓄势中断与恢复", "实际受伤取消本次预告，恢复后重新落雷。"),
}


def publish(capture, output):
    reports = collect(capture, output, cases=CASES)
    entries = []
    for key, (name, summary) in CASES.items():
        case = output / key
        check = case / "check.json"
        if not check.is_file():
            continue
        result = json.loads(check.read_text())
        records = f'<a href="{key}/check.json">真实作用记录</a>'
        media = []
        if (case / "battle.mp4").is_file():
            media.append(dict(type="video", label="原版实机", src=f"{key}/battle.mp4"))
            records += f' · <a href="{key}/record.json">游戏内导出</a>'
        if result.get("error"):
            records += f'<p>{escape(result["error"])}</p>'
        detail = (f'{result.get("hits", 0)} 名目标受击，{result.get("scarredTiles", 0)} 格灼痕，'
                  f'{result.get("damagedBuildings", 0)} 座建筑受损')
        if result.get("hazardHits", 0):
            detail += f' · {result["hazardHits"]} 次雷区受击'
        entries.append(dict(
            key=key, name=name, summary=summary, group="", groupName="", search=name, media=media,
            detail=detail,
            records=records, status="" if result["passed"] else "待复验",
        ))
    (output / "index.html").write_text(render_gallery("落雷 · 原版实机", entries, "", preferred="basic"),
                                      encoding="utf-8")
    print(output / "index.html", flush=True)
    return bool(reports) and all(row["passed"] for row in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=("all", "rest", "ground-affixes", *CASES), default="all")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--capture", type=Path, help="用已录好的游戏导出重新生成预览")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    capture = args.capture
    run = None
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-lightning-"))
        capture = run / "capture"
        code = (SCRIPTS / "record_lightning.script").read_text(encoding="utf-8")
        for key, value in {"CASE": args.case, "FIXTURE": FIXTURE, "OUTPUT": capture}.items():
            code = code.replace(f'"__{key}__"', json.dumps(str(value), ensure_ascii=False))
        code = code.replace("// __CITY_HELPER__", (SCRIPTS / "city_film_scene.script").read_text())
        code = code.replace("// __FILM_CELEBRATIONS__", (SCRIPTS / "film_celebrations.script").read_text())
        script = run / "record.script"
        script.write_text(code, encoding="utf-8")
        print(capture, flush=True)
        result = subprocess.run([sys.executable, str(DEV), "run", str(script), "--timeout", "520"], cwd=PROJECT)
        if not capture.is_dir():
            raise SystemExit(result.returncode or 1)
    passed = publish(capture, output)
    if passed and run is not None:
        shutil.rmtree(run)
    if not passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
