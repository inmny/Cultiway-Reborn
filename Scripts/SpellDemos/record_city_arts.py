#!/usr/bin/env python3
"""在独立原版游戏中录制两种城域样板，发布循环播放页。"""

import argparse
from html import escape
import json
from pathlib import Path
import subprocess
from tempfile import mkdtemp

from record_rice_field_arts import DEV, FIXTURE, OUTPUT as RICE_OUTPUT, PROJECT, REFERENCE, SCRIPTS, collect
from record_rice_field_arts import render as render_rice
from video_gallery import media_source, render_gallery

OUTPUT = PROJECT / "artifacts/pixelfx/城域像素斗法"
ARTS = {
    "sky-blades": ("天阙剑雨", "巨剑分批砸过城区，触地时切断道路，留下坑地与受损房屋。", "2.64"),
    "earth-ridge": ("地脉翻城", "裂隙沿横街向两侧分开。巨岩收势后，实际丘地和房屋废墟留在地图上。", "3.18"),
}


def publish(capture, output):
    """让每招实际录像、接触时点与结果同页可查。"""
    reports = collect(capture, output)
    entries = []
    for key, (name, summary, phase) in ARTS.items():
        folder = output / key
        if not (folder / "check.json").is_file():
            continue
        report = json.loads((folder / "check.json").read_text())
        records = f'<a href="{key}/check.json">实际接触与检查</a>'
        media = []
        if (folder / "battle.mp4").is_file():
            poster = key + "/contact.png"
            subprocess.run(["ffmpeg", "-y", "-v", "error", "-ss", phase, "-i", str(folder / "battle.mp4"),
                            "-frames:v", "1", "-vf", "scale=960:-1", "-threads", "1", str(output / poster)],
                           check=True)
            media.append(dict(type="video", label="原版实录", src=key + "/battle.mp4", poster=poster))
            records += f' · <a href="{key}/record.json">游戏内导出记录</a>'
            if "changedTiles" in report:
                after = key + "/aftermath.png"
                subprocess.run(["ffmpeg", "-y", "-v", "error", "-sseof", "-0.32", "-i", str(folder / "battle.mp4"),
                                "-frames:v", "1", "-vf", "scale=960:-1", "-threads", "1", str(output / after)],
                               check=True)
                media.append(dict(type="image", label="术后地图", src=after))
                records += f' · <a href="{after}">查看术后地图</a>'
        detail = f'{report["width"]:.0f} 格 · {report["hits"]} 名敌人受击' if "width" in report else "原版实录"
        if "changedTiles" in report:
            records += (f'<p>实际改变 {report["changedTiles"]} 格地形，'
                        f'{report["collapsedBuildings"]} 座房屋倒塌或成为废墟。</p>')
            if report.get("savedTerrain") and report.get("savedBuildings"):
                records += "<p>术后地图已从世界存档读回核对。</p>"
        if report.get("safe"):
            records += "<p>范围外的对照角色未受击。</p>"
        if report.get("error"):
            records += f'<p>{escape(report["error"])}</p>'
        entries.append(dict(key=key, name=name, group="", groupName="", detail=detail, summary=summary,
                            status="", search=name, media=media, records=records))
    rice_page = output.parent / RICE_OUTPUT.name / "index.html"
    navigation = (f'<a href="../{media_source(RICE_OUTPUT.name)}/index.html">稻地三招对照</a>'
                  if rice_page.is_file() else "")
    html = render_gallery("城域像素斗法", entries, navigation, preferred="sky-blades")
    (output / "index.html").write_text(html, encoding="utf-8")
    if output.parent == RICE_OUTPUT.parent and (RICE_OUTPUT / "index.html").is_file() and (REFERENCE / "assets.js").is_file():
        render_rice(RICE_OUTPUT, REFERENCE)
    print(output / "index.html", flush=True)
    return bool(reports) and all(item["passed"] for item in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=("all", *ARTS), default="all")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--capture", type=Path, help="发布已有实机录像")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    capture = args.capture
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-city-arts-"))
        capture = run / "capture"
        code = (SCRIPTS / "record_city_arts.script").read_text()
        values = {"CASE": args.case, "FIXTURE": str(FIXTURE), "OUTPUT": str(capture)}
        for key, value in values.items():
            code = code.replace(f'"__{key}__"', json.dumps(value, ensure_ascii=False))
        code = code.replace("// __CITY_HELPER__", (SCRIPTS / "city_film_scene.script").read_text())
        script = run / "record.script"
        script.write_text(code)
        print(capture, flush=True)
        result = subprocess.run(["python3", str(DEV), "run", str(script), "--timeout", "180"], cwd=PROJECT)
        if not capture.is_dir():
            raise SystemExit(result.returncode or 1)
    if not publish(capture, output):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
