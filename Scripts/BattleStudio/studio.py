#!/usr/bin/env python3
"""在本机打开演武台。首次开战自动准备独立游戏，空闲后回收。"""
import argparse
import base64
import json
import os
import re
import secrets
import subprocess
import signal
import shutil
import sys
import threading
import time
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

import engine
from engine import HERE, ROOT, STATE

PORT = 48731
CACHE = STATE / 'catalog.json'
HISTORY = STATE / 'history'


def history(limit=24):
    rows = []
    for path in sorted(HISTORY.glob('*/info.json'), reverse=True):
        key = path.parent.name
        if not key.isdigit() or not (path.parent / 'battle.mp4').is_file():
            continue
        try:
            row = json.loads(path.read_text())
        except (OSError, ValueError):
            continue
        row['id'] = key
        rows.append(row)
        if len(rows) >= limit:
            break
    return rows


def icons(data):
    """复用游戏资源，在离线图鉴中也能看到相同的法术图标。"""
    root = ROOT / 'GameResources/cultiway/icons'
    result = {}
    for key in {s.get('icon') for s in data['spells']} | {'artifact_atoms/sword_swarm', 'artifact_atoms/star_silver'}:
        if not key:
            continue
        file = (root / (key + '.png')).resolve()
        if file.is_relative_to(root) and file.is_file() and file.stat().st_size < 65536:
            result[key] = 'data:image/png;base64,' + base64.b64encode(file.read_bytes()).decode()
    return result


def cached_catalog():
    if CACHE.is_file():
        data = json.loads(CACHE.read_text())
        if data.get('spells') and 'gatherTarget' in data['spells'][0]:
            return data
    return {'spells': [], 'follow': {}}


def export_comparison(source, destination):
    """相邻 clips 目录可放按场景名命名的独立实录。每组只接受本地固定文件名。"""
    if not source:
        return None
    data = json.loads(source.read_text())
    for key, pair in data.items():
        if not re.fullmatch(r'[a-z0-9-]+', key):
            continue
        clip = source.parent / 'clips' / f'{key}.mp4'
        if clip.is_file() and not clip.is_symlink():
            target = destination / 'clips' / clip.name
            target.parent.mkdir(exist_ok=True)
            if clip.resolve() != target.resolve():
                shutil.copyfile(clip, target)
            pair['clip'] = True
    return data


def page(rows, live, port, comparison=None):
    data = cached_catalog()
    payload = dict(catalog=data, icons=icons(data), rows=rows, live=live, comparison=comparison, address=f'http://127.0.0.1:{port}/')
    source = (HERE / 'index.html').read_text()
    return (source.replace('/*STYLE*/', (HERE / 'style.css').read_text())
            .replace('/*ROLL*/', (HERE / 'roll.mjs').read_text())
            .replace('/*APP*/', (HERE / 'app.js').read_text())
            .replace('/*STATE*/', json.dumps(payload, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c')))


class Studio:
    """独占一个副本。只在执行命令时持有写入权，页面刷新用状态接口重新接上。"""
    def __init__(self):
        self.lock = threading.Lock()
        self.state = {'busy': False}
        self.warm = False
        self.last = time.monotonic()

    def progress(self, text):
        self.state = {'busy': True, 'message': text}

    def prepare(self):
        if self.warm:
            return
        self.progress('启动独立游戏，首次约需一分钟')
        try:
            info = engine.dev('status')
        except RuntimeError:
            info = {'status': 'absent'}
        if info['status'] in ('absent', 'cleaned'):
            engine.dev('setup', '--temporary')
        if info['status'] == 'uncertain':
            engine.dev('stop')
        self.warm = True
        if info['status'] != 'running':
            engine.dev('start')
        self.progress('读取游戏法术目录')
        data = engine.catalog()
        temp = CACHE.with_suffix('.tmp')
        temp.write_text(json.dumps(data, ensure_ascii=False))
        temp.replace(CACHE)

    def clean(self):
        if self.warm:
            try:
                engine.dev('clean')
            except RuntimeError as error:
                print('回收副本失败', error, file=sys.stderr, flush=True)
            finally:
                self.warm = False

    def run(self, config):
        try:
            self.prepare()
            if config is None:
                self.state = {'busy': False, 'ready': True}
            else:
                key = engine.record(config, json.loads(CACHE.read_text()), self.progress)
                self.state = {'busy': False, 'id': key}
        except (ValueError, KeyError, TypeError) as error:
            self.state = {'busy': False, 'error': '配招未通过校验，请修改后重试。' + str(error)[:180]}
        except Exception as error:
            print(error, file=sys.stderr, flush=True)
            self.state = {'busy': False, 'error': '独立游戏未完成本场。' + str(error)[:200]}
            self.clean()
        finally:
            self.last = time.monotonic()

    def submit(self, config):
        if not self.lock.acquire(blocking=False):
            return False
        self.progress('准备演武')

        def worker():
            try:
                self.run(config)
            finally:
                self.lock.release()
        threading.Thread(target=worker).start()
        return True

    def idle(self):
        if not self.warm or time.monotonic() - self.last < 240 or not self.lock.acquire(blocking=False):
            return
        try:
            self.clean()
        finally:
            self.lock.release()


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def send(self, data, mime='application/json', status=200):
        content = data.encode() if isinstance(data, str) else json.dumps(data).encode()
        self.send_response(status)
        self.send_header('Content-Type', mime + '; charset=utf-8')
        self.send_header('X-Content-Type-Options', 'nosniff')
        self.send_header('X-Frame-Options', 'DENY')
        self.send_header('Cache-Control', 'no-store')
        self.send_header('Content-Length', str(len(content)))
        self.end_headers()
        self.wfile.write(content)

    def allowed(self):
        return self.headers.get('Host') == self.server.address

    def do_GET(self):
        if not self.allowed():
            return self.send_error(403)
        path = urlsplit(self.path).path
        if path == '/':
            return self.send(page(history(), True, self.server.server_port), 'text/html')
        if path == '/status':
            return self.send(self.server.studio.state)
        if path == '/history':
            return self.send(history())
        match = re.fullmatch(r'/([0-9]{16,21})/(battle\.mp4|cover\.jpg)', path)
        if not match:
            return self.send_error(404)
        file = HISTORY / match[1] / match[2]
        try:
            stream = file.open('rb')
        except FileNotFoundError:
            return self.send_error(404)
        with stream:
            size = os.fstat(stream.fileno()).st_size
            start, end = 0, size - 1
            partial = re.fullmatch(r'bytes=(\d+)-(\d*)', self.headers.get('Range', ''))
            if partial:
                start = int(partial[1])
                end = min(end, int(partial[2] or end))
            if start > end:
                return self.send_error(416)
            self.send_response(206 if partial else 200)
            self.send_header('Content-Type', 'video/mp4' if file.suffix == '.mp4' else 'image/jpeg')
            self.send_header('Accept-Ranges', 'bytes')
            if partial:
                self.send_header('Content-Range', f'bytes {start}-{end}/{size}')
            self.send_header('Content-Length', str(end-start+1))
            self.end_headers()
            stream.seek(start)
            try:
                remaining = end - start + 1
                while remaining:
                    chunk = stream.read(min(remaining, 131072))
                    if not chunk:
                        break
                    self.wfile.write(chunk)
                    remaining -= len(chunk)
            except (BrokenPipeError, ConnectionResetError):
                pass

    def do_POST(self):
        if (not self.allowed() or self.path != '/battle' or
                self.headers.get('Origin') != 'http://' + self.server.address or
                self.headers.get_content_type() != 'application/json'):
            return self.send_error(403)
        size = self.headers.get('Content-Length', '')
        if not size.isdecimal() or not 1 <= int(size) <= 32768:
            return self.send_error(413)
        try:
            config = json.loads(self.rfile.read(int(size)))
            engine.validate(config, json.loads(CACHE.read_text()))
        except (ValueError, KeyError, TypeError, RecursionError, FileNotFoundError) as error:
            return self.send({'error': '配置无效。' + str(error)[:120]}, status=400)
        if not self.server.studio.submit(config):
            return self.send({'error': '正在录制上一场，请稍候。'}, status=409)
        self.send({'busy': True}, status=202)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', type=int, default=PORT)
    parser.add_argument('--no-open', action='store_true')
    parser.add_argument('--refresh', action='store_true', help='从游戏重新导出能力目录')
    commands = parser.add_mutually_exclusive_group()
    commands.add_argument('--record', type=Path, help='运行页面导出的 JSON 计划')
    commands.add_argument('--random', nargs='?', const=secrets.randbelow(2**31), type=int, metavar='SEED',
                          help='使用网页同一套算法生成随机对决，可指定种子')
    commands.add_argument('--export', type=Path, help='导出最近几场的网页和原版录像')
    parser.add_argument('--comparison', type=Path, help='把同场跑分结果附在演武台导出页')
    args = parser.parse_args()
    STATE.mkdir(exist_ok=True, parents=True)
    if args.export:
        args.export.mkdir(exist_ok=True, parents=True)
        rows = []
        for candidate in history():
            if any(row['config'] == candidate['config'] for row in rows):
                continue
            rows.append(candidate)
            if len(rows) == 10:
                break
        for row in rows:
            shutil.copytree(HISTORY / row['id'], args.export / row['id'], dirs_exist_ok=True)
        comparison = export_comparison(args.comparison, args.export)
        (args.export / 'index.html').write_text(page(rows, False, args.port, comparison))
        return
    # 网页和命令行需要共用同一个游戏副本，避免同时装载两个世界。
    import fcntl
    lease = (STATE / 'studio.lock').open('a')
    try:
        fcntl.flock(lease, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        raise SystemExit('演武台已在运行，请从已打开的页面开始实战，或关闭服务后重试。')
    studio = Studio()
    if args.record or args.random is not None:
        try:
            if args.random is not None:
                if not shutil.which('node'):
                    raise SystemExit('命令行随机配招需要 Node.js，也可以在网页中随机配招。')
                engine.number(args.random, 0, 2147483647)
                studio.prepare()
                config = json.loads(subprocess.check_output(
                    ['node', HERE / 'random.mjs', CACHE, str(args.random)], text=True))
                print('种子', args.random, flush=True)
            else:
                config = json.loads(args.record.read_text())
            studio.run(config)
            if 'error' in studio.state:
                raise SystemExit(studio.state['error'])
            print(HISTORY / studio.state['id'])
        finally:
            studio.clean()
        return
    with ThreadingHTTPServer(('127.0.0.1', args.port), Handler) as server:
        server.address = f'127.0.0.1:{server.server_port}'
        server.studio = studio
        server.timeout = 2
        url = 'http://' + server.address + '/'
        print('演武台', url, flush=True)
        if args.refresh or not cached_catalog()['spells']:
            studio.submit(None)
        if not args.no_open:
            webbrowser.open(url)
        signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))
        try:
            while True:
                server.handle_request()
                studio.idle()
        except KeyboardInterrupt:
            pass
        finally:
            with studio.lock:
                studio.clean()


if __name__ == '__main__':
    main()
