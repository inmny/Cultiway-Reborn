#!/usr/bin/env python3
"""从正式技能栏分批录制基础法术系列，发布有实机证据的组合。"""

import argparse
from binascii import crc32
from hashlib import file_digest, sha256
import json
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory

from record_rice_field_arts import FIXTURE, PROJECT, SCRIPTS, encode
from spell_affix_notes import recipe_affixes


SERIES = PROJECT / "Content" / "SpellSeries"
SCENES = SCRIPTS / "SpellSeriesScenes"
GALLERY = PROJECT / "artifacts" / "pixelfx"


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path, value):
    with TemporaryDirectory(dir=path.parent) as folder:
        temporary = Path(folder) / path.name
        temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        temporary.replace(path)


def basic_spell_scenes():
    specs = (SCRIPTS / "record_basic_spells.script").read_text(encoding="utf-8")
    return re.findall(r'\(key:\s*"([^"]+)",\s*id:\s*"([^"]+)"', specs)


def series_content():
    """按游戏的加载顺序读取配方，含接续使用的隐藏配方。"""
    content = PROJECT / "Content"
    recipes = {}
    for path in [content / "SpellPatterns.json", *sorted((content / "SpellPatternBatches").glob("*.json"))]:
        for recipe in read_json(path):
            recipes[recipe["id"]] = recipe
    series = [read_json(path) for path in sorted(SERIES.glob("*.json"))]
    for item in series:
        for support in item.get("support", []):
            recipes[support["id"]] = support
        for branch in item["branches"]:
            recipe = branch.get("recipe")
            if recipe:
                recipes[recipe["id"]] = recipe
    return series, recipes


def manifest(content=None):
    """旧配方的正式名称、逐招分支和原版场景各读一次。"""
    scenes = basic_spell_scenes()
    first = {}
    for key, spell in scenes:
        first.setdefault("basic." + spell, key)
    series, recipes = content or series_content()
    scene_changes = {
        key: change for path in sorted(SCENES.glob("*.json"))
        for key, change in read_json(path).items()
    }
    scene_ids = {key for key, _ in scenes}
    for item in series:
        for branch in item["branches"]:
            recipe = branch.get("recipe") or recipes.get(branch.get("use"))
            if recipe is None:
                continue
            film = dict(branch.get("film") or {})
            film.update(scene_changes.get(recipe["id"], {}))
            if max(recipe.get("visualScale", 1), recipe.get("primaryVisualScale", 1)) > 1:
                film.setdefault("wide", True)
                film.setdefault("baseline", True)
                if item["spell"] in {"ember_star", "fireball.basic", "lightning.basic"}:
                    film.setdefault("normalSizeBaseline", True)
            scene = film.get("scene") or first.get(item["spell"])
            if scene is None and item["spell"] in {"ember_star", "fireball.basic", "lightning.basic"}:
                scene = first["basic.water_orb"]
            scene = scene if scene in scene_ids else None
            capture_config = {key: value for key, value in film.items()
                              if key not in {"setup", "existing", "comparison", "grand"}}
            signature = sha256(json.dumps([recipe, scene, capture_config], sort_keys=True).encode()).hexdigest()
            yield item, branch, {"id": recipe["id"], "name": recipe["name"], "spell": item["spell"],
                                  "scene": scene, "film": film, "signature": signature}


def existing_film(gallery, take):
    """历史原片只有实录编号一致且通过原检查时才进入新的系列。"""
    hint = take["film"].get("existing")
    if not hint:
        return None
    video = gallery / hint.removeprefix("artifacts/pixelfx/")
    if not video.resolve().is_relative_to(gallery.resolve()) or not video.is_file():
        return None
    original_check = video.with_name("check.json")
    record = video.with_name("record.json")
    if not original_check.is_file() or not record.is_file():
        return None
    evidence = read_json(original_check)
    settings = read_json(record).get("settings") or {}
    identity = {settings.get(key) for key in ("entryId", "id", "recipe", "entry", "variant")
                if isinstance(settings.get(key), str)}
    if not evidence.get("passed") or take["id"] not in identity:
        return None
    return video


def gallery_series(gallery):
    """按基础术收录像。只有实际留下的片段和结果进入画廊。"""
    cards = {}
    reviews = grand_reviews(gallery)
    series, recipes = series_content()
    names = {"district.water_lane": "浅渠", "district.freeze_lane": "封冻水渠",
             "district.thaw_lane": "解冻水渠", "fireball.rain": "流星火雨"}
    names.update({item["spell"]: item["name"] for item in series})
    for item, branch, take in manifest((series, recipes)):
        key = take["id"]
        directory = gallery / "spell-series" / key
        check = directory / "check.json"
        report = read_json(check) if check.is_file() else {}
        original = existing_film(gallery, take)
        comparison = existing_comparison(gallery, take, original)
        matched = matching_baseline(gallery, key, take["signature"])
        if matched and not comparison:
            original = None
        video = original or (directory / "battle.mp4" if report.get("video") else None)
        card = cards.setdefault(item["spell"], {
            "id": "series-" + item["spell"].replace(".", "-").replace("_", "-"),
            "spell": item["spell"],
            "title": item["name"],
            "summary": item["summary"],
            "scenes": [], "records": [], "recordLabels": {}, "verified": 0,
            "total": len(item["branches"]),
            "grand": False,
        })
        media = []
        name = take["name"]
        passed = original is not None or recorded(gallery, key, take["signature"])
        paired = not needs_baseline(take) or bool(comparison) or matched
        if video is not None and video.is_file():
            label = "强化实录" if passed else "实录待复验"
            media.append({"view": label, "file": video.relative_to(gallery).as_posix()})
            card["verified"] += int(passed and paired)
        if comparison:
            media.append({"view": "旧版与新版 · 固定远景", "file": comparison})
        comparison = directory / "comparison.mp4"
        if not original and matched and comparison.is_file():
            label = "左原大小 · 右巨相" if take["film"].get("normalSizeBaseline") else "左原式 · 右巨相"
            media.append({"view": label, "file": comparison.relative_to(gallery).as_posix()})
        baseline = gallery / "spell-series" / (key + "_old") / "battle.mp4"
        if baseline.is_file():
            label = "原大小 · 同机位" if take["film"].get("normalSizeBaseline") else "原式 · 同机位"
            media.append({"view": label, "file": baseline.relative_to(gallery).as_posix()})
        if media:
            scene = {"label": name, "description": branch["description"], "media": media,
                     "affixes": recipe_affixes(recipes[key], recipes, names)}
            if take["film"].get("grand") and take["film"].get("wide") and passed and paired:
                approved = approved_grand(reviews, key, video)
                card["scenes"].insert(0, scene)
                card["grand"] |= approved
            else:
                card["scenes"].append(scene)
        evidence = original.with_name("check.json") if original else check
        if evidence.is_file():
            path = evidence.relative_to(gallery).as_posix()
            card["records"].append(path)
            outcome = ("通过" if paired else "同机位原式待录") if passed else report.get("error", "待复验")
            card["recordLabels"][path] = f"{name} · {outcome}"
    for card in cards.values():
        card["summary"] += f' 实机已通过 {card.pop("verified")} / {card.pop("total")} 种组合。'
        if not card.pop("grand"):
            card["summary"] += " 固定远景代表作待验收。"
    return {"id": "spell-series", "title": "基础法术系列", "cards": list(cards.values())}


def archive(capture, gallery, takes):
    """保留头尾完整的世界时间版本，同时保存原版事件和本次检查。"""
    results = []
    for take in takes:
        key = take["id"]
        path = capture / key / "check.json"
        if not path.is_file():
            print(f"{key} 未取得结果", file=sys.stderr)
            continue
        report = read_json(path)
        destination = gallery / "spell-series" / key
        destination.mkdir(parents=True, exist_ok=True)
        export = Path(report["export"]) if report.get("export") else None
        record = export / "record.json" if export else None
        if record and record.is_file():
            try:
                evidence = read_json(record)
                if encode(export, destination / "battle.mp4", evidence):
                    write_json(destination / "record.json", evidence)
                    report["video"] = "battle.mp4"
            except (OSError, subprocess.CalledProcessError) as error:
                report.update(passed=False, encodingError=str(error))
        if not report.get("video") and report.get("passed"):
            report.update(passed=False, error="未得到可播放的实机视频")
        report.pop("export", None)
        write_json(destination / "check.json", report)
        print(f"{key} {'通过' if report['passed'] else report.get('error', '待复验')}", flush=True)
        results.append(report)
    return results


def recorded(gallery, key, signature=None):
    """录像和同一次的正式验证都通过才计作已录。"""
    path = gallery / "spell-series" / key
    check = path / "check.json"
    record = path / "record.json"
    if not (check.is_file() and (path / "battle.mp4").is_file() and record.is_file() and
            read_json(check).get("passed") is True):
        return False
    evidence = read_json(record)
    settings = evidence.get("settings", {})
    previous = settings.get("variantSignature")
    return (settings.get("id") == key and len(evidence.get("frameTimes", ())) > 1 and
            (signature is None or previous is None or previous == signature))


def needs_baseline(take):
    return bool(take["film"].get("wide") and take["film"].get("baseline"))


def existing_comparison(gallery, take, original):
    relative = take["film"].get("comparison")
    if original is not None and relative:
        comparison = gallery / relative
        if comparison.resolve().is_relative_to(gallery) and comparison.is_file():
            return relative
    return None


def grand_reviews(gallery):
    record = gallery / "spell-series" / "grand-review.json"
    return read_json(record) if record.is_file() else {}


def approved_grand(reviews, key, video):
    proof = reviews.get(key)
    if not proof or video is None or not video.is_file():
        return False
    with video.open("rb") as clip:
        return proof.get("accepted") is True and proof.get("sha256") == file_digest(clip, "sha256").hexdigest()


def matching_baseline(gallery, key, signature=None):
    old_key = key + "_old"
    if not recorded(gallery, old_key, signature) or not recorded(gallery, key, signature):
        return False
    root = gallery / "spell-series"
    old = read_json(root / old_key / "record.json")["settings"]
    new = read_json(root / key / "record.json")["settings"]
    settings = ("fixture", "source", "aim", "camera", "zoom", "speed", "variantSignature")
    return all(old.get(setting) == new.get(setting) for setting in settings)


def pair_films(gallery, key):
    if not matching_baseline(gallery, key):
        return
    series = gallery / "spell-series"
    old = series / (key + "_old") / "battle.mp4"
    new = series / key / "battle.mp4"
    comparison = new.with_name("comparison.mp4")
    if comparison.is_file() and comparison.stat().st_mtime_ns >= max(old.stat().st_mtime_ns, new.stat().st_mtime_ns):
        return
    with TemporaryDirectory(dir=comparison.parent) as folder:
        output = Path(folder) / "comparison.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-i", str(old), "-i", str(new),
                        "-filter_complex", "[0:v][1:v]hstack=inputs=2:shortest=0", "-an", "-c:v", "libx264",
                        "-threads", "2", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(output)],
                       check=True)
        output.replace(comparison)


def record(args, takes):
    """借用已有的每招原版布景，实际施放时改走正式词条。"""
    for take in takes:
        variant = take.get("variant")
        if variant and recorded(args.gallery, variant, take["signature"]):
            report = read_json(args.gallery / "spell-series" / variant / "check.json")
            take["variantActionTimes"] = report.get("actionTimes")
    source = (SCRIPTS / "record_basic_spells.script").read_text(encoding="utf-8")
    for token, path in (("FILM_CELEBRATIONS", "film_celebrations.script"),
                        ("RECORD_SERIES_TAKE", "record_spell_series_take.script")):
        source = source.replace(f"// __{token}__", (SCRIPTS / path).read_text(encoding="utf-8"))
    with TemporaryDirectory(prefix="cultiway-spell-series-film-") as folder:
        folder = Path(folder)
        request = folder / "takes.json"
        script = folder / "film.script"
        capture = folder / "capture"
        write_json(request, takes)
        for token, value in {"SERIES": request, "FIXTURE": FIXTURE, "OUTPUT": capture, "CASE": "all"}.items():
            source = source.replace(f'"__{token}__"', json.dumps(str(value), ensure_ascii=False))
        script.write_text(source, encoding="utf-8")
        dev = PROJECT / ".agents" / "skills" / "develop" / "scripts" / "dev.py"
        command = [sys.executable, str(dev), "--worktree", str(args.worktree), "--name", args.environment,
                   "run", str(script), "--timeout", str(max(150, 45 + len(takes) * 55))]
        returncode = subprocess.run(command, cwd=PROJECT, stdout=subprocess.DEVNULL).returncode
        reports = archive(capture, args.gallery, takes)
        for key in {take.get("neutralOf") or take["id"].removesuffix("_old") for take in takes if needs_baseline(take)}:
            pair_films(args.gallery, key)
        return returncode == 0, len(reports) == len(takes) and all(report["passed"] for report in reports)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", default="", help="配方编号或基础术编号，用逗号分隔")
    parser.add_argument("--gallery", type=Path, default=GALLERY)
    parser.add_argument("--worktree", type=Path, default=PROJECT)
    parser.add_argument("--environment", default="default")
    parser.add_argument("--batch-size", type=int, default=8)
    parser.add_argument("--shard", type=int, default=0, help="从零起算的录制分组编号")
    parser.add_argument("--shards", type=int, default=1, help="本轮并行游戏环境数量")
    parser.add_argument("--resume", action="store_true", help="跳过已有实机通过的本轮组合")
    parser.add_argument("--grand-only", action="store_true", help="只取各招的固定远景代表作")
    parser.add_argument("--list", action="store_true", help="列出逐招的录像状态")
    parser.add_argument("--coverage", action="store_true", help="核对系列和实际录像的覆盖")
    parser.add_argument("--publish", action="store_true", help="每批录完即更新原画廊")
    args = parser.parse_args()
    args.gallery = args.gallery.resolve()
    args.worktree = args.worktree.resolve()
    if args.batch_size < 1:
        parser.error("每批至少有一个组合")
    if not 0 <= args.shard < args.shards:
        parser.error("录制分组编号必须在组数内")
    selected = set(filter(None, args.only.split(",")))
    takes = {}
    coverage = {}
    grand = {}
    reviewed = set()
    reviews = grand_reviews(args.gallery)
    for item, _, take in manifest():
        if args.grand_only and not (take["film"].get("grand") and take["film"].get("wide")):
            continue
        if crc32(item["spell"].encode()) % args.shards != args.shard:
            continue
        if selected and not selected.intersection((take["id"], item["spell"], item["spell"].removeprefix("basic."))):
            continue
        old = existing_film(args.gallery, take)
        complete = recorded(args.gallery, take["id"], take["signature"])
        has_base = matching_baseline(args.gallery, take["id"], take["signature"])
        needs_base = needs_baseline(take)
        prior_pair = existing_comparison(args.gallery, take, old)
        passed = bool((old or complete) and (not needs_base or has_base or prior_pair))
        coverage.setdefault(item["spell"], {})[take["id"]] = passed
        if take["film"].get("grand") and take["film"].get("wide"):
            grand[item["spell"]] = grand.get(item["spell"], False) or passed
            video = old if prior_pair else args.gallery / "spell-series" / take["id"] / "battle.mp4"
            if passed and approved_grand(reviews, take["id"], video):
                reviewed.add(item["spell"])
        if args.list:
            print(f'{item["spell"]}\t{take["id"]}\t{"已有实机" if complete or old else take["scene"] or "待布置"}')
        if not take["scene"]:
            continue
        missing_pair = needs_base and not (has_base or prior_pair)
        if not args.resume or not (complete or old) or missing_pair:
            takes[take["id"]] = take
        if needs_base and not prior_pair:
            key = take["id"] + "_old"
            neutral = take["film"].get("normalSizeBaseline")
            base = dict(take, id=key, name=item["name"] + (" · 原大小" if neutral else " · 原式"),
                        baseline=True, variant=take["id"])
            if neutral:
                base["neutralOf"] = take["id"]
            if not args.resume or not has_base:
                takes[key] = base
    if args.coverage:
        complete = [spell for spell, branches in coverage.items() if len(branches) >= 3 and all(branches.values())]
        print(json.dumps({"seriesWithBranches": len(coverage), "seriesWithAllFilms": len(complete),
                          "branches": sum(len(branches) for branches in coverage.values()),
                          "recorded": sum(sum(branches.values()) for branches in coverage.values()),
                          "seriesWithGrandPlanned": len(grand),
                          "seriesWithGrandFilms": sum(grand.values()),
                          "seriesWithGrandReviewed": len(reviewed),
                          "missingGrandFilms": [spell for spell in coverage if spell not in reviewed],
                          "missingFilms": {spell: [key for key, passed in branches.items() if not passed]
                                           for spell, branches in coverage.items() if spell not in complete}},
                         indent=2, ensure_ascii=False))
        return 0
    if args.list:
        return 0
    if not takes:
        parser.error("没有待录的组合")
    passed = True
    jobs = list(takes.values())
    for start in range(0, len(jobs), args.batch_size):
        game_ok, batch_ok = record(args, jobs[start:start + args.batch_size])
        passed &= game_ok and batch_ok
        if args.publish:
            subprocess.run([sys.executable, str(SCRIPTS / "publish_pixelfx_review.py"), "--root", str(args.gallery)],
                           cwd=PROJECT, check=True)
        if not game_ok:
            break
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
