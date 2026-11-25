#!/usr/bin/env python3
"""旧验证脚本共用的原版私有游戏路径与退出入口。"""

import argparse
import os
from pathlib import Path
import subprocess

from common import PROJECT

ROOT = PROJECT / "artifacts/skill_rebuild/native-verification"
PROFILE = ROOT / "environment/cultiway"
os.environ["CULTIWAY_BASELINE_ROOT"] = str(PROFILE)
os.environ["CULTIWAY_BASELINE_GAME"] = str(PROFILE / "game/worldbox")
import baseline_scenarios as baseline


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--quit", action="store_true", required=True)
    parser.parse_args()
    subprocess.run(["python3", str(Path(__file__).with_name("baseline_scenarios.py")), "quit"],
                   cwd=PROJECT, env=baseline.ENV, check=True)
