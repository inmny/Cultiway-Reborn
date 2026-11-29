#!/usr/bin/env python3
"""汇合城区法术实机录像、位置与结算记录。"""

import argparse
from concurrent.futures import ThreadPoolExecutor
from html import escape
import json
from pathlib import Path
import shutil
import subprocess

from record_rice_field_arts import encode
from video_gallery import render_gallery


OUTPUT = Path(__file__).resolve().parents[2] / "artifacts/pixelfx/城区法术"
DETAILS = {
    "district_fireball": "四翼分道横飞，先在侧街爆发。较慢的主火球随后抵达主街尽头。",
    "district_lightning": "上空同一片雷云逐处接地，接到浅水的落雷沿实地水路继续传导。",
    "district_copper_hook": "两侧铜锚低空放钩。确实扣住的索同拍收紧，把兵线向两边拉开。",
    "district_dune_fan": "整道砂脊经过城外开阔地，由门洞分流进街，封闭墙后的地块保留。",
    "district_fire_pillar": "地下热缝带出逐段炎柱，各柱在自己的峰值作用，最后一根主柱最高。",
    "district_flame_ring": "火唇从施术者身边向外推，受墙阻挡的方向留空，内场随前沿通过腾出。",
}
MIX_DETAILS = {
    "district_mix_fireball": "借铜钩的交错侧锚，从街道两侧分拍抛出火球，由外向内夹烧。",
    "district_mix_hook": "借火球的展翼发端。铜索伸向弧形阵位，分拍勾扣、收线。",
    "district_mix_sand": "借焰环的环形外推。沙脊绕城心向四面推出，圆心留白，墙后保留阴影。",
    "district_mix_ring": "借砂展的扇面绕行。两道火唇分拍穿门，汇合处共用一次直接命中的判定。",
    "district_mix_lightning": "在格阵中由外向内落雷。浅水沿渠传导，干燥可燃处留下余火。",
}
CHAIN_DETAILS = {
    "district_chain_ring": "两道火潮在命中点点亮第一根柱脚。火沿往前扫，下一根才拔起。",
    "district_chain_ring_control": "一路撤去目标，另一路的末柱被横墙截住。",
    "district_chain_hook": "铜索一收，砂从实际停步点擦起，沿拉动的反方向卷回街心。",
    "district_chain_hook_control": "横墙截住一侧铜索。只有拉动成功的一侧卷起砂浪。",
    "district_chain_lightning": "雷光沿浅渠爬上干岸，从抵岸点分成两束火光，再飞向相邻的街道。",
    "district_chain_lightning_control": "浅渠中间有一格被截断，雷光停在断口前，远端干岸不点火。",
    "district_chain_fireball": "三枚火球各从落点翻出一圈火沿。每圈能从受击脚下拔一根炎柱，同一目标只起一柱。",
    "district_chain_fireball_control": "三枚火球照常各从爆点起环。火沿扫空后直接收势。",
}
PRESENCE_DETAILS = {
    "district_fireball": "主火球的外壳和收尖火尾横过屋顶，爆焰从实际撞点沿来向翻起。",
    "district_dune_fan": "抬高的砂脊随真实前沿推进，在门洞收束，出门后连成砂墙。",
    "district_fire_pillar": "炎柱从原柱脚抬高，主柱展开火冠，断焰后从上往下收束。",
    "district_chain_fireball": "大火球触地后翻出焰环，火沿扫到目标脚下时再拔起火柱。",
    "district_chain_hook": "目标停步时脚下先擦起砂痕，砂脊随即抬高，沿街折返。",
}
GROWTH_DETAILS = {
    "district_growth_pillar": "炎柱边拔高边变粗，柱脚四周的映光也随柱身向外展开。",
    "district_growth_pillar_near": "看柱身向上生出新的火纹，火冠向两侧卷开，映光逐渐铺过相邻地块。",
    "district_growth_sand": "砂墙边推进边升高，浪背逐渐铺厚。前沿遇墙分开，地面边界仍沿实际通路。",
    "district_growth_sand_near": "看砂墙逐层卷起来，前缘继续向前，背后的厚砂浪顺着来路回落。",
}


def entries_from_reports(reports, details):
    rows = {}
    for report in reports:
        for row in json.loads(report.read_text(encoding="utf-8")):
            rows[row["id"]] = row
    return [rows[key] for key in details if key in rows]


def compare(old, new, destination, font):
    panels = []
    for index, label in enumerate(("旧版", "新版")):
        panels.append(
            f"[{index}:v]pad=iw:ih+48:0:48:0x191612,"
            f"drawtext=fontfile='{font}':text={label}:x=24:y=8:fontsize=26:fontcolor=0xf2e7d8[panel{index}]"
        )
    graph = ";".join(panels + ["[panel0][panel1]hstack=inputs=2[out]"])
    subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-i", str(old), "-i", str(new),
                    "-filter_complex", graph, "-map", "[out]", "-an", "-c:v", "libx264", "-threads", "2",
                    "-preset", "fast", "-crf", "21", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                    str(destination)], check=True)


def publish(row, output, details, baselines, font):
    key = row["id"]
    directory = output / key
    directory.mkdir(exist_ok=True)
    export = row.pop("export", None)
    records = f'<a href="{key}/check.json">实际作用与阵位</a>'
    media = []
    if export and (Path(export) / "battle.mp4").is_file():
        capture = Path(export)
        record = json.loads((capture / "record.json").read_text(encoding="utf-8"))
        destination = directory / "battle.mp4"
        if not encode(capture, destination, record):
            shutil.copyfile(capture / "battle.mp4", destination)
        shutil.copyfile(capture / "record.json", directory / "record.json")
        row["video"] = f"{key}/battle.mp4"
        records += f' · <a href="{key}/record.json">录像事件</a>'
    if row.get("video") and (output / row["video"]).is_file():
        media.append({"type": "video", "src": row["video"],
                      "label": "固定近景实机" if key.endswith("_near") else "固定远景实机"})
        old = next((base / key / "battle.mp4" for base in baselines
                    if (base / key / "battle.mp4").is_file()), None)
        if old:
            compare(old, output / row["video"], directory / "comparison.mp4", font)
            media.insert(0, {"type": "video", "src": f"{key}/comparison.mp4", "label": "固定远景 · 左旧右新"})
    passed = row["passed"]
    if not passed:
        records += f" · {escape(row['error'])}"
    result = (f"实际拉动 {row['shifted']} 人" if row.get("shifted") else f"实际伤及 {row.get('damaged', 0)} 人")
    if "triggered" in row:
        result = f"实际发出 {row['triggered']} 组后续 · " + result
    if row.get("sizes"):
        result = f"巨相 {row['sizes'][0]:g} → {row['sizes'][-1]:g} 倍 · " + result
    if row.get("spans"):
        what = "映光宽" if "pillar" in key else "浪身进深"
        result += f" · {what} {row['spans'][0]:.1f} → {row['spans'][-1]:.1f} 格"
    (directory / "check.json").write_text(json.dumps(row, indent=2, ensure_ascii=False), encoding="utf-8")
    return dict(key=key, name=row["name"], group="", groupName="", detail=result if passed else "待复验",
                summary=details[key], status="通过" if passed else "待复验", search=row["name"],
                media=media, records=records)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reports", nargs="+", type=Path)
    parser.add_argument("--output", type=Path, help="单独存放本轮录像，便于保留旧镜头")
    parser.add_argument("--baseline", action="append", type=Path, default=[],
                        help="加入同步对比，按参数顺序查找已有旧版录像")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--mix", action="store_true", help="生成跨术组合的单独总览")
    group.add_argument("--chain", action="store_true", help="生成法术接续与对照的总览")
    group.add_argument("--presence", action="store_true", help="生成城区巨相对比总览")
    group.add_argument("--growth", action="store_true", help="生成连续巨相的远近实机录像")
    options = parser.parse_args()
    output, details, title = OUTPUT, DETAILS, "六招城区法术"
    if options.mix:
        output, details, title = OUTPUT.with_name("城区词条混搭"), MIX_DETAILS, "城区法术 · 词条混搭"
    if options.chain:
        output, details, title = OUTPUT.with_name("城区法术接续"), CHAIN_DETAILS, "城区法术 · 接续与对照"
    if options.presence:
        output, details, title = OUTPUT.with_name("城区巨相"), PRESENCE_DETAILS, "城区法术 · 巨相"
    if options.growth:
        output, details, title = OUTPUT.with_name("连续巨相"), GROWTH_DETAILS, "城区法术 · 连续巨相"
    if options.output:
        output = options.output
    output.mkdir(parents=True, exist_ok=True)
    rows = entries_from_reports(options.reports, details)
    font = subprocess.check_output(["fc-match", "-f", "%{file}", "Noto Sans CJK SC"], text=True) if options.baseline else ""
    with ThreadPoolExecutor(max_workers=2) as workers:
        entries = list(workers.map(lambda row: publish(row, output, details, options.baseline, font), rows))
    (output / "check.json").write_text(json.dumps(rows, indent=2, ensure_ascii=False), encoding="utf-8")
    notice = ("使用同一个城区，分别固定远、近两种机位。录像按游戏世界时钟播放。"
              if options.growth else
              "沿用同一个近郊和城区的固定远景。录像保留聚势、实际作用和收束，按游戏世界时钟播放。")
    (output / "index.html").write_text(render_gallery(
        title, entries, '<a href="check.json">全部实机记录</a>',
        preferred=next(iter(details)),
        notice=notice
    ), encoding="utf-8")


if __name__ == "__main__":
    main()
