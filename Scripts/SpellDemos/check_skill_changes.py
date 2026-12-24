#!/usr/bin/env python3
"""选择受改动影响的技能复验，逐项保留命令和结果。"""
import argparse
from datetime import datetime
import json
import os
from pathlib import Path
import subprocess
import sys

from common import FIXTURE_DIR, PROJECT, release_bundles, write_json

SPELLS = Path("Scripts/SpellDemos")
SAVE_TESTS = Path("Scripts/WorldSaveTests")
DESCRIPTIONS = {
    "build": "模组开发编译",
    "tools": "演示工具的快速检查",
    "runtime": "领悟、重复学习、身份、抄录、存读与妖兽",
    "bounds": "实际碰撞、反射、失效与边界",
    "formation": "结丹领域、地表权限与干湿对照",
    "actions": "武器握持、落空、受阻、换装与净化",
    "parallel": "主图、洞天、演武并行与隔离",
    "save-data": "正式存档格式",
    "resources": "发布包、作用结构和绘制登记",
    "timeline": "相同时间线下的同拍碰撞和护盾",
    "weapons": "正式骑士战技目录及演武",
    "spells": "四代法术演武目录",
}
COMMANDS = {
    "build": ["dotnet", "build", "Cultiway.csproj", "-c", "Debug"],
    "tools": [sys.executable, "-m", "unittest", "discover", "-s", str(SPELLS), "-p", "test_*.py"],
    "save-data": ["dotnet", "run", "--project", str(SAVE_TESTS / "WorldSaveTests.csproj")],
    "runtime": [sys.executable, str(SPELLS / "verify_skill_study.py")],
    "formation": [sys.executable, str(SPELLS / "verify_formation_area.py")],
    "actions": [sys.executable, str(SPELLS / "verify_actions.py"), "thrust", "miss", "deflect", "drop",
                "hammer-miss", "knight", "charge-wall", "skyfall", "repulse-swap", "cleanse"],
}
UI = Path("Scripts/UiTests")
SCRIPTS = {
    "bounds": SPELLS / "verify_reflection.script",
    "resources": SPELLS / "verify_pixelfx_shapes.script",
    "timeline": UI / "verify_combat_timeline.script",
    "parallel": UI / "verify_combat_concurrent.script",
    "weapons": UI / "verify_duel_weapons.script",
    "spells": UI / "verify_duel_world.script",
}
OFFLINE = {"build", "tools", "save-data"}


def run_game_script(name, output):
    """只替换独立副本的路径。各场景自身断言失败会中止命令。"""
    import baseline_scenarios as baseline

    body = (PROJECT / SCRIPTS[name]).read_text(encoding="utf-8")
    if name == "bounds":
        for token, path in ((FIXTURE_DIR, PROJECT / FIXTURE_DIR),
                            ("artifacts/skill_rebuild/reflection-checks.json", output / "contacts.json")):
            origin = f'Path.Combine(root, "{token}")'
            if origin not in body:
                raise RuntimeError(f"反射场景路径已变化 {token}")
            body = body.replace(origin, json.dumps(str(path)))
    if name == "resources":
        write_json(output / "bundles.json", release_bundles(PROJECT))
    program = output / "input.script"
    program.write_text(body, encoding="utf-8")
    connection = baseline.connect(False, validate_runtime=False)
    write_json(output / "connection.json", connection)
    result = baseline.call("run", str(program), "240000")
    write_json(output / "result.json", result)
    if not result or isinstance(result, dict) and result.get("passed") is False:
        raise RuntimeError(f"实机复验未通过，见 {output / 'result.json'}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("checks", nargs="*", choices=tuple(DESCRIPTIONS), help="只列本次受影响的项")
    parser.add_argument("--plan", action="store_true", help="列出可选项，或只查看本次所选入口")
    parser.add_argument("--output", type=Path, help="本次新的结果目录")
    args = parser.parse_args()
    selected = list(dict.fromkeys(args.checks))
    if args.plan:
        for name in selected or DESCRIPTIONS:
            print(f"{name}\t{DESCRIPTIONS[name]}\t{COMMANDS.get(name) or str(SCRIPTS[name])}")
        return
    if not selected:
        parser.error("请选择受影响的项，先用 --plan 查看")
    if any(name not in OFFLINE for name in selected) and not os.environ.get("CULTIWAY_DEV_ACTIVE"):
        parser.error("实机复验请使用独立游戏的 dev.py exec")
    output = (args.output or Path(os.environ.get("CULTIWAY_DEV_OUTPUT", PROJECT / "artifacts/skill_rebuild")) / "regressions" /
              datetime.now().strftime("%Y%m%d-%H%M%S-%f")).resolve()
    output.mkdir(parents=True, exist_ok=False)
    write_json(output / "selection.json", {"selected": selected})
    for name in selected:
        step = output / name
        step.mkdir()
        print(f"{DESCRIPTIONS[name]} · {step}", flush=True)
        command = [value.format(output=step) for value in COMMANDS[name]] if name in COMMANDS else None
        write_json(step / "request.json", {"command": command, "script": str(SCRIPTS[name]) if command is None else None})
        try:
            if command is None:
                run_game_script(name, step)
            else:
                with (step / "run.log").open("w", encoding="utf-8") as log:
                    subprocess.run(command, cwd=PROJECT, stdout=log, stderr=subprocess.STDOUT, check=True)
        except (OSError, RuntimeError, subprocess.CalledProcessError) as error:
            write_json(step / "check.json", {"passed": False, "error": str(error)})
            parser.exit(1, f"复验未通过，见 {step}\n")
        write_json(step / "check.json", {"passed": True})
    print(f"通过 · {output}", flush=True)


if __name__ == "__main__":
    main()
