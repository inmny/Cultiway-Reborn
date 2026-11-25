"""把本批已通过、失败和跳过的项目写成同一份可搜索目录。"""
from html import escape
import json
from urllib.parse import quote

from video_gallery import media_source, render_gallery

STATUSES = {"passed": "通过", "failed": "失败", "skipped": "跳过"}
FILE_LABELS = {"result": "结果", "image": "截图", "video": "视频", "capture": "补录记录",
               "definition": "实际构造", "original": "原始构造"}
VIEW_LABELS = {"native": "原版", "worldfall": "三维旁观", "firstperson": "第一人称"}
INDEX_FILE = "index.json"


def short_reason(reason):
    prefix, separator, message = reason.partition(": ")
    if separator and prefix.endswith("Exception"):
        reason = message
    return reason.split("；可用", 1)[0]


def row(output, case, state, result=None, reason=""):
    """收录实际存在的资料，并保留请求参数供搜索和复验。"""
    result = result or {}
    key = case.get("key")
    files = {}
    if key:
        for label, name in (("result", "result.json"), ("image", "preview.png"), ("video", "demo.mp4"),
                            ("capture", "video-source.json"),
                            ("definition", "definition.json"), ("original", "source-definition.json")):
            path = f"{key}/{name}"
            if (output / path).is_file():
                files[label] = path
    parameters = {}
    for field, label in (("variant", "变体"), ("trajectory", "轨迹编号"), ("modifiers", "词条参数"),
                         ("constructionSource", "构造来源")):
        if field in case:
            parameters[label] = case[field]
    modes = {"base": "原始效果", "modifiers": "添加词条", "trajectory": "改变轨迹", "combined": "词条与轨迹",
             "cross-form": "跨形态", "material": "换材", "structure": "增加子部位"}
    mode = case.get("mode", "")
    label = case.get("label") or modes.get(mode, mode)
    variant = f"变体 {case['variant']}" if "variant" in case else ""
    facts = [label, variant, case.get("group"), case.get("trajectoryName") or case.get("trajectory"),
             VIEW_LABELS.get(result.get("view")), *case.get("modifierLabels", [])]
    if "capture" in files:
        facts.append("实机补录")
    name = case.get("name") or case["id"]
    detail = " · ".join(dict.fromkeys(filter(None, facts)))
    effect = (result.get("effect") or {}).get("confirmed")
    if state == "passed" and (result.get("execution") or {}).get("started"):
        reason = {True: "已出手，实际作用成立", False: "已出手，作用未成立", None: "已出手，作用待核对"}[effect]
    tags = [text for values in case.get("labels", {}).values() if isinstance(values, dict)
            for text in (*values.keys(), *values.values())]
    return dict(status=state, id=case["id"], name=name, key=key, mode=mode, label=label,
                detail=detail, summary=short_reason(reason), reason=reason, parameters=parameters, tags=tags, files=files)


def gallery_entry(item, group):
    parameters = json.dumps(item["parameters"], ensure_ascii=False, indent=2)
    search = " ".join([item["name"], item["id"], item["mode"], item["detail"], item["summary"], parameters, *item["tags"]])
    links = " ".join(link(path, FILE_LABELS[label]) for label, path in item["files"].items() if label != "video")
    image = item["files"].get("image")
    video = item["files"].get("video")
    media = []
    if video:
        source = dict(type="video", src=media_source(video), label="实机录像")
        if image:
            source["poster"] = media_source(image)
        media.append(source)
    elif image:
        media.append(dict(type="image", src=media_source(image), label="实机截图"))
    records = [f'<p>{escape(item["id"])}</p>']
    if item["reason"]:
        records.append(f'<p>{escape(item["reason"])}</p>')
    if item["parameters"]:
        records.append(f'<pre>{escape(parameters)}</pre>')
    records.append(f'<div class="links">{links}</div>')
    return dict(key=item["key"] or item["id"], name=item["name"], group=group, groupName=group,
                detail=" · ".join(filter(None, (STATUSES[item["status"]], item["detail"]))),
                summary="", status=item["status"], media=media, search=search, records="".join(records))


def link(path, label):
    return f'<a href="{quote(path)}">{escape(label)}</a>'


def write_index(output, cases, results, skipped, failures, playlists, batch_error=None):
    """网页、文字目录和机器索引共用状态及文件链接。"""
    by_key = {case["key"]: case for case in cases}
    catalog_path = output / "catalog.json"
    spells = json.loads(catalog_path.read_text(encoding="utf-8"))["spells"] if catalog_path.is_file() else []
    by_id = {spell["id"]: spell for spell in spells}
    rows = {
        "passed": [row(output, case, "passed", results[case["key"]]) for case in cases if case["key"] in results],
        "failed": [row(output, failure["case"], "failed", reason=failure["reason"]) for failure in failures],
        "skipped": [],
    }
    for skip in skipped:
        case = by_key.get(skip.get("key"))
        if case is None:
            known = by_id.get(skip["id"], {})
            case = {field: known[field] for field in ("name", "group", "labels") if field in known}
            case.update(id=skip["id"], mode=skip["case"])
        rows["skipped"].append(row(output, case, "skipped", reason=skip["reason"]))
    navigation = [(label, path) for label, path in [
        ("批次参数", "manifest.json"), ("结束状态", "status.json"), ("中文目录", "演示目录.md"),
        ("目录数据", INDEX_FILE)] if path in {"演示目录.md", INDEX_FILE} or (output / path).is_file()]
    navigation.extend(playlists)
    indexed = dict(counts={status: len(items) for status, items in rows.items()}, entries=rows,
                   files={label: path for label, path in navigation}, batchError=batch_error)
    (output / INDEX_FILE).write_text(json.dumps(indexed, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    markdown = ["# 法术实机演示", "", *(f"- [{label}]({quote(path)})" for label, path in navigation
                                      if path != "演示目录.md"), ""]
    if batch_error:
        markdown.extend([f"批次中止。{short_reason(batch_error)}", ""])
    for status, items in rows.items():
        if not items:
            continue
        heading = f"{STATUSES[status]}（{len(items)}）"
        markdown.extend([f"## {heading}", ""])
        for item in items:
            artifacts = "　".join(f"[{FILE_LABELS[key]}]({quote(path)})" for key, path in item["files"].items())
            markdown.append(f"- {item['name']} · {item['detail']}　{item['summary']}　{artifacts}".rstrip())
        markdown.append("")
    (output / "演示目录.md").write_text("\n".join(markdown) + "\n", encoding="utf-8")
    refresh_gallery(output, indexed, by_key)


def refresh_gallery(output, indexed, by_key):
    """从已发布的逐招索引重排播放器，供现有录像直接使用。"""
    entries = [gallery_entry(item, by_key.get(item["key"], {}).get("group") or "")
               for items in indexed["entries"].values() for item in items]
    resources = indexed["files"]
    navigation = " ".join(link(resources[label], label) for label in ("中文目录", "目录数据") if label in resources)
    notice = short_reason(indexed["batchError"]) if indexed.get("batchError") else ""
    html = render_gallery("逐招实机录像", entries, navigation, notice=notice, statuses=STATUSES)
    (output / "index.html").write_text(html, encoding="utf-8")
