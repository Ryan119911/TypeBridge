"""Bounded local diagnostics. Export works even when GTK or the daemon cannot start."""
import atexit
from collections import deque
from datetime import datetime
import hashlib
import json
import logging
from logging.handlers import RotatingFileHandler
import os
from pathlib import Path
import platform
import queue
import re
import subprocess
import sys
import tempfile
import threading
import time
import traceback
import zipfile

MAX_BYTES = 1024 * 1024
CONFIG_KEYS = ("bind", "port", "file_port", "file_recv_port", "file_send_host",
               "reverse_share", "edge_entry", "hotkey", "auto_deactivate_fcitx", "xdotool_delay_ms")


def log_directory():
    return Path(os.environ.get("TYPEBRIDGE_LOG_DIR") or
                Path(os.environ.get("XDG_STATE_HOME") or Path.home() / ".local/state") / "typebridge/logs")


def safe_log(text):
    # Older builds may have debug_input enabled. Never export their key-by-key history.
    return "\n".join("[input detail omitted]" if re.search(
        r"reverse -> (?:RK|K|T|C) |keydown |unsupported K payload:|bad [TC] payload:", line)
        else line for line in str(text).splitlines())


class DiagnosticLogger:
    def __init__(self, directory=None, max_bytes=MAX_BYTES):
        self.directory = Path(directory) if directory is not None else log_directory()
        self.max_bytes = max_bytes
        self.pending = queue.Queue(maxsize=1024)
        self.recent = deque(maxlen=1024)
        self.gate = threading.Lock()
        self.disk_gate = threading.Lock()
        self.error = ""
        self.dropped = 0
        self.stopping = threading.Event()
        self.worker = threading.Thread(target=self._run, name="TypeBridge-Log", daemon=True)
        self.worker.start()

    def write(self, message):
        if self.stopping.is_set():
            return
        line = datetime.now().astimezone().isoformat(timespec="milliseconds") + "  " + safe_log(message)[:8192]
        with self.gate:
            self.recent.append(line)
        try:
            self.pending.put_nowait(line)
        except queue.Full:
            self.dropped += 1

    def flush(self, timeout=3):
        end = time.monotonic() + timeout
        while self.pending.unfinished_tasks and time.monotonic() < end:
            time.sleep(.01)
        return not self.pending.unfinished_tasks

    def close(self):
        self.stopping.set()
        self.worker.join(3)

    def _run(self):
        handler = None
        while not self.stopping.is_set() or not self.pending.empty():
            try:
                line = self.pending.get(timeout=.1)
            except queue.Empty:
                continue
            try:
                with self.disk_gate:
                    if handler is None:
                        self.directory.mkdir(parents=True, exist_ok=True, mode=0o700)
                        handler = RotatingFileHandler(self.directory / "typebridge.log", maxBytes=self.max_bytes,
                                                      backupCount=3, encoding="utf-8")
                    # Call the handler's I/O directly so write failures are visible in the exported health report.
                    record = logging.LogRecord("typebridge", logging.INFO, "", 0, line, (), None)
                    if handler.shouldRollover(record):
                        handler.doRollover()
                    handler.stream.write(line + "\n")
                    handler.flush()
            except Exception as exc:
                self.error = str(exc)
                if handler is not None:
                    handler.close()
                    handler = None
            finally:
                self.pending.task_done()
        if handler is not None:
            handler.close()

    def memory(self):
        with self.gate:
            return "\n".join(self.recent)


_logger = None
_logger_gate = threading.Lock()


def write_log(message):
    global _logger
    with _logger_gate:
        if _logger is None:
            _logger = DiagnosticLogger()
            atexit.register(_logger.close)
    _logger.write(message)


def install_exception_logging():
    original = sys.excepthook

    def unhandled(kind, error, trace):
        write_log("unhandled exception:\n" + "".join(traceback.format_exception(kind, error, trace)))
        _logger.flush()
        original(kind, error, trace)
    sys.excepthook = unhandled
    if hasattr(threading, "excepthook"):
        original_thread = threading.excepthook

        def thread_error(args):
            write_log("thread exception:\n" + "".join(traceback.format_exception(
                args.exc_type, args.exc_value, args.exc_traceback)))
            original_thread(args)
        threading.excepthook = thread_error


def command_text(args):
    try:
        result = subprocess.run(args, capture_output=True, text=True, errors="replace", timeout=5)
        return "exit=%d\n%s\n%s" % (result.returncode, result.stdout[-MAX_BYTES:], result.stderr[-8192:])
    except Exception as exc:
        return "unavailable: " + str(exc)


def export_diagnostics(destination, config_file=None, directory=None, runner=command_text):
    """Collect only this application's config keys, logs, and bounded diagnostic command output."""
    destination = Path(destination)
    config_file = Path(config_file) if config_file else Path(os.environ.get(
        "TYPEBRIDGE_CONFIG_DIR", str(Path.home() / ".config/typebridge"))) / "config.json"
    directory = Path(directory) if directory else log_directory()
    config = {}
    config_error = ""
    try:
        data = json.loads(config_file.read_text(encoding="utf-8"))
        config = {key: data[key] for key in CONFIG_KEYS if key in data}
    except Exception as exc:
        config_error = str(exc)
    if _logger:
        _logger.flush()
    environment = {
        "exported": datetime.now().astimezone().isoformat(), "platform": platform.platform(),
        "python": sys.version, "session_type": os.environ.get("XDG_SESSION_TYPE", "unknown"),
        "display": os.environ.get("DISPLAY", ""), "config_read_error": config_error,
        "log_directory": str(directory), "log_error": _logger.error if _logger else "",
        "dropped": _logger.dropped if _logger else 0,
    }
    hashes = {}
    for name in ("typebridge-ubuntu.py", "typebridge_diagnostics.py", "typebridge_files.py", "typebridge_protocol.py"):
        path = Path(__file__).resolve().parent / name
        if path.is_file():
            hashes[name] = hashlib.sha256(path.read_bytes()).hexdigest()
    files = {
        "说明.txt": "复现后导出两端日志并附故障时间、步骤和现象。包含 IP、路径和运行信息，不附带输入或剪贴板正文。\n"
                      "文件返回通道可能由 file_send_host 单独指定；实际目标见 file target 日志。\n",
        "environment.json": json.dumps(environment, ensure_ascii=False, indent=2),
        "config-summary.json": json.dumps(config, ensure_ascii=False, indent=2),
        "source-sha256.json": json.dumps(hashes, indent=2),
        "service.txt": runner(["systemctl", "--user", "show", "typebridge.service",
                               "-p", "ActiveState,SubState,MainPID,NRestarts,ExecMainStatus,FragmentPath"]),
        "version.txt": runner(["dpkg-query", "-W", "-f=${Version}", "typebridge"]),
        "journal.txt": safe_log(runner(["journalctl", "--user", "-u", "typebridge.service", "--no-pager",
                                         "-n", "2000", "--since", "2 hours ago", "-o", "short-iso"])),
        "network.txt": runner(["ip", "-brief", "address"]),
    }
    ports = []
    for key, default in (("port", 4321), ("file_port", 4322), ("file_recv_port", 4323)):
        try:
            number = int(config.get(key, default))
            if 1 <= number <= 65535:
                ports.append(number)
        except (ValueError, TypeError):
            pass
    expression = " or ".join("sport = :%d or dport = :%d" % (p, p) for p in ports)
    files["connections.txt"] = runner(["ss", "-tnp", "(", expression, ")"]) if expression else "No valid ports"
    for name in ("typebridge.log.3", "typebridge.log.2", "typebridge.log.1", "typebridge.log"):
        path = directory / name
        try:
            with path.open("rb") as handle:
                handle.seek(max(0, path.stat().st_size - MAX_BYTES))
                files["logs/" + name] = safe_log(handle.read(MAX_BYTES).decode("utf-8", "replace"))
        except FileNotFoundError:
            continue
        except OSError as exc:
            files["logs/" + name + ".error.txt"] = str(exc)
    if _logger:
        files["logs/memory-tail.txt"] = _logger.memory()
    fd, temporary = tempfile.mkstemp(prefix=".typebridge-diagnostic-", suffix=".zip", dir=str(destination.parent))
    try:
        with os.fdopen(fd, "wb") as handle, zipfile.ZipFile(handle, "w", zipfile.ZIP_DEFLATED) as bundle:
            for name, content in files.items():
                bundle.writestr(name, content)
        os.replace(temporary, destination)
    finally:
        if os.path.exists(temporary):
            os.unlink(temporary)
    return str(destination)


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description="Export local TypeBridge diagnostics without GTK")
    parser.add_argument("--export", required=True, help="Destination ZIP file")
    args = parser.parse_args()
    print(export_diagnostics(args.export))
