"""向本次独立游戏的窗口送鼠标输入。用 dev.py exec 调用，脚本逐步读回游戏状态。"""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time


def desktop_run(script):
    """只操作指定游戏的 X11 窗口，失焦就停止，避免误点其它应用。"""
    pid = os.environ['CULTIWAY_DEV_PID']
    output = Path(os.environ['CULTIWAY_DEV_OUTPUT'])
    output.mkdir(parents=True, exist_ok=True)

    def xdo(*args):
        return subprocess.check_output(['xdotool', *map(str, args)], text=True).strip()

    window, = xdo('search', '--all', '--onlyvisible', '--pid', pid, '--name', '^WorldBox$').splitlines()
    xdo('windowfocus', '--sync', window)
    with tempfile.TemporaryDirectory(dir=output) as directory:
        root = Path(directory)
        source = Path(script).read_text(encoding='utf-8')
        case = root / 'input.script'
        case.write_text(source.replace('__INPUT_DIR__', json.dumps(directory, ensure_ascii=False)), encoding='utf-8')
        request, reply = root / 'request', root / 'reply'
        command = ['dotnet', os.environ['CULTIWAY_DEBUG_CLIENT'], 'run', str(case), '120000']
        with (output / 'desktop-result.json').open('w') as result, subprocess.Popen(command, stdout=result) as client:
            held = False
            try:
                while client.poll() is None:
                    if not request.exists():
                        time.sleep(.015)
                        continue
                    if xdo('getwindowfocus') != window or xdo('getwindowpid', window) != pid:
                        raise RuntimeError('独立游戏窗口已失去焦点')
                    action, x, y = request.read_text().split()
                    request.unlink()
                    xdo('mousemove', '--window', window, int(x), int(y))
                    time.sleep(.09)
                    if action in ('down', 'up'):
                        held = action == 'down'
                        xdo('mousedown' if held else 'mouseup', 1)
                    elif action in ('click', 'wheel'):
                        xdo('click', 1 if action == 'click' else 4)
                    elif action == 'repeat':
                        xdo('keydown', 'Shift_L')
                        try:
                            xdo('click', 1)
                        finally:
                            xdo('keyup', 'Shift_L')
                    elif action == 'cancel':
                        xdo('click', 3)
                    elif action != 'move':
                        raise ValueError(action)
                    reply.touch()
            finally:
                if held:
                    xdo('mouseup', 1)
                if client.poll() is None:
                    client.terminate()
        result = json.loads((output / 'desktop-result.json').read_text())
        if client.returncode or not result['Success']:
            raise RuntimeError(result.get('Error') or result.get('Diagnostics'))
        print(json.dumps(result['Result'], ensure_ascii=False))


if __name__ == '__main__':
    desktop_run(sys.argv[1])
