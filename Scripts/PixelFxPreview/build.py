"""从 WorldBox 测试存档截取地形，打包预览用的游戏贴图。"""
from __future__ import annotations

import argparse
import base64
import json
import shutil
import zlib
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEFAULT_OUTPUT = ROOT / "artifacts/worldbox-spell-preview"
FIXTURE = ROOT / "Scripts/WorldSaveTests/Fixtures/world-format-1/map.wbox"
MOD = ROOT / "GameResources"
CROPS = {"field": (55, 86, 28, 16), "coast": (83, 84, 28, 16)}
LAYERS = {
    "deep_ocean": 0, "close_ocean": 5, "shallow_waters": 6, "border_water": 8,
    "sand": 18, "soil_low": 20, "soil_high": 21, "grass_low": 40, "grass_high": 41,
    "maple_low": 50, "hills": 92, "Knowledge_low": 100, "Knowledge_high": 101,
    "Rice_low": 102, "Rice_high": 103,
}
SPELLS = {"palm": "寸掌葬岳", "sword": "剑冢开天", "thunder": "雷神凿世", "whale": "天鲸覆城"}


def build(game, output):
    sources = {}
    saved = json.loads(zlib.decompress(FIXTURE.read_bytes()))
    tile_names = saved["tileMap"]
    grid = [
        [tile_names[key] for key, length in zip(row, counts) for _ in range(length)]
        for row, counts in zip(saved["tileArray"], saved["tileAmounts"])
    ]
    variants = {}
    scenes = {}

    def tile_art(tile):
        if tile not in variants:
            material = tile.split(":")[-1]
            paths = sorted((MOD / "tiles" / material).glob("tile_*.png"))
            if not paths:
                paths = sorted((game / "tiles" / material).glob("tile_*.png"))
            if not paths:
                base = tile.split(":")[0].removeprefix("pit_")
                paths = sorted((game / "tiles" / base).glob("tile_*.png"))
            variants[tile] = paths
        return variants[tile]

    def is_water(x, y):
        tile = grid[y][x]
        return "ocean" in tile or "waters" in tile

    sources["tile/border_water"] = game / "tiles/border_water/tile_0.png"
    for name, (left, top, width, height) in CROPS.items():
        patches, props = [], []
        # 外围多取一圈，边缘地块同样参与重叠。
        for local_y in range(-1, height + 1):
            y = top - local_y
            for local_x in range(-1, width + 1):
                x = left + local_x
                tile = grid[y][x]
                art = tile_art(tile)
                path = art[(x * 719 ^ y * 947) % len(art)]
                key = f"tile/{path.parent.name}/{path.stem}"
                sources[key] = path
                layer = LAYERS[path.parent.name]
                patches.append((layer, key, local_x, local_y))
                if not is_water(x, y) and any(is_water(x + dx, y + dy)
                        for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1))):
                    patches.append((LAYERS["border_water"], "tile/border_water", local_x, local_y))
        patches.sort(key=lambda patch: patch[0])
        water = [[int(is_water(left + x, top - y)) for x in range(width)] for y in range(height)]

        for obj in saved["buildings"]:
            x = (obj["mainX"] - left) * 8 + 4
            y = (top - obj["mainY"]) * 8 + 6
            if not 0 <= x < width * 8 or not 0 <= y < height * 8:
                continue
            # 把练招区域留出来，外围树木保留存档里的位置。
            if name == "field" and 37 <= x <= 200 and 46 <= y <= 103:
                continue
            if name == "coast" and 46 <= x <= 104 and 36 <= y <= 86:
                continue
            name_id, frame = obj["asset_id"], obj.get("frameID", 0)
            sprite = f"main_{frame}.png"
            choices = [MOD / "buildings" / name_id / sprite, game / "buildings/trees" / name_id / sprite]
            path = next((path for path in choices if path.is_file()), None)
            if path:
                key = f"prop/{name_id}/{frame}"
                sources[key] = path
                props.append([key, x, y])
        scenes[name] = {"patches": [patch[1:] for patch in patches], "water": water, "props": props, "crop": CROPS[name]}

    for key, actor in {"caster": "Ming/male_1", "target": "Gui/leader", "guard": "Gui/male_1"}.items():
        for i in range(4):
            sources[f"{key}/{i}"] = MOD / f"actors/species/civs/Cultiway.{actor}/walk_{i}.png"

    images = {
        key: "data:image/png;base64," + base64.b64encode(path.read_bytes()).decode("ascii")
        for key, path in sources.items()
    }
    browser_source = output / "src"
    browser_source.mkdir(parents=True, exist_ok=True)
    for filename in ("draw.js", "preview.css", "preview.js", "spells.js"):
        shutil.copyfile(HERE / filename, browser_source / filename)

    (output / "assets.js").write_text(
        "window.PREVIEW_ASSETS = " + json.dumps({"scenes": scenes, "images": images}, separators=(",", ":")) + ";\n"
    )
    template = (HERE / "template.html").read_text()
    for key, name in {"index": "像素斗法预览", **SPELLS}.items():
        page = template.replace("%%TITLE%%", name).replace("%%SPELL%%", "" if key == "index" else key)
        (output / f"{key}.html").write_text(page)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game-assets", type=Path, default=ROOT / ".GameSource/Assets/Resources",
                        help="本机提取的 WorldBox 资源目录")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT, help="网页输出目录")
    args = parser.parse_args()
    build(args.game_assets, args.output)
