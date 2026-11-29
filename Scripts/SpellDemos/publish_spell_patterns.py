#!/usr/bin/env python3
"""把历次法术词条验收、世界时钟录像和预览结果汇入播放器。"""

import argparse
from concurrent.futures import ThreadPoolExecutor
from html import escape
import json
from pathlib import Path
import shutil

from record_rice_field_arts import encode
from video_gallery import render_gallery


PROJECT = Path(__file__).resolve().parents[2]
OUTPUT = PROJECT / "artifacts/pixelfx/法术词条编排"
DETAILS = {
    "city_comet_line": "九颗陨火沿错列连续压过城区，三颗主陨穿插其中。",
    "comet_cross": "五个横列落点由两端向中心汇合，触地后留下余火。",
    "wall_arc": "两侧先立墙，中央主位最后升起。实体墙能挡路。",
    "rain_front": "雨幕分四处落下，交叠区的同一人全招只恢复一次。",
    "thunder_lanes": "三路各打一个首目标，每路扣血后各跳一人。",
    "wind_curve": "施术者本人沿弧形路线分三段移动。",
    "earth_grid": "按格阵顺序清除五处焦土，阵外焦土保留。",
    "test_fire_ring": "六颗按环形同拍离云，其中两颗较重。",
    "test_wall_grid": "远侧先起，近侧后起。四段墙同列相叠，最后看成两道长墙。",
    "test_rain_repeat": "三片重叠的雨各自结算，同一人恢复三次。",
    "test_thunder_fork": "两路同拍出手，两个目标各受一次伤害。",
    "test_earth_sparse": "先清中心，再同时清两端，跳过已经干净的地块。",
    "test_wind_blocked": "障碍在施放前已存在，整次请求被拒绝，人物原地未动，灵力未扣。",
    "test_wind_stop": "障碍在走完第一段后出现，人物停在第一段终点。整次施放已经受理。",
}
EXPANDED_DETAILS = {
    "fire_nested": "内圈四枚同时落地，外圈四枚随后压下，两圈各有两颗主陨。",
    "wall_separated": "分别设置顺墙和横墙间距，远侧先起，四段墙之间留缝。",
    "thunder_focus": "两翼可选中同一个人，中心重击随后跟上，各路独立扣血。",
    "test_thunder_once": "三路预定同一目标，启用同一人只结算一次。",
    "test_thunder_merge": "把瞄到同一人的三路作用量合成一次重击。",
    "skin_transfer": "沿横列给附近三位友军转施，中心友军取得较强护甲。",
    "skin_extend": "三次续甲加到同一个人身上，逐拍延长护甲时间。",
    "wind_trace": "每走完一段留下风痕，收完最后一步后，三处风痕同时发力。",
    "test_wind_trace_stop": "走完第一段后遇阻，已留的风痕消散。",
    "hail_relay": "三簇雹落沿错列倒序触地，实际扣血点再跳击附近敌人。",
    "lob_burn": "三枚飞岩由中间向两侧出手，触及可燃地表后留下余火。",
    "ember_gate": "三处伏烬同时放下，敌人进入后才翻焰受伤。",
    "thaw_fan": "先解冻中间，再同时解冻两端，阵外冻土保留。",
    "test_wall_wings": "与火雨横线合击、牵雷两翼集火共用横列和向内节拍。两翼同拍先升，中间最后起较长的实体墙。",
    "test_hail_empty": "雹落实际触地，附近有潜在的接闪目标。三簇均未扣血，跳击没有触发。",
}


def read_rows(paths):
    rows = {}
    for report in paths:
        for row in json.loads(report.read_text(encoding="utf-8")):
            previous = rows.get(row["id"], {})
            if not row.get("export") and row["passed"] and previous.get("video"):
                row["video"] = previous["video"]
            rows[row["id"]] = row
    return rows


def preview_html(preview):
    """只展示正式选点得到的位置和预计时间。"""
    if not preview:
        return ""
    notes = "".join(f"<li>{escape(note)}</li>" for note in preview["Warnings"])
    warnings = f"<ul>{notes}</ul>" if notes else ""
    times = {"Release": "按出手排拍", "Effect": "按生效排拍"}.get(preview["phase"], "沿用基础术时序")
    lines = [f"{times} · 预计消耗 {preview['Cost']:.2f}"]
    for slot in preview["slots"]:
        moments = "、".join(
            f"{name} {slot[key]:.2f} 秒" for key, name in (("ReleaseAt", "出手"), ("EffectAt", "生效"))
            if slot[key] is not None
        ) or "时点由现场决定"
        extents = ""
        if slot["HalfLength"]:
            extents = f" · 实墙长 {2 * slot['HalfLength']:.2f} 格"
        elif slot["Radius"]:
            extents = f" · 半径 {slot['Radius']:.2f} 格"
        target = f" · 人物 {slot['Target']}" if slot["Target"] else ""
        primary = " · 主位" if slot["Primary"] else ""
        lines.append(f"第 {slot['Index']} 位 ({slot['X']:.2f}, {slot['Y']:.2f}) · {moments}{extents}{target}{primary}")
    return f"<details><summary>施放前预览</summary>{warnings}<pre>{escape(chr(10).join(lines))}</pre></details>"


def publish(row):
    key = row["id"]
    destination = OUTPUT / key
    destination.mkdir(exist_ok=True)
    export = row.pop("export", None)
    if export and (Path(export) / "battle.mp4").is_file():
        capture = Path(export)
        record = json.loads((capture / "record.json").read_text(encoding="utf-8"))
        video = destination / "battle.mp4"
        if not encode(capture, video, record):
            shutil.copyfile(capture / "battle.mp4", video)
        shutil.copyfile(capture / "record.json", destination / "record.json")
        row["video"] = f"{key}/battle.mp4"

    media = []
    records = f'<a href="{key}/check.json">核对记录</a>'
    if row.get("video") and (OUTPUT / row["video"]).is_file():
        media.append({"type": "video", "label": "实机录像", "src": row["video"]})
        records += f' · <a href="{key}/record.json">录像事件</a>'
    if row.get("error"):
        records += f" · {escape(row['error'])}"
    records += preview_html(row.get("preview"))
    (destination / "check.json").write_text(json.dumps(row, ensure_ascii=False, indent=2), encoding="utf-8")

    boundary = key in ("test_wind_blocked", "test_wind_stop", "test_wind_trace_stop")
    if boundary:
        group, group_name = "boundary", "受阻对照"
    elif key in EXPANDED_DETAILS:
        group, group_name = "compat", "兼容性扩测"
    elif key.startswith("test_"):
        group, group_name = "extra", "临时配方"
    else:
        group, group_name = "included", "自带配方"
    status = "通过" if row["passed"] else "待复验"
    detail = f"{row['count']} 份实际作用" if row["passed"] else status
    if boundary and row["passed"]:
        detail = "未受理 · 未扣费" if not row["accepted"] else "1 / 3 段 · 途中中断"
    return dict(key=key, name=row["label"], group=group, groupName=group_name, detail=detail,
                summary=DETAILS.get(key) or EXPANDED_DETAILS[key], status=status, search=row["label"], media=media, records=records)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reports", nargs="+", type=Path)
    parser.add_argument("--run-result", type=Path)
    arguments = parser.parse_args()
    OUTPUT.mkdir(parents=True, exist_ok=True)
    rows = read_rows(arguments.reports)
    with ThreadPoolExecutor(max_workers=2) as pool:
        entries = list(pool.map(publish, rows.values()))
    if arguments.run_result:
        registration = json.loads(arguments.run_result.read_text(encoding="utf-8"))["result"]["Result"]["registration"]
        (OUTPUT / "rejections.json").write_text(json.dumps(registration, ensure_ascii=False, indent=2), encoding="utf-8")
    (OUTPUT / "check.json").write_text(json.dumps(list(rows.values()), ensure_ascii=False, indent=2), encoding="utf-8")
    navigation = ('<a href="check.json">全部实机核对记录</a> · <a href="wind-obstacle.mp4">引风步受阻对照</a>'
                  ' · <a href="rejections.json">登记拒绝记录</a>')
    if (OUTPUT / "wall-grid-comparison.mp4").is_file():
        navigation += ' · <a href="wall-grid-comparison.mp4">岩垒新旧间距对照</a>'
    (OUTPUT / "index.html").write_text(render_gallery(
        "法术词条编排 · 原版实机", entries, navigation, preferred="wall_separated",
        notice="录像按游戏世界时间播放。展开验收记录可以核对实际结果与施放前预览。"
    ), encoding="utf-8")


if __name__ == "__main__":
    main()
