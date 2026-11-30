#!/usr/bin/env python3
"""用游戏已导出的媒体和检查记录发布固定位置的离线总览。"""

import argparse
from html import escape
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

from record_spell_series import basic_spell_scenes, gallery_series, read_json
from video_gallery import media_source, render_gallery


HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]


def spell_sections(root, cards):
    types = read_json(HERE / 'spell_overview.json')
    spell_types = {spell: (group, purpose) for group, item in types.items()
                   for spell, purpose in item['spells'].items()}
    order = {spell: index for index, spell in enumerate(spell_types)}
    native = {
        'fireball.basic': '新火球术/basic',
        'lightning.basic': '落雷/basic',
        'ember_star': '烬星/ember',
    }
    for key, spell in basic_spell_scenes():
        native.setdefault(f'basic.{spell}', f'基础法术/{key}')
    groups = {group: dict(id=group, title=item['name'], cards=[]) for group, item in types.items()}
    for card in sorted(cards, key=lambda card: order.get(card['spell'].removeprefix('basic.'), len(order))):
        spell = card['spell']
        group, purpose = spell_types.get(spell.removeprefix('basic.'), ('unclassified', card['summary']))
        card['purpose'] = purpose
        directory = native.get(spell)
        if directory:
            check = f'{directory}/check.json'
            film = f'{directory}/battle.mp4'
            if (root / film).is_file() and (root / check).is_file():
                report = read_json(root / check)
                if report['passed']:
                    card['scenes'].insert(0, dict(original=True, media=[dict(view='原始施放', file=film)]))
                    card['records'].insert(0, check)
                    card['recordLabels'][check] = '原始法术的实机记录'
                    card['originalName'] = report['name']
        groups.setdefault(group, dict(id=group, title='待分组', cards=[]))['cards'].append(card)
    return [section for section in groups.values() if section['cards']]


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
    spell = dict(original=None, branches=[]) if 'spell' in card else None
    for scene in card.get('scenes', ()):
        first = len(media)
        for item in scene['media']:
            label = item['view'] if spell else ' · '.join(filter(None, (scene.get('label'), item['view'])))
            source = dict(label=label, src=media_source(item['file']),
                          type='video' if Path(item['file']).suffix == '.mp4' else 'image')
            if 'poster' in item:
                source['poster'] = media_source(item['poster'])
            media.append(source)
        if spell and scene.get('original'):
            spell['original'] = first
        elif spell:
            spell['branches'].append(dict(name=scene['label'], purpose=scene['description'],
                                          media=list(range(first, len(media))), affixes=scene['affixes']))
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
    search = [card['title'], card['summary'], section['title'], *(item['label'] for item in media)]
    if spell:
        short_name = card['title'] + ' · '
        for branch in spell['branches']:
            search.extend((branch['name'], branch['purpose']))
            search.extend(f'{note["name"]} {note["kind"]}' for note in branch['affixes'])
            branch['name'] = branch['name'].removeprefix(short_name)
        search.extend((card['spell'], card['purpose'], card.get('originalName', '')))
    entry = dict(key=card['id'], name=card['title'], group=section['id'], groupName=section['title'],
                 detail=section['title'], summary=card.get('purpose', card['summary']), status='',
                 media=media, records='\n'.join(lines), search=' '.join(search))
    if spell:
        entry['spell'] = spell
    return entry


def render(root, sections, files, replacements):
    records = {}
    for file in sorted(files):
        source = replacements.get(file, root / file)
        if not source.is_file() or not source.stat().st_size:
            raise ValueError(f'缺少可发布文件 {source}')
        if file.suffix == '.json':
            records[file] = json.loads(source.read_text(encoding='utf-8'))
    entries = [gallery_entry(section, card, records) for section in sections for card in section['cards']]
    directory = next((file for section in sections for card in section['cards'] if card['id'] == 'full-sweep'
                      for file in card.get('records', ()) if Path(file).name == 'index.html'), None)
    links = [f'<a href="{address(directory)}">旧版逐招原片</a>'] if directory else []
    overview = any('spell' in entry for entry in entries)
    handoffs = Path('spell-series/agent-handoffs.json')
    if (root / handoffs).is_file():
        links.append(f'<a href="{address(handoffs)}">法术系列首轮分工</a>')
    registration = Path('spell-series/registration.json')
    if (root / registration).is_file():
        links.append(f'<a href="{address(registration)}">系列实机登记记录</a>')
    for section in ('新火球术', '落雷'):
        page = Path(section) / 'index.html'
        if (root / page).is_file():
            links.append(f'<a href="{address(page)}">{section}</a>')
    v4 = Path('skill-v4/index.html')
    if (root / v4).is_file():
        links.append(f'<a href="{address(v4)}">四代法术与词条装饰</a>')
    navigation = ' '.join(links)
    return render_gallery('基础法术总览' if overview else 'PixelFX 实机录像', entries, navigation,
                          preferred='series-fireball-basic' if overview else 'native-cleanup',
                          spell_catalog=overview)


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
    series = gallery_series(root)
    if series['cards']:
        sections[:0] = spell_sections(root, series['cards'])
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
