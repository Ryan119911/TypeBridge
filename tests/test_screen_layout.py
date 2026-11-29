"""Exercise shared edge protocol and the real reverse-input polling callback."""
import importlib.util
import json
import os
import pathlib
import socket
import sys
import unittest
from unittest.mock import patch

ROOT = pathlib.Path(__file__).resolve().parents[1]
PORTALS = [dict(side='left', start=6068, end=65536), dict(side='bottom', start=0, end=65536)]


@unittest.skipUnless(sys.platform == 'linux' and os.environ.get('DISPLAY') == ':97', 'requires private Xvfb :97')
class ScreenLayoutTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        spec = importlib.util.spec_from_file_location('screen_layout_daemon', ROOT / 'typebridge-ubuntu.py')
        cls.d = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.d)
        cls.real_enter = staticmethod(cls.d._enter)
        cls.real_xcap_ready = staticmethod(cls.d._xcap_ready)

    def setUp(self):
        d = self.d
        self.client, self.server = socket.socketpair()
        d.CONNS.clear()
        d.CONNS[self.server.fileno()] = dict(sock=self.server, addr=('192.0.2.10', 4321))
        d.LAST_PEER.update(addr=None, sock=None)
        d._RWIN.update(active=False, side='', portals=None, entry_side='', sw=1920, sh=1080, win_owns=False)
        d._EDGE.update(armed=True, since=0.0, cooldown=0.0, px=100, py=500)
        d._HOT.update(code=1)
        for name in ('_xcap_ready', '_query_pointer', '_enter', 'refresh_tray'):
            stub = patch.object(d, name)
            setattr(self, name, stub.start())
            self.addCleanup(stub.stop)
        self._xcap_ready.return_value = False
        self.addCleanup(self.client.close)
        self.addCleanup(self.server.close)
        d.handle_line('SW 5120 2580 left', self.server)

    def announce(self, portals=PORTALS):
        self.d.handle_line('SE ' + json.dumps(portals), self.server)

    def test_protocol_keeps_two_shared_sides(self):
        self.announce()
        self.assertEqual(self.d._RWIN['portals'], PORTALS)

    def test_primary_and_wireless_arrivals_select_different_sides(self):
        self.announce()
        self._query_pointer.return_value = (0, 500, 0)
        self.d._rwin_tick()
        self._enter.assert_called_once_with('边缘进入', int(65536 * 500 / 1080), 'left')
        self._enter.reset_mock()
        self.d._EDGE.update(armed=True, since=0.0, px=440, py=1040)
        self._query_pointer.return_value = (440, 1079, 0)
        self.d._rwin_tick()
        self._enter.assert_called_once_with('边缘进入', int(65536 * 440 / 1920), 'bottom')

    def test_unshared_part_of_left_edge_does_not_grab(self):
        self.announce()
        self._query_pointer.return_value = (0, 50, 0)
        self.d._rwin_tick()
        self._enter.assert_not_called()

    def test_exact_start_pixel_is_usable(self):
        self.announce()
        self.assertEqual(self.d._edge_portal(0, 100, 1920, 1080)[0], 'left')
        self.assertIsNone(self.d._edge_portal(0, 99, 1920, 1080)[0])

    def test_all_four_partial_edge_directions(self):
        for side, good, bad in [('left', (0, 500), (0, 50)), ('right', (1919, 500), (1919, 50)),
                                ('top', (800, 0), (50, 0)), ('bottom', (800, 1079), (50, 1079))]:
            self.announce([dict(side=side, start=16384, end=49152)])
            self.assertEqual(self.d._edge_portal(*good, 1920, 1080)[0], side)
            self.assertIsNone(self.d._edge_portal(*bad, 1920, 1080)[0])

    def test_empty_layout_disables_edges_and_legacy_sw_restores_fallback(self):
        self.announce([])
        self._query_pointer.return_value = (0, 500, 0)
        self.d._rwin_tick()
        self._enter.assert_not_called()
        self.d.handle_line('SW 1920 1080 left', self.server)
        self.assertIsNone(self.d._RWIN['portals'])
        self.assertEqual(self.d._edge_portal(0, 50, 1920, 1080)[0], 'left')

    def test_invalid_segments_cannot_replace_valid_layout(self):
        self.announce()
        for invalid in [None, {}, [dict(side='up', start=0, end=65536)], [dict(side='left', start=True, end=2)],
                        [dict(side='left', start=-1, end=20)], [dict(side='left', start=20, end=10)],
                        [dict(side='left', start=0, end=65537)], PORTALS * 65]:
            self.announce(invalid)
            self.assertEqual(self.d._RWIN['portals'], PORTALS)

    def test_unconfirmed_probe_cannot_replace_layout(self):
        self.announce()
        client, server = socket.socketpair()
        try:
            self.d.CONNS[server.fileno()] = dict(sock=server, addr=('192.0.2.11', 12345))
            self.d.handle_line('SE []', server)
            self.assertEqual(self.d._RWIN['portals'], PORTALS)
        finally:
            client.close()
            server.close()

    def test_release_warps_inside_the_actual_entry_side(self):
        self.d._RWIN.update(entry_side='bottom', last_x=440, last_y=1079)
        with patch.object(self.d, '_warp') as warp:
            self.d._warp_inside()
            warp.assert_called_once_with(440, 1040)

    def test_real_x11_grab_sends_entry_side_in_handshake(self):
        self.announce()
        self.assertTrue(self.d.ensure_display())
        self.assertTrue(self.real_xcap_ready())
        self._xcap_ready.return_value = True
        self._query_pointer.return_value = (440, 799, 0)
        with patch.object(self.d, '_session_locked', return_value=False), \
                patch.object(self.d, '_peer_sock', return_value=self.server), \
                patch.object(self.d, '_send_event') as send:
            try:
                self.real_enter('边缘进入', 22528, 'bottom')
                self.assertTrue(self.d._RWIN['active'])
                send.assert_any_call('RGW 1 22528 bottom')
                self.assertEqual(self.d._RWIN['entry_side'], 'bottom')
            finally:
                self.d._ungrab()
                self.d.set_pointer_visible(True)
                self.d._RWIN['active'] = False


if __name__ == '__main__':
    unittest.main()
