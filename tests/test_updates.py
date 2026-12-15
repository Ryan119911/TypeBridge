import importlib.util
import io
import json
import os
from pathlib import Path
import queue
import sys
import threading
import unittest
from unittest.mock import patch, Mock

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
import typebridge_updates as updates


def release(tag="v3.10.0", **values):
    return dict(tag_name=tag, draft=False, prerelease=False, **values)


class UpdateTests(unittest.TestCase):
    def test_numeric_version_order_and_equivalent_versions(self):
        for tag, current, newer in [("v3.10.0", "3.9.0.0", True),
                                    ("v3.9.0", "3.9.0.0", False),
                                    ("v3.9.0.0", "3.9.0", False),
                                    ("v3.8.7", "3.9.0", False)]:
            with self.subTest(tag=tag, current=current):
                self.assertEqual(updates.parse_release(release(tag), current)["newer"], newer)

    def test_invalid_responses_are_not_reported_as_latest(self):
        bad = [None, [], {}, release("v3.10.0-rc1"), release("broken"), release(None),
               release("v3.10"), release("v3.10.0\n"), release("v3.999999999999.0")]
        for field in ("draft", "prerelease"):
            for value in (True, "false", 0, None):
                data = release()
                data[field] = value
                bad.append(data)
        for data in bad:
            with self.subTest(data=data), self.assertRaises(ValueError):
                updates.parse_release(data)

    def test_download_link_is_official_even_if_payload_has_another_url(self):
        result = updates.parse_release(release(html_url="file:///tmp/untrusted"))
        self.assertEqual(result["url"], "https://github.com/Ryan119911/TypeBridge/releases/tag/v3.10.0")

    def test_fetch_headers_timeout_and_response(self):
        with patch.object(updates.urllib.request, "urlopen", return_value=io.BytesIO(json.dumps(release()).encode())) as open_url:
            self.assertTrue(updates.fetch_release("3.9.0")["newer"])
            request = open_url.call_args.args[0]
            self.assertEqual(request.full_url, updates.API_URL)
            self.assertIn("TypeBridge/3.9.0", request.get_header("User-agent"))
            self.assertEqual(open_url.call_args.kwargs["timeout"], 8)

    def test_fetch_rejects_oversize_and_malformed_json(self):
        for payload in (b"x" * (updates.MAX_RESPONSE + 1), b"not json"):
            with patch.object(updates.urllib.request, "urlopen", return_value=io.BytesIO(payload)):
                with self.assertRaises(ValueError):
                    updates.fetch_release()

    def test_worker_does_not_touch_ui_and_coalesces_manual_check(self):
        gate = threading.Event()
        callbacks = queue.Queue()
        result = updates.parse_release(release())
        seen = []
        fetch = Mock(side_effect=lambda: (gate.wait(2), result)[1])
        checker = updates.UpdateChecker(lambda *args: callbacks.put(args), lambda *args: seen.append(args), fetch)
        checker.check()
        checker.check(True)
        self.assertEqual(seen, [])
        self.assertTrue(checker.busy)
        gate.set()
        fn, *args = callbacks.get(timeout=3)
        self.assertEqual(seen, [])
        fn(*args)
        self.assertEqual(seen, [(result, None, True)])
        self.assertFalse(checker.busy)
        fetch.assert_called_once()

    def test_close_during_request_drops_callback(self):
        callbacks = queue.Queue()
        seen = Mock()
        checker = updates.UpdateChecker(lambda *args: callbacks.put(args), seen, lambda: updates.parse_release(release()))
        checker.check(True)
        fn, *args = callbacks.get(timeout=3)
        checker.close()
        fn(*args)
        seen.assert_not_called()
        self.assertFalse(checker.check())

    def test_failure_allows_retry(self):
        callbacks = queue.Queue()
        seen = Mock()
        fetch = Mock(side_effect=[TimeoutError("timed out"), updates.parse_release(release(), "3.9.0")])
        checker = updates.UpdateChecker(lambda *args: callbacks.put(args), seen, fetch)
        checker.check(True)
        fn, *args = callbacks.get(timeout=3)
        fn(*args)
        seen.assert_called_with(None, "timed out", True)
        checker.check(True)
        fn, *args = callbacks.get(timeout=3)
        fn(*args)
        self.assertTrue(seen.call_args.args[0]["newer"])


@unittest.skipUnless(os.environ.get("DISPLAY") == ":97", "requires private Xvfb :97")
class UpdateUiTests(unittest.TestCase):
    def load(self, name, path):
        spec = importlib.util.spec_from_file_location(name, ROOT / path)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        return module

    def test_settings_update_results_and_destroy(self):
        ui = self.load("update_ui_test", "ubuntu/typebridge-ui.py")
        with patch.object(ui.TypeBridgeWindow, "refresh_status", return_value=False), \
             patch.object(ui.TypeBridgeWindow, "refresh_addresses"), patch.object(ui, "load_config", return_value={}):
            window = ui.TypeBridgeWindow()
        self.addCleanup(window.destroy)
        # Do not make live requests or run a service in a UI test.
        ui.GLib.source_remove(window.update_start_timer)
        window.show_all()
        self.assertFalse(window.update_link.get_visible())
        result = updates.parse_release(release(), "3.9.0")
        window.on_update_result(result, None, False)
        self.assertTrue(window.update_link.get_visible())
        self.assertEqual(window.update_link.get_uri(), result["url"])
        window.on_update_result(None, "timeout", True)
        self.assertIn("失败", window.update_label.get_text())
        self.assertTrue(window.update_button.get_sensitive())
        window.on_update_result(updates.parse_release(release("v3.0.0")), None, True)
        self.assertIn("最新版本", window.update_label.get_text())
        self.assertFalse(window.update_link.get_visible())
        window.on_destroy()
        self.assertTrue(window.update_checker.closed)

    def test_daemon_dedup_manual_retry_and_download_menu(self):
        daemon = self.load("update_daemon_test", "typebridge-ubuntu.py")
        result = updates.parse_release(release(), "3.9.0")
        with patch.object(daemon, "_tray_notify") as notify, patch.object(daemon, "refresh_tray"), \
             patch.object(daemon, "log"):
            daemon._update_result(result, None, False)
            daemon._update_result(result, None, False)
            self.assertEqual(notify.call_count, 1)
            daemon._update_result(result, None, True)
            self.assertEqual(notify.call_count, 2)
            menu = daemon._build_tray_menu()
            labels = [item.get_label() for item in menu.get_children() if hasattr(item, "get_label")]
            self.assertIn("下载新版本 v3.10.0…", labels)
            menu.destroy()
            daemon._update_result(None, "timeout", True)
            self.assertEqual(notify.call_args.args[0], "检查更新失败")
            daemon._update_result(updates.parse_release(release("v3.0.0")), None, True)
            self.assertIsNone(daemon._UPDATE["release"])

    def test_tray_results_survive_missing_notify_send(self):
        daemon = self.load("update_daemon_no_notify", "typebridge-ubuntu.py")

        def labels():
            menu = daemon._build_tray_menu()
            self.addCleanup(menu.destroy)
            return [item.get_label() for item in menu.get_children() if hasattr(item, "get_label")]

        with patch.object(daemon.subprocess, "Popen", side_effect=FileNotFoundError) as send, \
             patch.object(daemon, "refresh_tray") as refresh, patch.object(daemon, "log"):
            daemon._update_result(None, "timeout", True)
            refresh.assert_called_once()
            self.assertIn("检查更新失败，请重试", labels())
            daemon._update_result(updates.parse_release(release(), "3.10.0"), None, True)
            self.assertIn("当前已是最新版本", labels())
            newer = updates.parse_release(release(), "3.9.0")
            daemon._update_result(newer, None, False)
            self.assertIn("下载新版本 v3.10.0…", labels())
            self.assertNotIn("当前已是最新版本", labels())
            self.assertIsNone(daemon._UPDATE["notified"])
            send.side_effect = None
            daemon._update_result(newer, None, False)
            self.assertEqual(daemon._UPDATE["notified"], "v3.10.0")

    def test_daemon_prefers_settings_from_its_own_installation(self):
        daemon = self.load("update_daemon_mixed_install", "typebridge-ubuntu.py")
        local_ui = "/example/.local/bin/typebridge-ui"
        system_ui = "/usr/bin/typebridge-ui"
        with patch.object(daemon, "__file__", "/example/.local/bin/typebridge.py"), \
             patch.object(daemon.shutil, "which", return_value=system_ui):
            for sibling, expected in [(local_ui + ".py", ["/usr/bin/python3", local_ui + ".py"]),
                                      (local_ui, [local_ui]), (None, [system_ui])]:
                with self.subTest(sibling=sibling), patch.object(
                        daemon.os.path, "exists", side_effect=lambda p: p in (sibling, system_ui)):
                    self.assertEqual(daemon.settings_command(), expected)
