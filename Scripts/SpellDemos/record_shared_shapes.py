#!/usr/bin/env python3
"""组合样板的正式施放、范围检查及两个视角的并排录像。"""
import argparse
import json
import os
import shutil
import subprocess
from pathlib import Path

from common import with_construction_fixtures, PROJECT, caption_font, write_json

GROUPS = {
    "shot": ("碎块飞射", {"Rock.Shot": "飞石", "Ice.Shot": "飞冰"}),
    "rain": ("碎块落雨", {"Rock.Rain": "落石雨", "Ice.Rain": "飞冰雨"}),
    "sword": ("单柄凝剑", {"Gold.Sword": "凝金剑", "Ice.Sword": "凝冰剑", "Fire.Sword": "凝火剑"}),
    "array": ("环身剑阵", {"Gold.Array": "凝金剑阵", "Ice.Array": "凝冰剑阵", "Fire.Array": "凝火剑阵"}),
}
NAMES = {key: name for _, cases in GROUPS.values() for key, name in cases.items()}
VIEWS = {"native": "原版视角", "worldfall": "Worldfall 视角"}


def run(view, cases, video, output):
    """复用既有测试世界与调试通道，正式能力来自游戏自身目录。"""
    if not os.environ.get("CULTIWAY_DEV_ACTIVE"):
        raise RuntimeError("请通过 develop 的 dev.py exec 运行")
    import baseline_scenarios as baseline

    folder = output / view
    folder.mkdir(parents=True, exist_ok=True)
    shutil.copytree(PROJECT / "Scripts/WorldSaveTests/Fixtures/world-format-1", folder / "input-world",
                    dirs_exist_ok=True)
    source = Path(__file__).with_name("verify_body_footwork.script").read_text().split("var bindingType =", 1)[0]
    source = source.replace('Path.Combine(root, "artifacts/skill_rebuild/body-footwork")',
                            json.dumps(str(folder), ensure_ascii=False))
    source = source.replace('Path.Combine(root, "Scripts/WorldSaveTests/Fixtures/world-format-1")',
                            'Path.Combine(folder, "input-world")')
    source = source.replace("    ConstructedAbilityService.Register(d);\n", "")
    body = with_construction_fixtures(Path(__file__).with_suffix(".script").read_text(), "SharedShape")
    args = "new[] { " + ", ".join(json.dumps(key) for key in cases) + " }"
    body = body.replace("EXAMPLES", args).replace("VIEW_WORLDFALL", str(view == "worldfall").lower())
    body = body.replace("RECORD_VIDEO", str(video).lower())
    script = folder / "input.script"
    script.write_text(source + "\n" + body)
    connected = baseline.connect(False, validate_runtime=False)
    write_json(folder / "connection.json", connected)
    result = baseline.call("run", str(script), "470000")
    write_json(folder / "result.json", result)
    print(json.dumps(result, ensure_ascii=False), flush=True)
    if not result["passed"]:
        raise RuntimeError("存在未通过场景，详见各段的结果与现场记录")


def encode(folder, destination, name, view):
    """以录制的世界时间差还原速度，保留分帧的开始与结算画面。"""
    recording = json.loads((folder / "recording.json").read_text())
    frames = recording["frames"]
    if len(frames) < 4:
        raise RuntimeError("缺少逐帧实录：" + str(folder))
    entries = ["ffconcat version 1.0"]
    for current, next_frame in zip(frames, frames[1:]):
        gap = next_frame["time"] - current["time"]
        if gap > 0:
            entries += [f"file 'frames/{current['frame']:05d}.png'", f"duration {gap:.8f}"]
    entries += [f"file 'frames/{frames[-1]['frame']:05d}.png'", "duration 0.22",
                f"file 'frames/{frames[-1]['frame']:05d}.png'"]
    (folder / "frames.ffconcat").write_text("\n".join(entries) + "\n")
    (folder / "caption.txt").write_text(f"{name}　·　{VIEWS[view]}")
    font = caption_font()
    video = f"drawtext=fontfile='{font}':textfile=caption.txt:fontsize=26:fontcolor=white:box=1:boxcolor=black@0.65:x=20:y=18"
    if view == "worldfall":
        # 原始相机输出保留。对照片裁到交战区，方便看清实际凝形。
        span = .65 if folder.name.endswith(".Rain") else .53
        video = f"crop=iw*{span}:ih*{span},scale=960:540:flags=neighbor," + video
    hit = next(event for event in recording["events"] if event["kind"] == "contact" and event["HealthLost"] > 0)
    hit_time = max(0, hit["WorldTime"] - frames[0]["time"])
    (folder / "hit.txt").write_text(f"实际命中 · 扣血 {hit['HealthLost']}")
    video += (f",drawtext=fontfile='{font}':textfile=hit.txt:fontsize=23:fontcolor=white:box=1:"
              f"boxcolor=black@0.65:x=20:y=h-th-20:enable='between(t,{hit_time:.6f},{hit_time + .68:.6f})'")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-i", "frames.ffconcat",
                    "-vf", video, "-r", "30", "-pix_fmt", "yuv420p", "-c:v", "libx264", "-crf", "18",
                    "-movflags", "+faststart", str(destination)], cwd=folder, check=True)
    duration = subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                                        "-of", "csv=p=0", str(destination)], text=True)
    return float(duration)


def compare(output):
    """每种法术的原版视角与 Worldfall 同屏，结束后用末帧补齐时间差。"""
    delivery = output / "对照"
    delivery.mkdir(exist_ok=True)
    rows = []
    for key, (title, examples) in GROUPS.items():
        pieces = []
        for case, name in examples.items():
            views = []
            for view in VIEWS:
                folder = output / view / case
                result = json.loads((folder / "result.json").read_text())
                if not result["passed"]:
                    raise RuntimeError("仍有未通过的实机段：" + str(folder))
                clip = delivery / f"{case}-{view}.mp4"
                seconds = encode(folder, clip, name, view)
                views.append((view, clip, seconds, result))
            duration = max(item[2] for item in views)
            filters = ";".join(f"[{i}:v]tpad=stop_mode=clone:stop_duration={duration - item[2] + .06:.6f}[v{i}]"
                               for i, item in enumerate(views)) + ";[v0][v1]hstack=inputs=2[v]"
            combined = delivery / f"{case}.mp4"
            subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(views[0][1]), "-i", str(views[1][1]),
                            "-filter_complex", filters, "-map", "[v]", "-t", f"{duration:.6f}", "-c:v", "libx264",
                            "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(combined)], check=True)
            pieces.append(combined.name)
            rows.append({"case": case, "title": name, "movie": combined.name, "seconds": duration,
                         "views": {view: result for view, _, _, result in views}})
        (delivery / f"{key}.ffconcat").write_text("ffconcat version 1.0\n" + "".join(f"file '{file}'\n" for file in pieces))
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-i", f"{key}.ffconcat", "-c", "copy",
                        "-movflags", "+faststart", f"{title}.mp4"], cwd=delivery, check=True)
    write_json(delivery / "结果.json", {"passed": True,
                                       "display": "左为原版相机，右为 Worldfall 实际发布帧的交战区裁切",
                                       "cases": rows})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--view", choices=tuple(VIEWS), default="native")
    parser.add_argument("--case", nargs="+", choices=tuple(NAMES), default=tuple(NAMES))
    parser.add_argument("--output", type=Path)
    parser.add_argument("--record", action="store_true")
    parser.add_argument("--compare", action="store_true")
    options = parser.parse_args()
    output = options.output or Path(os.environ["CULTIWAY_DEV_OUTPUT"]) / "shared-shapes"
    output = output.resolve()
    if options.compare:
        compare(output)
    else:
        run(options.view, options.case, options.record, output)


if __name__ == "__main__":
    main()
