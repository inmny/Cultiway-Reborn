"""按游戏导出的事件时点取前后画格。"""

import argparse
import json
from pathlib import Path
import shutil
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("record", type=Path, help="游戏导出的 record.json")
    parser.add_argument("marker", help="完整事件名")
    parser.add_argument("--take", type=int, default=1, help="同名事件从第几次取，默认第一次")
    parser.add_argument("--offsets", type=float, nargs="+", default=[-.04, 0, .04, .12],
                        help="相对事件时点的世界秒数")
    parser.add_argument("--out", type=Path, required=True, help="取出的图片目录")
    args = parser.parse_args()

    record = json.loads(args.record.read_text(encoding="utf-8"))
    matches = [event for event in record["events"] if event["Marker"] == args.marker]
    if not 1 <= args.take <= len(matches):
        parser.error(f"实录里找到 {len(matches)} 次「{args.marker}」")
    times = record["frameTimes"]
    if not times:
        parser.error("这份实录没有画格")

    args.out.mkdir(parents=True, exist_ok=True)
    moment = matches[args.take - 1]["Time"]
    clip = args.record.parent / "battle.mp4"
    samples = []
    for index, offset in enumerate(args.offsets):
        frame = min(range(len(times)), key=lambda number: abs(times[number] - moment - offset))
        image = args.out / f"{index:02d}.png"
        raw = args.record.parent / "frames" / f"frame_{frame:05d}.png"
        if raw.is_file():
            shutil.copyfile(raw, image)
            source = "导出原帧"
        else:
            if not clip.is_file():
                parser.error("找不到导出原帧，也找不到同目录的 battle.mp4")
            subprocess.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{times[frame] - times[0]:.6f}",
                            "-i", str(clip), "-frames:v", "1", "-threads", "1", str(image)], check=True)
            source = "成片按世界时间取帧"
        samples.append({"offset": offset, "sampledOffset": round(times[frame] - moment, 4),
                        "frame": frame, "source": source, "image": str(image.resolve())})
    print(json.dumps(samples, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
