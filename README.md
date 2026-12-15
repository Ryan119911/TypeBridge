# TypeBridge

<img src="assets/typebridge-128.png" width="96" alt="TypeBridge icon">

**一套键盘鼠标，同时操控 Windows 和 Ubuntu。**

TypeBridge 让 Windows 上的输入直接进入 Ubuntu 当前窗口：键盘、鼠标、剪贴板、文件全部打通，随时用一个键在两台机器之间来回切。它只转发输入、不传画面，所以几乎不占带宽；中文由 **Ubuntu 自己的输入法**组词选字，候选窗口和词库都还是你熟悉的那一套。

反过来也一样：坐在 Ubuntu 前面时按一个键（默认 `Ctrl + Alt + U`），共享就调个头，用 Ubuntu 的键鼠操作 Windows——两台机器谁都能当主机。

[![Build TypeBridge](https://github.com/Ryan119911/TypeBridge/actions/workflows/build.yml/badge.svg)](https://github.com/Ryan119911/TypeBridge/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/Ryan119911/TypeBridge)](https://github.com/Ryan119911/TypeBridge/releases)

**推荐下载 [3.9.0 正式版](https://github.com/Ryan119911/TypeBridge/releases/tag/v3.9.0)**。本版全面重构 Windows / Ubuntu 双端现代 Fluent 界面（自适应系统深浅色），在屏幕排列中引入 Windows / Ubuntu 系统标志，并新增**以管理员权限开机自启**与**单击托盘打开设置**选项。[查看完整更新说明](docs/releases/v3.9.0.md)。

## 适合谁用

- 两台机器（Windows + Ubuntu）摆在一起，想用一套键鼠操控，桌面不用摆两个键盘。
- 需要频繁在两边复制粘贴、传文件，但不想每次插 U 盘或走网盘。
- 要在 Ubuntu 里正常打中文，又不想在 Windows 上再装一套输入法。
- 不想上远程桌面：画面传输吃带宽、缩放和延迟都别扭，而这里只传输入事件。

不适合：需要看到 Ubuntu 画面的场景（本程序不传画面）、Wayland 会话、公网直连。

## 功能

### 键盘

- **一键切换**：全局快捷键（默认 `Ctrl + Alt + U`），在任何软件里都能按，不用先切窗口。
- **完整转发**：字母数字与标点、方向键、F1–F12、小键盘、Home/End/PageUp/PageDown、Insert/Delete、媒体键（音量、播放、上一曲），以及 `Ctrl+A`、`Alt+Tab`、`Win+E` 这类组合键。
- **修饰键单独可用**：Ctrl / Shift / Alt / Win 单独按下也会送到 Ubuntu。
- **大写状态跟随 Windows**：CapsLock 打开时发过去就是大写字母，不会因为两端状态不同打错。
- **输入法还是 Ubuntu 的**：拼音字母、数字、空格发往 Ubuntu，候选窗口由 Ubuntu 输入法弹出，可以按数字选字，也能用鼠标点候选。
- **不漏字**：Ubuntu 模式下被转发的按键不会同时进入 Windows 的当前软件；切回 Windows 立刻恢复本机输入。
- **安全兜底**：连接断开或对端无响应时自动把键鼠还给 Windows，不会让人卡在另一端。

### 鼠标

- **完整接管**：移动、左/中/右键、侧键（前进/后退）、滚轮上下左右都送到 Ubuntu，拖拽、框选、拖放手感与本地一致。
- **分辨率无关**：按位移转发而不是跳坐标，两端分辨率、缩放比例不同也能用。
- **光标不碍眼**：接管期间 Windows 上的光标会隐藏（否则它会僵在屏幕中间），切回来立刻恢复并回到原位置。
- **对端指针不藏**：控制权在 Windows 时，Ubuntu 的指针照常显示——人走到 Ubuntu 前面随时能接着用（3.7.3 起不再自动隐藏，之前会一直看不见）。

### 双向共享（Ubuntu → Windows）

- **调头就用**：在 Ubuntu 上按 `Ctrl + Alt + U`，它的键盘、鼠标、滚轮、侧键就转到 Windows，Windows 上的光标跟着动、点哪算哪。
- **推边缘就过去**：把 Ubuntu 的指针推到共享边就过渡到 Windows——和 Windows 那边推边缘完全一致，按位置判定，不看推得快慢。
- **随时抢得回来**：Windows 正把键鼠送到 Ubuntu 时，直接搬一下 Ubuntu 的鼠标就把控制权拿回来（不用推边缘，也不会因为指针停在边上而误抢）。
- **在 Windows 这边也能收回**：Ubuntu 正驱动本机时，碰一下 Windows 的鼠标或键盘，控制权立刻回来——对端没主动交还时也不会把本机锁在接管态。
- **回来的路**：再按一次 `Ctrl + Alt + U`；或把 Windows 上的光标顶到共享边继续外推。Windows 端按的也是同一个键——坐在哪边，就把它交给另一边。
- **不会互抢**：一边正在驱动另一边时，另一边的接管请求会被拒绝，两个方向永远只有一个生效。
- **断了自己回来**：连接断了、心跳没了、对端没确认，Ubuntu 都会立刻放开抓取，不会把你锁在远端。

### 屏幕边缘切换

- **像硬件 KVM**：鼠标推出指定边就过去，从共享边推回就回来，不用按快捷键。
- **推到边上就切**：按位置判定，光标落到共享边这一拍就切，不看推得快慢，也不要求停在边上等。
- **多屏排列**：设置页按真实位置和大小比例显示所有本机屏幕，本机屏幕跟随 Windows 显示设置；拖动 Ubuntu 与任意屏幕贴边，松手自动吸附，绿色边段表示可以切换的通路。
- **按接壤位置切换**：只在 Ubuntu 与本机屏幕真正相接的边段切换，本机各屏幕之间正常通行。例如主屏在左、无线屏在右下、Ubuntu 在右上时，主屏右上进入 Ubuntu、右下进入无线屏，无线屏上边也能进入 Ubuntu。
- **连接变化自动刷新**：连接、断开或重新排列本机显示器后自动更新边段；已保存的位置若不再与本机屏幕相接，可在设置里重新摆放 Ubuntu。双端更新后，Ubuntu 的反向切换也使用相同的共享边段。
- **切屏落点稳定**：过滤切换前排队的旧鼠标坐标，避免刚进入 Ubuntu 就跳到屏幕中间；切换后的真实移动正常转发。
- **可关闭**：不想用就关掉，只保留快捷键切换。

Ubuntu 的位置保存在 `typebridge.ini` 的 `ubuntu_position=x,y`（Windows 桌面物理像素，允许负坐标）。旧 `switch_edge` / `layout_offset` 会在没有新位置时转换为相邻位置。修改排列不改变 Windows 显示设置。多边段的反向切换需要两端均使用支持 `SE` 的版本；旧 Ubuntu 端继续使用 `SW` 的单方向兼容模式。

### 剪贴板

- **双向自动同步**：Windows 复制、Ubuntu 粘贴（或反过来），文本和图片都支持，不用按任何键。
- **截图直接过**：Windows 截图工具、浏览器「复制图片」、Excel 复制区域，都能在另一端直接粘贴；图和文本会一起带过去，粘到哪里由目标程序自己挑。

### 文件互传

- **Windows → Ubuntu**：按住左键把文件拖到屏幕边缘的传送区，或从托盘菜单选「发送文件…」。传完会提示文件落在 Ubuntu 的哪个目录。
- **Ubuntu → Windows**：把文件丢进桌面的「发送到Windows」文件夹，自动传到 Windows 的接收目录（默认 `下载\typebridge`）。
- **看得见进度**：右下角小面板显示文件名、百分比、已传/总大小、实时速度和剩余时间，中途可以取消。
- **断了能续**：网络中断、手动取消、机器重启之后，重发同一个文件会从断点继续，不用重头再来。
- **不打断打字**：传输在后台进行，键盘鼠标照常用。
- **命令行**：`TypeBridge.exe --send "D:\big.iso"`，可一次跟多个文件，适合脚本和计划任务。

### 托盘与设置

- 托盘图标显示当前状态（在哪一侧、是否连接、往返延迟），右键可切换、发送文件、打开设置。
- 设置窗口可改地址、端口、快捷键、屏幕排列、文件目录，保存即生效。
- 键盘与鼠标可**联动**（一个键一起切），也可**分开**（两个快捷键各管一边，适合鼠标在 Windows 查资料、键盘在 Ubuntu 输入）。
- **安装版**：独立的 `TypeBridgeSetup.exe` 会把程序装到固定目录并自动注册开始菜单，桌面快捷方式和开机自启可在安装时勾选；装好后也能在设置页「开机与快捷方式」里随时改。

## 软件更新提示（下一版本）

Windows 托盘程序（含开机自启）和 Ubuntu 常驻服务在启动约 15 秒后自动检查 GitHub 最新正式版，运行期间每 6 小时再检查。同一新版本在一次运行中自动通知一次；通知不抢焦点，不会自动下载、安装或重启。断网或 GitHub 暂时不可达时不影响键鼠共享。

两端托盘菜单提供「检查更新」，发现新版后保留「下载新版本」入口。自动检查期间点击「检查更新」会在本次请求结束时显示结果，失败时可重试。Windows 也可点击更新气泡。Ubuntu 桌面通知依赖 `libnotify-bin`，即使通知被关闭，仍可在托盘菜单查看检查结果。没有托盘时可在设置页查看当前版本、检查结果和下载按钮。检查仅访问公开 Release 元数据，不发送配置、地址或输入内容。

旧版没有这项能力，需要先手动安装包含更新提示的新版本，之后发布更高版本时才能自动收到提醒。Linux 源码安装需同时复制 `typebridge_updates.py` 和 `typebridge_version.py`；DEB 构建会把实际发布版本写进随包版本文件，用户目录安装同样应复制这些模块。

## 连接测试与诊断日志

以下功能从 3.8.4 正式版开始提供。

Windows 设置页输入多个地址后点击「测一下」，会按当前端口并行测试所有地址，逐项显示 TypeBridge PING/PONG 往返延迟（ms）、本地网卡和失败原因，并标记本次最快的地址。只接受 TCP 连接但不返回有效 PONG 的服务会报告失败。测试不会更换正在使用的连接；保存或断线重连时会重新探测并选择当时最快的有效地址。

「当前通道与诊断日志」显示实际控制 IP/端口、本地和远端 socket 地址、本地网卡、服务往返、发送排队和界面等待。托盘菜单也显示当前控制通道。服务往返包含服务端处理，并非纯 ICMP 延迟；网卡名称代表应用的本地出口，不保证 VPN 的底层直连/中继路径。文件/图片通道单独显示最近传输的目标和结果，文件通道可能回退到其他候选 IP，Ubuntu 返回路径也可能由 `file_send_host` 单独指定。

Ubuntu 托盘菜单分别显示实际控制连接与文件返回地址。诊断探测连接不会接管反向键鼠、收到剪贴板广播，或清理已连接会话的按键状态。

在出现问题的电脑上复现后，从 Windows 托盘或设置页、Ubuntu 设置页点击「导出诊断日志」，保存 ZIP；两端分别导出，并附发生时间、操作步骤及现象。诊断包包含版本/源码哈希、系统与网络摘要、实际连接、近期轮转日志和异常，不包含键盘输入正文、剪贴板正文或传输文件内容。IP、目录和文件名可能出现在诊断信息中。

- Windows 日志：`%LOCALAPPDATA%\TypeBridge\logs`，不可写时回退到 `%TEMP%\TypeBridge\logs`；磁盘失败时仍保留本次进程的近期内存记录。
- Ubuntu 日志：`${XDG_STATE_HOME:-~/.local/state}/typebridge/logs`；导出时同时收集 TypeBridge 用户服务最近两小时、最多 2,000 行 journal。日志每份约 1 MiB，保留当前文件和三个历史文件；后台队列有上限。
- Ubuntu 界面打不开时可执行：`python3 /usr/lib/typebridge/typebridge_diagnostics.py --export ~/TypeBridge-诊断.zip`。服务未启动、日志不存在或个别诊断命令不可用时，包中会明确记录，不要求重启或管理员权限。

## 安装

### 下载

- **Windows 推荐安装版**：[TypeBridgeSetup.exe](https://github.com/Ryan119911/TypeBridge/releases/download/v3.9.0/TypeBridgeSetup.exe)（自动注册开始菜单）
- Windows 免安装：[TypeBridge.exe](https://github.com/Ryan119911/TypeBridge/releases/download/v3.9.0/TypeBridge.exe)（单文件直接运行）
- **Ubuntu 推荐 DEB**：[typebridge_3.9.0_all.deb](https://github.com/Ryan119911/TypeBridge/releases/download/v3.9.0/typebridge_3.9.0_all.deb)
- 校验文件：[SHA256SUMS.txt](https://github.com/Ryan119911/TypeBridge/releases/download/v3.9.0/SHA256SUMS.txt)
- 最新版本：<https://github.com/Ryan119911/TypeBridge/releases/latest>

每台 Windows 都只连接**你自己填写的 Ubuntu**，项目没有中央服务器。

### Ubuntu 端

1. 下载 `.deb`，双击安装（输入一次管理员密码）。
2. 从应用菜单打开 **TypeBridge**，页面上会显示本机 IP 和端口，把它填到 Windows 端。
3. 完成，不需要敲命令。

这个页面还能启停/重启服务、改端口、复制地址、通过系统授权窗口放行防火墙。

> 装完如果在应用列表里没看到图标，注销重新登录一次就出现了（服务已设为开机自启，安装脚本也会尽力帮当前用户启动一次）。图标是系统级安装的，机器上所有用户都能看到。

**要求**：Ubuntu 22.04 及以上、**X11 会话**（Wayland 下不可用），已启用输入法（fcitx 或 ibus）。

#### Ubuntu / GNOME 托盘图标不显示

如果日志出现 `AyatanaAppIndicator3 不可用`、`AppIndicator3 不可用`，原因是 `Namespace … not available`，随后显示 `回退到 Gtk.StatusIcon`，说明缺少可选的托盘库，程序已尝试兼容回退。服务仍为 `active (running)` 且能正常连接时，这些缺库提示不表示键鼠转发或安装失败；回退路径可能伴随 GTK 弃用警告。能否看到图标还取决于桌面是否提供托盘支持。

DEB 把 `gir1.2-ayatanaappindicator3-0.1` 列为推荐依赖。使用命令行安装时建议运行 `sudo apt install ./typebridge_3.9.0_all.deb`，让 APT 处理依赖；仅用 `dpkg -i` 或禁用推荐依赖时，可能需要另行安装托盘库：

```bash
sudo apt install gir1.2-ayatanaappindicator3-0.1
systemctl --user restart typebridge
```

GNOME 桌面还需要安装并启用 AppIndicator 扩展；已有并启用该扩展时可以跳过：

```bash
sudo apt install gnome-shell-extension-appindicator
gnome-extensions enable appindicatorsupport@rgcjonas.gmail.com
```

在当前桌面用户的终端执行扩展启用命令，不要加 `sudo`。若新装后提示找不到扩展或图标仍未出现，先注销并重新登录 X11 会话，再在“扩展”应用中确认 **Ubuntu AppIndicators / AppIndicator and KStatusNotifierItem Support** 已启用。其他桌面环境按其托盘机制配置，无需安装 GNOME 扩展。

没有托盘图标时，仍可从应用菜单打开 **TypeBridge**，或运行 `typebridge-ui` 进入设置、查看服务状态和导出诊断日志。重启 TypeBridge 服务会短暂中断当前跨电脑控制。

<details>
<summary>手动安装</summary>

```bash
sudo apt install -y python3-gi gir1.2-gtk-3.0 xdotool libnotify-bin
install -Dm755 typebridge-ubuntu.py ~/.local/bin/typebridge.py
install -m755 ubuntu/typebridge-ui.py ~/.local/bin/typebridge-ui
install -m644 typebridge_protocol.py typebridge_files.py typebridge_diagnostics.py typebridge_updates.py typebridge_version.py ~/.local/bin/
```

`~/.config/systemd/user/typebridge.service`：

```ini
[Unit]
Description=TypeBridge - Windows to Ubuntu input bridge
PartOf=graphical-session.target
After=graphical-session.target

[Service]
ExecStart=/usr/bin/python3 %h/.local/bin/typebridge.py
Restart=on-failure
RestartSec=2
Environment=DISPLAY=:0
Environment=XAUTHORITY=%t/gdm/Xauthority
Environment=GTK_IM_MODULE=fcitx
Environment=QT_IM_MODULE=fcitx
Environment=XMODIFIERS=@im=fcitx

[Install]
WantedBy=graphical-session.target
```

用 ibus 就把三处 `fcitx` 换掉。`XAUTHORITY` **不能照抄**，它随登录管理器而变：gdm/GNOME 是 `%t/gdm/Xauthority`，LightDM / SDDM 一般是 `%h/.Xauthority`，Wayland 会话里还有 `%t/.mutter-Xwaylandauth.*`。填错的表现是服务在跑但键盘注入不了。`.deb` 安装的那份用包装脚本自动挑，手动安装时自己确认一下：

```bash
ls -l /run/user/$(id -u)/gdm/Xauthority ~/.Xauthority 2>/dev/null
```

```bash
systemctl --user daemon-reload
systemctl --user enable --now typebridge
sudo ufw allow 4321:4323/tcp     # 只在可信网络里放行
```

Ubuntu 端配置在 `~/.config/typebridge/config.json`：

```json
{
  "port": 4321,
  "auto_deactivate_fcitx": false,
  "reverse_share": true,
  "hotkey": "ctrl+alt+u",
  "edge_entry": true,
  "file_send_host": ""
}
```

`auto_deactivate_fcitx` 必须保持 `false`，否则拼音进不了输入法。

`reverse_share` 关掉后不再注册全局热键、也不做边缘进入（托盘菜单里的接管仍可用）；`hotkey` 是反向切换键，写法与按键协议一致（`ctrl+alt+u`、`super+grave`，也可以单独用一个 `ScrollLock`）；`edge_entry` 控制"指针顶到共享边停半秒就切过去"。改完 `systemctl --user restart typebridge` 生效。

`file_send_host` 用于指定 Ubuntu 向 Windows 发送文件和剪贴板图片的目标地址。默认留空，跟随已确认的 Windows 控制连接；探测连接不会改变目标，控制连接断开后暂停发送。如果键鼠已连接、文件却因多网卡或代理路由无法返回，可填 Ubuntu 能访问的 **Windows 地址**（例如 Windows 的 Tailscale IP，不带端口），并确保 Windows 文件接收端口（默认 `4323`）可达。修改后重启上述用户服务生效。

</details>

### Windows 端

两种用法选一种：

1. **安装版（推荐）**：下载 `TypeBridgeSetup.exe`，双击运行，按提示选择安装位置和选项。开始菜单快捷方式会自动注册。
2. **免安装**：下载 `TypeBridge.exe`，双击直接运行。

第一次启动都会弹出设置窗口，填**你自己的 Ubuntu 地址和端口**；之后右键托盘图标 →「设置...」可随时修改。

依赖只有系统自带的 .NET Framework 4.x，不需要额外安装运行时。

如果 Windows Terminal 或其他目标程序以管理员权限运行，请在 TypeBridge 托盘菜单选择「以管理员权限重启（兼容管理员终端）」并确认 Windows 授权提示。托盘显示「管理员模式已开启」后，再使用热键或屏幕边缘切换。Windows 的权限隔离会限制普通权限程序对管理员窗口的输入操作。

### Windows 安装版

`TypeBridgeSetup.exe` 是独立安装程序，主程序已经打包在里面，不需要和 `TypeBridge.exe` 放在一起。

安装时可以选择：

- **安装位置**：默认 `%LOCALAPPDATA%\Programs\TypeBridge`，只装给当前用户，不需要管理员权限；
- **开机自动启动**：登录 Windows 后自动在托盘运行，不用每次手动打开；
- **创建桌面快捷方式**：在桌面放一个 TypeBridge 图标。

**开始菜单快捷方式在安装时自动注册**，之后在开始菜单搜索 TypeBridge 就能打开，也会出现在「设置 → 应用」的已安装列表里。

重装或升级会覆盖程序文件，但**保留安装目录里已有的 `typebridge.ini`**，地址和快捷键不会丢。安装包旁边如果放了 `typebridge.ini`，首次安装会一并复制过去，适合批量部署。

装好之后，设置页最下面的「托盘与系统集成」卡片可以随时切换点击托盘图标行为（双击切换键鼠 / 单击打开设置），以及开关开机自启、管理员权限开机自启（免 UAC 弹窗）、桌面快捷方式和开始菜单快捷方式。免安装运行时这张卡片管理的是当前 exe 的集成状态；想要固定位置和开始菜单，用安装版。

卸载：托盘右键 →「卸载 TypeBridge...」，或 Windows「设置 → 应用 → 已安装的应用」里找到 TypeBridge。卸载会删除开始菜单/桌面快捷方式、开机启动项，以及安装目录中的程序文件。

### 命令行

| 命令 | 作用 |
|---|---|
| `TypeBridgeSetup.exe` | 安装到本机（独立安装程序） |
| `TypeBridge.exe --uninstall` | 卸载已安装的副本（Windows「设置 → 应用」用的也是它） |
| `TypeBridge.exe --send "D:\big.iso"` | 直接发送文件，可一次跟多个 |

`--autostart` 由开机启动项自动带上，手动运行不需要。

### 两边怎么连

推荐 Tailscale（自带加密和 NAT 穿透），也可以直接用局域网 IP：

```bash
tailscale ip -4          # 例如 100.x.y.z
ip -4 addr | grep inet   # 局域网地址
```

地址支持填多个，用逗号分隔，程序会**自动挑延迟最低的那条**，适合同时开着代理 / TUN 的情况：

```ini
ip=100.64.0.10, 192.168.1.20
```

## 使用

### 切换键盘鼠标

**联动（默认）**：按一次 `Ctrl + Alt + U`，键盘和鼠标一起交给 Ubuntu；再按一次一起回来。

**分开**：在设置里取消「键盘和鼠标一起切换」，此后

- `Ctrl + Alt + U` 只切键盘，
- `Ctrl + Alt + M` 只切鼠标。

适合「鼠标留在 Windows 查资料、键盘去 Ubuntu 输入」的用法。两个快捷键都能改，但不能相同。

### 反过来：用 Ubuntu 的键鼠操作 Windows

坐在 Ubuntu 前面时不用碰 Windows 的键盘：

- 按 `Ctrl + Alt + U`（Ubuntu 端的全局热键，可在 `~/.config/typebridge/config.json` 里改），Windows 上的光标立刻出现，键盘输入的字符直接打进 Windows 当前窗口。
- 或者把指针推到共享边，直接过渡过去；Windows 正在驱动 Ubuntu 时，搬一下 Ubuntu 的鼠标就能拿回控制权。
- 回来：再按一次 `Ctrl + Alt + U`，或者把 Windows 上的光标顶到共享边继续外推；也可以直接在 Windows 上按 `Ctrl + Alt + U` 收回。

Windows 设置页里的「双向共享」开关（ini 里的 `reverse_enable`）可以整体关掉这个方向。两边同时只有一个方向生效。

> 两边默认用**同一个组合键** `Ctrl + Alt + U`：坐在哪台机器前，按一下就把键鼠交给另一台。别用 `Ctrl + Alt + W`——那是微信的全局热键，按下先弹微信。Ubuntu 端要换键，改 `~/.config/typebridge/config.json` 的 `hotkey`。

### 摆放屏幕

打开设置 →「屏幕排列」，本机所有显示器的位置和大小跟随 Windows 显示设置；按住 Ubuntu 方块拖到任意本机屏幕旁边，松手自动吸附。绿色边段表示可以切换的通路。

摆好之后，鼠标推出绿色共享边段就进入 Ubuntu，从对应边段推回来就回到 Windows。本机屏幕之间正常通行；只有角点相碰或两屏之间有空隙时不会切换。Ubuntu 在右上、无线屏在右下时，可分别通过主屏右上边段和无线屏上边进入 Ubuntu。

同一个卡片下面有「启用边缘切屏」开关，关掉后边缘不再触发切换（方块会变灰），只能用快捷键切；对应 ini 里的 `edge_switch`。注意这个开关是总开关，位置本身仍由拖动决定。

### 传文件

- **发到 Ubuntu**：按住左键把文件拖到屏幕边缘的传送区，或托盘菜单「发送文件…」。
- **发到 Windows**：把文件放进 Ubuntu 桌面的「发送到Windows」文件夹。
- 进度面板可以取消；取消或失败后重发同一文件会接着传。

## 配置项

Windows 端配置在 EXE 同目录的 `typebridge.ini`，设置窗口保存时会重写该文件。

| 键 | 默认 | 说明 |
|---|---|---|
| `ip` | `127.0.0.1` | Ubuntu 地址，可写多个（逗号分隔），自动挑延迟最低的 |
| `port` | `4321` | 控制端口 |
| `keyboard_hotkey` | `Ctrl+Alt+U` | 键盘切换键，也是联动模式的总切换键 |
| `mouse_hotkey` | `Ctrl+Alt+M` | 分开模式下单独切鼠标 |
| `mouse_with_keyboard` | `1` | `1` 联动切换；`0` 键盘鼠标分开 |
| `edge_switch` | `1` | `1` 启用屏幕边缘切换；`0` 关闭 |
| `ubuntu_position` | 空 | Ubuntu 左上角在 Windows 桌面物理坐标中的位置（如 `2560,-100`），支持负坐标，由设置页拖动保存 |
| `switch_edge` | `right` | 兼容旧版的切屏方向：`left` / `right` / `top` / `bottom`；没有新位置配置时用于迁移 |
| `layout_offset` | 空 | 兼容旧版的排列偏移；没有 `ubuntu_position` 时转换为相邻位置 |
| `switch_toast` | `0` | `1` 切换时在右下角弹提示 |
| `file_port` | `4322` | Windows → Ubuntu 的文件端口 |
| `file_recv_port` | `4323` | Ubuntu → Windows 的文件端口 |
| `recv_dir` | 空 | Windows 接收目录，空表示 `下载\typebridge` |
| `remote_dir` | 空 | Ubuntu 接收目录，空表示 Ubuntu 桌面 |
| `reverse_enable` | `1` | `1` 允许 Ubuntu 反向控制本机；`0` 一律拒绝它的接管请求 |
| `tray_click_action` | `toggle` | 点击托盘图标行为：`toggle` 双击切换键鼠，`settings` 单击打开设置 |
| `mouse_hz` | `250` | 鼠标移动上报频率（50–1000）。手写项：改完不要再在设置里点保存 |

**快捷键怎么设**：在设置里点输入框、直接按下想要的组合键即可，不需要记写法。必须带 Ctrl / Alt / Shift 之一；想用一个不会和任何软件冲突的整键，可以单独用 `ScrollLock`、`Pause` 或 `Menu`（在设置里按对应键即可）。

开机自启和快捷方式属于 Windows 系统状态（`HKCU\...\Run` 与开始菜单/桌面的 `.lnk`），不写进 `typebridge.ini`；在设置页「开机与快捷方式」里改即可。

## 安全提示

TypeBridge 走**明文 TCP，没有内置认证或加密**，安全边界完全依赖网络环境：

- 推荐只在 Tailscale / WireGuard 这类加密私有网络里使用。
- 或在可信局域网里使用，并用防火墙限制 4321–4323 端口。
- **不要**在公网路由上做端口转发。
- 能连上 4321 的人可以向 Ubuntu 当前窗口注入按键、移动指针和点击；能连上 4323 的人可以给你投放文件（文件名已做穿越与非法字符过滤）。

Windows 端使用全局键盘/鼠标钩子：只在 Ubuntu 模式下拦截并转发，Windows 模式下全部放行，不记录、不保存输入内容。部分安全软件会把全局钩子标记为敏感行为，这是功能实现所必需的。

## 已知限制

- 仅支持 X11；Wayland 会话不可用。
- 不传画面，不能当远程桌面用，也看不到 Ubuntu 屏幕。
- 鼠标按相对位移转发，无法把指针直接「跳」到 Ubuntu 的某个绝对坐标。
- 不提供候选词界面，中文完全依赖 Ubuntu 输入法。
- 独占全屏的游戏、走原始输入（Raw Input）的程序可能收不到转发。
- 键盘厂商自定义的额外按键可能没有对应的 X11 键名。
- 边缘切换需要两屏有实际接壤的水平或垂直边段；仅角点相碰或留有空隙不能切换。
- 反向共享用 `SendInput` 注入：Windows 上以管理员权限运行的窗口（UAC 提权）收不到这些按键和点击。
- 反向共享时中文要用 **Windows 自己的输入法**——Ubuntu 的候选窗口在另一块屏幕上，看不见。
- 连接是单条 TCP，反向共享要求 Ubuntu 端是 3.7 或更高版本；旧版 Ubuntu 端收到接管请求不会回应，Windows 会拒绝。
- 文件传输是单条连接，速度由网络决定，1 GB 大约 2–3 分钟。
- 明文协议，必须配合 Tailscale 或可信局域网 + 防火墙。

## 从源码构建

推 `main` 由 GitHub Actions 产出 EXE 与 DEB；推 `v*` 标签自动创建 Release。

本地构建：Windows 双击 `build.bat`（用系统自带 .NET Framework，不需要 Visual Studio），会同时产出 `TypeBridge.exe` 和 `TypeBridgeSetup.exe`（安装器把主程序内嵌在里面）；Ubuntu 上 `VERSION=<版本> bash ubuntu/build-deb.sh`，产物在 `dist/`。

Windows 回归测试运行 `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test`。
鼠标回调回归测试运行 `powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-DesktopChecks.ps1 -Executable ./TypeBridge.Tests.exe -Argument --clipboard-sync`，在独立的 Windows 桌面中验证程序移动不会误收回控制、真实移动和点击仍可收回。
多屏与切屏落点回归运行同一桌面测试脚本并传入 `-Argument --layout-runtime`，覆盖共享边段、慢速推边和 48 组排队旧坐标/切屏后真实移动场景；可用 `--handoff-runtime` 单独检查落点。
Ubuntu 回归测试运行 `python3 tests/run_linux.py`，需要 `xvfb`、`x11-utils` 以及正常运行所需的 GTK 和 xdotool。测试在独立的 X11 显示 `:97` 中运行。

Windows 的连接、剪贴板、文件、反向控制和输入钩子分别放在 `BridgeTransport.cs`、`BridgeClipboard.cs`、`BridgeFiles.cs`、`BridgeReverse.cs` 和 `InputHooks.cs`。`ControlProtocol.cs` 管理分帧与有界发送队列。Ubuntu 的文件传输和协议缓冲位于 `typebridge_files.py` 与 `typebridge_protocol.py`。这些模块使用系统运行时和标准库。
