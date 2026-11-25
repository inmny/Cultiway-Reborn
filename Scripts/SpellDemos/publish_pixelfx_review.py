#!/usr/bin/env python3
"""用游戏已导出的媒体和检查记录发布固定位置的离线总览。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

from video_gallery import media_source, render_gallery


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
    return escape(media_source(file))


def review_checks(record):
    if isinstance(record, list):
        return record
    if 'checks' in record:
        return record['checks']
    probe = record['result']['Result']
    return [{'pass': probe['passed'], 'name': name} for name in probe['results']]


def gallery_entry(section, card, records):
    media, lines = [], []
    for scene in card.get('scenes', ()):
        for item in scene['media']:
            label = ' · '.join(filter(None, (scene.get('label'), item['view'])))
            source = dict(label=label, src=media_source(item['file']),
                          type='video' if Path(item['file']).suffix == '.mp4' else 'image')
            if 'poster' in item:
                source['poster'] = media_source(item['poster'])
            media.append(source)
    if 'checks' in card:
        checks = review_checks(records[Path(card['checks'])])
        lines.append('<ul>')
        for check in checks:
            status = '通过' if check['pass'] else '未通过'
            lines.append(f'<li>{status} · {escape(check["name"])}</li>')
        lines.append('</ul>')
    filenames = list(dict.fromkeys([*card.get('records', ()), *([card['checks']] if 'checks' in card else [])]))
    if filenames:
        lines.append('<div class="links">')
        labels = card.get('recordLabels', {})
        lines.extend(f'<a href="{address(file)}">{escape(labels.get(file, Path(file).name))}</a>' for file in filenames)
        lines.append('</div>')
    return dict(key=card['id'], name=card['title'], group=section['id'], groupName=section['title'],
                detail=section['title'], summary=card['summary'], status='',
                media=media, records='\n'.join(lines),
                search=' '.join([card['title'], card['summary'], section['title'], *(item['label'] for item in media)]))


def render(root, sections, files, replacements):
    records = {}
    for file in sorted(files):
        source = replacements.get(file, root / file)
        if not source.is_file() or not source.stat().st_size:
            raise ValueError(f'缺少可发布文件 {source}')
        if file.suffix == '.json':
            records[file] = json.loads(source.read_text(encoding='utf-8'))
    entries = [gallery_entry(section, card, records) for section in sections for card in section['cards']]
    entries.sort(key=lambda entry: (entry['key'] != 'native-cleanup', not entry['media']))
    directory = next((file for section in sections for card in section['cards'] if card['id'] == 'full-sweep'
                      for file in card.get('records', ()) if Path(file).name == 'index.html'), None)
    navigation = f'<a href="{address(directory)}">全量逐招录像</a>' if directory else ''
    return render_gallery('PixelFX 实机录像', entries, navigation, preferred='native-cleanup')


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
