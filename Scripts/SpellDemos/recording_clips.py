"""保留录像证据与编码流程，与测试场景和战技编辑无关。"""
import json
import subprocess
from pathlib import Path
from common import PROJECT, caption_font, file_sha256, same_recording, write_json


def encode(case, folder, output, native, label=None, milestone=None, skip_initial=0,
           crop_worldfall=True, worldfall_crop=None, recording=None):
    """按真实世界时间差编码；宽主体可明确调整裁切，不插入离线动作。"""
    data = json.loads((folder / "recording.json").read_text())
    frames = data["frames"][skip_initial:]
    gaps = [b["time"] - a["time"] for a, b in zip(frames, frames[1:])]
    if not gaps or any(gap <= 0 for gap in gaps):
        raise RuntimeError("缺少连续且递增的世界时间：" + str(folder))
    durations = gaps + [1 / 24]
    timeline = [0.0]
    for duration in durations:
        timeline.append(timeline[-1] + duration)
    lines = []
    for frame, duration in zip(frames, durations):
        lines += [f"file 'frames/{frame['frame']:05d}.png'", f"duration {duration:.9f}"]
    lines.append(f"file 'frames/{frames[-1]['frame']:05d}.png'")
    (folder / "frames.ffconcat").write_text("\n".join(["ffconcat version 1.0", *lines]) + "\n")
    view = "原版独立安装" if native else "Worldfall"
    name = label or case
    title = f"{name} · {view} · 世界时间常速"
    (folder / "title.txt").write_text(title)
    filters = [] if native or not crop_worldfall else [worldfall_crop or ("crop=iw/2:ih/2:iw*0.05:ih*0.1" if case == "flying" else "crop=iw/2:ih/2")]
    filters.append("scale=960:540:flags=" + ("neighbor" if native else "bicubic"))
    font = caption_font()
    filters.append(f"drawtext=fontfile='{font}':textfile='title.txt':fontsize=21:fontcolor=white:box=1:boxcolor=black@0.65:x=16:y=14")
    stages = []
    for index, frame in enumerate(frames):
        stage_name = frame["stage"]
        if frame.get("staggered") and stage_name == "身体控制归还":
            stage_name = "动作已收回，实际停顿仍生效"
        if not stages or stages[-1]["name"] != stage_name:
            stages.append(dict(name=stage_name, first=index, last=index))
        else:
            stages[-1]["last"] = index
    for index, stage in enumerate(stages):
        caption = f"stage-{index}.txt"
        prefix = milestone or ("4.24 连续抓投" if case.startswith("throw") else "4.23 接触关系验证")
        (folder / caption).write_text(prefix + " · " + stage["name"])
        start, end = timeline[stage["first"]], timeline[stage["last"] + 1]
        filters.append(f"drawtext=fontfile='{font}':textfile='{caption}':fontsize=20:fontcolor=white:box=1:boxcolor=black@0.65:x=16:y=h-th-14:enable='between(t,{start:.6f},{end:.6f})'")
    movie = output / f"{case}.mp4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-safe", "0", "-f", "concat", "-i", "frames.ffconcat",
                    "-vf", ",".join(filters), "-r", "24", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", str(movie)],
                   cwd=folder, check=True)
    metadata = json.loads((folder / "metadata.json").read_text())
    evidence = dict(case=case, name=name, view=data["view"], movie=str(movie), recording=str(folder / "recording.json"),
                    definition=str(folder / "definition.json"), result=str(folder / "result.json"),
                    duration=timeline[-1], frames=len(frames), maxWorldGap=max(gaps), stages=stages,
                    worldfallCrop=None if native or not crop_worldfall else filters[0],
                    trimmedInitialFrames=skip_initial, worldStart=frames[0]["time"], worldEnd=frames[-1]["time"],
                    events=data["events"], version=metadata["version"])
    if recording is not None:
        evidence.update(recordingEnvironment=recording, files=specialized_files(evidence, movie))
    write_json(output / f"{case}.json", evidence)
    print(movie, flush=True)
    return evidence


def specialized_files(entry, movie):
    return dict(movie=file_sha256(movie), result=file_sha256(Path(entry["result"])),
                recording=file_sha256(Path(entry["recording"])))


def existing_clips(output, keys, recording):
    """共用输出目录只接纳同一运行版本的原片，核对的是将被拼接的实际文件。"""
    entries = {}
    for key in keys:
        try:
            entry = json.loads((output / f"{key}.json").read_text())
        except FileNotFoundError:
            continue
        try:
            expected = entry["recordingEnvironment"]
            if (recording is not None and entry["case"] == key and entry["view"] == recording["view"]
                    and same_recording(expected, recording)
                    and entry["files"] == specialized_files(entry, output / f"{key}.mp4")):
                entries[key] = entry
                continue
        except (OSError, KeyError):
            pass
        raise ValueError(f"已有片段的版本或文件不符：{key}。请换目录或重新录制该段")
    return entries


def require_archive_directory(output, keys):
    """历史画面的重新编码使用独立目录，保留原有验收文件。"""
    if any((output / f"{key}.json").exists() for key in keys):
        raise ValueError("历史画面请重新编码到新目录")
