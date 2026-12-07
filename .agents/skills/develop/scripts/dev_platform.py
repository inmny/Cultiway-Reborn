"""独立开发环境在各系统上的游戏文件、复制和进程操作。"""

from contextlib import contextmanager
import errno
import os
from pathlib import Path
import shutil
import signal
import subprocess
import time


class DevError(RuntimeError):
    """可以直接呈现给开发者的环境错误。"""


@contextmanager
def locked(path):
    """以本机文件锁阻止同一环境的操作交错，进程退出后由系统释放。"""
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("a+b") as handle:
        try:
            if os.name == "nt":
                import msvcrt
                handle.seek(0)
                msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError as error:
            if error.errno not in (errno.EACCES, errno.EAGAIN, errno.EDEADLK):
                raise
            raise DevError("这个环境已有命令在运行，请等待它结束；其他环境仍可使用") from error
        yield


def process_stat(pid):
    """读取 Linux 进程状态，进程已经消失时返回空。"""
    try:
        return (Path("/proc") / str(pid) / "stat").read_bytes().rsplit(b")", 1)[1].split()
    except (FileNotFoundError, ProcessLookupError):
        return None


def process_identity(pid):
    """读取进程开始标记，退出和僵尸进程均返回空。"""
    fields = process_stat(pid)
    return fields[19].decode() if fields and fields[0] not in (b"Z", b"X") else None


def group_running(group):
    """检查组内是否还有能运行的进程，忽略已经退出的进程。"""
    for entry in Path("/proc").glob("[0-9]*"):
        try:
            fields = process_stat(entry.name)
        except PermissionError:
            continue
        if fields and int(fields[2]) == group and fields[0] not in (b"Z", b"X"):
            return True
    return False


class LinuxPlatform:
    """Linux 原生游戏的资料与进程操作。"""

    name = "linux"
    executable = "worldbox"
    required_root_files = ("UnityPlayer.so", "libdoorstop.so")
    required_loader_files = ("BepInEx/core/BepInEx.Preloader.dll",)
    optional_root_files = ()
    profile_options = "unity3d/mkarpenko/WorldBox/worldboxData"
    runtime_issue = None
    validation_process_options = {"start_new_session": True}
    process_identity = staticmethod(process_identity)

    @staticmethod
    def default_root():
        return Path.home() / ".local/state/cultiway-dev"

    @staticmethod
    def copy(source, target, command):
        command(["cp", "-aL", "--reflink=auto", source, target], timeout=300)

    @staticmethod
    def runtime_environment(profile, temporary):
        return {"TMPDIR": str(temporary), "XDG_CONFIG_HOME": str(profile)}

    def check_process(self, launch, game):
        """用启动时间、可执行文件和环境标记确定进程归属。"""
        pid = launch["pid"]
        start = self.process_identity(pid)
        if start is None:
            return False
        process = Path("/proc") / str(pid)
        expected = ("CULTIWAY_DEV_RUN=" + launch["id"]).encode()
        if (start != launch["processStart"] or
                (process / "exe").resolve() != (game / self.executable).resolve() or
                expected not in (process / "environ").read_bytes().split(b"\0")):
            raise DevError("记录的进程身份已改变，拒绝连接或终止它")
        return True

    def launch_game(self, game, run, env, software_rendering):
        """使用本机加载器启动私有副本，标准输出和 Unity 日志分别保存。"""
        env.update(DOORSTOP_ENABLED="1", DOORSTOP_IGNORE_DISABLED_ENV="0",
                   DOORSTOP_TARGET_ASSEMBLY=str(game / "BepInEx/core/BepInEx.Preloader.dll"),
                   LD_PRELOAD=str(game / "libdoorstop.so"), SDL_VIDEO_X11_WMCLASS="ai-owned")
        if software_rendering:
            env["LIBGL_ALWAYS_SOFTWARE"] = "1"
            env["__GLX_VENDOR_LIBRARY_NAME"] = "mesa"
        launcher = shutil.which("ai-gui")
        args = ([launcher] if launcher else []) + [str(game / self.executable)]
        args += ["-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0",
                 "-logFile", str(run / "player.log")]
        with (run / "console.log").open("w") as log:
            return subprocess.Popen(args, cwd=game, env=env, stdout=log,
                                    stderr=subprocess.STDOUT, start_new_session=True)

    def stop_game(self, launch, game, request_quit):
        """固定进程句柄后再核对归属，正常退出超时才结束进程。"""
        pid = launch["pid"]
        try:
            descriptor = os.pidfd_open(pid)
        except ProcessLookupError:
            return
        try:
            if not self.check_process(launch, game):
                return
            request_quit()
            for attempt in range(60):
                if self.process_identity(pid) is None:
                    break
                if attempt == 20:
                    signal.pidfd_send_signal(descriptor, signal.SIGTERM)
                if attempt == 50:
                    signal.pidfd_send_signal(descriptor, signal.SIGKILL)
                time.sleep(.2)
            if self.process_identity(pid) is not None:
                raise DevError("所属游戏仍未退出，保留环境")
        finally:
            os.close(descriptor)

    @staticmethod
    def stop_validation(process):
        """结束验证命令及同组进程，等它们全部退出后再返回。"""
        signals = signal.pthread_sigmask(signal.SIG_BLOCK, {signal.SIGINT, signal.SIGTERM})
        try:
            try:
                os.killpg(process.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
            while group_running(process.pid):
                time.sleep(0.02)
            process.wait()
        finally:
            signal.pthread_sigmask(signal.SIG_SETMASK, signals)


class WindowsPlatform:
    """Windows 准备入口。实机接入前先落实独立存档和退出归属。"""

    name = "windows"
    executable = "worldbox.exe"
    required_root_files = ("UnityPlayer.dll",)
    required_loader_files = ()
    optional_root_files = ("UnityCrashHandler64.exe", "MonoBleedingEdge", "winhttp.dll", "doorstop_config.ini")
    profile_options = None
    runtime_issue = "Windows 独立运行仍待接入，须先验证测试账号、存档目录和进程归属"

    @staticmethod
    def default_root():
        return Path(os.environ.get("LOCALAPPDATA") or Path.home() / "AppData/Local") / "cultiway-dev"

    @staticmethod
    def copy(source, target, _command):
        if source.is_dir():
            shutil.copytree(source, target)
        else:
            shutil.copy2(source, target)


def select_platform(system):
    """按运行脚本的本机系统选择对应实现。"""
    if system == "linux":
        return LinuxPlatform()
    if system == "win32":
        return WindowsPlatform()
    raise DevError(f"暂未接入这个系统的开发环境：{system}")
