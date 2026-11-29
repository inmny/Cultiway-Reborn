#!/usr/bin/env python3
"""把三招原版实录与原 HTML 画法放在同一页。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory, mkdtemp

SCRIPTS = Path(__file__).resolve().parent
PROJECT = SCRIPTS.parents[1]
REFERENCE = PROJECT / "artifacts/worldbox-spell-preview"
OUTPUT = PROJECT / "artifacts/pixelfx/三招原版复刻"
FIXTURE = PROJECT / "Scripts/WorldSaveTests/Fixtures/world-format-1"
DEV = PROJECT / ".agents/skills/develop/scripts/dev.py"
ARTS = {
    "palm": ("寸掌葬岳", "压身、短踏、掌面接触，裂土随后掀起"),
    "sword": ("剑冢开天", "残剑归拢，巨刃下斩入地，金属碎屑分开飞散"),
    "thunder": ("雷神凿世", "石像举锤，先凿地，再沿地面传雷"),
}


def encode(export, final, record):
    """按实际世界时距编码完整录像，保留接触和收势的原速节奏。"""
    points = []
    for index, time in enumerate(record["frameTimes"]):
        if not points or time > points[-1][1] + .0001:
            points.append((index, time))
    if not points:
        return False
    lines = ["ffconcat version 1.0"]
    for i, (index, time) in enumerate(points):
        duration = points[i + 1][1] - time if i + 1 < len(points) else .04
        lines.append(f"file frames/frame_{index:05d}.png")
        lines.append(f"duration {duration:.8f}")
    lines.append(f"file frames/frame_{points[-1][0]:05d}.png")

    timeline = export / "game-time.ffconcat"
    timeline.write_text("\n".join(lines) + "\n", encoding="utf-8")
    with TemporaryDirectory(dir=final.parent) as temporary:
        video = Path(temporary) / "battle.mp4"
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "1", "-i", timeline.name,
                        "-vf", "fps=25,pad=ceil(iw/2)*2:ceil(ih/2)*2", "-c:v", "libx264", "-threads", "2",
                        "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(video)],
                       cwd=export, check=True)
        video.replace(final)
    return True


def collect(capture, output, *, cases=None):
    """覆盖对应原版短片，保留真实失败现场和检查结论。"""
    reports = []
    for check in sorted(capture.glob("*/check.json")):
        report = json.loads(check.read_text())
        key = report["key"]
        if cases is not None and key not in cases:
            continue
        case = output / key
        case.mkdir(parents=True, exist_ok=True)
        export_name = report.get("export")
        export = Path(export_name) if export_name else None
        published = False
        if export is not None and (export / "record.json").is_file():
            shutil.copyfile(export / "record.json", case / "record.json")
            record = json.loads((case / "record.json").read_text())
            published = encode(export, case / "battle.mp4", record)
        if published:
            report.update(export="record.json", video="battle.mp4")
        else:
            (case / "battle.mp4").unlink(missing_ok=True)
            (case / "record.json").unlink(missing_ok=True)
        (case / "check.json").write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        reports.append(report)
    return reports


def report_line(output, key):
    """短片旁显示同次的实际扣血和时点。"""
    check = output / key / "check.json"
    if not check.is_file():
        return "等待实机录像"
    row = json.loads(check.read_text())
    if "events" not in row:
        return "实机验证未完成，可打开记录查看原因"
    hits = [entry for entry in row["events"] if entry["Target"]]
    if not hits:
        return "实际伤害 0"
    first = hits[0]
    detail = f'实际伤害 {first["HealthLost"]}，受击发生在 {first["Time"]:.2f} 秒'
    if key == "thunder":
        ground = next(entry for entry in row["events"] if entry["Phase"] == "锤面凿地")
        detail = f'先凿地 {ground["Time"]:.2f} 秒，' + detail
    return detail


def render(output, reference):
    """原稿仍使用原绘制函数，右侧播放游戏导出。"""
    assets = output / "reference"
    assets.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(reference / "assets.js", assets / "assets.js")
    for name in ("draw.js", "spells.js"):
        shutil.copyfile(PROJECT / "Scripts/PixelFxPreview" / name, assets / name)

    cards = []
    for key, (title, detail) in ARTS.items():
        case = output / key
        if (case / "battle.mp4").is_file():
            video = f'<video muted autoplay loop playsinline controls preload="metadata" src="{key}/battle.mp4"></video>'
        else:
            video = '<div class="empty">等待实机录像</div>'
        check = f'<a href="{key}/check.json">命中记录</a>' if (case / "check.json").is_file() else ""
        miss = f'<a href="{key}-miss/battle.mp4">范围外录像</a>' if (output / (key + "-miss") / "battle.mp4").is_file() else ""
        reverse = '<a href="palm-left/battle.mp4">左向掌击</a>' if (
            key == "palm" and (output / "palm-left/battle.mp4").is_file()) else ""
        cards.append(f'''
<section id="{key}">
  <header><h2>{title}</h2><p>{detail}</p></header>
  <div class="pair">
    <figure><figcaption>HTML 原稿</figcaption><canvas data-art="{key}" width="224" height="128" aria-label="{title} HTML 原稿"></canvas></figure>
    <figure><figcaption>原版实录</figcaption>{video}</figure>
  </div>
  <footer><span>{escape(report_line(output, key))}</span>{check}{miss}{reverse}</footer>
</section>''')

    template = (SCRIPTS / "rice_field_review.html").read_text(encoding="utf-8")
    city = output.parent / "城域像素斗法" / "index.html"
    related = '<a href="../城域像素斗法/index.html">城域样板</a>' if city.is_file() else ""
    page = template.replace("{{CARDS}}", "".join(cards)).replace("{{RELATED}}", related)
    (output / "index.html").write_text(page, encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    choices = ("all", "palm-left", *ARTS, *(key + "-both" for key in ARTS), *(key + "-miss" for key in ARTS))
    parser.add_argument("--case", choices=choices, default="all")
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--reference", type=Path, default=REFERENCE)
    parser.add_argument("--capture", type=Path, help="发布已有实机结果")
    args = parser.parse_args()
    if not (args.reference / "assets.js").is_file():
        parser.error("缺少网页原稿资源，请先用 Scripts/PixelFxPreview/build.py 生成")
    output = args.output.resolve()
    capture = args.capture
    if capture is None:
        run = Path(mkdtemp(prefix="cultiway-rice-field-"))
        capture = run / "capture"
        code = (SCRIPTS / "record_rice_field_arts.script").read_text(encoding="utf-8")
        replacements = {"CASE": args.case, "FIXTURE": str(FIXTURE), "OUTPUT": str(capture)}
        for key, value in replacements.items():
            code = code.replace(f'"__{key}__"', json.dumps(value, ensure_ascii=False))
        script = run / "record.script"
        script.write_text(code, encoding="utf-8")
        print(capture, flush=True)
        result = subprocess.run(["python3", str(DEV), "run", str(script), "--timeout", "290"], cwd=PROJECT)
        if not capture.is_dir():
            raise SystemExit(result.returncode or 1)

    reports = collect(capture, output)
    render(output, args.reference)
    print(output / "index.html")
    if not reports or any(not item["passed"] for item in reports):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
