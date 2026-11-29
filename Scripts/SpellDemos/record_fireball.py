#!/usr/bin/env python3
"""录制正式火球术并生成原版实机循环预览。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
import subprocess
from tempfile import mkdtemp
from urllib.parse import quote

from record_rice_field_arts import DEV, FIXTURE, PROJECT, SCRIPTS, collect
from video_gallery import render_gallery

OUTPUT = PROJECT / "artifacts/pixelfx/新火球术"
RULES = ("rules", "interrupt", "reflection", "seal", "artifact", "hard-orbit", "ember-save")
ARTS = {
    "basic": ("火球术", "暖白火芯裹着透光火舌，接触时短闪，随后向外翻卷。"),
    "burning": ("火球术·燃烧", "爆炸后留下贴地余火，站在有效地块上的敌人持续受灼伤。"),
    "burning_exit": ("燃烧·离开火区", "人物离开后火还在原地，后续灼伤不会再追上去。"),
    "burning_miss": ("燃烧·掠空", "火核掠空熄灭，地面没有余火或灼伤。"),
    "miss": ("掠空", "沿出手方向飞行，射程末端回暗。"),
    "shield": ("屏障反射", "护盾改变真实飞行方向，术者被自己的火球击中。"),
    "water": ("弧火入水", "火核实际触到水面时熄灭，只在落点腾起短促蒸汽。"),
    "arc": ("弧火", "高抛越过地面，落点预告先于实际触地。"),
    "pierce": ("穿火", "火芯按实际接触逐次消耗，穿过后轮廓缩小。"),
    "charged": ("重蓄", "长一拍蓄力，爆心后留下确实生效的灼热范围。"),
    "research": ("厚芯束焰", "修士把厚芯和束焰组合在一起。热区沿来势伸展，侧面的对手可避开。"),
    "orbit": ("环火", "来袭箭矢耗掉一颗火球，随后高抛一颗，再双发。"),
    "rain": ("流星火雨", "陨火触地短闪，炽屑沿地面弹散。原版余火随后接续。"),
    "rain_far": ("流星火雨·城区固定远景", "固定机位保留聚火前、整次施放和收势后的城区。"),
    "sun": ("赤日", "热浪在圆形爆区向四周推进，火焰翻卷后由真正着火的地块接续。"),
}
EMBER = {"ember": ("烬星", "地表先向暗核收拢，随后坍缩，碎屑沿地面掀开。")}


def write_gallery(output, arts, title, supplemental):
    entries = []
    for key, (name, summary) in arts.items():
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
        if row.get("hazardHits", 0):
            detail += f' · {row["hazardHits"]} 次余火受击'
        if row.get("changed", 0):
            detail += f' · {row["changed"]} 格地块变化'
        entries.append(dict(key=key, name=name, group="", groupName="", detail=detail, summary=summary,
                            status="" if row["passed"] else "待复验", search=name, media=media, records=records))
    (output / "index.html").write_text(render_gallery(title, entries, supplemental, preferred=next(iter(arts))),
                                       encoding="utf-8")
    print(output / "index.html", flush=True)


def publish(capture, output):
    """分别更新火球和烬星的原版实录，保留当前失败片段。"""
    ember = output.parent / "烬星" if output == OUTPUT else output / "ember-star"
    reports = collect(capture, output, cases=ARTS)
    ember_reports = collect(capture, ember, cases=EMBER)
    if ember_reports:
        write_gallery(ember, EMBER, "烬星 · 原版实机", "")
        old_case = output / "ember"
        if old_case.is_dir():
            shutil.rmtree(old_case)
    links = []
    if (output / "rules.json").is_file():
        links.append('<a href="rules.json">打断、交锋与载体验证</a>')
    if (ember / "index.html").is_file():
        relative = "../" + quote(ember.name) if ember.parent == output.parent else quote(ember.name)
        links.append(f'<a href="{relative}/index.html">独立法术烬星</a>')
    write_gallery(output, ARTS, "新火球术 · 原版实机", " ".join(links))
    reports += ember_reports
    return bool(reports) and all(row["passed"] for row in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=("all", "duels", "city", "focus", "rest", "ground-affixes", *ARTS, *EMBER, *RULES), default="all")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--capture", type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    capture = args.capture
    run = None
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-new-fireball-"))
        capture = run / "capture"
        code = (SCRIPTS / "record_fireball.script").read_text(encoding="utf-8")
        if args.case in RULES:
            code = code.split("var specs = ", 1)[0] + (SCRIPTS / "verify_fireball_rules.script").read_text(encoding="utf-8")
        for key, value in {"CASE": args.case, "FIXTURE": str(FIXTURE), "OUTPUT": str(capture)}.items():
            code = code.replace(f'"__{key}__"', json.dumps(value, ensure_ascii=False))
        code = code.replace("// __CITY_HELPER__", (SCRIPTS / "city_film_scene.script").read_text())
        code = code.replace("// __FILM_CELEBRATIONS__", (SCRIPTS / "film_celebrations.script").read_text())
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
    if run is not None:
        shutil.rmtree(run)


if __name__ == "__main__":
    main()
