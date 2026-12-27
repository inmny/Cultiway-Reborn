"""核对末档的城市、现场与流离人口，校验每页但不逐个展开居民。"""
import base64
import hashlib
import json
import sys
import zlib
from pathlib import Path


def households(book):
    """原版城市、旧压缩名册和分页名册共用同一份成员结构。"""
    rows = book.get('Residents', [])
    if isinstance(rows, list):
        yield from rows
        return
    total = 0
    for size, digest, body in rows['v1']:
        raw = zlib.decompress(base64.b64decode(body), -15)
        if len(raw) != size or hashlib.sha256(raw).digest() != base64.b64decode(digest):
            raise ValueError('城册页损坏')
        page = json.loads(raw)
        if len(page) != min(128, rows['rows'] - total):
            raise ValueError('城册页行数错误')
        total += len(page)
        yield from page
    if total != rows['rows']:
        raise ValueError('城册缺页')


def examine(path):
    """按起档文明种族核对本组地图。末帧和保存时刻分开记录。"""
    raw = path.read_bytes()
    world = json.loads(zlib.decompress(raw))
    origin = json.loads(zlib.decompress((path.parents[4] / 'world/map.wbox').read_bytes()))
    species = {actor['asset_id'] for actor in origin['actors_data']
               if actor.get('cityID', actor.get('city_id', -1)) > 0}
    if not species:
        raise ValueError('检查起档的居民种族')
    actual = [a['id'] for a in world['actors_data'] if a['asset_id'] in species]
    ranges = [(i, i + 1) for i in actual]

    def add(book):
        for row in households(book):
            size = 0
            for span in row['Units']:
                if span['Length'] <= 0 or span['First'] <= 0:
                    raise ValueError('城册范围无效')
                ranges.append((span['First'], span['First'] + span['Length']))
                size += span['Length']
            if size != row['People']:
                raise ValueError('城册数量不符')

    city_born = 0
    for city in world['cities']:
        text = city.get('custom_data_string', {}).get('Cultiway.Residents.V1') or '{}'
        if text.startswith('deflate1.'):
            text = zlib.decompress(base64.b64decode(text[9:]), -15)
        book = json.loads(text)
        city_born += book.get('Born', 0)
        add(book)
    settled = sum(b-a for a, b in ranges)
    displaced = world['mapStats'].get('custom_data', {}).get('custom_data_string', {}).get('Cultiway.Displaced.V1')
    for group in json.loads(displaced or '[]'):
        add(group)
    ranges.sort()
    births = {}
    for sub in world['subspecies']:
        if sub.get('total_births'):
            key = sub['species_id']
            births[key] = births.get(key, 0) + sub['total_births']
    saved = json.loads((path.parent / 'sample.json').read_text())
    return dict(live=len(actual), cityAndLive=settled, displaced=sum(b-a for a, b in ranges)-settled,
                overlaps=sum(u[1] > v[0] for u, v in zip(ranges, ranges[1:])),
                savedPopulation=saved['values']['population'], saveTime=saved['time'], originSpecies=sorted(species),
                survivingBirths=births, cityBorn=city_born,
                survivingImmigrants=sum(v.get('migrated', 0) for v in world['cities']),
                mapBirths=world['mapStats'].get('creaturesBorn', 0), sha256=hashlib.sha256(raw).hexdigest())


if __name__ == '__main__':
    for source in sorted(Path(sys.argv[1]).glob('*/*/*/sample-0/map.wbox')):
        folder = source.parent.parent
        if not (folder / 'sizes.json').exists():
            continue
        report = examine(source)
        (folder / 'audit.json').write_text(json.dumps(report))
        if report['overlaps'] or report['cityAndLive'] + report['displaced'] != report['savedPopulation']:
            print('复查', source)
