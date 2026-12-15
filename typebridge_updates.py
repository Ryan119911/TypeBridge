"""Background release checks shared by the Ubuntu daemon and settings UI."""
import json
import re
import threading
import urllib.request
from typebridge_version import VERSION

API_URL = "https://api.github.com/repos/Ryan119911/TypeBridge/releases/latest"
RELEASES_URL = "https://github.com/Ryan119911/TypeBridge/releases/latest"
CHECK_INTERVAL = 6 * 60 * 60
MAX_RESPONSE = 1024 * 1024


def version_tuple(value):
    if not isinstance(value, str) or not re.fullmatch(r"v?[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?", value):
        raise ValueError("版本号无效")
    parts = tuple(int(part) for part in value.lstrip("v").split("."))
    if any(part > 2147483647 for part in parts):
        raise ValueError("版本号无效")
    return parts + (0,) * (4 - len(parts))


def parse_release(data, current=VERSION):
    if not isinstance(data, dict) or data.get("draft") is not False or data.get("prerelease") is not False:
        raise ValueError("未取得有效的正式版信息")
    tag = data.get("tag_name")
    available = version_tuple(tag)
    return {"tag": tag, "newer": available > version_tuple(current),
            "url": "https://github.com/Ryan119911/TypeBridge/releases/tag/" + tag}


def fetch_release(current=VERSION):
    request = urllib.request.Request(API_URL, headers={
        "User-Agent": "TypeBridge/" + current, "Accept": "application/vnd.github+json"})
    with urllib.request.urlopen(request, timeout=8) as response:
        payload = response.read(MAX_RESPONSE + 1)
    if len(payload) > MAX_RESPONSE:
        raise ValueError("发布信息过大")
    return parse_release(json.loads(payload.decode("utf-8")), current)


class UpdateChecker:
    """All state/callbacks live on the UI loop; only HTTP runs on a worker."""
    def __init__(self, dispatch, on_result, fetch=fetch_release):
        self.dispatch = dispatch
        self.on_result = on_result
        self.fetch = fetch
        self.busy = False
        self.closed = False
        self.manual_pending = False

    def check(self, manual=False):
        if self.closed:
            return False
        self.manual_pending = self.manual_pending or manual
        if self.busy:
            return False
        self.busy = True

        def worker():
            result, error = None, None
            try:
                result = self.fetch()
            except Exception as exc:
                error = str(exc)
            self.dispatch(self._finish, result, error)
        threading.Thread(target=worker, name="TypeBridge-Update", daemon=True).start()
        return False  # suitable for a one-shot GLib timer

    def _finish(self, result, error):
        self.busy = False
        manual = self.manual_pending
        self.manual_pending = False
        if not self.closed:
            self.on_result(result, error, manual)
        return False

    def close(self):
        self.closed = True
