#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""TypeBridge Ubuntu 设置页。"""

import json
import os
import re
import shutil
import subprocess
import sys
import threading
import urllib.request

UPDATE_API = "https://api.github.com/repos/Ryan119911/TypeBridge/releases/latest"
UPDATE_PAGE = "https://github.com/Ryan119911/TypeBridge/releases/latest"

def check_for_updates(window, manual=False):
    def worker():
        try:
            request = urllib.request.Request(UPDATE_API, headers={"User-Agent": "TypeBridge-Ubuntu"})
            with urllib.request.urlopen(request, timeout=8) as response:
                data = json.loads(response.read().decode("utf-8"))
            latest = str(data.get("tag_name", "")).strip()
            current = (run_command(["dpkg-query", "-W", "-f=${Version}", "typebridge"]).stdout or "3.9.0").strip()
            def version_tuple(value):
                numbers = re.findall(r"\d+", value)
                return tuple(int(item) for item in numbers[:3]) if numbers else (0, 0, 0)
            if version_tuple(latest) <= version_tuple(current):
                if manual: GLib.idle_add(window.show_message, "当前已是最新版本")
                return
            def notify():
                dialog = Gtk.MessageDialog(transient_for=window, flags=0, message_type=Gtk.MessageType.INFO, buttons=Gtk.ButtonsType.YES_NO, text="发现 TypeBridge 新版本 %s" % latest)
                dialog.format_secondary_text("现在打开下载页面吗？")
                answer = dialog.run()
                dialog.destroy()
                if answer == Gtk.ResponseType.YES: subprocess.Popen(["xdg-open", str(data.get("html_url", UPDATE_PAGE))])
                return False
            GLib.idle_add(notify)
        except Exception as exc:
            if manual: GLib.idle_add(window.show_message, "检查更新失败：%s" % exc, True)
    threading.Thread(target=worker, name="TypeBridge-Update", daemon=True).start()
from datetime import datetime
from pathlib import Path

# The source layout keeps this UI under ubuntu/, while packages put it beside the daemon.
sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from typebridge_diagnostics import export_diagnostics

import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
from gi.repository import Gdk, GLib, Gtk

SERVICE = "typebridge.service"
CONF_DIR = Path.home() / ".config" / "typebridge"
CONF_FILE = CONF_DIR / "config.json"
DEFAULT_PORT = 4321

APP_CSS = b"""
.tb-window {
    background-color: #F4F6FA;
    color: #0F172A;
}

.tb-card {
    background-color: #FFFFFF;
    border: 1px solid #E2E8F0;
    border-radius: 12px;
    padding: 16px 18px;
}

.tb-hero {
    background-color: #FFFFFF;
    border: 1px solid #E2E8F0;
    border-radius: 12px;
    padding: 16px 18px;
}

.tb-inset {
    background-color: #F3F6FB;
    border: 1px solid #E2E8F0;
    border-radius: 8px;
    padding: 10px 12px;
}

.tb-divider {
    background-color: #EEF2F7;
    min-height: 1px;
}

.tb-title {
    font-size: 18px;
    font-weight: 700;
    color: #0F172A;
}

.tb-card-title {
    font-size: 14px;
    font-weight: 700;
    color: #0F172A;
}

.tb-muted {
    font-size: 12px;
    color: #64748B;
}

.tb-sub {
    font-size: 12.5px;
    color: #475569;
}

.tb-pill {
    border-radius: 999px;
    padding: 4px 11px;
    font-size: 12px;
    font-weight: 600;
}

.tb-pill-running {
    background-color: #ECFDF5;
    color: #047857;
    border: 1px solid #A7F3D0;
}

.tb-pill-stopped {
    background-color: #FFFBEB;
    color: #B45309;
    border: 1px solid #FDE68A;
}

.tb-pill-missing {
    background-color: #FEF2F2;
    color: #B91C1C;
    border: 1px solid #FECACA;
}

button.tb-btn-primary {
    background-image: none;
    background-color: #2563EB;
    color: #FFFFFF;
    border: 1px solid #1D4ED8;
    border-radius: 8px;
    padding: 7px 15px;
    font-weight: 600;
    box-shadow: none;
    text-shadow: none;
}

button.tb-btn-primary:hover {
    background-color: #1D4ED8;
}

button.tb-btn-primary:disabled {
    background-color: #93C5FD;
    border-color: #93C5FD;
    color: #EFF6FF;
}

button.tb-btn-secondary {
    background-image: none;
    background-color: #FFFFFF;
    color: #0F172A;
    border: 1px solid #CBD5E1;
    border-radius: 8px;
    padding: 7px 14px;
    font-weight: 500;
    box-shadow: none;
    text-shadow: none;
}

button.tb-btn-secondary:hover {
    background-color: #F1F5F9;
}

button.tb-btn-secondary:disabled {
    color: #94A3B8;
    background-color: #F8FAFC;
    border-color: #E2E8F0;
}

button.tb-btn-danger {
    background-image: none;
    background-color: #FEF2F2;
    color: #B91C1C;
    border: 1px solid #FECACA;
    border-radius: 8px;
    padding: 7px 14px;
    font-weight: 600;
    box-shadow: none;
    text-shadow: none;
}

button.tb-btn-danger:hover {
    background-color: #FEE2E2;
}

button.tb-btn-danger:disabled {
    background-color: #F8FAFC;
    color: #94A3B8;
    border-color: #E2E8F0;
}

.tb-banner {
    border-radius: 9px;
    padding: 10px 14px;
}

.tb-banner-ok {
    background-color: #ECFDF5;
    border: 1px solid #A7F3D0;
    color: #047857;
}

.tb-banner-err {
    background-color: #FEF2F2;
    border: 1px solid #FECACA;
    color: #B91C1C;
}
"""


def apply_css():
    try:
        screen = Gdk.Screen.get_default()
        if screen is None:
            return
        provider = Gtk.CssProvider()
        provider.load_from_data(APP_CSS)
        Gtk.StyleContext.add_provider_for_screen(
            screen, provider, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION
        )
    except Exception:
        pass


def make_card(extra_class="tb-card"):
    box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
    box.get_style_context().add_class(extra_class)
    return box


def make_divider():
    line = Gtk.Box()
    line.get_style_context().add_class("tb-divider")
    return line


def style_button(button, variant="tb-btn-secondary"):
    button.get_style_context().add_class(variant)
    return button


def run_command(args, timeout=8):
    try:
        return subprocess.run(
            args,
            capture_output=True,
            text=True,
            timeout=timeout,
        )
    except Exception as exc:
        return subprocess.CompletedProcess(args, 1, "", str(exc))


def user_systemctl(*args):
    return run_command(["systemctl", "--user", *args])


def load_config():
    try:
        with open(CONF_FILE, "r", encoding="utf-8") as handle:
            data = json.load(handle)
            return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def save_config(port):
    data = load_config()
    data["port"] = int(port)
    data["auto_deactivate_fcitx"] = False
    CONF_DIR.mkdir(parents=True, exist_ok=True)
    with open(CONF_FILE, "w", encoding="utf-8") as handle:
        json.dump(data, handle, ensure_ascii=False, indent=2)
        handle.write("\n")


def detect_addresses():
    addresses = []
    seen = set()

    if shutil.which("tailscale"):
        result = run_command(["tailscale", "ip", "-4"])
        for ip in (result.stdout or "").split():
            if ip not in seen:
                addresses.append(("Tailscale", ip))
                seen.add(ip)

    result = run_command(["ip", "-4", "-o", "addr", "show", "scope", "global"])
    for line in (result.stdout or "").splitlines():
        match = re.match(r"^\d+:\s+(\S+)\s+inet\s+([0-9.]+)/", line)
        if not match:
            continue
        iface, ip = match.group(1), match.group(2)
        if iface.startswith(("docker", "br-", "veth", "virbr", "lo")):
            continue
        if ip not in seen:
            addresses.append((iface, ip))
            seen.add(ip)

    return addresses


class TypeBridgeWindow(Gtk.Window):
    def __init__(self):
        super().__init__(title="TypeBridge")
        apply_css()
        self.set_default_size(740, 680)
        self.set_size_request(620, 560)
        self.set_icon_name("typebridge")
        self.set_position(Gtk.WindowPosition.CENTER)
        self.get_style_context().add_class("tb-window")

        self.config = load_config()
        self.active = False
        self.loaded = False
        self.closed = False
        self.connect("destroy", self.on_destroy)

        header = Gtk.HeaderBar()
        header.set_show_close_button(True)
        header.set_title("TypeBridge")
        header.set_subtitle("Ubuntu 输入桥控制台")
        self.set_titlebar(header)

        scroll = Gtk.ScrolledWindow()
        scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        self.add(scroll)

        outer = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=14)
        outer.set_border_width(20)
        scroll.add(outer)

        outer.pack_start(self.build_hero_card(), False, False, 0)
        outer.pack_start(self.build_status_card(), False, False, 0)
        outer.pack_start(self.build_address_card(), False, False, 0)
        outer.pack_start(self.build_settings_card(), False, False, 0)
        outer.pack_start(self.build_update_card(), False, False, 0)
        outer.pack_start(self.build_diagnostics_card(), False, False, 0)

        self.message_box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=8)
        self.message_box.get_style_context().add_class("tb-banner")
        self.message_box.set_no_show_all(True)
        self.message_label = Gtk.Label(xalign=0)
        self.message_label.set_line_wrap(True)
        self.message_label.show()
        self.message_box.pack_start(self.message_label, True, True, 0)
        outer.pack_start(self.message_box, False, False, 0)

        self.refresh_status()
        self.refresh_addresses()
        GLib.timeout_add_seconds(2, self.refresh_status)
        check_for_updates(self)

    def build_hero_card(self):
        card = make_card("tb-hero")
        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=14)

        icon = Gtk.Image.new_from_icon_name("typebridge", Gtk.IconSize.DIALOG)
        icon.set_pixel_size(44)
        row.pack_start(icon, False, False, 0)

        text_col = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=3)
        title = Gtk.Label(label="TypeBridge Ubuntu", xalign=0)
        title.get_style_context().add_class("tb-title")
        subtitle = Gtk.Label(
            label="接收 Windows 键鼠与文件传输，使用本机 Ubuntu 输入法自然组词。",
            xalign=0,
        )
        subtitle.get_style_context().add_class("tb-muted")
        subtitle.set_line_wrap(True)
        text_col.pack_start(title, False, False, 0)
        text_col.pack_start(subtitle, False, False, 0)
        row.pack_start(text_col, True, True, 0)

        self.status_badge = Gtk.Label(label="检测中…")
        self.status_badge.get_style_context().add_class("tb-pill")
        self.status_badge.set_valign(Gtk.Align.CENTER)
        row.pack_end(self.status_badge, False, False, 0)

        card.pack_start(row, False, False, 0)
        return card

    def build_status_card(self):
        card = make_card()

        heading = Gtk.Label(label="服务状态", xalign=0)
        heading.get_style_context().add_class("tb-card-title")
        card.pack_start(heading, False, False, 0)
        card.pack_start(make_divider(), False, False, 0)

        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        self.status_icon = Gtk.Image()
        self.status_icon.set_pixel_size(32)
        row.pack_start(self.status_icon, False, False, 0)

        text_box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=3)
        self.status_label = Gtk.Label(xalign=0)
        self.status_detail = Gtk.Label(xalign=0)
        self.status_detail.get_style_context().add_class("tb-muted")
        self.status_detail.set_line_wrap(True)
        text_box.pack_start(self.status_label, False, False, 0)
        text_box.pack_start(self.status_detail, False, False, 0)
        row.pack_start(text_box, True, True, 0)

        buttons = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=8)
        buttons.set_valign(Gtk.Align.CENTER)
        self.start_button = style_button(Gtk.Button(label="启动"), "tb-btn-primary")
        self.restart_button = style_button(Gtk.Button(label="重启"), "tb-btn-secondary")
        self.stop_button = style_button(Gtk.Button(label="停止"), "tb-btn-danger")
        self.start_button.connect("clicked", self.on_start)
        self.stop_button.connect("clicked", self.on_stop)
        self.restart_button.connect("clicked", self.on_restart)
        buttons.pack_start(self.start_button, False, False, 0)
        buttons.pack_start(self.restart_button, False, False, 0)
        buttons.pack_start(self.stop_button, False, False, 0)
        row.pack_end(buttons, False, False, 0)

        card.pack_start(row, False, False, 0)
        return card

    def build_address_card(self):
        card = make_card()

        heading = Gtk.Label(label="Windows 端连接地址", xalign=0)
        heading.get_style_context().add_class("tb-card-title")
        card.pack_start(heading, False, False, 0)
        card.pack_start(make_divider(), False, False, 0)

        hint = Gtk.Label(
            label="在 Windows 的 TypeBridge 设置中填写以下 IP 和端口，多个地址可用逗号分隔（优先推荐 Tailscale）。",
            xalign=0,
        )
        hint.get_style_context().add_class("tb-sub")
        hint.set_line_wrap(True)
        card.pack_start(hint, False, False, 0)

        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=8)
        self.address_combo = Gtk.ComboBoxText()
        self.address_combo.set_hexpand(True)
        row.pack_start(self.address_combo, True, True, 0)

        copy_button = style_button(Gtk.Button(label="复制 IP"), "tb-btn-primary")
        copy_button.connect("clicked", self.on_copy_address)
        row.pack_start(copy_button, False, False, 0)

        refresh_button = style_button(Gtk.Button(label="刷新地址"), "tb-btn-secondary")
        refresh_button.connect("clicked", lambda _button: self.refresh_addresses())
        row.pack_start(refresh_button, False, False, 0)
        card.pack_start(row, False, False, 0)

        inset = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL)
        inset.get_style_context().add_class("tb-inset")
        self.address_hint = Gtk.Label(xalign=0)
        self.address_hint.get_style_context().add_class("tb-muted")
        self.address_hint.set_line_wrap(True)
        inset.pack_start(self.address_hint, True, True, 0)
        card.pack_start(inset, False, False, 0)

        return card

    def build_settings_card(self):
        card = make_card()

        heading = Gtk.Label(label="服务设置", xalign=0)
        heading.get_style_context().add_class("tb-card-title")
        card.pack_start(heading, False, False, 0)
        card.pack_start(make_divider(), False, False, 0)

        port_row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        port_label = Gtk.Label(label="TCP 控制端口", xalign=0)
        port_label.get_style_context().add_class("tb-sub")
        port_row.pack_start(port_label, False, False, 0)

        self.port_spin = Gtk.SpinButton.new_with_range(1, 65535, 1)
        self.port_spin.set_value(int(self.config.get("port", DEFAULT_PORT)))
        port_row.pack_start(self.port_spin, False, False, 0)

        save_button = style_button(Gtk.Button(label="保存并重启服务"), "tb-btn-primary")
        save_button.connect("clicked", self.on_save)
        port_row.pack_end(save_button, False, False, 0)
        card.pack_start(port_row, False, False, 0)

        card.pack_start(make_divider(), False, False, 0)

        fw_row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        firewall_button = style_button(Gtk.Button(label="防火墙放行端口"), "tb-btn-secondary")
        firewall_button.connect("clicked", self.on_firewall)
        fw_row.pack_start(firewall_button, False, False, 0)

        config_label = Gtk.Label(xalign=0)
        config_label.set_line_wrap(True)
        fw_row.pack_start(config_label, True, True, 0)
        self.config_label = config_label
        self.update_config_label()
        card.pack_start(fw_row, False, False, 0)

        return card

    def build_update_card(self):
        card = make_card()
        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        text_col = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=3)
        heading = Gtk.Label(label="软件更新", xalign=0)
        heading.get_style_context().add_class("tb-card-title")
        hint = Gtk.Label(label="启动设置页时自动检查 GitHub 最新正式版，不会自动下载或替换当前程序。", xalign=0)
        hint.get_style_context().add_class("tb-muted")
        hint.set_line_wrap(True)
        text_col.pack_start(heading, False, False, 0)
        text_col.pack_start(hint, False, False, 0)
        row.pack_start(text_col, True, True, 0)
        button = style_button(Gtk.Button(label="检查更新"), "tb-btn-secondary")
        button.connect("clicked", lambda _button: check_for_updates(self, True))
        row.pack_end(button, False, False, 0)
        card.pack_start(row, False, False, 0)
        return card

    def build_diagnostics_card(self):
        card = make_card()

        row = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        text_col = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=3)
        heading = Gtk.Label(label="诊断日志", xalign=0)
        heading.get_style_context().add_class("tb-card-title")
        hint = Gtk.Label(
            label="复现故障后导出日志 ZIP（含服务、连接与异常信息，不含输入正文）。",
            xalign=0,
        )
        hint.get_style_context().add_class("tb-muted")
        hint.set_line_wrap(True)
        text_col.pack_start(heading, False, False, 0)
        text_col.pack_start(hint, False, False, 0)
        row.pack_start(text_col, True, True, 0)

        self.export_button = style_button(Gtk.Button(label="导出诊断日志…"), "tb-btn-secondary")
        self.export_button.set_valign(Gtk.Align.CENTER)
        self.export_button.connect("clicked", self.on_export)
        row.pack_end(self.export_button, False, False, 0)

        card.pack_start(row, False, False, 0)
        return card

    def update_config_label(self):
        if self.config.get("auto_deactivate_fcitx", False):
            self.config_label.set_markup(
                "<span foreground='#b91c1c' weight='bold'>当前配置会关闭 fcitx，中文可能无法组词；保存设置会自动修正。</span>"
            )
        else:
            self.config_label.set_markup(
                "<span foreground='#047857'>Ubuntu 输入法保持启用，配置正常。</span>"
            )

    def _set_status_pill(self, text, style_class):
        ctx = self.status_badge.get_style_context()
        for cls in ("tb-pill-running", "tb-pill-stopped", "tb-pill-missing"):
            ctx.remove_class(cls)
        ctx.add_class(style_class)
        self.status_badge.set_text(text)

    def refresh_status(self):
        load_state = user_systemctl(
            "show", "-p", "LoadState", "--value", SERVICE
        ).stdout.strip()
        active_state = user_systemctl("is-active", SERVICE).stdout.strip()
        enabled_state = user_systemctl("is-enabled", SERVICE).stdout.strip()

        self.loaded = load_state == "loaded"
        self.active = active_state == "active"

        if not self.loaded:
            self.status_icon.set_from_icon_name("dialog-warning", Gtk.IconSize.DIALOG)
            self.status_label.set_markup("<b>服务未安装</b>")
            self.status_detail.set_text("请安装 TypeBridge 的 Ubuntu 安装包。")
            self._set_status_pill("未安装", "tb-pill-missing")
            for button in (self.start_button, self.stop_button, self.restart_button):
                button.set_sensitive(False)
        elif self.active:
            self.status_icon.set_from_icon_name("emblem-ok-symbolic", Gtk.IconSize.DIALOG)
            self.status_label.set_markup("<b>守护服务运行中</b>")
            self.status_detail.set_text(
                "开机自启：%s  ·  监听端口：%s"
                % (enabled_state or "unknown", self.config.get("port", DEFAULT_PORT))
            )
            self._set_status_pill("● 运行中", "tb-pill-running")
            self.start_button.set_sensitive(False)
            self.stop_button.set_sensitive(True)
            self.restart_button.set_sensitive(True)
        else:
            self.status_icon.set_from_icon_name("process-stop-symbolic", Gtk.IconSize.DIALOG)
            self.status_label.set_markup("<b>服务已停止</b>")
            self.status_detail.set_text("开机自启：%s" % (enabled_state or "unknown"))
            self._set_status_pill("● 已停止", "tb-pill-stopped")
            self.start_button.set_sensitive(True)
            self.stop_button.set_sensitive(False)
            self.restart_button.set_sensitive(True)

        return True

    def refresh_addresses(self):
        addresses = detect_addresses()
        selected = self.address_combo.get_active_id()
        self.address_combo.remove_all()
        for label, ip in addresses:
            self.address_combo.append(ip, "%s: %s" % (label, ip))
        if addresses:
            if selected and any(ip == selected for _, ip in addresses):
                self.address_combo.set_active_id(selected)
            else:
                self.address_combo.set_active(0)
            self.address_hint.set_text(
                "当前端口：%s（局域网访问请确认防火墙允许该 TCP 端口）" % self.config.get("port", DEFAULT_PORT)
            )
        else:
            self.address_hint.set_text("未检测到可用地址，请检查网络接口或 Tailscale。")

    def selected_ip(self):
        return self.address_combo.get_active_id() or ""

    def show_message(self, text, error=False):
        ctx = self.message_box.get_style_context()
        ctx.remove_class("tb-banner-ok")
        ctx.remove_class("tb-banner-err")
        ctx.add_class("tb-banner-err" if error else "tb-banner-ok")
        self.message_label.set_text(text)
        self.message_box.show()

    def systemctl_action(self, action, success_text):
        result = user_systemctl(action, SERVICE)
        if result.returncode != 0:
            detail = (result.stderr or result.stdout or "操作失败").strip()
            self.show_message(detail.splitlines()[-1], True)
        else:
            self.show_message(success_text)
        self.refresh_status()

    def on_start(self, _button):
        self.systemctl_action("start", "服务已启动")

    def on_destroy(self, *_args):
        self.closed = True

    def on_export(self, _button):
        dialog = Gtk.FileChooserDialog(title="导出 TypeBridge 诊断日志", transient_for=self,
                                       action=Gtk.FileChooserAction.SAVE)
        dialog.add_buttons("取消", Gtk.ResponseType.CANCEL, "保存", Gtk.ResponseType.OK)
        dialog.set_do_overwrite_confirmation(True)
        dialog.set_current_name("TypeBridge-诊断-Ubuntu-%s.zip" % datetime.now().strftime("%Y%m%d-%H%M%S"))
        response = dialog.run()
        path = dialog.get_filename() if response == Gtk.ResponseType.OK else None
        dialog.destroy()
        if not path:
            return
        self.export_button.set_sensitive(False)
        self.show_message("正在收集诊断日志…")

        def finish(message, failed):
            if not self.closed:
                self.export_button.set_sensitive(True)
                self.show_message(message, failed)
            return False

        def collect():
            try:
                export_diagnostics(path, CONF_FILE)
                GLib.idle_add(finish, "诊断日志已保存：" + path, False)
            except Exception as exc:
                GLib.idle_add(finish, "导出失败：" + str(exc), True)
        threading.Thread(target=collect, name="TypeBridge-Export", daemon=True).start()

    def on_stop(self, _button):
        self.systemctl_action("stop", "服务已停止")

    def on_restart(self, _button):
        self.systemctl_action("restart", "服务已重新启动")

    def on_copy_address(self, _button):
        ip = self.selected_ip()
        if not ip:
            self.show_message("没有可复制的地址", True)
            return
        clipboard = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        clipboard.set_text(ip, -1)
        clipboard.store()
        self.show_message("已复制 IP：%s" % ip)

    def on_save(self, _button):
        port = int(self.port_spin.get_value())
        try:
            save_config(port)
            self.config = load_config()
            self.update_config_label()
            self.refresh_addresses()
            self.systemctl_action(
                "restart" if self.active else "start",
                "端口已保存为 %s，服务已重启" % port,
            )
        except Exception as exc:
            self.show_message("无法保存配置：%s" % exc, True)

    def on_firewall(self, _button):
        if not shutil.which("pkexec") or not shutil.which("ufw"):
            self.show_message("未找到 pkexec 或 ufw，无法自动放行防火墙", True)
            return
        port = int(self.port_spin.get_value())
        try:
            subprocess.Popen(["pkexec", "ufw", "allow", "%s/tcp" % port])
            self.show_message("已打开授权窗口，请确认放行 %s/tcp" % port)
        except Exception as exc:
            self.show_message("无法启动授权程序：%s" % exc, True)


def main():
    window = TypeBridgeWindow()
    window.connect("destroy", Gtk.main_quit)
    window.show_all()
    Gtk.main()


if __name__ == "__main__":
    main()
