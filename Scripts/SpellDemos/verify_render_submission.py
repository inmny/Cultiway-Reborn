#!/usr/bin/env python3
"""核对原版形体绘制的像素及提交次数。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

from common import write_json


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--section', choices=('pixels',), default='pixels')
    parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请在原版独立游戏运行')
    import baseline_scenarios as baseline

    folder = Path(tempfile.mkdtemp(prefix='render-submission-pixels-',
                                   dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    scripts = Path(__file__).parent
    code = (scripts / 'verify_form_batch.script').read_text().split('// 实际场景只发布', 1)[0]
    code = code.replace('Path.Combine(root, "artifacts/skill_rebuild/form-batch")', json.dumps(str(folder)))
    point = '    var many ='
    code = code.replace(point, '''    var one = new[] { Item(0, true, 0) };
    var expected = Render(one, true, false, false);
    var actual = Render(one, true, true, false);
    Check(expected.SequenceEqual(actual) && (int)Get(probe, "DrawCount") == 1 &&
        (int)Get(probe, "UploadBytes") == 0, "单个原版部件不上传实例资料且画面相同");
''' + point)
    code += '\nreturn new { passed = checks.All(c => (bool)Get(c, "pass")), checks };'
    script = folder / 'input.script'
    script.write_text(code, encoding='utf-8')
    baseline.connect(False, validate_runtime=False)
    try:
        result = baseline.call('run', str(script), '115000')
    except RuntimeError as error:
        write_json(folder / 'result.json', dict(passed=False, error=str(error)))
        raise
    write_json(folder / 'result.json', result)
    if not result.get('passed'):
        raise RuntimeError(f'绘制复验失败，见 {folder}')
    print(folder)


if __name__ == '__main__':
    main()
