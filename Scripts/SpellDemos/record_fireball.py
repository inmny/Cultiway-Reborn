#!/usr/bin/env python3
"""录制正式火球术并生成原版实机循环预览。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
import subprocess
from tempfile import mkdtemp

from record_rice_field_arts import DEV, FIXTURE, PROJECT, SCRIPTS, collect
from video_gallery import render_gallery

OUTPUT = PROJECT / "artifacts/pixelfx/新火球术"
RULES = ("rules", "interrupt", "reflection", "seal", "artifact", "hard-orbit")
ARTS = {
    "basic": ("火球术", "整身沉力、凝火、推出和真实接触。"),
    "miss": ("掠空", "沿出手方向飞行，射程末端回暗。"),
    "shield": ("屏障反射", "护盾改变真实飞行方向，术者被自己的火球击中。"),
    "water": ("弧火入水", "火核实际触到水面时熄灭，只在落点腾起短促蒸汽。"),
    "arc": ("弧火", "高抛越过地面，落点预告先于实际触地。"),
    "pierce": ("穿火", "火芯按实际接触逐次消耗，穿过后轮廓缩小。"),
    "charged": ("重蓄", "长一拍蓄力，爆心后留下确实生效的灼热范围。"),
    "research": ("厚芯束焰", "修士把厚芯和束焰组合在一起。热区沿来势伸展，侧面的对手可避开。"),
    "orbit": ("环火", "来袭箭矢耗掉一颗火球，随后高抛一颗，再双发。"),
    "ember": ("烬星", "先牵引，随后升核并在中心起爆。"),
    "rain": ("流星火雨", "地面先后预告，火核分波落到一个个实际接触点。"),
    "sun": ("赤日", "跨过屋顶的一颗大火核，起火地面和建筑延续到术后。"),
}


def publish(capture, output):
    """逐段覆盖本轮证据，失败片段仍保留画面。"""
    reports = collect(capture, output)
    entries = []
    for key, (name, summary) in ARTS.items():
        case = output / key
        if not (case / "check.json").is_file():
            continue
        row = json.loads((case / "check.json").read_text())
        records = f'<a href="{key}/check.json">真实作用记录</a>'
        media = []
        if (case / "battle.mp4").is_file():
            media.append(dict(type="video", label="原版实机", src=key + "/battle.mp4"))
            records += f' · <a href="{key}/record.json">实机导出</a>'
        if row.get("error"):
            records += f'<p>{escape(row["error"])}</p>'
        detail = f'{row.get("hits", 0)} 名目标受击'
        if row.get("changed", 0):
            detail += f' · {row["changed"]} 格地块变化'
        entries.append(dict(key=key, name=name, group="", groupName="", detail=detail, summary=summary,
                            status="" if row["passed"] else "待复验", search=name, media=media, records=records))
    supplemental = '<a href="rules.json">打断、交锋与载体验证</a>' if (output / "rules.json").is_file() else ""
    (output / "index.html").write_text(render_gallery("新火球术 · 原版实机", entries, supplemental, preferred="basic"),
                                       encoding="utf-8")
    print(output / "index.html", flush=True)
    return bool(reports) and all(row["passed"] for row in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=("all", "duels", "city", *ARTS, *RULES), default="all")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--capture", type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    capture = args.capture
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-new-fireball-"))
        capture = run / "capture"
        code = (SCRIPTS / "record_fireball.script").read_text(encoding="utf-8")
        if args.case in RULES:
            code = code.split("var specs = ", 1)[0] + (SCRIPTS / "verify_fireball_rules.script").read_text(encoding="utf-8")
        for key, value in {"CASE": args.case, "FIXTURE": str(FIXTURE), "OUTPUT": str(capture)}.items():
            code = code.replace(f'"__{key}__"', json.dumps(value, ensure_ascii=False))
        code = code.replace("// __CITY_HELPER__", (SCRIPTS / "city_film_scene.script").read_text())
        script = run / "record.script"
        script.write_text(code, encoding="utf-8")
        print(capture, flush=True)
        result = subprocess.run(["python3", str(DEV), "run", str(script), "--timeout", "480"], cwd=PROJECT)
        if not capture.is_dir():
            raise SystemExit(result.returncode or 1)
        for key in ("basic", "research", "sun"):
            case = capture / key
            check = case / "check.json"
            save = case / "verify-save"
            if check.is_file() and save.is_dir() and json.loads(check.read_text())["passed"]:
                shutil.rmtree(save)
    if args.case in RULES:
        report = capture / "rules.json"
        if not report.is_file():
            raise SystemExit(1)
        checks = json.loads(report.read_text())
        previous_path = output / "rules.json"
        previous = json.loads(previous_path.read_text()) if previous_path.is_file() else []
        merged = {item["key"]: item for item in (*previous, *checks)}
        previous_path.write_text(json.dumps(list(merged.values()), indent=2, ensure_ascii=False) + "\n")
        if not checks or not all(check["passed"] for check in checks):
            raise SystemExit(1)
        return
    if not publish(capture, output):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
