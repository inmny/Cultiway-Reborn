#!/usr/bin/env python3
"""用游戏已导出的媒体和检查记录发布固定位置的离线总览。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
from string import Template
from tempfile import TemporaryDirectory
from urllib.parse import quote


HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]


def files_for(sections):
    """列出网页引用的所有文件，供发布前校验及替换时复制。"""
    files = set()
    for section in sections:
        for card in section['cards']:
            files.update(card.get('records', ()))
            if 'checks' in card:
                files.add(card['checks'])
            for scene in card.get('scenes', ()):
                for media in scene['media']:
                    files.add(media['file'])
                    if 'poster' in media:
                        files.add(media['poster'])
    return {Path(file) for file in files}


def address(file):
    return escape(quote(str(file)))


def figure(item, title):
    file = address(item['file'])
    view = escape(item['view'])
    description = f'{escape(title)} · {view}'
    if Path(item['file']).suffix == '.mp4':
        poster = f' poster="{address(item["poster"])}"' if 'poster' in item else ''
        media = (f'<video controls preload="none" playsinline aria-label="{description}"{poster} src="{file}">'
                 f'<a href="{file}">打开录像</a></video>')
    else:
        media = f'<a href="{file}"><img loading="lazy" src="{file}" alt="{description}"></a>'
    return f'<figure>{media}<figcaption>{view}</figcaption></figure>'


def review_checks(record):
    if isinstance(record, list):
        return record
    if 'checks' in record:
        return record['checks']
    probe = record['result']['Result']
    return [{'pass': probe['passed'], 'name': name} for name in probe['results']]


def render_card(card, records):
    title = card['title']
    scenes = card.get('scenes', ())
    wide = ' class="wide"' if any(len(scene['media']) > 1 for scene in scenes) else ''
    lines = [f'<article id="{escape(card["id"])}"{wide}>', f'<h3>{escape(title)}</h3>',
             f'<p>{escape(card["summary"])}</p>']
    for scene in scenes:
        if 'label' in scene:
            lines.append(f'<h4>{escape(scene["label"])}</h4>')
        media = scene['media']
        columns = 'media single' if len(media) == 1 else 'media'
        lines.append(f'<div class="{columns}">')
        lines.extend(figure(item, title) for item in media)
        lines.append('</div>')
    if 'checks' in card:
        checks = review_checks(records[Path(card['checks'])])
        results = '实机检查通过' if all(check['pass'] for check in checks) else '有未通过的检查'
        lines.append(f'<details><summary>{results} · 展开记录</summary><ul>')
        for check in checks:
            status = '<span class="pass">通过</span>' if check['pass'] else '<span class="fail">未通过</span>'
            lines.append(f'<li>{status} · {escape(check["name"])}</li>')
        lines.append('</ul></details>')
    filenames = list(dict.fromkeys([*card.get('records', ()), *([card['checks']] if 'checks' in card else [])]))
    if filenames:
        lines.append('<div class="records">')
        labels = card.get('recordLabels', {})
        lines.extend(f'<a href="{address(file)}">{escape(labels.get(file, Path(file).name))}</a>' for file in filenames)
        lines.append('</div>')
    return '\n'.join([*lines, '</article>'])


def render(root, sections, files, replacements):
    records = {}
    for file in sorted(files):
        source = replacements.get(file, root / file)
        if not source.is_file() or not source.stat().st_size:
            raise ValueError(f'缺少可发布文件 {source}')
        if file.suffix == '.json':
            records[file] = json.loads(source.read_text(encoding='utf-8'))
    navigation, blocks = [], []
    for section in sections:
        name, title = escape(section['id']), escape(section['title'])
        navigation.append(f'<a href="#{name}">{title}</a>')
        cards = '\n'.join(render_card(card, records) for card in section['cards'])
        blocks.append(f'<section id="{name}"><h2>{title}</h2><div class="cards">\n{cards}\n</div></section>')
    template = Template((HERE / 'pixelfx_review.html').read_text(encoding='utf-8'))
    return template.substitute(navigation=''.join(navigation), sections='\n'.join(blocks))


def write_pages(root, html, staging):
    """总览使用固定地址，旧书签跳到同一页。"""
    page = staging / 'review.html'
    for folder, anchor in (('实机预览', ''), ('全身像素战技', '#martial')):
        target = f'../index.html{anchor}'
        page.write_text(f'<!doctype html><html lang="zh-CN"><meta charset="utf-8">'
                        f'<title>PixelFX 实机预览</title><meta http-equiv="refresh" content="0;url={target}">'
                        f'<a href="{target}">打开 PixelFX 实机预览</a></html>\n', encoding='utf-8')
        (root / folder).mkdir(exist_ok=True)
        page.replace(root / folder / 'index.html')
    page.write_text(html, encoding='utf-8')
    page.replace(root / 'index.html')


def replace_bundle(root, sections, files, directory, source, staging):
    selected = {file for file in files if file.parent == directory}
    target = root / directory
    if (not selected or not target.resolve().is_relative_to(root) or
            any(directory in file.parents for file in files - selected)):
        raise ValueError(f'只能覆盖总览中单组素材的目录 {directory}')
    incoming = staging / 'incoming'
    incoming.mkdir()
    for file in sorted(selected):
        shutil.copy2(source / file.name, incoming / file.name)
    replacements = {file: incoming / file.name for file in selected}
    html = render(root, sections, files, replacements)
    previous = staging / 'previous'
    target.parent.mkdir(parents=True, exist_ok=True)
    try:
        if target.exists():
            target.rename(previous)
        incoming.rename(target)
        write_pages(root, html, staging)
    except BaseException:
        if not incoming.exists() and target.exists():
            target.rename(incoming)
        if previous.exists():
            previous.rename(target)
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=PROJECT / 'artifacts/pixelfx', help='实机结果目录')
    parser.add_argument('--replace', nargs=2, type=Path, metavar=('条目目录', '新素材目录'),
                        help='核对新文件后覆盖现有条目，清理该组旧媒体')
    args = parser.parse_args()
    root = args.root.resolve()
    sections = json.loads((HERE / 'pixelfx_review.json').read_text(encoding='utf-8'))
    files = files_for(sections)
    with TemporaryDirectory(prefix='.review-', dir=root) as directory:
        staging = Path(directory)
        if args.replace:
            replace_bundle(root, sections, files, *args.replace, staging)
        else:
            write_pages(root, render(root, sections, files, {}), staging)
    print(root / 'index.html')


if __name__ == '__main__':
    main()
