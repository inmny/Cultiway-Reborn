#!/usr/bin/env python3
"""在已启动的独立游戏里检查词条接续、城区排阵和收势。默认不录像。"""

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


def run_suite(folder, test, selected, render=""):
    source = (SCRIPTS / f"{test}.script").read_text()
    source = source.replace('const string only = "__ONLY__";', f"const string only = {json.dumps(selected)};")
    for key, value in {"FIXTURE": str(FIXTURE), "VIEW": "far", "RENDER": render}.items():
        source = source.replace(f'"__{key}__"', json.dumps(value))
    script = folder / f"{test}.script"
    script.write_text(source.replace("__RECORD__", "false"))
    result = subprocess.run(
        [sys.executable, str(DEV), "run", str(script), "--timeout", "180"],
        cwd=PROJECT, stdout=subprocess.PIPE, text=True, check=True)
    summary = json.loads(result.stdout)["result"]["Result"]
    output = Path(summary["output"])
    checks = summary.get("checks")
    if checks is None:
        checks = json.loads((output / "check.json").read_text()) if summary["cases"] else []
    print(output, flush=True)
    for check in checks:
        print(f'{check["id"]} {"通过" if check["passed"] else check.get("error", "未通过")}', flush=True)
    requested = set(selected.split(","))
    missing = requested - {check["id"] for check in checks}
    if missing and selected != "all":
        print(f'未找到检查场景 {"、".join(sorted(missing))}', file=sys.stderr)
        return False
    return bool(checks) and all(check["passed"] for check in checks)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--patterns", default="lob_burn,test_lob_blocked,hail_relay,test_hail_empty,ember_gate",
                        help="词条场景，空串跳过")
    parser.add_argument("--district", default="district_fire_pillar,district_chain_fireball,district_chain_lightning",
                        help="城区场景，空串跳过")
    parser.add_argument("--render", choices=("", "gpu"), default="", help="记录城区画层提交量")
    args = parser.parse_args()
    with TemporaryDirectory(prefix="cultiway-spell-cleanup-") as folder:
        checks = [
            run_suite(Path(folder), test, selected, render)
            for test, selected, render in (("verify_spell_patterns", args.patterns, ""),
                                           ("verify_district_spells", args.district, args.render))
            if selected
        ]
    return 0 if checks and all(checks) else 1


if __name__ == "__main__":
    raise SystemExit(main())
