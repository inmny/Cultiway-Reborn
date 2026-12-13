"""从灵物谱的程序模型生成原版像素帧。只在修改模型时运行，运行游戏不需要浏览器。"""
from pathlib import Path
import base64
import gzip
import sys
import json
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
OUT = ROOT.parents[1] / 'Content' / 'CreationModels'


def main():
    browser = shutil.which('google-chrome') or shutil.which('chromium') or shutil.which('chrome')
    if not browser:
        raise SystemExit('请将 Chrome 或 Chromium 加入命令搜索路径')
    script = '\n'.join((ROOT / name).read_text(encoding='utf8') for name in ('raster.js', 'shapes.js', 'bake.js'))
    masks = '--parts' in sys.argv
    if masks:
        script = script.rsplit('bake();', 1)[0] + (ROOT / 'parts.js').read_text(encoding='utf8')
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / 'bake.html'
        page.write_text('<!doctype html><body><script>' + script + '</script>', encoding='utf8')
        result = subprocess.run([browser, '--headless', '--disable-gpu', '--disable-background-networking',
                                 '--user-data-dir=' + tmp + '/profile', '--dump-dom', page.as_uri()],
                                text=True, capture_output=True, check=True, timeout=120)
        data = json.loads(result.stdout.split('<body>')[1].split('</body>')[0])
    OUT.mkdir(parents=True, exist_ok=True)
    if masks:
        from io import BytesIO
        from PIL import Image
        dest = OUT / 'Parts'
        dest.mkdir(exist_ok=True)
        for name, encoded in data.items():
            with Image.open(BytesIO(base64.b64decode(encoded))) as image:
                channel = image.getchannel('R').transpose(Image.Transpose.FLIP_TOP_BOTTOM)
                (dest / (name + '.gz')).write_bytes(gzip.compress(channel.tobytes(), mtime=0))
        return
    # 法宝的几何配方复用同一曲面采样，完整模型仍由既有的模型重制工具输出。
    branches = data.pop('guard')
    rows = [json.dumps([[[round(x, 6) for x in point] for point in row] for row in branch],
                       separators=(',', ':')) for branch in branches]
    (ROOT / 'antler.json').write_text('[\n' + ',\n'.join(rows) + '\n]\n', encoding='utf8')
    for name, png in data.items():
        (OUT / (name + '.png')).write_bytes(base64.b64decode(png, validate=True))


if __name__ == '__main__':
    main()
