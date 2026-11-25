#!/usr/bin/env python3
"""复用原墙的已学入口，并排核对同一世界时刻的冰墙和灵盾。"""
import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from verify_legacy_variants import run

ASSETS = {"ice": "IceWall", "spirit": "SpiritShield"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", nargs="+", choices=tuple(ASSETS), default=tuple(ASSETS))
    args = parser.parse_args()
    directory = Path(__file__).parent
    recording = (directory / "record_shared_shapes.script").read_text()
    camera = "Type external =" + recording.split("Type external =", 1)[1].split("/// <summary>命中胶囊", 1)[0]
    camera = camera.replace(">= version + 2, 1200", ">= version + 2, 320")
    wall = (directory / "verify_wall_migration.script").read_text()
    learning = wall[wall.index("Actor source"):wall.index("var converter")]
    learning = learning.replace("SkillEntities.EarthWall", "asset").replace("await Advance(.2f);", "")
    use = wall[wall.index("bool Use("):wall.index("/// <summary>墙根位置")]
    source = "bool threeDimensional = false;\n" + camera + "\n" + learning
    source += use.replace("new ActiveAbilityTarget(target,", "asset == SkillEntities.SpiritShield ? "
                          "new ActiveAbilityTarget(source, source.GetSimPos()) : new ActiveAbilityTarget(target,")
    declaration = "SkillEntityAsset asset = SkillEntities.IceWall;\n"
    body = (directory / "verify_barrier_formation.script").read_text()
    with TemporaryDirectory(prefix="cultiway-barrier-formation-") as temporary:
        script = Path(temporary) / "verify_barrier_formation.script"
        script.write_text(declaration + source + body)
        run(tuple("Cultiway." + ASSETS[key] for key in args.case), script, [0])


if __name__ == "__main__":
    main()
