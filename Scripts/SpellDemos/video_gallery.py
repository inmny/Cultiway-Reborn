"""从已有录像和验收记录生成共用的离线播放器。"""
from collections import Counter
from html import escape
import json
from pathlib import Path
from string import Template
from urllib.parse import quote


def render_gallery(title, entries, navigation, *, preferred=None, notice="", statuses=None, spell_catalog=False):
    """每页只装载当前画面，保留全部条目的入口和资料。"""
    initial = next((entry for entry in entries if entry["key"] == preferred and entry["media"]), None)
    if initial is None:
        initial = next((entry for entry in entries if entry["media"]), entries[0] if entries else None)

    groups = {entry["group"]: entry["groupName"] for entry in entries if entry["group"]}
    group_counts = Counter(entry["group"] for entry in entries)
    buttons, details, payload = [], [], []
    current_group = None
    for index, entry in enumerate(entries):
        if spell_catalog and entry["group"] != current_group:
            current_group = entry["group"]
            buttons.append(f'<h3 class="recording-group" data-group="{escape(current_group)}">'
                           f'<span>{escape(entry["groupName"])}</span>'
                           f'<small>{group_counts[current_group]}</small></h3>')
        name = escape(entry["name"])
        detail = escape(entry["detail"])
        current = ' aria-current="true"' if entry is initial else ""
        subtitle = f'<small>{detail}</small>' if not spell_catalog else ""
        buttons.append(
            f'<button type="button" class="recording" data-index="{index}"{current}>'
            f'<span>{name}</span>{subtitle}</button>')
        details.append(f'<template id="details-{index}">{entry["records"]}</template>')
        payload.append({field: entry[field] for field in
                        ("key", "name", "detail", "summary", "group", "status", "search", "media")})
        if "spell" in entry:
            payload[-1]["spell"] = entry["spell"]

    active = entries.index(initial) if initial is not None else -1
    video = picture = ""
    media_index = initial["spell"]["original"] if initial and "spell" in initial else 0
    media = initial["media"][media_index] if initial and media_index is not None and initial["media"] else None
    if media and media["type"] == "video":
        video = f' src="{escape(media["src"])}"'
        if media.get("poster"):
            video += f' poster="{escape(media["poster"])}"'
    if media and media["type"] == "image":
        picture = f' src="{escape(media["src"])}" alt="{escape(media["label"])}"'

    def picker(identifier, label, options):
        if not options:
            return ""
        items = "".join(f'<option value="{escape(value)}">{escape(name)}</option>' for value, name in options.items())
        return f'<label><span>{label}</span><select id="{identifier}"><option value="">全部</option>{items}</select></label>'

    template = Template(Path(__file__).with_name("video_gallery.html").read_text(encoding="utf-8"))
    return template.substitute(
        title=escape(title), navigation=navigation, page_class="spell-overview" if spell_catalog else "",
        browse=('<nav id="browse" aria-label="总览栏目">'
                '<a id="catalog-link" href="#spell-series" aria-current="page">基础法术</a>'
                '<a id="experiments-link" href="#experiments">实验录像</a></nav>'
                if spell_catalog else ""),
        notice=f'<p class="notice">{escape(notice)}</p>' if notice else "",
        name=escape(initial["name"] if initial else "实机录像"),
        detail=escape(initial["detail"] if initial else ""),
        summary=escape(initial["summary"] if initial else ""),
        summary_hidden="" if initial and initial["summary"] else " hidden",
        video=video or " hidden", picture=picture or ' alt="" hidden',
        stage_hidden="" if media else " hidden",
        open_media=(f' href="{escape(media["src"])}"' if media else " hidden"),
        controls=picker("group", "分类", groups) + picker("status", "结果", statuses or {}),
        buttons="\n".join(buttons), details="\n".join(details),
        records=initial["records"] if initial else "",
        data=json.dumps({"initial": active, "entries": payload, "spellCatalog": spell_catalog},
                        ensure_ascii=False).replace("<", "\\u003c"),
    )


def media_source(path):
    return quote(str(path))
