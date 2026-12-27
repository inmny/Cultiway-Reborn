"""给实机捕获加镜头、章节和下方说明。保留正常播放速度，冲锋额外附带慢放。"""
from pathlib import Path
import json
import subprocess
import sys
import tempfile

# 每项为起始段落与保留的画面宽度。放大只裁去镜头外围，不改变战斗。
scenes = {
    "practicum": ("白石皇家魔法学院", [(0,1)]),
    "tribunal": ("银翼骑士团", [(0,1)]),
    "mandala": ("修仙宗门", [(0,1)]),
    "expedition": ("自由冒险者公会", [(0,1),(6,.41),(8,1)]),
    "college": ("白石皇家魔法学院", [(0,1)]),
    "banner": ("银翼骑士团", [(0,1)]),
    "lineage": ("修仙宗门", [(0,1)]),
    "guild": ("自由冒险者公会", [(0,1),(6,.35),(7,1)]),
    "autoport": ("自主发展", [(0, .9)]),
    "conduit": ("魔导工程", [(0, 1)]),
    "haven": ("浮空城", [(0, 1), (1, .96), (2, 1)]),
    "divert": ("紧急着陆", [(0, 1)]),
    "revival": ("失传与复兴", [(0, 1), (1, .57), (2, 1), (5, .74)]),
    "offshoot": ("两地分化", [(0, 1)]),
    "ritual": ("三人合术", [(0, .82)]),
    "edict": ("禁咒与替补", [(0, .93)]),
    "convergence": ("洞天合术", [(0, .94)]),
    "company": ("混编小队", [(0, .78)], 1),
    "front": ("领域交锋", [(0, 1)]),
    "pasture": ("牧场与军需", [(0, .92), (2, 1)]),
    "mixed": ("牛马同栏", [(0, .92), (2, 1)]),
    "theory": ("两部作品", [(0, .84), (7, .90)]),
    "flow": ("运气与凝形", [(0, .68), (3, 1), (6, .78)]),
    "wings": ("化翼", [(0, 1)], 0),
    "succession": ("师承分流", [(0, .76), (5, .90)]),
    "redeem": ("誓言与赎罪", [(0, .90), (1, .55), (2, .90), (3, .55), (4, .90),
                         (5, .58), (6, .90), (7, .73), (8, .90), (9, .63), (13, .90)]),
    "drill": ("牛马 · 营队合练", [(0, .97), (2, .7)]),
    "cross-dragon": ("青龙 · 原班过界", [(0, .88)]),
    "cross-shell": ("玄武 · 原班过界", [(0, .74)]),
    "patrol-dragon-crew": ("青龙 · 洞天合战", [(0, .94)]),
    "balance-horse": ("战马 · 稳身与落马", [(0, .70)], 3),
    "tandem-ox-bite": ("牛 · 合击", [(0, .65)]),
    "tandem-tiger-bite": ("白虎 · 扑击", [(0, .62)]),
    "tandem-horse": ("灵马 · 骑射", [(0, .79)]),
    "tandem-eagle": ("鹰 · 迎击", [(0, .8)]),
    "tandem-wyvern": ("飞龙 · 空战", [(0, 1)]),
    "tandem-dragon": ("青龙 · 协同", [(0, .96)]),
    "voyage-dragon": ("青龙 · 双人御龙", [(0, .99)]),
    "voyage-shell": ("玄武 · 双人浮渡", [(0, .77)]),
    "patrol-eagle": ("鹰 · 洞天", [(0, .8), (1, .94)]),
    "ride-ox": ("牛 · 乘坐", [(0, .52)]),
    "ride-horse": ("马 · 乘坐", [(0, .52)]),
    "ride-tiger": ("白虎 · 乘坐", [(0, .52)]),
    "fight-ox": ("牛 · 骑剑", [(0, .62)], 1),
    "fight-horse": ("马 · 骑枪", [(0, .78)], 1),
    "fight-tiger": ("白虎 · 骑射", [(0, .79)], 1),
    "casting-horse": ("马 · 施法", [(0, .9)]),
    "duel-horse": ("战马 · 遭遇战", [(0, .81)]),
    "duel-ox": ("牛 · 遭遇战", [(0, .81)]),
    "duel-tiger": ("白虎 · 遭遇战", [(0, .81)]),
    "growth": ("两条修行路", [(0, .88)]),
    "study": ("常备模型", [(0, .88)]),
    "research": ("试稿与发表", [(0, .88), (2, .55), (4, .88)]),
    "passage": ("携术入界", [(0, .88), (1, .50), (3, .88)]),
    "books": ("著书传习", [(0, .88)]),
    "admissions": ("人口册授业", [(0, .88)]),
    "council": ("分院迁驻", [(0, .88)]),
    "oath": ("誓言与责任", [(0, .88), (1, .52), (2, .88), (3, .52), (4, .88), (7, .52), (8, .88), (9, .52), (10, .88)]),
    "cavalry": ("主世界骑战", [(0, .45)], 2),
    "inside": ("洞天骑战", [(0, .45), (4, 1)], 2),
    "domain": ("模型与领域", [(0, 1)]),
    "legacy": ("驻地遗产", [(0, .68)]),
}

style = """[Script Info]
ScriptType: v4.00+
PlayResX: 1536
PlayResY: 944
WrapStyle: 2
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Title,Noto Sans CJK SC,46,&H00E9F5FF,&H0,&H0,&H0,-1,0,0,0,100,100,1,0,1,0,0,4,0,0,0,1
Style: Detail,Noto Sans CJK SC,38,&H00E2E9EC,&H0,&H0,&H0,0,0,0,0,100,100,0,0,1,0,0,4,0,0,0,1
Style: Series,Noto Sans CJK SC,29,&H008AC6E9,&H0,&H0,&H0,-1,0,0,0,100,100,2,0,1,0,0,4,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""


def clock(t):
    h, rest = divmod(round(t * 100), 360000)
    m, rest = divmod(rest, 6000)
    return f"{h}:{m:02d}:{rest / 100:05.2f}"


def shot(folder, name, work):
    label, widths, *replay = scenes[name]
    result = json.loads((folder / f"{name}.json").read_text())
    assert result["ok"], name
    movie = Path(result["folder"]) / "battle.mp4"
    length = float(subprocess.check_output(["ffprobe", "-loglevel", "error", "-show_entries",
        "format=duration", "-of", "csv=p=0", movie]))
    marks = []
    for mark in result["marks"]:
        # 同一画面里受伤、失衡相继发生时只保留最后一个状态，避免空白片段。
        if marks and mark["at"] - marks[-1]["at"] < .08:
            marks.pop()
        marks.append(mark)
    marks[0]["at"] = 0
    if "--organizations" in sys.argv or "--institutions" in sys.argv:
        # 最后一页读完即止，省去关闭卷册时的背景和提示框。
        length=min(length,marks[-1]["at"]+(2.1 if name=="college" else 3.0))
    starts = [m["at"] for m in marks] + [length]
    parts, captions = [], []
    offset = 0

    def note(start, end, title, line):
        for kind, x, y, text in (("Series", 48, 851, ("组织议事  /  " if "--institutions" in sys.argv else "组织与势力  /  " if "--organizations" in sys.argv else "魔法与骑士  /  ") + label),
                                ("Title", 48, 901, title), ("Detail", 440, 880, line)):
            text = text.replace("{", "（").replace("}", "）")
            captions.append(f"Dialogue: 0,{clock(start)},{clock(end)},{kind},,0,0,0,,{{\\pos({x},{y})}}{text}\n")

    for i, m in enumerate(marks):
        a, b = starts[i:i + 2]
        # 居中放大实际入界人物，回到卷册前剪去切换视角的空镜。
        skip=max(0,b-a-2.35) if name=="guild" and m["title"]=="派驻" else 0
        b-=skip
        width = [w for j, w in widths if j <= i][-1]
        def segment(s, e, speed=1):
            parts.append(f"[0:v]trim=start={s}:end={e},setpts=(PTS-STARTPTS)*{speed},"
                         f"crop=trunc(iw*{width}/2)*2:trunc(ih*{width}/2)*2,"
                         f"scale=1536:818:flags=neighbor,setsar=1,fps=30[v{len(parts)}]")
        title = "洞天入口" if name == "inside" and i == 0 else m["title"]
        note(a + offset, b + offset, title, m["line"])
        segment(a, b)
        offset-=skip
        if i in replay:
            segment(a, b, 2)
            note(b + offset, 2*b - a + offset, "动作回放", "半速回看  ·  " + title)
            offset += b - a

    layout = style.replace("SC,38,", "SC,34,") if "--institutions" in sys.argv else style
    (work / "text.ass").write_text(layout + "".join(captions))
    streams = "".join(f"[v{i}]" for i in range(len(parts)))
    parts.append(f"{streams}concat=n={len(parts)}:v=1:a=0,pad=1536:944:0:0:color=0x101c26,"
                 "drawbox=x=0:y=818:w=iw:h=3:c=0x5ba99b:t=fill,"
                 "drawbox=x=398:y=846:w=2:h=68:c=0x486070:t=fill,ass=text.ass[out]")
    out = work / f"{name}.mp4"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-filter_complex_threads", "3",
        "-i", movie, "-filter_complex", ";".join(parts), "-map", "[out]", "-c:v", "libx264",
        "-pix_fmt", "yuv420p", "-threads", "5", "-crf", "16", "-preset", "veryfast",
        "-r", "30", "-movflags", "+faststart", out], cwd=work, check=True)
    print(name, round(length + offset, 1), flush=True)
    return out


def join(work, paths, out):
    (work / "pieces.txt").write_text("".join(f"file '{p.name}'\n" for p in paths))
    markers = [";FFMETADATA1"]
    start = 0
    for path in paths:
        length = float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries",
            "format=duration", "-of", "csv=p=0", path]))
        end = start + round(length * 1000)
        markers += ["[CHAPTER]", "TIMEBASE=1/1000", f"START={start}", f"END={end}",
                    "title=" + scenes[path.stem][0]]
        start = end
    (work / "chapters.txt").write_text("\n".join(markers) + "\n")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", "pieces.txt",
        "-f", "ffmetadata", "-i", "chapters.txt", "-map", "0:v:0", "-map_chapters", "1",
        "-c", "copy", "-movflags", "+faststart", out], cwd=work, check=True)


if __name__ == "__main__":
    folder, destination = [Path(p).resolve() for p in sys.argv[1:3]]
    destination.mkdir(parents=True, exist_ok=True)
    groups = [
        ("01-模型与魔网", "growth study research passage"),
        ("02-传承与学院", "books admissions council"),
        ("03-誓言与骑战", "oath cavalry inside"),
        ("04-领域与遗产", "domain legacy"),
    ]
    collection = "魔法与骑士-实机合集"
    if "--mounted" in sys.argv[3:]:
        groups = [
            ("01-牛与骑剑", "ride-ox fight-ox duel-ox"),
            ("02-马与骑枪施法", "ride-horse fight-horse casting-horse duel-horse"),
            ("03-白虎与骑射", "ride-tiger fight-tiger duel-tiger"),
            ("04-洞天骑战", "inside"),
        ]
        collection = "骑乘与骑战-实机合集"
    if "--sky" in sys.argv[3:]:
        groups = [
            ("01-并肩作战", "tandem-tiger-bite tandem-ox-bite tandem-horse duel-horse balance-horse"),
            ("02-飞行骑战", "tandem-eagle tandem-wyvern patrol-eagle"),
            ("03-双人御龙与浮渡", "voyage-dragon tandem-dragon voyage-shell"),
        ]
        collection = "骑乘协同与御龙-实机合集"
    if "--company" in sys.argv[3:]:
        groups = [
            ("01-牛马合练", "drill"),
            ("02-青龙过界与合战", "cross-dragon patrol-dragon-crew"),
            ("03-玄武过界", "cross-shell"),
        ]
        collection = "驯养军制与跨界编队-实机合集"
    if "--lineages" in sys.argv[3:]:
        groups = [
            ("01-魔法理论与学派形成", "theory"),
            ("02-斗气运用与化翼", "flow wings"),
            ("03-自创流派与师承分化", "succession"),
            ("04-誓言与赎罪", "redeem"),
        ]
        collection = "魔法与骑士-学派与流派实机合集"
    if "--concord" in sys.argv[3:]:
        groups = [
            ("05-多人仪式与禁咒", "ritual edict convergence"),
            ("06-军团协同", "company"),
            ("07-领域交锋", "front"),
            ("08-牧场选育与调拨", "pasture"),
        ]
        collection = "魔法与骑士-合术军团与牧场实机合集"
    if "--pasture" in sys.argv[3:]:
        groups = [("牛马同栏", "mixed"), ("出生与领用", "pasture")]
        collection = "牧场与牲畜-实机合集"
    if "--civilization" in sys.argv[3:]:
        groups = [("09-魔导工程", "conduit"), ("10-浮空城与迫降", "haven divert"),
                  ("11-分化失传与复兴", "offshoot revival"), ("双城自主建造", "autoport")]
        collection = "魔导工程与浮空城-实机合集"
    if "--organizations" in sys.argv[3:]:
        groups = [("01-白石皇家魔法学院","college"), ("02-银翼骑士团","banner"),
                  ("03-修仙宗门","lineage"), ("04-自由冒险者公会","guild")]
        collection = "统一组织与势力演化-实机合集"
    if "--institutions" in sys.argv[3:]:
        groups = [("01-学院实修与研究","practicum"), ("02-骑士团护送与违誓","tribunal"),
                  ("03-宗门改阵与守密","mandala"), ("04-公会远征与分配","expedition")]
        collection = "社会行为与制度-实机合集"
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        work = Path(tmp)
        all_shots = []
        for title, names in groups:
            paths = [shot(folder, name, work) for name in names.split()]
            join(work, paths, destination / (title + ".mp4"))
            all_shots.extend(paths)
        join(work, all_shots, destination / (collection + ".mp4"))
