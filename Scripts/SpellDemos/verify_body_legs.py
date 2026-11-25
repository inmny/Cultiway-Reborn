#!/usr/bin/env python3
"""从原版独立游戏验证膝足的实际作用。"""
import json
from pathlib import Path

from common import PROJECT, version_stamp, write_json
import native_verification as view


def main():
    """复用已准备的原版独立游戏。"""
    folder = PROJECT / "artifacts/skill_rebuild/body-legs"
    folder.mkdir(parents=True, exist_ok=True)
    connected = view.baseline.connect(True)
    write_json(folder / "metadata.json", dict(version=version_stamp()[0], connection=connected))
    result = view.baseline.call("run", str(Path(__file__).with_suffix(".script")), "180000")
    write_json(folder / "result.json", result)
    print(json.dumps(dict(name="body-legs", passed=result["passed"], checks=len(result["checks"])), ensure_ascii=False), flush=True)
    if not result["passed"]:
        raise RuntimeError("膝足实际作用专项未通过")


if __name__ == "__main__":
    main()
