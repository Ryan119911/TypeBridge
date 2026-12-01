import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from typebridge_diagnostics import DiagnosticLogger, export_diagnostics, safe_log


class DiagnosticsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='typebridge-diagnostics-')
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)

    def test_rotates_and_preserves_recent_utf8_error(self):
        logger = DiagnosticLogger(self.root / 'logs', max_bytes=1024)
        try:
            for index in range(40):
                logger.write('record %d %s' % (index, 'x' * 300))
            logger.write('最后错误：连接失败')
            self.assertTrue(logger.flush())
            files = sorted((self.root / 'logs').glob('typebridge.log*'))
            self.assertEqual(len(files), 4)
            self.assertIn('最后错误', (self.root / 'logs/typebridge.log').read_text(encoding='utf-8'))
        finally:
            logger.close()

    def test_disk_failure_keeps_memory_log(self):
        blocked = self.root / 'blocked'
        blocked.write_text('fixture')
        logger = DiagnosticLogger(blocked)
        try:
            logger.write('cannot write but retain diagnostic')
            self.assertTrue(logger.flush())
            self.assertTrue(logger.error)
            self.assertIn('retain diagnostic', logger.memory())
        finally:
            logger.close()

    def test_export_config_allowlist_redaction_and_missing_commands(self):
        config = self.root / 'config.json'
        config.write_text(json.dumps({'port': 7777, 'file_send_host': '192.0.2.20',
                                     'token': 'secret-token', 'clipboard': 'secret-content'}))
        logs = self.root / 'logs'
        logs.mkdir()
        (logs / 'typebridge.log').write_text('connected 192.0.2.20\nkeydown PRIVATE_KEY_HISTORY\n', encoding='utf-8')
        calls = []

        def runner(args):
            calls.append(args)
            return 'unavailable: fixture missing command\nreverse -> RK PRIVATE_KEY_HISTORY down'

        target = self.root / '诊断.zip'
        export_diagnostics(target, config, logs, runner)
        with zipfile.ZipFile(target) as bundle:
            self.assertIsNone(bundle.testzip())
            contents = '\n'.join(bundle.read(name).decode('utf-8') for name in bundle.namelist())
            self.assertNotIn('secret-token', contents)
            self.assertNotIn('secret-content', contents)
            self.assertNotIn('PRIVATE_KEY_HISTORY', bundle.read('journal.txt').decode())
            self.assertNotIn('PRIVATE_KEY_HISTORY', bundle.read('logs/typebridge.log').decode())
            self.assertIn('192.0.2.20', contents)
            self.assertIn('unavailable:', contents)
            self.assertEqual(json.loads(bundle.read('config-summary.json'))['port'], 7777)
        self.assertTrue(any('7777' in ' '.join(args) for args in calls if args[0] == 'ss'))

    def test_export_empty_logs_bad_config_and_atomic_failure(self):
        config = self.root / 'config.json'
        config.write_text('invalid json')
        target = self.root / 'diagnostic.zip'
        export_diagnostics(target, config, self.root / 'missing', lambda args: 'unavailable')
        original = target.read_bytes()
        with zipfile.ZipFile(target) as bundle:
            self.assertTrue(json.loads(bundle.read('environment.json'))['config_read_error'])
        with patch('typebridge_diagnostics.os.replace', side_effect=OSError('fixture failure')):
            with self.assertRaises(OSError):
                export_diagnostics(target, config, self.root / 'missing', lambda args: 'unavailable')
        self.assertEqual(target.read_bytes(), original)
        self.assertEqual(list(self.root.glob('.typebridge-diagnostic-*')), [])

    def test_redacts_input_debug_without_losing_route_errors(self):
        self.assertNotIn('private', safe_log('reverse -> RK private down\nkeydown private\nunsupported K payload: private'))
        self.assertEqual(safe_log('file target -> 192.0.2.20'), 'file target -> 192.0.2.20')


if __name__ == '__main__':
    unittest.main()
