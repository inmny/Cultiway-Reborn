"""独立游戏模拟实验。输入世界只读，落盘结果保留完整配置和来源。"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEV = ROOT / '.agents/skills/develop/scripts/dev.py'


def read(path):
    return Path(path).read_text(encoding='utf-8')


def write(path, value):
    Path(path).write_text(json.dumps(value, indent=2, ensure_ascii=False, allow_nan=False), encoding='utf-8')


def dev(name, *command):
    args = [sys.executable, str(DEV), '--name', name, *map(str, command)]
    response = subprocess.run(args, cwd=ROOT, env=dict(os.environ, DOTNET_ROLL_FORWARD='Major'),
                              capture_output=True, text=True)
    if response.returncode:
        text = response.stdout + response.stderr
        try:
            detail = json.loads(json.loads(response.stdout)['error'])
            issues = [x for x in detail['Diagnostics'] if x['Severity'] == 'error']
            text = str(issues or detail.get('Error') or detail)
        except (TypeError, ValueError, KeyError):
            pass
        raise RuntimeError(text[:3000])
    return json.loads(response.stdout)


def validate(plan):
    allowed = {'mode','template','people','tiles','prepare','execute','goal','sample','detail','focus',
               'speed','seed','every','keep','seconds','rates','save','timeout','daySeconds','fixedStep','largeStep'}
    if set(plan) - allowed:
        raise ValueError(f'未知参数 {sorted(set(plan)-allowed)}')
    mode = plan['mode']
    if mode not in ('natural','accelerated','prepared','execute'):
        raise ValueError('缺少正确的实验模式')
    if 'goal' in plan and not isinstance(plan['goal'], dict):
        raise ValueError('停止条件必须为对象')
    if 'rates' in plan and not isinstance(plan['rates'], list):
        raise ValueError('倍率必须为数组')
    if mode != 'execute' and plan.get('execute'):
        raise ValueError('只有指定执行组可以下达运行期指令')
    if mode in ('natural','accelerated') and any(plan.get(k) for k in ('people','tiles','prepare')):
        raise ValueError('存在人工前提，请标记为构造组或指定执行组')
    if mode == 'natural' and plan.get('rates'):
        raise ValueError('自然组含有干预项')
    if not isinstance(plan.get('fixedStep', False), bool):
        raise ValueError('fixedStep 须为布尔值')
    if not isinstance(plan.get('largeStep', False), bool) or (plan.get('largeStep') and plan.get('fixedStep')):
        raise ValueError('largeStep 须为布尔值且与 fixedStep 互斥')
    if plan.get('speed','x40') not in ('slow_mo','x1','x2','x3','x4','x5','x10','x15','x20','x40','max'):
        raise ValueError('不支持的速度')
    if not 1 <= plan.get('keep',3) <= 50 or plan.get('every',0) < 0:
        raise ValueError('样本数量或间隔无效')
    plan.setdefault('timeout', 300)
    if plan['timeout'] < 10:
        raise ValueError('实时时限过短')


def samples(folder, minimums, origin=None):
    """用实际保存时的普查筛选检查点，缺失指标不能满足条件。"""
    for meta in sorted(Path(folder).rglob('sample.json')):
        info = json.loads(read(meta))
        if origin and info['origin'] != origin:
            continue
        if all(k in info['values'] and info['values'][k] >= v for k, v in minimums.items()):
            yield meta.parent


def digest(path):
    return hashlib.sha256((path/'map.wbox').read_bytes()).hexdigest()


def run(plan, save, output, name='default', *, setup=None):
    plan = dict(plan)
    validate(plan)
    if bool(plan.get('template')) == bool(save):
        raise ValueError('须在新地图模板与输入存档之间选择一个')
    output = Path(output).resolve()
    if output.exists():
        raise FileExistsError(output)
    output.parent.mkdir(parents=True, exist_ok=True)
    source = {'origin':'generated'}
    if save:
        save = Path(save).resolve()
        if output.is_relative_to(save):
            raise ValueError('输出须在原档之外')
        index = save/'sample.json'
        source = json.loads(read(index)) if index.exists() else {'origin':'external'}
        original = digest(save)
        if source.get('sha256', original) != original:
            raise ValueError('样本摘要与存档不符')
        source['sha256'] = original
    version = subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT,text=True).strip()
    with tempfile.TemporaryDirectory(prefix='.experiment-',dir=output.parent) as staging:
        folder = Path(staging)
        if save:
            shutil.copytree(save,folder/'world')
            if digest(folder/'world') != source['sha256']:
                raise ValueError('复制期间输入改变')
        write(folder/'plan.json',plan)
        script = folder/'run.script'
        text = read(HERE/'run.script')
        if setup is not None:
            if plan['mode'] != 'prepared':
                raise ValueError('额外的场景准备仅适用于构造组')
            text = setup(text)
        script.write_text(text.replace('__FOLDER__',str(folder).replace('"','""')), encoding='utf-8')
        case = dev(name, 'run', script, '--timeout', plan['timeout'] + 60)
        inputs = Path(case['evidence']).parents[1] / 'inputs.json'
        snapshot = json.loads(read(inputs))['sha256']
        result = json.loads(read(folder/'observed.json'))
        result.update(plan=plan, source=source, version=version, snapshot=snapshot)
        target = folder/'result'
        target.mkdir()
        for item in folder.glob('sample-*'):
            meta = item/'sample.json'
            data = json.loads(read(meta))
            origin = source['origin'] if plan['mode']=='natural' else plan['mode']
            if data['sha256'] != digest(item):
                raise ValueError('保存后的样本与索引摘要不符')
            data.update(origin=origin, parent=source.get('sha256'), version=version, snapshot=snapshot,
                        history=source.get('history',[])+[plan['mode']])
            write(meta,data)
            item.rename(target/item.name)
        write(target/'result.json',result)
        target.rename(output)
    return result


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('plan',type=Path)
    cli.add_argument('output',type=Path)
    cli.add_argument('--save',type=Path)
    cli.add_argument('--name',default='default')
    args = cli.parse_args()
    result = run(json.loads(read(args.plan)),args.save,args.output,args.name)
    summary = result['run']
    print(args.output, summary['result'], round(summary['elapsed'],2), summary['counters'].get('resident.Major',0))
    if 'goal' in result['plan'] and summary['result'] != 'goal':
        raise SystemExit('观察期内未达标，已保留实际结果')


if __name__ == '__main__':
    main()
