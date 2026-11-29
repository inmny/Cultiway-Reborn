#!/usr/bin/env python3
"""在已启动的独立世界录制巨相，或执行基础术词条的无录像验收。"""

import argparse
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory


SCRIPTS = Path(__file__).resolve().parent
PROJECT = SCRIPTS.parents[1]
DEV = PROJECT / ".agents/skills/develop/scripts/dev.py"
FIXTURE = PROJECT / "Scripts/WorldSaveTests/Fixtures/world-format-1"
CHECKS = {
    "combat": {"growth_water_orb", "growth_mist_overlap", "growth_mist_once", "growth_ice_screen"},
    "support": {"growth_wave_stride", "growth_spring_heal"},
}


def run_script(args, folder, name, replacements):
    """填入同一场景参数，通过独立环境运行并保留实际用过的脚本。"""
    source = (SCRIPTS / f"{name}.script").read_text(encoding="utf-8")
    for key, value in {"FIXTURE": str(args.fixture.resolve()), **replacements}.items():
        source = source.replace(f'"__{key}__"', json.dumps(value, ensure_ascii=False))
    script = folder / f"{name}.script"
    script.write_text(source, encoding="utf-8")
    command = [sys.executable, str(DEV), "--worktree", str(args.worktree.resolve()), "--name", args.name]
    if args.root:
        command.extend(["--root", str(args.root.resolve())])
    command.extend(["run", str(script), "--timeout", str(args.timeout)])
    result = subprocess.run(command, cwd=PROJECT, stdout=subprocess.PIPE, text=True, check=True)
    envelope = json.loads(result.stdout)
    return envelope["result"]["Result"], envelope["evidence"]


def run_checks(args, folder, selected):
    """按顺序执行所选场景，汇报实机结果文件的位置。"""
    reports = {}
    passed = True
    for suite, recipes in CHECKS.items():
        if args.check not in (suite, "all") or not (chosen := selected & recipes):
            continue
        summary, evidence = run_script(
            args, folder, f"verify_spell_growth_{suite}", {"ONLY": ",".join(sorted(chosen))}
        )
        checks = summary["checks"]
        missing = chosen - {check["id"] for check in checks}
        reports[suite] = {**summary, "evidence": evidence, "missing": sorted(missing)}
        passed &= bool(checks) and not missing and all(check["passed"] for check in checks)
    print(json.dumps({"passed": passed, "suites": reports}, ensure_ascii=False, indent=2))
    return 0 if passed else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--record", choices=("old", "giant", "auto"), help="选择要录制的版本")
    mode.add_argument("--check", choices=("combat", "support", "all", "batches"), help="选择无录像验收范围")
    parser.add_argument("--fixture", type=Path, default=FIXTURE, help="旧版和新版共用的场景目录")
    parser.add_argument("--worktree", type=Path, default=PROJECT, help="独立游戏所属工作目录")
    parser.add_argument("--root", type=Path, help="独立环境的存放目录")
    parser.add_argument("--name", default="default", help="当前运行的独立游戏环境名")
    parser.add_argument("--timeout", type=int, default=180, help="单份游戏脚本的超时秒数")
    parser.add_argument("--only", default="all", help="用逗号分隔的验收配方编号")
    parser.add_argument("--spell", choices=("venom-mist", "frost-ground"), default="venom-mist",
                        help="选择要录制的巨相")
    args = parser.parse_args()
    if not (args.fixture / "map.wbox").is_file():
        parser.error(f"场景目录没有 map.wbox：{args.fixture}")

    with TemporaryDirectory(prefix="cultiway-spell-growth-") as folder:
        if args.record:
            report, evidence = run_script(args, Path(folder), "record_spell_growth", {
                "TAKE": args.record, "SPELL": args.spell
            })
            print(json.dumps({**report, "evidence": evidence}, ensure_ascii=False, indent=2))
            return 0 if report["passed"] else 1
        if args.check == "batches":
            report, evidence = run_script(args, Path(folder), "verify_spell_growth_batches", {"ONLY": args.only})
            print(json.dumps({**report, "evidence": evidence}, ensure_ascii=False, indent=2))
            complete = args.only != "all" or len(report["checks"]) == 10
            return 0 if complete and report["checks"] and all(check["pass"] for check in report["checks"]) and \
                not report["coverage"]["missing"] and not report["coverage"]["absent"] else 1
        available = set.union(*CHECKS.values()) if args.check == "all" else CHECKS[args.check]
        selected = available if args.only == "all" else {item.strip() for item in args.only.split(",")}
        if unknown := selected - available:
            parser.error(f"当前范围没有这些配方：{'、'.join(sorted(unknown))}")
        return run_checks(args, Path(folder), selected)


if __name__ == "__main__":
    raise SystemExit(main())
