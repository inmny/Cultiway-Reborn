#!/usr/bin/env python3
"""从原版独立游戏验证身体构造。"""
import json
from pathlib import Path

from common import PROJECT, version_stamp, write_json
import native_verification as view


def main():
    """复用已准备的原版独立游戏。"""
    folder = PROJECT / "artifacts/skill_rebuild/body-construction"
    folder.mkdir(parents=True, exist_ok=True)
    connection = view.baseline.connect(True)
    write_json(folder / "metadata.json", dict(version=version_stamp()[0], connection=connection))
    source = Path(__file__).with_name("verify_body_construction.script")
    result = view.baseline.call("run", str(source), "180000")
    write_json(folder / "result.json", result)
    print(json.dumps(dict(name="construction", passed=result["passed"], checks=len(result["checks"])), ensure_ascii=False), flush=True)
    if not result["passed"]:
        raise RuntimeError("身体构造专项未通过")


if __name__ == "__main__":
    main()
