"""把 review_spell_ink.script 导出的两层实机画面拼成分页图册，筛出需要人工复看的条目。"""
import argparse
import csv
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def coverage(mask, threshold):
    """只读取可见像素。落到取景外的部分不计入遮挡。"""
    hist = mask.histogram()
    return sum(hist[threshold:]) / max(1, sum(hist))


def measure(folder, frame):
    """人物用演武场的当前脚点和身高定位，地面层永远不算遮人。"""
    with Image.open(folder / (frame["file"] + "a.png")) as a, Image.open(folder / (frame["file"] + "b.png")) as b:
        front = a.convert("RGBA")
        mask = front.getchannel("A")
        image = Image.alpha_composite(b.convert("RGBA"), front)
    alpha = image.getchannel("A")
    bounds = alpha.point(lambda n: 255 if n > 40 else 0).getbbox()
    edge = bool(bounds and (min(bounds[:2]) == 0 or bounds[2] == image.width or bounds[3] == image.height))
    blocked = 0
    for x, y, h in frame["bodies"]:
        r = max(2, h // 5)
        box = max(0, x-r), max(0, y-h), min(image.width, x+r), min(image.height, y)
        if box[2] > box[0] and box[3] > box[1]:
            blocked = max(blocked, coverage(mask.crop(box), 204))
    return dict(frame, area=coverage(alpha, 40), edge=edge, blocked=blocked, preview=image)


def evaluate(folder, entry):
    """对起手、出手和第一次接触分别取样。面积、遮挡和反馈只是候选提示。"""
    frames = [measure(folder, f) for f in entry["frames"]]
    active = [f for f in frames if f["released"]]
    contacts = [f for f in frames if f["contact"]]
    peak = max(active or frames, key=lambda f: f["area"])
    blocked = sum(f["blocked"] > .8 for f in frames)
    flags = []
    if not active or peak["area"] == 0:
        flags.append("未采到主体")
    elif peak["area"] < .00025:
        flags.append("尺寸偏小")
    if peak["area"] > .43 or sum(f["edge"] for f in frames) >= 3:
        flags.append("过大或持续触边")
    if blocked >= 3:
        flags.append("多帧遮人")
    # 落地后可能到下一拍才返还地格变化，给延后生效的画面留一个采样间隔。
    feedback = [f for f in frames if any(0 <= f["time"] - c["time"] <= .28 for c in contacts)]
    if contacts and not any(f["area"] for f in feedback):
        flags.append("接触后未采到反馈")
    if entry["peak"] > 4096 or entry["extra"] > 1536:
        flags.append("绘制量高")
    first = next((f for f in frames if f["area"]), frames[0])
    last = max(feedback or active or frames, key=lambda f: f["area"])
    candidates = [f for f in frames if f["area"] and f["time"] > peak["time"]]
    if last is peak and candidates:
        last = candidates[0]
    samples = sorted([first, peak, last], key=lambda f: f["time"])
    row = [entry["id"], entry["title"], entry["material"], f'{peak["area"]:.3%}', blocked,
           entry["peak"], entry["extra"], "、".join(flags)]
    return row, samples


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="游戏脚本返回的文件夹")
    parser.add_argument("--font", default="/usr/share/fonts/opentype/noto/NotoSansCJK-Medium.ttc")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    output = args.output or args.folder / "pages"
    output.mkdir(parents=True, exist_ok=True)
    entries = (args.folder / "index.jsonl").read_text(encoding="utf-8-sig").splitlines()
    font = ImageFont.truetype(args.font, 22)
    small = ImageFont.truetype(args.font, 16)
    with (output / "检查.csv").open("w", encoding="utf-8-sig", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(["编号", "名称", "材质", "最大画面占比", "遮挡帧数", "采样峰值笔数", "附加峰值", "复看提示"])
        for i, line in enumerate(entries):
            row, samples = evaluate(args.folder, json.loads(line))
            writer.writerow(row)
            if i % 6 == 0:
                page = Image.new("RGB", (1184, 226 * min(6, len(entries) - i)), "#111f27")
                draw = ImageDraw.Draw(page)
            y = i % 6 * 226
            draw.text((24, y+28), row[1], font=font, fill="#ffdfa0")
            draw.text((24, y+70), row[0], font=small)
            draw.text((24, y+100), f"{row[3]}    {row[5]} 笔", font=small, fill="#9fe1d7")
            draw.text((24, y+136), row[-1].replace("、", "\n"), font=small, fill="#e9b2a7")
            for n, f in enumerate(samples):
                image = f["preview"]
                board = Image.new("RGB", image.size, "#395348")
                marks = ImageDraw.Draw(board)
                for x, foot, h in f["bodies"]:
                    marks.ellipse((x-4, foot-2, x+4, foot+2), fill="#a2c09a")
                board.paste(image, mask=image.getchannel("A"))
                board.thumbnail((240, 200), Image.Resampling.LANCZOS)
                x = 370 + n * 270
                page.paste(board, (x, y+12))
                draw.text((x+6, y+14), f'{f["time"]:.2f} s', font=small)
            if i % 6 == 5 or i == len(entries)-1:
                page.save(output / f"{i//6 + 1:02}.png")


if __name__ == "__main__":
    main()
